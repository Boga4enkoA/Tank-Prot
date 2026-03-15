using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Reusable health system for any tank (player or enemy).
///
/// Setup:
///   - Add to the tank root GameObject.
///   - PlayerController / EnemyController and TankShooter must also be on the tank.
///   - Adjust maxHealth and explosionRadius in the Inspector.
/// </summary>
public class Health : MonoBehaviour
{
    // ─── Inspector ────────────────────────────────────────────────────────────

    [Header("Health")]
    public float maxHealth     = 100f;
    public float currentHealth = 100f;

    [Header("Death Explosion Gizmo")]
    [Tooltip("Radius of the debug explosion sphere drawn on death.")]
    public float explosionRadius = 3f;

    [Tooltip("How long the explosion gizmo stays visible after death (seconds).")]
    public float explosionGizmoDuration = 1.5f;

    [Tooltip("Seconds before the tank GameObject is destroyed after death.")]
    public float destroyDelay = 3f;

    // ─── State ────────────────────────────────────────────────────────────────

    public bool IsDead { get; private set; }

    // Explosion gizmo timer – counted down in Update after death.
    private float _explosionTimer;
    private bool  _exploding;

    // ─────────────────────────────────────────────────────────────────────────

    void Awake()
    {
        // Ensure currentHealth never starts above max.
        currentHealth = maxHealth;
    }

    void Update()
    {
        if (_exploding && _explosionTimer > 0f)
            _explosionTimer -= Time.deltaTime;
    }

    // ─── Public API ───────────────────────────────────────────────────────────

    /// <summary>Apply damage to this tank. Triggers Die() when HP reaches zero.</summary>
    public void TakeDamage(float damage)
    {
        if (IsDead) return;

        currentHealth -= damage;
        currentHealth  = Mathf.Max(currentHealth, 0f);

        Debug.Log($"{gameObject.name} took {damage} damage. Current HP: {currentHealth}");

        if (currentHealth <= 0f)
            Die();
    }

    /// <summary>Restore HP up to maxHealth. No effect once dead.</summary>
    public void Heal(float amount)
    {
        if (IsDead) return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
    }

    // ─── Death ────────────────────────────────────────────────────────────────

    void Die()
    {
        if (IsDead) return;
        IsDead = true;

        Debug.Log($"{gameObject.name} has been destroyed.");

        DisableMovement();
        DisableShooting();
        StopNavMesh();
        TriggerExplosionGizmo();

        Destroy(gameObject, destroyDelay);
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Disables PlayerController or EnemyController if present.</summary>
    void DisableMovement()
    {
        // Player tank.
        if (TryGetComponent(out PlayerController pc))
            pc.enabled = false;

        // Enemy tank – disabled via the EnemyController type if it exists.
        // (Comment out if you haven't created EnemyController yet.)
        // if (TryGetComponent(out EnemyController ec))
        //     ec.enabled = false;
    }

    /// <summary>Disables TankShooter if present.</summary>
    void DisableShooting()
    {
        if (TryGetComponent(out TankShooter shooter))
            shooter.enabled = false;
    }

    /// <summary>Stops and disables NavMeshAgent if present (used by AI tanks).</summary>
    void StopNavMesh()
    {
        if (TryGetComponent(out NavMeshAgent agent) && agent.enabled)
        {
            agent.isStopped = true;
            agent.enabled   = false;
        }
    }

    /// <summary>Starts the explosion gizmo countdown.</summary>
    void TriggerExplosionGizmo()
    {
        _exploding     = true;
        _explosionTimer = explosionGizmoDuration;
    }

    // ─── Gizmos ───────────────────────────────────────────────────────────────

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (!_exploding || _explosionTimer <= 0f) return;

        float t = _explosionTimer / explosionGizmoDuration;   // 1 → 0

        // Solid sphere – orange, fades out as timer depletes.
        Gizmos.color = new Color(1f, 0.35f, 0f, t * 0.5f);
        Gizmos.DrawSphere(transform.position, explosionRadius);

        // Wire outline – yellow.
        Gizmos.color = new Color(1f, 1f, 0f, t);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
#endif
}
