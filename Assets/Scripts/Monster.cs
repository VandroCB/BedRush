using System.Collections.Generic;
using UnityEngine;

public enum MonsterSpeed
{
    Slow,
    Normal,
    Fast
}


// A monster. It patrols between points, hunts the player when it has a clear line of sight,
// and when hit by the focused flashlight beam it is blinded: it retreats along the beam
// and can't hurt the player until it recovers.
// Touching the player removes hearts.

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class Monster : MonoBehaviour
{
    private enum Behaviour { Patrol, Chase, Search, Retreat, Stunned }

    private static readonly DecisionAction<Monster, Behaviour> PatrolAction = new(Behaviour.Patrol);

    private static readonly DecisionNode<Monster, Behaviour> BehaviourTree =
        new Decision<Monster, Behaviour>(monster => monster.IsStunned,
            new DecisionAction<Monster, Behaviour>(Behaviour.Stunned),
            new Decision<Monster, Behaviour>(monster => monster.IsBlinded,
                new DecisionAction<Monster, Behaviour>(Behaviour.Retreat),
                new Decision<Monster, Behaviour>(monster => monster.PlayerHidden,
                    PatrolAction,
                    new Decision<Monster, Behaviour>(monster => monster.CanSeePlayer(),
                        new DecisionAction<Monster, Behaviour>(Behaviour.Chase),
                        new Decision<Monster, Behaviour>(monster => monster._loseSightTimer > 0f,
                            new DecisionAction<Monster, Behaviour>(Behaviour.Search),
                            PatrolAction)))));

    [Header("Behaviour")]
    [Tooltip("How fast this monster moves. The actual speeds are in GameConfig.txt")]
    [SerializeField] private MonsterSpeed speedTier = MonsterSpeed.Normal;
    [Tooltip("Optional patrol waypoints in the scene.")]
    [SerializeField] private Transform[] patrolPoints;
    [Tooltip("Waypoints relative to the spawn, used when no scene waypoints are assigned. Leave both empty for a guard.")]
    [SerializeField] private Vector2[] patrolOffsets;
    [Tooltip("Layers that block its line of sight: Walls")]
    [SerializeField] private LayerMask sightBlockers;

    [Header("References")]
    [Tooltip("Player to hunt. Empty = found automatically")]
    [SerializeField] private PlayerHealth player;

    [Header("Feedback")]
    [Tooltip("Sprite tinted while the monster is blinded (optional)")]
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Color blindedColor = new Color(1f, 1f, 0.55f);

    [SerializeField] private Color stunnedColor = new Color(0.55f, 0.65f, 1f);

    private float _stunTimer;
    private PlayerPowerUps _playerPowerUps;

    // True while it is blinded and walking back. A blinded monster can't hurt the player.
    public bool IsBlinded => _retreatTimer > 0f;
    public bool IsStunned => !_rigidbody.simulated;

    private bool PlayerHidden => player == null || player.IsDead ||
        (_playerPowerUps != null && _playerPowerUps.MaskActive);

    private Vector2 _retreatDirection;

    private Rigidbody2D _rigidbody;
    private Vector2[] _patrolPositions;
    private int _patrolIndex;
    private Behaviour _behaviour;
    private MonsterNavigation _navigation;

    private Vector2 _lastKnownPlayerPosition;
    private float _loseSightTimer;
    private float _retreatTimer;
    private float _health;
    private float _speedMultiplier = 1f;
    private Color _normalColor = Color.white;

    private float BaseSpeed
    {
        get
        {
            switch (speedTier)
            {
                case MonsterSpeed.Slow: return GameConfig.MonsterSpeedSlow;
                case MonsterSpeed.Fast: return GameConfig.MonsterSpeedFast;
                default: return GameConfig.MonsterSpeedNormal;
            }
        }
    }
    private float Speed => BaseSpeed * _speedMultiplier;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody2D>();
        _rigidbody.gravityScale = 0f;
        _rigidbody.freezeRotation = true;
        _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        _rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        _navigation = new MonsterNavigation(_rigidbody, GetComponent<BoxCollider2D>(), sightBlockers);
        _speedMultiplier = GameConfig.MonsterSpeedMultiplier;

        _health = GameConfig.MonsterMaxHealth;

        // Copy the positions now, so it doesn't matter if the points are moved or parented later.
        var positions = new List<Vector2>();
        if (patrolPoints != null)
        {
            foreach (Transform point in patrolPoints)
                if (point != null)
                    positions.Add(point.position);
        }

        if (positions.Count == 0 && patrolOffsets != null)
        {
            foreach (Vector2 offset in patrolOffsets)
                positions.Add(transform.TransformPoint(offset));
        }
        _patrolPositions = positions.ToArray();

        if (sprite != null)
            _normalColor = sprite.color;
    }

    private void Start()
    {
        if (player == null)
            player = FindAnyObjectByType<PlayerHealth>();
        if (player != null)
            _playerPowerUps = player.GetComponent<PlayerPowerUps>();
    }

    private void Update()
    {
        if (sprite != null)
            sprite.color = IsStunned ? stunnedColor : IsBlinded ? blindedColor : _normalColor;
    }

    // All the 'CPU' movement happens in the physics loop.
    private void FixedUpdate()
    {
        _retreatTimer = Mathf.Max(0f, _retreatTimer - Time.fixedDeltaTime);
        _loseSightTimer = Mathf.Max(0f, _loseSightTimer - Time.fixedDeltaTime);

        Behaviour selected = BehaviourTree.Evaluate(this);
        if (selected != _behaviour)
        {
            if (selected != Behaviour.Search)
                _navigation.Clear();
            _behaviour = selected;
        }

        switch (selected)
        {
            case Behaviour.Stunned:
                _stunTimer -= Time.fixedDeltaTime;
                if (_stunTimer <= 0f)
                    _rigidbody.simulated = true;   // physics and hitbox back on
                break;
            case Behaviour.Retreat:
                _rigidbody.linearVelocity = _retreatDirection * Speed * GameConfig.MonsterRepelSpeedFactor;
                break;
            case Behaviour.Chase:
                _lastKnownPlayerPosition = player.transform.position;
                _loseSightTimer = GameConfig.MonsterLoseSightSeconds;
                goto case Behaviour.Search;
            case Behaviour.Search:
                _rigidbody.linearVelocity = _navigation.VelocityTo(_lastKnownPlayerPosition, Speed, false);
                break;
            case Behaviour.Patrol:
                _loseSightTimer = 0f;
                _rigidbody.linearVelocity = Patrol();
                break;
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (IsBlinded || IsStunned)
            return;

        PlayerHealth victim = collision.collider.GetComponentInParent<PlayerHealth>();
        if (victim != null)
            victim.TakeDamage(GameConfig.MonsterDamage);
    }

    // Pushes the monster away along a straight line for 'seconds'. Calling it again renews the effect. Ignored while stunned.
    public void Repel(Vector2 direction, float seconds)
    {
        if (IsStunned || direction.sqrMagnitude < 0.0001f)
            return;

        _retreatTimer = Mathf.Max(_retreatTimer, seconds);
        _retreatDirection = direction.normalized;
        _loseSightTimer = 0f;
    }

    // Called every physics step the focused flashlight beam is on this monster. 'direction' is the beam's direction (from the player outwards).
    public void HitByFocusBeam(Vector2 direction, float deltaTime)
    {
        Repel(direction, GameConfig.MonsterBlindSeconds);

        float damagePerSecond = GameConfig.FocusDamagePerSecond;
        if (damagePerSecond > 0f)
        {
            _health -= damagePerSecond * deltaTime;
            if (_health <= 0f)
            {
                Disappear();
            }
        }
    }

    // Knocks the monster out. Its physics body is switched off, so every collider on it stops existing and the player can walk over it.
    public void Stun(float seconds)
    {
        if (!IsStunned)
        {
            _rigidbody.linearVelocity = Vector2.zero;
            _rigidbody.simulated = false;
        }

        _retreatTimer = 0f;
        _loseSightTimer = 0f;
        _stunTimer = seconds;
    }

    // Removes the monster (killed, or the level ended).
    public void Disappear()
    {
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------

    private bool CanSeePlayer()
    {
        Vector2 toPlayer = (Vector2)player.transform.position - _rigidbody.position;
        float distance = toPlayer.magnitude;

        if (distance > GameConfig.MonsterDetectRadius)
            return false;
        if (distance < 0.001f)
            return true;

        return Physics2D.Raycast(_rigidbody.position, toPlayer / distance, distance, sightBlockers).collider == null;
    }

    private Vector2 Patrol()
    {
        if (_patrolPositions.Length == 0)
            return Vector2.zero;

        Vector2 target = _patrolPositions[_patrolIndex];
        if (_patrolPositions.Length > 1 && Vector2.Distance(_rigidbody.position, target) < 0.025f)
        {
            _patrolIndex = (_patrolIndex + 1) % _patrolPositions.Length;
            target = _patrolPositions[_patrolIndex];
        }

        return _navigation.VelocityTo(target, Speed * GameConfig.MonsterPatrolSpeedFactor, true);
    }
}
