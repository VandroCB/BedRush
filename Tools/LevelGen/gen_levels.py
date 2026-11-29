#!/usr/bin/env python3
"""
BedRush level generator.

Rebuilds the MAP of Level1/2/3 (walls, floor, bed, monsters, power-ups) from the ASCII
layouts in levels.py. Everything else in each scene (player, camera, UI, LevelManager,
lights, audio) is left untouched.

Usage (from the repo root, with the Unity editor closed or the scene not open):
    python Tools/LevelGen/gen_levels.py            # preview + validate + write the scenes
    python Tools/LevelGen/gen_levels.py --preview  # only PNG previews and validation

Previews are written to Tools/LevelGen/preview/.
"""
import math
import os
import re
import sys
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
from levels import LEVELS  # noqa: E402

CELL = 0.32                      # one map cell = one Wall prefab (32 px)
MONSTER_SCRIPT = '656a22cd75786b843a4288831108d406'
MAP_PREFABS = ['Wall', 'Wall45', 'Monster', 'MonsterNormal', 'MonsterFast', 'Battery', 'Heart',
               'Lantern', 'SuperLantern', 'Mask', 'ShockWave', 'Bed']
PICKUPS = {'b': 'Battery', 'h': 'Heart', 'l': 'Lantern', 's': 'SuperLantern', 'm': 'Mask', 'w': 'ShockWave'}
MONSTERS = {'slow': 'Monster', 'normal': 'MonsterNormal', 'fast': 'MonsterFast'}
PLAYER_HALF = (0.08, 0.12)       # half of the player's BoxCollider2D
MONSTER_HALF = (0.08, 0.08)
PLAYER_SPEED = 0.30              # units / second (GameConfig PlayerSpeedPx = 30)


