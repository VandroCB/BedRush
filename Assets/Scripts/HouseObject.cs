using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public sealed class HouseObject : MonoBehaviour
{
    private SpriteRenderer _spriteRenderer;
    private BoxCollider2D _collider;

    private void OnEnable()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _collider = GetComponent<BoxCollider2D>();
        _spriteRenderer.RegisterSpriteChangeCallback(SyncCollider);
        SyncCollider(_spriteRenderer);
    }

    private void OnDisable()
    {
        if (_spriteRenderer != null)
            _spriteRenderer.UnregisterSpriteChangeCallback(SyncCollider);
    }

    private void SyncCollider(SpriteRenderer renderer)
    {
        Sprite sprite = renderer.sprite;
        if (_collider.isTrigger)
            _collider.isTrigger = false;

        if (sprite == null)
        {
            if (_collider.enabled)
                _collider.enabled = false;
            return;
        }

        Bounds bounds = sprite.bounds;
        Vector2 size = bounds.size;
        Vector2 offset = bounds.center;
        if (renderer.flipX)
            offset.x = -offset.x;
        if (renderer.flipY)
            offset.y = -offset.y;

        if (_collider.size != size)
            _collider.size = size;
        if (_collider.offset != offset)
            _collider.offset = offset;
        if (!_collider.enabled)
            _collider.enabled = true;
    }
}
