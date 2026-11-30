using UnityEngine;

/// <summary>
/// Everything needed to launch one bullet. A plain struct: building one allocates nothing,
/// and it is the single "currency" that spawners / the future pattern system hand to the BulletManager.
/// </summary>
public readonly struct BulletSpawnData
{
    public readonly Bullet Prefab;            // Which pool to draw from (pools are keyed by prefab)
    public readonly Vector3 Position;
    public readonly Vector2 Direction;        // Expected to be normalized by the caller
    public readonly float Speed;
    public readonly float Lifetime;
    public readonly float Angle;              // Sprite rotation around Z, in degrees
    public readonly BulletVisual Visual;      // null = use the prefab's own look
    public readonly IMovementPattern Pattern; // null = plain straight-line motion (zero allocations)

    // A constructor (rather than object initializers) so that required values can't be forgotten:
    // a default Lifetime of 0 would make the bullet expire instantly.
    public BulletSpawnData(
        Bullet prefab,
        Vector3 position,
        Vector2 direction,
        float speed,
        float lifetime = 3.0f,
        float angle = 0.0f,
        BulletVisual visual = null,
        IMovementPattern pattern = null)
    {
        Prefab = prefab;
        Position = position;
        Direction = direction;
        Speed = speed;
        Lifetime = lifetime;
        Angle = angle;
        Visual = visual;
        Pattern = pattern;
    }
}
