using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles player-controlled tank firing.
/// Attach to the tank root (or the gun GameObject).
/// </summary>
public class TankShooter : MonoBehaviour
{
    // ─── References ───────────────────────────────────────────────────────────
    [Header("References")]
    [Tooltip("Spawn point at the muzzle of the barrel.")]
    public Transform firePoint;

    [Tooltip("Prefab with a Projectile component, Rigidbody, and Collider.")]
    public GameObject projectilePrefab;

    // ─── Parameters ───────────────────────────────────────────────────────────
    [Header("Firing")]
    [Tooltip("Maximum shots per second.")]
    public float fireRate = 1f;

    [Tooltip("Launch speed of the projectile (m/s).")]
    public float projectileSpeed = 80f;

    [Tooltip("Damage value passed to a Health component on impact.")]
    public float damage = 50f;

    // ─── Gizmo – Muzzle Flash ─────────────────────────────────────────────────
    [Header("Muzzle Flash Gizmo")]
    [Tooltip("Radius of the muzzle-flash debug sphere.")]
    public float muzzleFlashRadius = 0.3f;

    [Tooltip("How long the muzzle-flash gizmo stays visible (seconds).")]
    public float muzzleFlashDuration = 0.08f;

    // ─── Internals ────────────────────────────────────────────────────────────
    private float _nextFireTime;
    private float _muzzleFlashTimer;

    /// <summary>0 = just fired, 1 = ready to fire. Used by CrosshairHUD.</summary>
    public float ReloadProgress =>
        Mathf.Clamp01(1f - (_nextFireTime - Time.time) * Mathf.Max(fireRate, 0.01f));

    // ─────────────────────────────────────────────────────────────────────────

    void Start()
    {
        if (firePoint == null)        Debug.LogError("[TankShooter] FirePoint не назначен!", this);
        if (projectilePrefab == null) Debug.LogError("[TankShooter] ProjectilePrefab не назначен!", this);
    }

    void Update()
    {
        bool fireInput = Mouse.current.leftButton.wasPressedThisFrame
                      || Keyboard.current.spaceKey.wasPressedThisFrame;

        if (fireInput)
        {
            if (CanFire()) Fire();
            else Debug.Log($"[TankShooter] Не может стрелять: firePoint={firePoint != null}, prefab={projectilePrefab != null}, cooldown={Time.time < _nextFireTime}");
        }

        if (_muzzleFlashTimer > 0f)
            _muzzleFlashTimer -= Time.deltaTime;
    }

    // ─── Firing ───────────────────────────────────────────────────────────────

    bool CanFire() =>
        firePoint != null &&
        projectilePrefab != null &&
        Time.time >= _nextFireTime;

    void Fire()
    {
        _nextFireTime = Time.time + 1f / Mathf.Max(fireRate, 0.01f);

        // Spawn projectile.
        GameObject go = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);

        // Configure and launch.
        if (go.TryGetComponent(out Projectile proj))
            proj.Init(damage);

        if (go.TryGetComponent(out Rigidbody rb))
            rb.linearVelocity = firePoint.forward * projectileSpeed;

        // Trigger muzzle flash gizmo.
        _muzzleFlashTimer = muzzleFlashDuration;

        // Directional debug ray visible in Scene view.
        Debug.DrawRay(firePoint.position, firePoint.forward * 5f, Color.yellow, 0.5f);
    }

    // ─── Gizmos ───────────────────────────────────────────────────────────────

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (firePoint == null) return;

        // Muzzle flash – bright sphere while timer is active.
        if (_muzzleFlashTimer > 0f)
        {
            float t = _muzzleFlashTimer / muzzleFlashDuration;       // 1 → 0
            Gizmos.color = new Color(1f, 0.6f, 0f, t);               // orange, fades out
            Gizmos.DrawSphere(firePoint.position, muzzleFlashRadius * t);
        }

        // Always draw a small marker at the fire point.
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(firePoint.position, 0.05f);
        Gizmos.DrawRay(firePoint.position, firePoint.forward * 1.5f);
    }
#endif
}
