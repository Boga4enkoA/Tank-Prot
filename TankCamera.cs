using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// WoT Arcade camera.
/// - Mouse rotates camera (yaw + pitch). Cursor locked to center.
/// - Camera follows tank position, decoupled from hull heading.
/// - Hold RMB: free-look orbit WITHOUT moving turret aim.
/// - Scroll wheel: zoom.
/// - SphereCast prevents clipping into walls.
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Zoom")]
    [SerializeField] private float distance    = 8f;
    [SerializeField] private float minDistance = 3f;
    [SerializeField] private float maxDistance = 20f;
    [SerializeField] private float zoomSpeed   = 4f;
    [SerializeField] private float zoomDamping = 10f;

    [Header("Rotation Sensitivity")]
    [SerializeField] private float sensitivityX     = 0.25f;
    [SerializeField] private float sensitivityY     = 0.20f;
    [SerializeField] private float minPitch         = 8f;
    [SerializeField] private float maxPitch         = 55f;

    [Header("Follow")]
    [SerializeField] private float followDamping = 12f;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionMask   = 1;
    [SerializeField] private float     collisionRadius = 0.25f;

    // ─── Private ──────────────────────────────────────────────────────────────
    private float   _yaw;
    private float   _pitch          = 25f;
    private float   _currentDist;
    private float   _desiredDist;
    private Vector3 _smoothPos;

    private static readonly Vector3 Offset = new(0f, 1.5f, 0f);

    // ─── Public ───────────────────────────────────────────────────────────────
    /// Screen center in pixels — used by TankAutoAim for aim ray.
    public Vector2 ScreenCenter => new(Screen.width * 0.5f, Screen.height * 0.5f);

    /// True when RMB is held (free-look, no turret update).
    public bool FreeLook => Mouse.current.rightButton.isPressed;

    // ─────────────────────────────────────────────────────────────────────────

    void Awake()
    {
        if (target == null) Debug.LogError("[TankCamera] Target not assigned!", this);

        _currentDist = distance;
        _desiredDist = distance;
        _smoothPos   = target != null ? target.position + Offset : Vector3.zero;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
    }

    void OnDestroy()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void LateUpdate()
    {
        if (target == null) return;

        ReadMouseInput();
        HandleZoom();
        UpdatePosition();
    }

    // ─── Input ────────────────────────────────────────────────────────────────

    void ReadMouseInput()
    {
        Vector2 delta = Mouse.current.delta.ReadValue();
        _yaw   += delta.x * sensitivityX;
        _pitch -= delta.y * sensitivityY;
        _pitch  = Mathf.Clamp(_pitch, minPitch, maxPitch);
    }

    void HandleZoom()
    {
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
            _desiredDist -= scroll * zoomSpeed;

        _desiredDist = Mathf.Clamp(_desiredDist, minDistance, maxDistance);
        _currentDist = Mathf.Lerp(_currentDist, _desiredDist, Time.deltaTime * zoomDamping);
    }

    // ─── Position ─────────────────────────────────────────────────────────────

    void UpdatePosition()
    {
        _smoothPos = Vector3.Lerp(
            _smoothPos,
            target.position + Offset,
            Time.deltaTime * followDamping
        );

        Quaternion rot     = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 desiredPos = _smoothPos - rot * Vector3.forward * _currentDist;
        float   safeDist   = GetSafeDistance(_smoothPos, desiredPos);

        transform.position = _smoothPos - rot * Vector3.forward * safeDist;
        transform.LookAt(_smoothPos);
    }

    float GetSafeDistance(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        if (Physics.SphereCast(from, collisionRadius, dir.normalized,
                out RaycastHit hit, dir.magnitude, collisionMask))
            return Mathf.Max(hit.distance - collisionRadius, minDistance);

        return _currentDist;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (target == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(target.position + Offset, transform.position);
    }
#endif
}
