using UnityEngine;

/// <summary>
/// Physical projectile launched by <see cref="TankShooter"/>.
/// Requires a Rigidbody and at least one Collider on the same GameObject.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class Projectile : MonoBehaviour
{
    // ─── Parameters ───────────────────────────────────────────────────────────
    [Header("Explosion")]
    [Tooltip("Visual radius of the explosion gizmo sphere.")]
    public float explosionRadius = 2f;

    [Tooltip("How long the explosion gizmo remains visible (seconds).")]
    public float explosionGizmoDuration = 0.5f;

    [Header("Lifetime")]
    [Tooltip("Seconds before the projectile self-destructs if it hits nothing.")]
    public float maxLifetime = 10f;

    // ─── Internals ────────────────────────────────────────────────────────────
    private float _damage;
    private bool  _hasExploded;

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Called by <see cref="TankShooter"/> right after instantiation.</summary>
    public void Init(float damage)
    {
        _damage = damage;
        Destroy(gameObject, maxLifetime);
    }

    void Update()
    {
        // Debug ray showing current travel direction.
        if (TryGetComponent(out Rigidbody rb))
            Debug.DrawRay(transform.position, rb.linearVelocity.normalized * 2f, Color.red);
    }

    // ─── Collision ────────────────────────────────────────────────────────────

    void OnCollisionEnter(Collision collision)
    {
        if (_hasExploded) return;
        Explode(collision.contacts[0].point, collision.gameObject);
    }

    void Explode(Vector3 point, GameObject other)
    {
        _hasExploded = true;

        // Spawn a temporary gizmo marker that survives this object's destruction.
        ExplosionGizmoMarker.Spawn(point, explosionRadius, explosionGizmoDuration);

        // Deal damage if the hit object (or its parents) has a Health component.
        other.GetComponentInParent<Health>()?.TakeDamage(_damage);

        Destroy(gameObject);
    }

    // ─── Gizmos ───────────────────────────────────────────────────────────────

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        // In-flight: small sphere.
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, 0.1f);
    }
#endif
}

// ─────────────────────────────────────────────────────────────────────────────
// Helper – spawned at explosion point, draws gizmo, then self-destructs.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Temporary marker that renders an explosion gizmo sphere for a fixed duration.
/// Created automatically by <see cref="Projectile"/> and requires no manual setup.
/// </summary>
public class ExplosionGizmoMarker : MonoBehaviour
{
    private float _radius;
    private float _duration;
    private float _elapsed;

    public static void Spawn(Vector3 position, float radius, float duration)
    {
        GameObject go = new("ExplosionGizmoMarker");
        go.transform.position = position;

        ExplosionGizmoMarker marker = go.AddComponent<ExplosionGizmoMarker>();
        marker._radius   = radius;
        marker._duration = duration;
    }

    void Update()
    {
        _elapsed += Time.deltaTime;
        if (_elapsed >= _duration)
            Destroy(gameObject);
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        float t = 1f - Mathf.Clamp01(_elapsed / _duration);  // 1 → 0 over lifetime

        // Solid expanding sphere (orange → transparent).
        Gizmos.color = new Color(1f, 0.35f, 0f, t * 0.5f);
        Gizmos.DrawSphere(transform.position, _radius * (1f - t * 0.5f));

        // Wire outline (yellow).
        Gizmos.color = new Color(1f, 1f, 0f, t);
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
#endif
}