# --------------------------------------------------------------------------- layout -> geometry
class Layout:
    def __init__(self, name, spec):
        self.name = name
        rows = spec['map']
        self.W = max(len(r) for r in rows)
        self.H = len(rows)
        self.errors = [f'row {i} is {len(r)} characters long, expected {self.W}'
                       for i, r in enumerate(rows) if len(r) != self.W]
        grid = [list(r.ljust(self.W)) for r in rows]
        # optional "things": (character, row, column) placed on top of the drawing
        for k, r, c in spec.get('things', []):
            if not (0 <= r < self.H and 0 <= c < self.W) or grid[r][c] != '.':
                self.errors.append(f'thing {k!r} at row {r} col {c} is not on a free floor cell')
            else:
                grid[r][c] = k
        self.rows = [''.join(r) for r in grid]
        self.walls = set()      # (cx, cy, angle) in cell coords (x right, y DOWN), angle 0 / 90
        self.diags = []          # (r, c, char)
        self.full = set()        # (r, c) cells fully covered by floor
        self.half = []           # (r, c, char, side) half floor cells; side = 'UL','LR','LL','UR'
        self.entities = []       # (prefab, name, col_center, row_center, patrol)
        self.player = None
        self._parse(spec)

    def ch(self, r, c):
        return self.rows[r][c] if 0 <= r < self.H and 0 <= c < self.W else ' '

    def _parse(self, spec):
        void = lambda r, c: self.ch(r, c) == ' '
        diag = lambda r, c: self.ch(r, c) in '/\\'
        counts = {}
        for r in range(self.H):
            for c in range(self.W):
                k = self.ch(r, c)
                if k == ' ':
                    continue
                if k in '/\\':
                    # '/' : halves UL (left, top) and LR (right, bottom);  '\' : LL (left, bottom) and UR (right, top)
                    if k == '/':
                        halves = {'UL': [(r, c - 1), (r - 1, c)], 'LR': [(r, c + 1), (r + 1, c)]}
                    else:
                        halves = {'LL': [(r, c - 1), (r + 1, c)], 'UR': [(r, c + 1), (r - 1, c)]}
                    floor_sides = []
                    for side, nb in halves.items():
                        v = [void(*n) for n in nb]
                        if v[0] != v[1]:
                            self.errors.append(f'diagonal at row {r} col {c}: side {side} touches both void and floor')
                        if not v[0] and not v[1]:
                            floor_sides.append(side)
                    if not floor_sides:
                        self.errors.append(f'diagonal at row {r} col {c} has no floor side')
                    self.diags.append((r, c, k))
                    if len(floor_sides) == 2:
                        self.full.add((r, c))
                    elif floor_sides:
                        self.half.append((r, c, k, floor_sides[0]))
                    continue
                self.full.add((r, c))
                x, y = c + 0.5, r + 0.5
                if k == '@':
                    self.player = (x, y)
                elif k == '$':
                    self.entities.append(('Bed', 'Bed', x, y, None))
                elif k in PICKUPS:
                    p = PICKUPS[k]
                    counts[p] = counts.get(p, 0) + 1
                    self.entities.append((p, p if counts[p] == 1 else f'{p} ({counts[p] - 1})', x, y, None))
                elif k.isupper():
                    if k not in spec['monsters']:
                        self.errors.append(f'monster {k} has no entry in "monsters"')
                        continue
                    kind, patrol = spec['monsters'][k]
                    self.entities.append((MONSTERS[kind], f'{MONSTERS[kind]} {k}', x, y, patrol))
                elif k != '.':
                    self.errors.append(f'unknown character {k!r} at row {r} col {c}')
        if self.player is None:
            self.errors.append('no player (@)')
        # outer walls: every edge between a void cell and a (non diagonal) floor cell
        for r in range(self.H + 1):
            for c in range(self.W):
                a, b = (r - 1, c), (r, c)
                if not diag(*a) and not diag(*b) and void(*a) != void(*b):
                    self.walls.add((c + 0.5, float(r), 0))
        for r in range(self.H):
            for c in range(self.W + 1):
                a, b = (r, c - 1), (r, c)
                if not diag(*a) and not diag(*b) and void(*a) != void(*b):
                    self.walls.add((float(c), r + 0.5, 90))
        # inner walls, in vertex coordinates: ('h', y, x1, x2) / ('v', x, y1, y2)
        for w in spec.get('walls', []):
            kind, line, a, b = w
            a, b = sorted((a, b))
            for i in range(a, b):
                if kind == 'h':
                    self.walls.add((i + 0.5, float(line), 0))
                else:
                    self.walls.add((float(line), i + 0.5, 90))

    # cell coords -> world (player at the origin, y up)
    def world(self, x, y):
        return (x - self.player[0]) * CELL, (self.player[1] - y) * CELL

    def wall_segments(self):
        """World segments (x1, y1, x2, y2) of every wall, for previews and validation."""
        segs = []
        for cx, cy, ang in self.walls:
            if ang == 0:
                segs.append(self.world(cx - 0.5, cy) + self.world(cx + 0.5, cy))
            else:
                segs.append(self.world(cx, cy - 0.5) + self.world(cx, cy + 0.5))
        for r, c, k in self.diags:
            if k == '/':
                segs.append(self.world(c, r + 1) + self.world(c + 1, r))
            else:
                segs.append(self.world(c, r) + self.world(c + 1, r + 1))
        return segs

    def floor_rects(self):
        """Merged axis-aligned floor rectangles in cell coords: (c1, r1, c2, r2)."""
        runs = {}
        for r in range(self.H):
            c = 0
            while c < self.W:
                if (r, c) in self.full:
                    c0 = c
                    while (r, c) in self.full:
                        c += 1
                    runs.setdefault((c0, c), []).append(r)
                else:
                    c += 1
        rects = []
        for (c0, c1), rs in runs.items():
            rs.sort()
            start = prev = rs[0]
            for r in rs[1:] + [None]:
                if r is None or r != prev + 1:
                    rects.append((c0, start, c1, prev + 1))
                    start = r
                prev = r
        return rects

    def floor_bands(self):
        """Rotated rectangles covering the half floor cells: (cx, cy, angle) in cell coords."""
        off = {'UL': (-0.25, -0.25), 'LR': (0.25, 0.25), 'LL': (-0.25, 0.25), 'UR': (0.25, -0.25)}
        out = []
        for r, c, k, side in self.half:
            dx, dy = off[side]
            out.append((c + 0.5 + dx, r + 0.5 + dy, 45 if k == '/' else -45))
        return out


