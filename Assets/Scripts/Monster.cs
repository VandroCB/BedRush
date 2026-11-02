using System.Collections.Generic;
using UnityEngine;

public enum MonsterSpeed
{
    Slow,
    Normal,
    Fast
}


// A monster. It patrols between points, hunts the player when it has a clear line of sight,
// and when hit by the focused flashlight beam it is blinded: it walks back along its own steps
// (a trail of breadcrumbs) and can't hurt the player until it recovers.
// Touching the player removes hearts.

[RequireComponent(typeof(Rigidbody2D))]
public class Monster : MonoBehaviour
{
    private enum State
    {
        Patrol,
        Chase,
        Retreat,
        Stunned
    }

    [Header("Behaviour")]
    [Tooltip("How fast this monster moves. The actual speeds are in GameConfig.txt")]
    [SerializeField] private MonsterSpeed speedTier = MonsterSpeed.Normal;
    [Tooltip("Points it walks between while it hasn't noticed the player. Empty = stands still. " +
             "Keep a clear straight path between consecutive points.")]
    [SerializeField] private Transform[] patrolPoints;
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

    private bool _repelledThisStep;
    private bool _repelled;
    private Vector2 _repelDirection;
    private float _stunTimer;
    private PlayerPowerUps _playerPowerUps;

    // True while it is blinded and walking back. A blinded monster can't hurt the player.
    public bool IsBlinded => _state == State.Retreat;
    public bool IsStunned => _state == State.Stunned;

    private Vector2 _retreatDirection;

    private Rigidbody2D _rigidbody;
    private Vector2[] _patrolPositions;
    private int _patrolIndex;
    private State _state = State.Patrol;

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
        _speedMultiplier = GameConfig.MonsterSpeedMultiplier;

        _health = GameConfig.MonsterMaxHealth;

        // Copy the positions now, so it doesn't matter if the points are moved or parented later.
        _patrolPositions = new Vector2[patrolPoints != null ? patrolPoints.Length : 0];
        for (int i = 0; i < _patrolPositions.Length; i++)
            _patrolPositions[i] = patrolPoints[i].position;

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
        if (_state == State.Stunned)
        {
            _stunTimer -= Time.fixedDeltaTime;
            if (_stunTimer <= 0f)
            {
                _rigidbody.simulated = true;   // physics and hitbox back on
                _state = State.Patrol;
            }
            return;
        }

        if (_state == State.Retreat)
        {
            _retreatTimer -= Time.fixedDeltaTime;
            if (_retreatTimer > 0f)
            {
                _rigidbody.linearVelocity =
                    _retreatDirection * Speed * GameConfig.MonsterRepelSpeedFactor;
                return;
            }

            _state = State.Patrol;   // retreat is over: continue below with normal behaviour
        }

        UpdateAwareness();

        _rigidbody.linearVelocity = _state == State.Chase ? MoveToward(_lastKnownPlayerPosition, Speed) : Patrol(); ;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (IsBlinded)
            return;

        PlayerHealth victim = collision.collider.GetComponentInParent<PlayerHealth>();
        if (victim != null)
            victim.TakeDamage(GameConfig.MonsterDamage);
    }

    // Called every physics step the focused flashlight beam is on this monster.
    /*
    public void HitByFocusBeam(float deltaTime)
    {


        _state = State.Retreat;
        _retreatTimer = GameConfig.MonsterBlindSeconds;

        float damagePerSecond = GameConfig.FocusDamagePerSecond;
        if (damagePerSecond > 0f)
        {
            _health -= damagePerSecond * deltaTime;
            if (_health <= 0f)
                Disappear();
        }
    }
    */


    // Pushes the monster away along a straight line for 'seconds'. Calling it again renews the effect. Ignored while stunned.
    public void Repel(Vector2 direction, float seconds)
    {
        if (_state == State.Stunned || direction.sqrMagnitude < 0.0001f)
            return;

        _retreatTimer = _state == State.Retreat ? Mathf.Max(_retreatTimer, seconds) : seconds;
        _retreatDirection = direction.normalized;
        _state = State.Retreat;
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
        if (_state != State.Stunned)
        {
            _rigidbody.linearVelocity = Vector2.zero;
            _rigidbody.simulated = false;
        }

        _state = State.Stunned;
        _stunTimer = seconds;
    }

    // Removes the monster (killed, or the level ended).
    public void Disappear()
    {
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------

    private void UpdateAwareness()
    {
        /*
        bool maskOn = false;
        if (_playerPowerUps != null)
        {
            maskOn = _playerPowerUps.MaskActive;
        }
        */

        bool maskOn = _playerPowerUps != null ? _playerPowerUps.MaskActive : false;


        if (CanSeePlayer() && !maskOn)
        {
            /*
            // checks if the player has the mask
            if (_playerPowerUps != null && _playerPowerUps.MaskActive)
                return;
            */
            _lastKnownPlayerPosition = player.transform.position;
            _loseSightTimer = GameConfig.MonsterLoseSightSeconds;
            _state = State.Chase;
        }
        else if (_state == State.Chase)
        {
            _loseSightTimer -= Time.fixedDeltaTime;
            //check here in case of issues with mask while being chased
            if (_loseSightTimer <= 0f || maskOn)
                _state = State.Patrol;
        }
    }

    private bool CanSeePlayer()
    {
        if (player == null || player.IsDead)
            return false;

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
        if (Vector2.Distance(_rigidbody.position, target) < 0.1f)
        {
            _patrolIndex = (_patrolIndex + 1) % _patrolPositions.Length;
            target = _patrolPositions[_patrolIndex];
        }

        return MoveToward(target, Speed * GameConfig.MonsterPatrolSpeedFactor);
    }

    // Walks back over the breadcrumbs, until the blind timer runs out or the trail is empty.
    

    // Velocity towards a point; never overshoots it within one physics step.
    private Vector2 MoveToward(Vector2 target, float speed)
    {
        Vector2 delta = target - _rigidbody.position;
        float distance = delta.magnitude;

        if (distance < 0.01f)
            return Vector2.zero;

        float maxSpeedToStopOnTarget = distance / Time.fixedDeltaTime;
        return delta / distance * Mathf.Min(speed, maxSpeedToStopOnTarget);
    }
}
