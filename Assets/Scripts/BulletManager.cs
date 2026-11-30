using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// Owns ALL bullets in the scene:
///  - one pool per bullet prefab (shared by every spawner / enemy / the player),
///  - the list of active bullets, ticked from a single Update instead of one Update per bullet.
/// Place exactly one in the scene (e.g. on a "Managers" object).
/// </summary>
// Runs before default-order scripts, so a bullet spawned this frame is first moved NEXT frame
// and therefore appears exactly at its spawn position, independent of script ordering.
[DefaultExecutionOrder(-100)]
public sealed class BulletManager : MonoBehaviour
{
    public static BulletManager Instance { get; private set; }

    [Header("Pooling")]
    [SerializeField] private int _defaultCapacity = 256;
    [Tooltip("Max INACTIVE bullets kept per prefab. Active bullets are never limited by this.")]
    [SerializeField] private int _maxPooledPerPrefab = 4096;

    [Header("Debug")]
    [SerializeField] private bool _showStats = false;

#if UNITY_EDITOR
    private const bool CollectionCheck = true;  // throws on double-release while developing
#else
    private const bool CollectionCheck = false;
#endif

    private readonly Dictionary<Bullet, ObjectPool<Bullet>> _pools = new();
    private readonly List<Bullet> _active = new(1024);
    private Transform _root;

    public int ActiveCount => _active.Count;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Multiple BulletManagers in scene; destroying the duplicate.", this);
            Destroy(gameObject);
            return;
        }

        Instance = this;

        _root = new GameObject("Bullets").transform;
        _root.SetParent(transform, false);
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        _pools.Clear();
        _active.Clear();
    }

    void Update()
    {
        float deltaTime = Time.deltaTime; // single place to later swap for a GameClock (pause / slowdown / time stop)

        // Iterate backwards: Release() swap-removes, and the element swapped into slot i
        // is the last one, which has already been processed this frame.
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Bullet bullet = _active[i];
            if (!bullet.Tick(deltaTime))
                Release(bullet);
        }
    }

    /// <summary>Launch a bullet. Returns it (e.g. to tweak it further), or null on failure.</summary>
    public Bullet Spawn(in BulletSpawnData data)
    {
        if (data.Prefab == null)
        {
            Debug.LogError("BulletManager.Spawn called without a bullet prefab.", this);
            return null;
        }

        Bullet bullet = GetPool(data.Prefab).Get();

        // Configure while still inactive, THEN activate: the bullet never exists
        // (and never collides) at a stale position from its previous life.
        bullet.Launch(data);
        bullet.gameObject.SetActive(true);

        bullet.ActiveIndex = _active.Count;
        _active.Add(bullet);

        return bullet;
    }

    /// <summary>Return a bullet to its pool. Safe to call more than once per bullet.</summary>
    public void Release(Bullet bullet)
    {
        // Guard: two overlapping colliders can both report a hit in the same physics step.
        if (bullet == null || !bullet.IsActive) return;

        // O(1) swap-remove from the active list
        int index = bullet.ActiveIndex;
        int last = _active.Count - 1;
        Bullet moved = _active[last];

        _active[index] = moved;
        moved.ActiveIndex = index;
        _active.RemoveAt(last);

        bullet.ActiveIndex = -1;
        bullet.Pool.Release(bullet);
    }

    /// <summary>Instantly return every active bullet (bomb, boss phase change, player death, level end...).</summary>
    public void ClearAll()
    {
        for (int i = _active.Count - 1; i >= 0; i--)
            Release(_active[i]);
    }

    /// <summary>Make sure at least 'count' inactive bullets of this prefab exist. Call during loading, not mid-fight.</summary>
    public void Prewarm(Bullet prefab, int count)
    {
        if (prefab == null) return;

        ObjectPool<Bullet> pool = GetPool(prefab);
        int missing = count - pool.CountInactive;
        if (missing <= 0) return;

        using (ListPool<Bullet>.Get(out List<Bullet> temp))
        {
            for (int i = 0; i < missing; i++) temp.Add(pool.Get());
            for (int i = 0; i < temp.Count; i++) pool.Release(temp[i]);
        }
    }

    private ObjectPool<Bullet> GetPool(Bullet prefab)
    {
        if (_pools.TryGetValue(prefab, out ObjectPool<Bullet> existing))
            return existing;

        ObjectPool<Bullet> pool = null; // assigned below; captured by createFunc so bullets know their own pool
        pool = new ObjectPool<Bullet>(
            createFunc: () =>
            {
                Bullet bullet = Instantiate(prefab, _root);
                bullet.Pool = pool;
                bullet.gameObject.SetActive(false);
                return bullet;
            },
            actionOnGet: null,  // activation is done in Spawn(), after the bullet is configured
            actionOnRelease: bullet => bullet.gameObject.SetActive(false),
            actionOnDestroy: bullet =>
            {
                if (bullet != null) Destroy(bullet.gameObject);
            },
            collectionCheck: CollectionCheck,
            defaultCapacity: _defaultCapacity,
            maxSize: _maxPooledPerPrefab
        );

        _pools.Add(prefab, pool);
        return pool;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void OnGUI()
    {
        if (!_showStats) return;

        int pooled = 0;
        foreach (var pool in _pools.Values) pooled += pool.CountInactive;

        GUI.Label(new Rect(8, 8, 360, 24), $"Bullets active: {_active.Count}   pooled: {pooled}   pools: {_pools.Count}");
    }
#endif
}