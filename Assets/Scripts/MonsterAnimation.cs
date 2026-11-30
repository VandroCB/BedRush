using UnityEngine;

/*
Plays the monster's walk animation only while it moves, and flips the sprite to face the way it goes.
It reads the real movement (how much the position changed), so it works however Monster.cs moves it.
*/

public class MonsterAnimation : MonoBehaviour
{

    [Header("References (empty = searched on this object or its children)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;

    [Header("Look")]
    [Tooltip("ON: the sprites, as drawn, look to the RIGHT. OFF: they look to the LEFT")]
    [SerializeField] private bool spriteFacesRight = true;
    [Tooltip("Speed (units per second) below which the monster counts as standing still")]
    [SerializeField] private float movingThreshold = 0.1f;

    private Vector3 _lastPosition;

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        _lastPosition = transform.position;
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.deltaTime <= 0f)
            return; // game paused

        Vector2 velocity = (transform.position - _lastPosition) / Time.deltaTime;
        _lastPosition = transform.position;

        // Walk cycle only while it moves (stunned or blocked monsters freeze on their current frame).
        animator.speed = velocity.sqrMagnitude > movingThreshold * movingThreshold ? 1f : 0f;

        // Face the last horizontal direction. Moving only up/down keeps the previous side.
        if (Mathf.Abs(velocity.x) > movingThreshold)
        {
            bool movingRight = velocity.x > 0f;
            spriteRenderer.flipX = movingRight != spriteFacesRight;
        }
    }
}
