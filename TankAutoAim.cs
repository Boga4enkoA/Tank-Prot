using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// WoT-style aiming system.
///
/// Crosshair  — fixed at screen center (where camera looks).
/// Aim circle — shows where the turret is CURRENTLY pointing (chases crosshair).
/// Turret     — rotates toward the crosshair ray with configurable lag.
/// RMB hold   — free-look: camera orbits, turret aim is frozen.
/// RMB click  — lock-on to an enemy.
///
/// Setup:
///   - Add to tank root alongside PlayerController and TankShooter.
///   - Assign turretPivot, gunTransform, tankCamera, shooter.
///   - Tag enemy tanks as "Enemy".
/// </summary>
public class TankAutoAim : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform   turretPivot;
    [SerializeField] private Transform   gunTransform;
    [SerializeField] private TankCamera  tankCamera;
    [SerializeField] private TankShooter shooter;

    [Header("Turret")]
    [SerializeField] private float turretRotationSpeed = 80f;
    [SerializeField] private float gunMinAngle         = -5f;
    [SerializeField] private float gunMaxAngle         = 20f;
    [SerializeField] private LayerMask aimMask         = ~0;

    [Header("Auto-Aim")]
    [SerializeField] private float     detectionRange = 50f;
    [SerializeField] private LayerMask obstacleMask   = 1;

    [Header("Center Dot")]
    [SerializeField] private float dotSize            = 5f;
    [SerializeField] private Color dotColor           = Color.white;

    [Header("Aim Sight (gun position)")]
    [SerializeField] private float aimLineSize        = 10f;   // crosshair line length
    [SerializeField] private float aimLineGap         = 4f;
    [SerializeField] private float aimLineThickness   = 2f;
    [SerializeField] private Color aimColorDefault    = Color.white;
    [SerializeField] private Color aimColorEnemy      = Color.yellow;
    [SerializeField] private Color aimColorLocked     = Color.red;

    [Header("Reload Ring (around aim sight)")]
    [SerializeField] private float reloadRingSize     = 70f;
    [SerializeField] private float reloadRingThickness = 0.08f;
    [SerializeField] private Color reloadReady        = Color.white;
    [SerializeField] private Color reloadActive       = new Color(1f, 0.55f, 0f, 1f);
    [SerializeField] private Color reloadBg           = new Color(1f, 1f, 1f, 0.12f);

    [Header("Lock-on Box")]
    [SerializeField] private float lockBoxSize = 50f;
    [SerializeField] private Color lockBoxFill = new Color(1f, 0.1f, 0.1f, 0.18f);

    [Header("Enemy Labels")]
    [SerializeField] private int   labelFontSize    = 14;
    [SerializeField] private float labelHeight      = 2.5f;
    [SerializeField] private float damageDuration   = 1.5f;

    // ─── Private ──────────────────────────────────────────────────────────────

    private Transform  _lockedTarget;
    private Camera     _cam;
    private Texture2D  _dot;
    private bool       _hoveringEnemy;

    // Frozen aim point used during RMB free-look.
    private Vector3    _frozenAimPoint;
    private bool       _aimFrozen;

    // Canvas-based aim sight (moves with gun aim point each frame).
    private RectTransform _aimRoot;
    private Image         _ringFill;

    // Cached per-frame aim point — shared by AimTurret, AimGun, UpdateAimHUD.
    private Vector3 _aimPoint;

    // Cached enemy list for labels — refreshed every 0.5 s, not every OnGUI call.
    private Health[] _cachedEnemies = System.Array.Empty<Health>();
    private float    _enemyCacheTimer;
    private const float EnemyCacheInterval = 0.5f;

    // Cached GUI styles — initialized once on first OnGUI call.
    private GUIStyle _labelStyle;
    private GUIStyle _damageStyle;
    private bool     _stylesReady;

    // Reusable remove-list for TickDamage — avoids per-frame allocation.
    private readonly List<Health> _removeList = new();

    private class DamageInfo { public float damage; public float timeLeft; }
    private readonly Dictionary<Health, DamageInfo> _damageMap = new();

    // ─────────────────────────────────────────────────────────────────────────

    void Awake()
    {
        _cam = Camera.main;

        _dot = new Texture2D(1, 1);
        _dot.SetPixel(0, 0, Color.white);
        _dot.Apply();

        if (turretPivot == null) Debug.LogError("[TankAutoAim] TurretPivot not assigned!", this);
        if (tankCamera  == null) Debug.LogError("[TankAutoAim] TankCamera not assigned!",  this);

        BuildAimHUD();
    }

    // ─── Canvas reload ring ───────────────────────────────────────────────────

    void BuildAimHUD()
    {
        var canvasGO = new GameObject("AimHUDCanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        canvasGO.AddComponent<CanvasScaler>();
        canvasGO.AddComponent<GraphicRaycaster>();

        // Root that moves to aim circle screen position every frame.
        var rootGO = new GameObject("AimRoot");
        rootGO.transform.SetParent(canvasGO.transform, false);
        _aimRoot = rootGO.AddComponent<RectTransform>();

        // Reload ring background.
        var bgGO  = new GameObject("ReloadBg");
        bgGO.transform.SetParent(rootGO.transform, false);
        var bgImg = bgGO.AddComponent<Image>();
        bgImg.sprite = MakeRingSprite(128, reloadRingThickness);
        bgImg.color  = reloadBg;
        CenterRect(bgGO, reloadRingSize);

        // Reload ring fill.
        var fillGO              = new GameObject("ReloadFill");
        fillGO.transform.SetParent(rootGO.transform, false);
        _ringFill               = fillGO.AddComponent<Image>();
        _ringFill.sprite        = MakeRingSprite(128, reloadRingThickness);
        _ringFill.type          = Image.Type.Filled;
        _ringFill.fillMethod    = Image.FillMethod.Radial360;
        _ringFill.fillOrigin    = (int)Image.Origin360.Top;
        _ringFill.fillClockwise = true;
        _ringFill.fillAmount    = 1f;
        _ringFill.color         = reloadReady;
        CenterRect(fillGO, reloadRingSize);
    }

    static void CenterRect(GameObject go, float size)
    {
        var rt              = go.GetComponent<RectTransform>();
        rt.anchorMin        = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta        = new Vector2(size, size);
    }

    static Sprite MakeRingSprite(int texSize, float innerRatio)
    {
        var   tex     = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);
        var   center  = new Vector2(texSize * 0.5f, texSize * 0.5f);
        float outerR  = texSize * 0.5f;
        float innerR  = outerR * (1f - innerRatio);

        for (int x = 0; x < texSize; x++)
        for (int y = 0; y < texSize; y++)
        {
            float d      = Vector2.Distance(new Vector2(x, y), center);
            float outer  = Mathf.Clamp01(outerR - d);
            float inner  = Mathf.Clamp01(d - innerR);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Min(outer, inner)));
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, texSize, texSize), Vector2.one * 0.5f);
    }

    void Update()
    {
        // Cache aim point once — shared by AimTurret, AimGun, UpdateAimHUD, CheckHover.
        _aimPoint = CurrentAimPoint();

        // Refresh enemy cache on interval.
        _enemyCacheTimer -= Time.deltaTime;
        if (_enemyCacheTimer <= 0f)
        {
            _cachedEnemies   = FindObjectsByType<Health>(FindObjectsSortMode.None);
            _enemyCacheTimer = EnemyCacheInterval;
        }

        HandleFreeLook();
        ValidateLock();
        CheckHover();
        HandleLockInput();
        AimTurret();
        AimGun();
        TickDamage();
        UpdateAimHUD();
    }

    // ─── Free-look (RMB hold) ─────────────────────────────────────────────────

    void HandleFreeLook()
    {
        bool rmb = tankCamera != null && tankCamera.FreeLook;

        if (rmb && !_aimFrozen)
        {
            // Freeze on the first frame of RMB hold.
            // Lock-on input skips when free-look is active, preventing race condition.
            _frozenAimPoint = GetAimPoint();
            _aimFrozen      = true;
        }
        else if (!rmb && _aimFrozen)
        {
            _aimFrozen = false;
        }
    }

    // ─── Aim helpers ──────────────────────────────────────────────────────────

    Ray CenterRay() => _cam.ScreenPointToRay(tankCamera.ScreenCenter);

    Vector3 GetAimPoint()
    {
        Ray ray = CenterRay();
        return Physics.Raycast(ray, out RaycastHit hit, 2000f, aimMask)
            ? hit.point
            : ray.GetPoint(500f);
    }

    Vector3 CurrentAimPoint()
    {
        if (_lockedTarget != null) return _lockedTarget.position;
        if (_aimFrozen)            return _frozenAimPoint;
        return GetAimPoint();
    }

    // ─── Lock validation ──────────────────────────────────────────────────────

    void ValidateLock()
    {
        if (_lockedTarget == null) return;

        Health h = _lockedTarget.GetComponentInParent<Health>();
        if (h != null && h.IsDead) { _lockedTarget = null; return; }

        if (Vector3.Distance(turretPivot.position, _lockedTarget.position) > detectionRange * 1.2f)
        {
            _lockedTarget = null;
            Debug.Log("[TankAutoAim] Lock released — out of range.");
        }
    }

    void CheckHover()
    {
        if (_lockedTarget != null) { _hoveringEnemy = false; return; }
        _hoveringEnemy = Physics.Raycast(CenterRay(), out RaycastHit hit, detectionRange)
                         && hit.transform.CompareTag("Enemy")
                         && (hit.transform.GetComponentInParent<Health>()?.IsDead == false);
    }

    void HandleLockInput()
    {
        // RMB click toggles lock-on. Skip if free-look just started this frame.
        if (!Mouse.current.rightButton.wasPressedThisFrame || _aimFrozen) return;

        if (Physics.Raycast(CenterRay(), out RaycastHit hit, detectionRange))
        {
            Health h = hit.transform.GetComponentInParent<Health>();
            if (hit.transform.CompareTag("Enemy") && HasLOS(hit.transform) && (h == null || !h.IsDead))
            {
                _lockedTarget = _lockedTarget == hit.transform ? null : hit.transform;
                Debug.Log(_lockedTarget != null
                    ? $"[TankAutoAim] Locked: {_lockedTarget.name}"
                    : "[TankAutoAim] Lock released.");
                return;
            }
        }

        if (_lockedTarget != null)
        {
            _lockedTarget = null;
            Debug.Log("[TankAutoAim] Lock released.");
        }
    }

    bool HasLOS(Transform t)
    {
        Vector3 dir  = t.position - turretPivot.position;
        float   dist = dir.magnitude;
        if (Physics.Raycast(turretPivot.position, dir.normalized, out RaycastHit hit, dist, obstacleMask))
            return hit.transform == t || hit.transform.IsChildOf(t);
        return true;
    }

    // ─── Turret & Gun ─────────────────────────────────────────────────────────

    void AimTurret()
    {
        if (turretPivot == null) return;

        Vector3 dir = _aimPoint - turretPivot.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        turretPivot.rotation = Quaternion.RotateTowards(
            turretPivot.rotation,
            Quaternion.LookRotation(dir),
            turretRotationSpeed * Time.deltaTime
        );
    }

    void AimGun()
    {
        if (gunTransform == null) return;

        Vector3 toTarget = _aimPoint - gunTransform.position;
        Vector2 flat     = new(toTarget.x, toTarget.z);

        float targetAngle = -Mathf.Atan2(toTarget.y, Mathf.Max(flat.magnitude, 0.01f)) * Mathf.Rad2Deg;
        targetAngle = Mathf.Clamp(targetAngle, gunMinAngle, gunMaxAngle);

        Vector3 local   = gunTransform.localEulerAngles;
        float   current = local.x > 180f ? local.x - 360f : local.x;
        float   next    = Mathf.MoveTowards(current, targetAngle, turretRotationSpeed * Time.deltaTime);

        gunTransform.localEulerAngles = new Vector3(next, local.y, local.z);
    }

    // ─── Damage ───────────────────────────────────────────────────────────────

    public void RegisterDamage(Health tank, float damage)
    {
        if (_damageMap.TryGetValue(tank, out var info))
        {
            info.damage  += damage;
            info.timeLeft = damageDuration;
        }
        else _damageMap[tank] = new DamageInfo { damage = damage, timeLeft = damageDuration };
    }

    void TickDamage()
    {
        _removeList.Clear();
        foreach (var kvp in _damageMap)
        {
            kvp.Value.timeLeft -= Time.deltaTime;
            if (kvp.Value.timeLeft <= 0f) _removeList.Add(kvp.Key);
        }
        foreach (var k in _removeList) _damageMap.Remove(k);
    }

    // ─── GUI ──────────────────────────────────────────────────────────────────

    void UpdateAimHUD()
    {
        if (_aimRoot == null || turretPivot == null) return;

        // Position canvas root at gun aim screen point (reuses cached _aimPoint).
        Vector3 screen = _cam.WorldToScreenPoint(_aimPoint);
        if (screen.z > 0f)
        {
            _aimRoot.gameObject.SetActive(true);
            _aimRoot.position = new Vector3(screen.x, screen.y, 0f);
        }
        else
        {
            _aimRoot.gameObject.SetActive(false);
        }

        // Reload fill.
        if (shooter != null && _ringFill != null)
        {
            float p              = shooter.ReloadProgress;
            _ringFill.fillAmount = p;
            _ringFill.color      = p >= 1f ? reloadReady : reloadActive;
        }
    }

    void InitStyles()
    {
        if (_stylesReady) return;
        _labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize  = labelFontSize,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        _labelStyle.normal.textColor = Color.white;
        _damageStyle = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleLeft };
        _damageStyle.normal.textColor = Color.red;
        _stylesReady = true;
    }

    void OnGUI()
    {
        InitStyles();

        // Center dot.
        float cx = Screen.width  * 0.5f;
        float cy = Screen.height * 0.5f;
        GUI.color = dotColor;
        GUI.DrawTexture(new UnityEngine.Rect(cx - dotSize * 0.5f, cy - dotSize * 0.5f, dotSize, dotSize), _dot);
        GUI.color = Color.white;

        // Crosshair lines at aim circle screen position.
        DrawAimLines();

        DrawEnemyLabels();
        if (_lockedTarget != null) DrawLockBox();
    }

    // Crosshair lines drawn at the aim circle (gun position on screen).
    void DrawAimLines()
    {
        if (turretPivot == null || _aimRoot == null || !_aimRoot.gameObject.activeSelf) return;

        // Use the canvas root position (already calculated in UpdateAimHUD).
        float ax  = _aimRoot.position.x;
        float ay  = Screen.height - _aimRoot.position.y;   // flip Y for OnGUI
        float len = aimLineSize;
        float gap = aimLineGap;
        float th  = aimLineThickness;

        GUI.color = _lockedTarget != null ? aimColorLocked
                  : _hoveringEnemy        ? aimColorEnemy
                  :                         aimColorDefault;

        Rect(ax - len - gap, ay - th * 0.5f, len, th);   // left
        Rect(ax + gap,        ay - th * 0.5f, len, th);   // right
        Rect(ax - th * 0.5f, ay - len - gap, th, len);   // up
        Rect(ax - th * 0.5f, ay + gap,        th, len);   // down

        GUI.color = Color.white;
    }

    // Semi-transparent box on locked target.
    void DrawLockBox()
    {
        Vector3 sp = _cam.WorldToScreenPoint(_lockedTarget.position);
        if (sp.z < 0f) return;

        float x = sp.x - lockBoxSize * 0.5f;
        float y = Screen.height - sp.y - lockBoxSize * 0.5f;
        float s = lockBoxSize;
        float t = 2f;

        GUI.color = lockBoxFill;
        GUI.DrawTexture(new Rect(x, y, s, s), _dot);

        GUI.color = aimColorLocked;
        Rect(x,         y,         s, t);
        Rect(x,         y + s - t, s, t);
        Rect(x,         y,         t, s);
        Rect(x + s - t, y,         t, s);

        GUI.color = Color.white;
        GUI.Label(new Rect(x, y - 18f, 120f, 18f), _lockedTarget.name);
    }

    // Enemy HP labels — uses cached enemy list, cached styles.
    void DrawEnemyLabels()
    {
        float lh = labelFontSize + 6f;

        foreach (Health h in _cachedEnemies)
        {
            if (h == null || h.gameObject == gameObject || h.IsDead) continue;

            Vector3 sp = _cam.WorldToScreenPoint(h.transform.position + Vector3.up * labelHeight);
            if (sp.z < 0f) continue;

            float lw = 100f;
            float x  = sp.x - lw * 0.5f;
            float y  = Screen.height - sp.y - lh * 0.5f;

            GUI.Label(new Rect(x, y, lw, lh), $"{h.currentHealth:F0}/{h.maxHealth:F0}", _labelStyle);

            if (_damageMap.TryGetValue(h, out DamageInfo info))
                GUI.Label(new Rect(x + lw, y, 60f, lh), $"-{info.damage:F0}", _damageStyle);
        }
    }

    // Helper to avoid repeating GUI.DrawTexture.
    void Rect(float x, float y, float w, float h) =>
        GUI.DrawTexture(new UnityEngine.Rect(x, y, w, h), _dot);
}