# --------------------------------------------------------------------------- validation
def walk_grid(layout, half, step=0.04):
    segs = layout.wall_segments()
    xs = [v for s in segs for v in (s[0], s[2])]
    ys = [v for s in segs for v in (s[1], s[3])]
    x0, y0 = min(xs) - 0.6, min(ys) - 0.6
    nx, ny = int((max(xs) + 0.6 - x0) / step) + 1, int((max(ys) + 0.6 - y0) / step) + 1
    blocked = [bytearray(nx) for _ in range(ny)]
    ex, ey = half[0] + 0.021, half[1] + 0.021
    for x1, y1, x2, y2 in segs:
        n = max(2, int(math.hypot(x2 - x1, y2 - y1) / 0.015) + 1)
        for i in range(n + 1):
            px, py = x1 + (x2 - x1) * i / n, y1 + (y2 - y1) * i / n
            ia, ib = math.ceil((px - ex - x0) / step), math.floor((px + ex - x0) / step)
            ja, jb = math.ceil((py - ey - y0) / step), math.floor((py + ey - y0) / step)
            for j in range(max(ja, 0), min(jb, ny - 1) + 1):
                row = blocked[j]
                for k in range(max(ia, 0), min(ib, nx - 1) + 1):
                    row[k] = 1
    return blocked, x0, y0, nx, ny, step


def bfs(grid, start):
    blocked, x0, y0, nx, ny, step = grid
    si, sj = round((start[0] - x0) / step), round((start[1] - y0) / step)
    dist = {(si, sj): 0.0}
    q = deque([(si, sj)])
    leak = False
    while q:
        i, j = q.popleft()
        d = dist[(i, j)]
        for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, j + dj
            if not (0 <= a < nx and 0 <= b < ny):
                leak = True
                continue
            if blocked[b][a] or (a, b) in dist:
                continue
            dist[(a, b)] = d + step
            q.append((a, b))
    return dist, leak


def validate(layout):
    errors = list(layout.errors)
    info = {}
    if errors:
        return errors, info
    pg = walk_grid(layout, PLAYER_HALF)
    pd, leak = bfs(pg, (0.0, 0.0))
    if leak:
        errors.append('the map is not closed: the player can walk out of it')
    mg = walk_grid(layout, MONSTER_HALF)
    md, _ = bfs(mg, (0.0, 0.0))

    def cell(grid, x, y):
        return round((x - grid[1]) / grid[5]), round((y - grid[2]) / grid[5])

    for prefab, name, cx, cy, patrol in layout.entities:
        x, y = layout.world(cx, cy)
        if prefab.startswith('Monster'):
            pts = [(x, y)] + [(x + dx * CELL, y - dy * CELL) for dx, dy in (patrol or [])]
            for p in pts:
                if cell(mg, *p) not in md:
                    errors.append(f'{name}: point ({p[0]:.2f}, {p[1]:.2f}) is inside a wall or unreachable')
        else:
            k = cell(pg, x, y)
            if k not in pd:
                errors.append(f'{name} cannot be reached by the player')
            elif prefab == 'Bed':
                info['bed_path'] = pd[k]
    return errors, info


