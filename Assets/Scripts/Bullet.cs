using UnityEngine;
using UnityEngine.Pool;

[RequireComponent(typeof(SpriteRenderer))]
public class Bullet : MonoBehaviour, IProjectile
{
    [SerializeField] private int _damage = 1;
    [SerializeField] private float _rotationSpeed = 0.0f;

    public int Damage { get => _damage; set => _damage = value; }

    // --- Pool bookkeeping (managed exclusively by BulletManager) ---
    internal ObjectPool<Bullet> Pool { get; set; }
    internal int ActiveIndex { get; set; } = -1;
    public bool IsActive => ActiveIndex >= 0;

    // --- Per-launch state ---
    private IMovementPattern _pattern;   // null = straight-line motion using _velocity
    private Vector2 _velocity;
    private Quaternion _baseRotation;
    private float _lifetime;
    private float _age;

    // --- Cached components / prefab defaults (needed so pooled bullets never inherit a previous look) ---
    private Transform _transform;
    private SpriteRenderer _sprite;
    private Sprite _defaultSprite;
    private Color _defaultColor;
    private Vector3 _defaultScale;

    void Awake()
    {
        _transform = transform;
        _sprite = GetComponent<SpriteRenderer>();

        _defaultSprite = _sprite.sprite;
        _defaultColor = _sprite.color;
        _defaultScale = _transform.localScale;
    }

    /// <summary>(Re)initialise this bullet for a new life. Called by BulletManager while the object is inactive.</summary>
    internal void Launch(in BulletSpawnData data) // Passed the readonly struct by-reference without creating a defensive copy; big yay for performance :)
    {
        _baseRotation = Quaternion.Euler(0f, 0f, data.Angle);
        _transform.SetPositionAndRotation(data.Position, _baseRotation);

        _velocity = data.Direction * data.Speed;
        _lifetime = data.Lifetime;
        _age = 0.0f;

        _pattern = data.Pattern;
        _pattern?.Enter(gameObject);

        ApplyVisual(data.Visual);
    }

    /// <summary>Called once per frame by BulletManager. Returns false when the bullet has expired.</summary>
    internal bool Tick(float deltaTime)
    {
        _age += deltaTime;
        if (_age >= _lifetime) return false;

        MoveTick(deltaTime);

        if (_rotationSpeed != 0.0f)
            _transform.rotation = _baseRotation * Quaternion.Euler(0f, 0f, _rotationSpeed * _age);

        return true;
    }

    public void MoveTick(float deltaTime)
    {
        if (_pattern != null)
            _pattern.Tick(gameObject, deltaTime);
        else
            _transform.position += (Vector3)(_velocity * deltaTime);
    }

    public void OnHit(Collider2D collider)
    {
        if (collider.TryGetComponent(out IDamageable damageable))
        {
            damageable.OnHit(Damage);
            Release();
        }
    }

    public void Release()
    {
        BulletManager.Instance?.Release(this);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        OnHit(collision);
    }

    private void ApplyVisual(BulletVisual visual)
    {
        if (visual == null)
        {
            _sprite.sprite = _defaultSprite;
            _sprite.color = _defaultColor;
            _transform.localScale = _defaultScale;
            return;
        }

        _sprite.sprite = visual.Sprite;
        _sprite.color = visual.Color;
        _transform.localScale = visual.Scale != Vector3.zero ? visual.Scale : _defaultScale;
    }
}
