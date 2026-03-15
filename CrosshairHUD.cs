using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// Builds a screen-space crosshair + radial reload ring at runtime.
/// No prefabs or sprites needed — attach to any GameObject and assign shooter.
/// </summary>
public class CrosshairHUD : MonoBehaviour
{
    [Header("References")]
    public TankShooter shooter;

    [Header("Crosshair Dot")]
    public float dotSize          = 8f;
    public Color dotColor         = Color.white;

    [Header("Reload Ring")]
    public float ringSize         = 52f;
    public float ringThickness    = 0.18f;        // inner radius ratio  (0–1)
    public Color ringBgColor      = new Color(1f, 1f, 1f, 0.15f);
    public Color ringReadyColor   = Color.white;
    public Color ringReloadColor  = new Color(1f, 0.6f, 0f, 1f);  // orange while reloading

    // ─── Private ──────────────────────────────────────────────────────────────
    private Image         _ringFill;
    private RectTransform _crosshairRoot;

    // ─────────────────────────────────────────────────────────────────────────

    void Start() => BuildUI();

    void Update()
    {
        MoveCrosshairToCursor();

        if (shooter == null || _ringFill == null) return;

        float progress       = shooter.ReloadProgress;
        _ringFill.fillAmount = progress;
        _ringFill.color      = progress >= 1f ? ringReadyColor : ringReloadColor;
    }

    void MoveCrosshairToCursor()
    {
        if (_crosshairRoot == null) return;

        // Convert mouse screen position to Canvas local position.
        _crosshairRoot.position = Mouse.current.position.ReadValue();
    }

    // ─── UI Construction ──────────────────────────────────────────────────────

    void BuildUI()
    {
        // Canvas
        var canvasGO = new GameObject("CrosshairCanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        canvasGO.AddComponent<CanvasScaler>();
        canvasGO.AddComponent<GraphicRaycaster>();

        // Single root that moves with the cursor.
        var rootGO = new GameObject("CrosshairRoot");
        rootGO.transform.SetParent(canvasGO.transform, false);
        _crosshairRoot = rootGO.AddComponent<RectTransform>();

        // Background ring (faint)
        CreateRingImage("RingBg", rootGO.transform, ringSize, ringBgColor, false);

        // Filled ring (reload progress)
        _ringFill = CreateRingImage("RingFill", rootGO.transform, ringSize, ringReadyColor, true);

        // Dot crosshair on top
        CreateDotImage("Dot", rootGO.transform);
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    Image CreateRingImage(string goName, Transform parent, float size, Color color, bool filled)
    {
        var go  = new GameObject(goName);
        go.transform.SetParent(parent, false);

        var img    = go.AddComponent<Image>();
        img.sprite = MakeRingSprite(128, 1f - ringThickness, color);
        img.color  = color;

        if (filled)
        {
            img.type          = Image.Type.Filled;
            img.fillMethod    = Image.FillMethod.Radial360;
            img.fillOrigin    = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount    = 1f;
        }

        CenterRect(go, size);
        return img;
    }

    void CreateDotImage(string goName, Transform parent)
    {
        var go  = new GameObject(goName);
        go.transform.SetParent(parent, false);

        var img    = go.AddComponent<Image>();
        img.sprite = MakeCircleSprite(32, dotColor);
        img.color  = dotColor;

        CenterRect(go, dotSize);
    }

    static void CenterRect(GameObject go, float size)
    {
        var rt             = go.GetComponent<RectTransform>();
        rt.anchorMin       = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta       = new Vector2(size, size);
    }

    // ─── Procedural Sprites ───────────────────────────────────────────────────

    static Sprite MakeCircleSprite(int size, Color color)
    {
        var tex    = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = new Vector2(size * 0.5f, size * 0.5f);
        float r    = size * 0.5f;

        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
        {
            float dist = Vector2.Distance(new Vector2(x, y), center);
            float a    = Mathf.Clamp01((r - dist));          // 1px AA
            tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f);
    }

    static Sprite MakeRingSprite(int size, float innerRatio, Color color)
    {
        var tex    = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = new Vector2(size * 0.5f, size * 0.5f);
        float outerR = size * 0.5f;
        float innerR = outerR * innerRatio;

        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
        {
            float dist   = Vector2.Distance(new Vector2(x, y), center);
            float outerA = Mathf.Clamp01(outerR - dist);     // outer edge AA
            float innerA = Mathf.Clamp01(dist - innerR);     // inner edge AA
            float a      = Mathf.Min(outerA, innerA);
            tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f);
    }
}