# --------------------------------------------------------------------------- preview
def preview(layout, path):
    from PIL import Image, ImageDraw
    K = 44
    M = 30
    im = Image.new('RGB', (layout.W * K + 2 * M, layout.H * K + 2 * M), (16, 16, 34))
    d = ImageDraw.Draw(im)
    P = lambda x, y: (M + x * K, M + y * K)
    for c0, r0, c1, r1 in layout.floor_rects():
        d.rectangle([P(c0, r0), P(c1, r1)], fill=(70, 70, 78))
    for cx, cy, ang in layout.floor_bands():
        a = math.radians(-ang)
        hx, hy = math.sqrt(2) / 2, math.sqrt(2) / 4
        pts = []
        for sx, sy in ((-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)):
            pts.append(P(cx + sx * math.cos(a) - sy * math.sin(a), cy + sx * math.sin(a) + sy * math.cos(a)))
        d.polygon(pts, fill=(70, 70, 78))
    for i in range(layout.W + 1):
        d.line([P(i, 0), P(i, layout.H)], fill=(40, 40, 60))
        if i < layout.W:
            d.text((M + i * K + K / 2 - 6, 8), str(i), fill=(130, 130, 160))
    for j in range(layout.H + 1):
        d.line([P(0, j), P(layout.W, j)], fill=(40, 40, 60))
        if j < layout.H:
            d.text((6, M + j * K + K / 2 - 6), str(j), fill=(130, 130, 160))
    for cx, cy, ang in layout.walls:
        if ang == 0:
            d.line([P(cx - 0.5, cy), P(cx + 0.5, cy)], fill=(214, 150, 70), width=6)
        else:
            d.line([P(cx, cy - 0.5), P(cx, cy + 0.5)], fill=(214, 150, 70), width=6)
    for r, c, k in layout.diags:
        if k == '/':
            d.line([P(c, r + 1), P(c + 1, r)], fill=(240, 180, 60), width=6)
        else:
            d.line([P(c, r), P(c + 1, r + 1)], fill=(240, 180, 60), width=6)
    cols = {'Monster': (60, 230, 60), 'MonsterNormal': (255, 130, 40), 'MonsterFast': (190, 60, 255),
            'Battery': (150, 255, 120), 'Heart': (255, 60, 80), 'Lantern': (255, 220, 90),
            'SuperLantern': (150, 220, 255), 'ShockWave': (150, 160, 255), 'Mask': (210, 160, 120),
            'Bed': (255, 255, 255)}
    for prefab, name, cx, cy, patrol in layout.entities:
        col = cols[prefab]
        if patrol:
            pts = [P(cx + dx, cy + dy) for dx, dy in patrol]
            d.line(pts + [pts[0]], fill=(255, 255, 0), width=2)
        s = {'Bed': (0.6, 0.35)}.get(prefab, (0.25, 0.25))
        if prefab.startswith('Monster'):
            d.ellipse([P(cx - 0.3, cy - 0.3), P(cx + 0.3, cy + 0.3)], fill=col, outline=(0, 0, 0))
            d.text(P(cx - 0.1, cy - 0.15), name[-1], fill=(0, 0, 0))
        else:
            d.rectangle([P(cx - s[0], cy - s[1]), P(cx + s[0], cy + s[1])], fill=col, outline=(0, 0, 0))
            d.text(P(cx - 0.12, cy - 0.15), {v: k for k, v in PICKUPS.items()}.get(prefab, '$'), fill=(0, 0, 0))
    px, py = layout.player
    d.rectangle([P(px - 0.25, py - 0.38), P(px + 0.25, py + 0.38)], fill=(60, 200, 255), outline=(0, 0, 0))
    d.text(P(px - 0.1, py - 0.15), '@', fill=(0, 0, 0))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)


# --------------------------------------------------------------------------- Unity YAML
def fnum(v):
    v = round(v, 4)
    if v == 0:
        return '0'
    return repr(int(v)) if v == int(v) else repr(v)


def prefab_info(name):
    path = os.path.join(ROOT, 'Assets', 'Prefabs', name + '.prefab')
    guid = re.search(r'^guid: (\w+)', open(path + '.meta', encoding='utf-8').read(), re.M).group(1)
    txt = open(path, encoding='utf-8').read().replace('\r\n', '\n')
    info = dict(guid=guid, tf=None, go=None, mon=None)
    for b in re.split(r'\n(?=--- !u!)', txt):
        m = re.match(r'--- !u!(\d+) &(-?\d+)', b)
        if not m:
            continue
        if m.group(1) == '4' and 'm_Father: {fileID: 0}' in b:
            info['tf'] = m.group(2)
            info['go'] = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', b).group(1)
        if m.group(1) == '114' and MONSTER_SCRIPT in b:
            info['mon'] = m.group(2)
    assert info['tf'] and info['go'], name
    return info


