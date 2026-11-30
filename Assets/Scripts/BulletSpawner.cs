using UnityEngine;
using UnityEngine.Serialization;

public class BulletSpawner : MonoBehaviour
{
    enum SpawnerType
    {
        StraightVector2,
        RotatingVector2,

        AimedAtPlayer,
        AimedAheadOfPlayer,
    }

    enum FiringMode
    {
        ShotsPerSecond,
        TimeBetweenShots,
        Instant
    }

    [Header("Spawner Settings")]
    [SerializeField] private SpawnerType _spawnerType = SpawnerType.StraightVector2;
    [SerializeField] private FiringMode _firingMode = FiringMode.ShotsPerSecond;

    [SerializeField] private int _maxShots = 1000;
    [SerializeField] private float _maxLifetime = 1000.0f;
    [SerializeField] private float _rotationDegrees = 1.0f;
    [SerializeField] private float _rotationOffset = 0.0f;
    [SerializeField] private int _burstSize = 1;
    [SerializeField] private Vector2 _spread = Vector2.zero;
    [SerializeField] private bool _randomSpread = false;
    [SerializeField] private Vector2 _randomSpreadArea;
    [SerializeField] private bool _autoFire = true;

    [Range(0.001f, 256.0f)]
    [SerializeField] private float _fireRate = 10.0f;
    [Range(0.001f, 10.0f)]
    [SerializeField] private float _timeBetweenShots = 0.5f;

    [Header("Bullet Settings")]
    [SerializeField] private Bullet _bulletPrefab;
    [SerializeField] private float _bulletSpeed = 1.0f;
    [SerializeField] private float _bulletLifetime = 3.0f;
    [Tooltip("Ensures the global pool holds at least this many ready bullets of this prefab. Not a limit.")]
    [FormerlySerializedAs("_poolSize")]
    [SerializeField] private int _prewarmCount = 64;
    [SerializeField] private Transform _firePoint;
    [SerializeField] private Vector2 _fireDirection = Vector2.down;

    [Header("Visual Settings")]
    [SerializeField] private BulletVisualSelector _visualSelector;
    private IBulletVisualSelector _runtimeVisualSelector;

    private float _fireTimer;
    private float _lifetime;
    private int _shotsFired;

    void Awake()
    {
        if (_visualSelector != null)
            _runtimeVisualSelector = _visualSelector.CreateRuntime();
    }

    void Start()
    {
        if (BulletManager.Instance == null)
        {
            Debug.LogError("No BulletManager in the scene; this spawner cannot fire.", this);
            return;
        }

        BulletManager.Instance.Prewarm(_bulletPrefab, _prewarmCount);
    }

    void Update()
    {
        if (!_autoFire) return;

        _lifetime += Time.deltaTime;

        if (_lifetime > _maxLifetime)
        {
            Despawn();
            return;
        }

        TryShoot();
    }

    private void ShootXTimes(int amount)
    {
        for (int i = 0; i < amount; i++) Shoot();
    }

    private void Shoot()
    {
        _fireTimer = 0.0f; // Reset fire timer
        _shotsFired++;     // Register shot as fired

        float centeredIndex = _shotsFired % _burstSize - (_burstSize - 1) / 2.0f;
        Vector2 offset = _spread * centeredIndex;

        Vector3 position = _firePoint.position + (Vector3)offset;
        if (_randomSpread)
            position += new Vector3(
                Random.Range(-_randomSpreadArea.x, _randomSpreadArea.x),
                Random.Range(-_randomSpreadArea.y, _randomSpreadArea.y),
                0.0f
            );

        Vector2 direction = _fireDirection;
        float angle = _firePoint.eulerAngles.z;

        switch (_spawnerType)
        {
            case SpawnerType.RotatingVector2:
                angle = _shotsFired * _rotationDegrees + _rotationOffset;
                Vector2 rotated = Quaternion.Euler(0f, 0f, angle) * _fireDirection;
                direction = rotated.normalized;
                break;

            case SpawnerType.AimedAtPlayer:
                if (Player.Instance != null)
                {
                    Vector2 toPlayer = Player.Instance.transform.position - _firePoint.position;
                    direction = toPlayer.normalized;
                }
                break;

            case SpawnerType.StraightVector2:
            case SpawnerType.AimedAheadOfPlayer: // TODO: not implemented yet; falls back to straight
            default:
                break;
        }

        BulletManager.Instance.Spawn(new BulletSpawnData(
            _bulletPrefab,
            position,
            direction,
            _bulletSpeed,
            _bulletLifetime,
            angle,
            _runtimeVisualSelector?.GetNextVisual()
        ));

        if (_shotsFired >= _maxShots * _burstSize) Despawn();
    }

    private float GetShotInterval()
    {
        return _firingMode switch
        {
            FiringMode.Instant =>
                float.MinValue,

            FiringMode.ShotsPerSecond =>
                1.0f / Mathf.Max(_fireRate, 0.001f),

            FiringMode.TimeBetweenShots =>
                _timeBetweenShots,

            _ => 1f
        };
    }

    public bool TryShoot()
    {
        _fireTimer += Time.deltaTime;
        bool shouldFire = _fireTimer >= GetShotInterval();

        if (shouldFire)
            ShootXTimes(_firingMode == FiringMode.Instant ? _maxShots * _burstSize : _burstSize);

        return shouldFire;
    }

    public void SetBulletPrefab(Bullet bullet)
    {
        _bulletPrefab = bullet;
    }

    private void Despawn()
    {
        // Bullets belong to the BulletManager now, so they safely outlive their spawner.
        Destroy(gameObject);
    }
}