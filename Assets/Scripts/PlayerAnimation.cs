using UnityEngine;

/*
Chooses the player's animation. Needs an Animator with an Int parameter named "Direction"
(0 = Down, 1 = Up, 2 = Left, 3 = Right). The walk cycle only plays while the player moves.
*/

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerAnimation : MonoBehaviour
{

    // These numbers must match the conditions of the Animator transitions.
    private enum Direction { Down = 0, Up = 1, Left = 2, Right = 3 }

    [Tooltip("OFF: the character looks where it walks. ON: it looks where the flashlight points")]
    [SerializeField] private bool faceFlashlightAim;
    [Tooltip("Speed (units per second) below which the player counts as standing still")]
    [SerializeField] private float movingThreshold = 0.1f;

    private static readonly int DirectionParameter = Animator.StringToHash("Direction");

    private Animator _animator;
    private Rigidbody2D _rigidbody;
    private Flashlight _flashlight;
    private RuntimeAnimatorController _controller;
    private Direction _direction = Direction.Down;
    private bool _wasMoving;


    private void Awake()
    {
        // Works whether the Animator is on the Player or on a child with the sprite.
        _animator = GetComponentInChildren<Animator>();
        _rigidbody = GetComponent<Rigidbody2D>();
        _flashlight = GetComponent<Flashlight>();
        _controller = _animator.runtimeAnimatorController;
    }



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        Vector2 velocity = _rigidbody.linearVelocity;
        bool isMoving = velocity.sqrMagnitude > movingThreshold * movingThreshold;

        // Which way does the character look?
        Direction previous = _direction;
        if (faceFlashlightAim && _flashlight != null)
            _direction = ToDirection(_flashlight.AimDirection);
        else if (isMoving)
            _direction = ToDirection(velocity);

        bool mustRefresh = _direction != previous;

        // The mask power-up swaps the controller, which resets the Animator: refresh when that happens.
        if (_animator.runtimeAnimatorController != _controller)
        {
            _controller = _animator.runtimeAnimatorController;
            mustRefresh = true;
        }

        _animator.SetInteger(DirectionParameter, (int)_direction);

        if (isMoving)
        {
            _animator.speed = 1f;
        }
        else
        {
            // Just stopped: go back to the first frame of the current clip and freeze it there.
            if (_wasMoving)
                _animator.Play(_animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0f);

            // Let the Animator run for one frame when it has to switch clips.
            _animator.speed = mustRefresh ? 1f : 0f;
        }

        _wasMoving = isMoving;
    }

    // On a diagonal, left/right wins.
    private static Direction ToDirection(Vector2 vector)
    {
        if (Mathf.Abs(vector.x) >= Mathf.Abs(vector.y))
            return vector.x < 0f ? Direction.Left : Direction.Right;

        return vector.y < 0f ? Direction.Down : Direction.Up;
    }
}