def instance_block(pid, info, name, x, y, parent='0', angle=0, scale=None, patrol=None):
    mods = []

    def mod(target, path, value):
        mods.append(f"    - target: {{fileID: {target}, guid: {info['guid']}, type: 3}}\n"
                    f"      propertyPath: {path}\n      value: {value}\n      objectReference: {{fileID: 0}}")

    mod(info['go'], 'm_Name', name)
    if scale is not None:
        for ax in 'xyz':
            mod(info['tf'], f'm_LocalScale.{ax}', fnum(scale))
        mod(info['tf'], 'm_ConstrainProportionsScale', 1)
    mod(info['tf'], 'm_LocalPosition.x', fnum(x))
    mod(info['tf'], 'm_LocalPosition.y', fnum(y))
    mod(info['tf'], 'm_LocalPosition.z', 0)
    half = math.radians(angle) / 2
    mod(info['tf'], 'm_LocalRotation.w', repr(round(math.cos(half), 8)) if angle else 1)
    mod(info['tf'], 'm_LocalRotation.x', 0)
    mod(info['tf'], 'm_LocalRotation.y', 0)
    mod(info['tf'], 'm_LocalRotation.z', repr(round(math.sin(half), 8)) if angle else 0)
    mod(info['tf'], 'm_LocalEulerAnglesHint.x', 0)
    mod(info['tf'], 'm_LocalEulerAnglesHint.y', 0)
    mod(info['tf'], 'm_LocalEulerAnglesHint.z', fnum(angle))
    if patrol:
        mod(info['mon'], 'patrolOffsets.Array.size', len(patrol))
        for i, (dx, dy) in enumerate(patrol):
            mod(info['mon'], f'patrolOffsets.Array.data[{i}].x', fnum(dx * CELL))
            mod(info['mon'], f'patrolOffsets.Array.data[{i}].y', fnum(-dy * CELL))
    return (f"--- !u!1001 &{pid}\nPrefabInstance:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n"
            f"  m_Modification:\n    serializedVersion: 3\n    m_TransformParent: {{fileID: {parent}}}\n"
            f"    m_Modifications:\n" + '\n'.join(mods) + "\n"
            f"    m_RemovedComponents: []\n    m_RemovedGameObjects: []\n    m_AddedGameObjects: []\n"
            f"    m_AddedComponents: []\n"
            f"  m_SourcePrefab: {{fileID: 100100000, guid: {info['guid']}, type: 3}}")


def stripped_transform(tid, info, pid):
    return (f"--- !u!4 &{tid} stripped\nTransform:\n"
            f"  m_CorrespondingSourceObject: {{fileID: {info['tf']}, guid: {info['guid']}, type: 3}}\n"
            f"  m_PrefabInstance: {{fileID: {pid}}}\n  m_PrefabAsset: {{fileID: 0}}")


def set_list(block, key, ids):
    pat = re.compile(r'  ' + key + r':(?: \[\]|(?:\n  - \{fileID: -?\d+\})+)')
    assert pat.search(block), key
    new = f'  {key}:' + (''.join(f'\n  - {{fileID: {i}}}' for i in ids) if ids else ' []')
    return pat.sub(lambda _: new, block, count=1)


def get_list(block, key):
    m = re.search(r'  ' + key + r':((?:\n  - \{fileID: -?\d+\})*)', block)
    return re.findall(r'fileID: (-?\d+)', m.group(1))


