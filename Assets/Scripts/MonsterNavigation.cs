using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class MonsterNavigation
{
    private const float CellSize = 0.125f;
    private const float ReplanInterval = 0.25f;
    private const float RetryInterval = 0.75f;
    private const float WaypointTolerance = 0.01f;
    private const float CastInset = 0.002f;
    private const float GridClearance = 0.02f;
    private const float ArrivalRadius = 0.15f;

    private static readonly Dictionary<(int mask, Vector2 size), NavigationGrid> Grids = new();
    private static Scene _gridScene;

    private readonly Rigidbody2D _body;
    private readonly Vector2 _footprint;
    private readonly Vector2 _offset;
    private readonly ContactFilter2D _walls;
    private readonly RaycastHit2D[] _hit = new RaycastHit2D[1];
    private readonly List<Vector2> _route = new();
    private Vector2 _plannedGoal;
    private int _waypoint;
    private float _nextSearch;
    private bool _foundRoute;

    public MonsterNavigation(Rigidbody2D body, BoxCollider2D collider, LayerMask blockers)
    {
        _body = body;
        _offset = (Vector2)collider.bounds.center - body.position;
        Vector2 size = collider.bounds.size;
        _footprint = new Vector2(Mathf.Round(size.x * 10000f), Mathf.Round(size.y * 10000f)) / 10000f;
        _walls = new ContactFilter2D { useTriggers = false };
        _walls.SetLayerMask(blockers);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGrids()
    {
        Grids.Clear();
        _gridScene = default;
    }

    public Vector2 VelocityTo(Vector2 destination, float speed, bool arrive)
    {
        Vector2 position = _body.position + _offset;
        Vector2 goal = destination + _offset;

        if (CanTravel(position, goal))
        {
            _route.Clear();
            _waypoint = 0;
            _foundRoute = false;
            return Steering(goal - position, speed, arrive);
        }

        float now = Time.fixedTime;
        bool goalMoved = (goal - _plannedGoal).sqrMagnitude >= CellSize * CellSize;
        bool routeBlocked = _waypoint >= _route.Count || !CanTravel(position, _route[_waypoint]);

        if (now >= _nextSearch && (goalMoved || routeBlocked))
        {
            _plannedGoal = goal;
            _waypoint = 0;
            _foundRoute = Grid().FindPath(position, goal, _route);
            _nextSearch = now + (_foundRoute ? ReplanInterval : RetryInterval);
        }

        if (!_foundRoute)
            return Vector2.zero;

        while (_waypoint < _route.Count && (_route[_waypoint] - position).sqrMagnitude <= WaypointTolerance * WaypointTolerance)
            _waypoint++;

        if (_waypoint >= _route.Count || !CanTravel(position, _route[_waypoint]))
            return Vector2.zero;

        return Steering(_route[_waypoint] - position, speed, arrive && _waypoint == _route.Count - 1);
    }

    public void Clear()
    {
        _route.Clear();
        _waypoint = 0;
        _nextSearch = 0f;
        _foundRoute = false;
    }

    private static Vector2 Steering(Vector2 delta, float speed, bool arrive)
    {
        float distance = delta.magnitude;
        if (distance < 0.005f)
            return Vector2.zero;

        if (arrive)
            speed *= Mathf.Min(1f, distance / ArrivalRadius);

        return delta / distance * Mathf.Min(speed, distance / Time.fixedDeltaTime);
    }

    private bool CanTravel(Vector2 from, Vector2 to)
    {
        // A small inset lets a body already touching a wall move away. The full collider still resolves contacts.
        return CorridorClear(from, to, _footprint - Vector2.one * CastInset, _walls, _hit);
    }

    private NavigationGrid Grid()
    {
        Scene scene = _body.gameObject.scene;
        if (_gridScene != scene)
        {
            Grids.Clear();
            _gridScene = scene;
        }

        var key = (_walls.layerMask.value, _footprint);
        if (!Grids.TryGetValue(key, out NavigationGrid grid))
        {
            grid = new NavigationGrid(scene, _footprint, _walls);
            Grids.Add(key, grid);
        }

        return grid;
    }

    private static bool CorridorClear(Vector2 from, Vector2 to, Vector2 size, ContactFilter2D walls, RaycastHit2D[] hit)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        return distance < 0.0001f || Physics2D.BoxCast(from, size, 0f, delta / distance, walls, hit, distance) == 0;
    }

    private sealed class NavigationGrid
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new(1, 1), new(-1, 1), new(1, -1), new(-1, -1)
        };

        private readonly Vector2 _origin;
        private readonly Vector2 _size;
        private readonly Vector2 _anchorSize;
        private readonly ContactFilter2D _walls;
        private readonly int _width;
        private readonly int _height;
        private readonly sbyte[] _occupancy;
        private readonly byte[] _checkedEdges;
        private readonly byte[] _openEdges;
        private readonly float[] _cost;
        private readonly int[] _parent;
        private readonly Collider2D[] _overlap = new Collider2D[1];
        private readonly RaycastHit2D[] _hit = new RaycastHit2D[1];
        private readonly SortedSet<(float priority, int cell)> _frontier = new();

        public NavigationGrid(Scene scene, Vector2 footprint, ContactFilter2D walls)
        {
            _size = footprint + Vector2.one * GridClearance;
            _anchorSize = footprint - Vector2.one * CastInset;
            _walls = walls;

            Bounds bounds = default;
            bool hasWalls = false;
            foreach (Collider2D collider in Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude))
            {
                if (collider.gameObject.scene != scene || !collider.enabled || collider.isTrigger ||
                    (walls.layerMask.value & (1 << collider.gameObject.layer)) == 0)
                    continue;

                if (hasWalls)
                    bounds.Encapsulate(collider.bounds);
                else
                    bounds = collider.bounds;
                hasWalls = true;
            }

            _origin = bounds.min;
            _width = Mathf.CeilToInt(bounds.size.x / CellSize) + 1;
            _height = Mathf.CeilToInt(bounds.size.y / CellSize) + 1;
            int count = _width * _height;
            _occupancy = new sbyte[count];
            _checkedEdges = new byte[count];
            _openEdges = new byte[count];
            _cost = new float[count];
            _parent = new int[count];
        }

        public bool FindPath(Vector2 startPosition, Vector2 goalPosition, List<Vector2> route)
        {
            route.Clear();
            int start = FindAnchor(startPosition);
            int goal = FindAnchor(goalPosition);
            if (start < 0 || goal < 0)
                return false;

            System.Array.Fill(_cost, float.PositiveInfinity);
            _frontier.Clear();
            _cost[start] = 0f;
            _frontier.Add((Heuristic(start, goal), start));

            while (_frontier.Count > 0)
            {
                var current = _frontier.Min;
                _frontier.Remove(current);
                int cell = current.cell;
                if (cell == goal)
                {
                    route.Add(goalPosition);
                    while (cell != start)
                    {
                        route.Add(Position(cell));
                        cell = _parent[cell];
                    }
                    route.Add(Position(start));
                    route.Reverse();
                    return true;
                }

                Vector2Int coords = Coordinates(cell);
                for (int i = 0; i < Directions.Length; i++)
                {
                    int neighbor = Index(coords + Directions[i]);
                    if (neighbor < 0)
                        continue;

                    float cost = _cost[cell] + (i < 4 ? 1f : 1.41421356f);
                    if (cost >= _cost[neighbor] || !CanCross(cell, neighbor, i))
                        continue;

                    float heuristic = Heuristic(neighbor, goal);
                    if (!float.IsPositiveInfinity(_cost[neighbor]))
                        _frontier.Remove((_cost[neighbor] + heuristic, neighbor));
                    _cost[neighbor] = cost;
                    _parent[neighbor] = cell;
                    _frontier.Add((cost + heuristic, neighbor));
                }
            }

            return false;
        }

        private bool CanCross(int from, int to, int direction)
        {
            byte bit = (byte)(1 << direction);
            if ((_checkedEdges[from] & bit) == 0)
            {
                _checkedEdges[from] |= bit;
                if (Walkable(to) && CorridorClear(Position(from), Position(to), _size, _walls, _hit))
                    _openEdges[from] |= bit;
            }
            return (_openEdges[from] & bit) != 0;
        }

        private bool Walkable(int cell)
        {
            if (_occupancy[cell] == 0)
                _occupancy[cell] = Physics2D.OverlapBox(Position(cell), _size, 0f, _walls, _overlap) == 0 ? (sbyte)1 : (sbyte)-1;
            return _occupancy[cell] == 1;
        }

        private int FindAnchor(Vector2 position)
        {
            Vector2 relative = (position - _origin) / CellSize;
            int x = Mathf.RoundToInt(relative.x);
            int y = Mathf.RoundToInt(relative.y);
            int closest = -1;
            float best = float.PositiveInfinity;

            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int cell = Index(new Vector2Int(x + dx, y + dy));
                if (cell < 0)
                    continue;

                Vector2 point = Position(cell);
                float distance = (point - position).sqrMagnitude;
                if (distance >= best || !Walkable(cell) ||
                    !CorridorClear(position, point, _anchorSize, _walls, _hit))
                    continue;

                best = distance;
                closest = cell;
            }

            return closest;
        }

        private int Index(Vector2Int cell) =>
            cell.x >= 0 && cell.x < _width && cell.y >= 0 && cell.y < _height ? cell.y * _width + cell.x : -1;

        private Vector2Int Coordinates(int cell) => new(cell % _width, cell / _width);
        private Vector2 Position(int cell) => _origin + (Vector2)Coordinates(cell) * CellSize;
        private float Heuristic(int from, int to) => Vector2.Distance(Coordinates(from), Coordinates(to));
    }
}