def write_scene(layout, scene_path, prefabs):
    raw = open(scene_path, encoding='utf-8', newline='').read()
    crlf = '\r\n' in raw
    txt = raw.replace('\r\n', '\n').rstrip('\n')
    blocks = re.split(r'\n(?=--- !u!)', txt)
    header, blocks = blocks[0], blocks[1:]
    guid_names = {p['guid']: n for n, p in prefabs.items()}

    def bid(b):
        return re.match(r'--- !u!\d+ &(-?\d+)', b).group(1)

    def cls(b):
        return b.split('\n')[1].rstrip(':')

    removed = set()
    # 1. prefab instances of map objects, and their stripped children
    for b in blocks:
        if cls(b) == 'PrefabInstance':
            g = re.search(r'm_SourcePrefab: \{fileID: \d+, guid: (\w+)', b).group(1)
            if g in guid_names:
                removed.add(bid(b))
    for b in blocks:
        if ' stripped' in b.split('\n')[0]:
            m = re.search(r'm_PrefabInstance: \{fileID: (-?\d+)\}', b)
            if m and m.group(1) in removed:
                removed.add(bid(b))
    # components added in the scene on top of a removed instance (e.g. an extra Bed script on the old bed)
    for b in blocks:
        m = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', b)
        if m and m.group(1) in removed:
            removed.add(bid(b))
    # 2. floor squares
    square_gos = {bid(b) for b in blocks if cls(b) == 'GameObject' and ' stripped' not in b.split('\n')[0]
                  and re.search(r'm_Name: Square', b)}
    square_tpl = {}
    for b in blocks:
        m = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', b)
        if bid(b) in square_gos or (m and m.group(1) in square_gos):
            removed.add(bid(b))
            square_tpl.setdefault(cls(b), b)
    assert set(square_tpl) == {'GameObject', 'Transform', 'SpriteRenderer'}, 'no floor Square to use as template'

    kept = [b for b in blocks if bid(b) not in removed]
    names = {bid(b): re.search(r'm_Name: (.*)', b).group(1) for b in kept
             if cls(b) == 'GameObject' and ' stripped' not in b.split('\n')[0]}
    special = {}
    for i, b in enumerate(kept):
        if cls(b) == 'Transform' and ' stripped' not in b.split('\n')[0]:
            n = names.get(re.search(r'm_GameObject: \{fileID: (-?\d+)\}', b).group(1))
            if n in ('Map', 'BG'):
                special[n] = i
        if cls(b) == 'SceneRoots':
            special['roots'] = i
    assert set(special) == {'Map', 'BG', 'roots'}, special
    for i, b in enumerate(kept):
        if i in special.values():
            continue
        for ref in re.findall(r'fileID: (-?\d+)', b):
            assert ref not in removed, f'{scene_path}: block {bid(b)} still references removed object {ref}'

    used = {bid(b) for b in kept}
    counter = [410000000]

    def new_id():
        while True:
            counter[0] += 7919
            if str(counter[0]) not in used:
                used.add(str(counter[0]))
                return str(counter[0])

    def vec(b, key):
        return [float(v) for v in re.findall(r'[xyz]: (-?[\d.e-]+)', re.search(key + r': \{(.*?)\}', b).group(1))]

    map_tf, bg_tf = bid(kept[special['Map']]), bid(kept[special['BG']])
    map_pos, bg_pos = vec(kept[special['Map']], 'm_LocalPosition'), vec(kept[special['BG']], 'm_LocalPosition')

    new_blocks, map_children, bg_children, roots = [], [], [], []
    # walls (children of Map)
    n = 0
    for cx, cy, ang in sorted(layout.walls, key=lambda w: (w[1], w[0])):
        x, y = layout.world(cx, cy)
        pid, tid = new_id(), new_id()
        new_blocks.append(instance_block(pid, prefabs['Wall'], 'Wall' if n == 0 else f'Wall ({n})',
                                         x - map_pos[0], y - map_pos[1], map_tf, ang))
        new_blocks.append(stripped_transform(tid, prefabs['Wall'], pid))
        map_children.append(tid)
        n += 1
    n = 0
    for r, c, k in sorted(layout.diags):
        x, y = layout.world(c + 0.5, r + 0.5)
        pid, tid = new_id(), new_id()
        new_blocks.append(instance_block(pid, prefabs['Wall45'], 'Wall45' if n == 0 else f'Wall45 ({n})',
                                         x - map_pos[0], y - map_pos[1], map_tf, -90 if k == '/' else 0))
        new_blocks.append(stripped_transform(tid, prefabs['Wall45'], pid))
        map_children.append(tid)
        n += 1
    # bed, monsters, power-ups (scene roots)
    for prefab, name, cx, cy, patrol in layout.entities:
        x, y = layout.world(cx, cy)
        pid = new_id()
        new_blocks.append(instance_block(pid, prefabs[prefab], name, x, y, '0',
                                         scale=0.5 if prefab == 'Battery' else None, patrol=patrol))
        roots.append(pid)
    # floor (children of BG)
    quads = []
    for c0, r0, c1, r1 in layout.floor_rects():
        x, y = layout.world((c0 + c1) / 2, (r0 + r1) / 2)
        quads.append((x, y, (c1 - c0) * CELL, (r1 - r0) * CELL, 0))
    for cx, cy, ang in layout.floor_bands():
        x, y = layout.world(cx, cy)
        quads.append((x, y, math.sqrt(2) * CELL, math.sqrt(2) / 2 * CELL, ang))
    for i, (x, y, w, h, ang) in enumerate(quads):
        go, tf, sr = new_id(), new_id(), new_id()
        g = square_tpl['GameObject']
        g = re.sub(r'^--- !u!1 &-?\d+', f'--- !u!1 &{go}', g)
        g = re.sub(r'  m_Component:(?:\n  - component: \{fileID: -?\d+\})+',
                   f'  m_Component:\n  - component: {{fileID: {tf}}}\n  - component: {{fileID: {sr}}}', g)
        g = re.sub(r'm_Name: .*', 'm_Name: ' + ('Square' if i == 0 else f'Square ({i})'), g)
        half = math.radians(ang) / 2
        t = (f"--- !u!4 &{tf}\nTransform:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n"
             f"  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_GameObject: {{fileID: {go}}}\n"
             f"  serializedVersion: 2\n"
             f"  m_LocalRotation: {{x: 0, y: 0, z: {repr(round(math.sin(half), 8)) if ang else 0}, "
             f"w: {repr(round(math.cos(half), 8)) if ang else 1}}}\n"
             f"  m_LocalPosition: {{x: {fnum(x - bg_pos[0])}, y: {fnum(y - bg_pos[1])}, z: 20}}\n"
             f"  m_LocalScale: {{x: {fnum(w)}, y: {fnum(h)}, z: 1}}\n  m_ConstrainProportionsScale: 0\n"
             f"  m_Children: []\n  m_Father: {{fileID: {bg_tf}}}\n"
             f"  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: {fnum(ang)}}}")
        s = square_tpl['SpriteRenderer']
        s = re.sub(r'^--- !u!212 &-?\d+', f'--- !u!212 &{sr}', s)
        s = re.sub(r'm_GameObject: \{fileID: -?\d+\}', f'm_GameObject: {{fileID: {go}}}', s)
        new_blocks += [g, t, s]
        bg_children.append(tf)

    i = special['Map']
    kept[i] = set_list(kept[i], 'm_Children', [c for c in get_list(kept[i], 'm_Children') if c not in removed] + map_children)
    i = special['BG']
    kept[i] = set_list(kept[i], 'm_Children', [c for c in get_list(kept[i], 'm_Children') if c not in removed] + bg_children)
    i = special['roots']
    kept[i] = set_list(kept[i], 'm_Roots', [c for c in get_list(kept[i], 'm_Roots') if c not in removed] + roots)

    roots_block = kept.pop(special['roots'])
    out = '\n'.join([header] + kept + new_blocks + [roots_block]) + '\n'
    if crlf:
        out = out.replace('\n', '\r\n')
    open(scene_path, 'w', encoding='utf-8', newline='').write(out)


# --------------------------------------------------------------------------- main
def main():
    only_preview = '--preview' in sys.argv
    prefabs = {n: prefab_info(n) for n in MAP_PREFABS}
    ok = True
    for name, spec in LEVELS.items():
        layout = Layout(name, spec)
        errors, info = validate(layout)
        if layout.player:
            preview(layout, os.path.join(HERE, 'preview', name + '.png'))
        kinds = {}
        for prefab, *_ in layout.entities:
            kinds[prefab] = kinds.get(prefab, 0) + 1
        print(f'== {name}: {layout.W}x{layout.H} cells, {len(layout.walls)} walls, {len(layout.diags)} diagonals')
        print('   ' + ', '.join(f'{k} x{v}' for k, v in sorted(kinds.items())))
        if 'bed_path' in info:
            print(f"   shortest path to the bed: {info['bed_path']:.1f} units (~{info['bed_path'] / PLAYER_SPEED:.0f} s walking)")
        for e in errors:
            ok = False
            print('   ERROR: ' + e)
        if not errors and not only_preview:
            write_scene(layout, os.path.join(ROOT, 'Assets', 'Scenes', name + '.unity'), prefabs)
            print('   scene written')
    sys.exit(0 if ok else 1)


if __name__ == '__main__':
    main()
