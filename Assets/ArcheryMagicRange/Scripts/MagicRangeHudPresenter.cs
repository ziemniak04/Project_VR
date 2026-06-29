using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MagicRangeHudPresenter : MonoBehaviour
{
    [System.Serializable]
    public struct HudConfig
    {
        public Camera WorldCamera;
        public Font Font;
        public Material BackingMaterial;
        public Vector2 Size;
        public float WorldScale;
        public Color PanelColor;
        public Color BracketColor;
        public Color TextColor;
        public Color MutedTextColor;
        public Color HealthColor;
        public Color MissingHealthColor;
        public Color ChargeColor;
        public Color ChargeReadyColor;
    }

    [System.Serializable]
    public struct HudState
    {
        public int Score;
        public int Wave;
        public int CurrentHealth;
        public int MaxHealth;
        public int ActiveEnemies;
        public float ChargePercent;
        public bool IsCharging;
        public string Status;
    }

    private const int DefaultHealthSegments = 8;
    private const int ChargeSegments = 10;

    private readonly List<Image> healthSegments = new List<Image>();
    private readonly List<Image> chargeTicks = new List<Image>();

    private Canvas canvas;
    private RectTransform canvasRect;
    private Text scoreText;
    private Text waveText;
    private Text targetText;
    private Text statusText;
    private Text healthLabelText;
    private Text chargeLabelText;
    private RectTransform chargeFillRect;
    private Image chargeFillImage;
    private GameObject physicalBacking;
    private HudConfig config;
    private bool built;

    public Canvas Canvas => canvas;
    public RectTransform CanvasRect => canvasRect;
    public GameObject PhysicalBacking => physicalBacking;

    public static MagicRangeHudPresenter CreateWorldSpaceHud(Transform parent, Camera worldCamera, Font font = null)
    {
        GameObject hudObject = new GameObject("Magic Range HUD Presenter");
        if (parent != null)
        {
            hudObject.transform.SetParent(parent, false);
        }

        MagicRangeHudPresenter presenter = hudObject.AddComponent<MagicRangeHudPresenter>();
        HudConfig hudConfig = CreateDefaultConfig(worldCamera, font);
        presenter.Build(hudConfig);
        return presenter;
    }

    public static HudConfig CreateDefaultConfig(Camera worldCamera, Font font = null)
    {
        HudConfig hudConfig = new HudConfig();
        hudConfig.WorldCamera = worldCamera;
        hudConfig.Font = font != null ? font : GetDefaultFont();
        hudConfig.Size = new Vector2(980f, 340f);
        hudConfig.WorldScale = 0.0032f;
        hudConfig.PanelColor = new Color(0.02f, 0.025f, 0.035f, 0.82f);
        hudConfig.BracketColor = new Color(0.35f, 0.95f, 1f, 0.95f);
        hudConfig.TextColor = new Color(0.95f, 0.98f, 1f, 1f);
        hudConfig.MutedTextColor = new Color(0.58f, 0.72f, 0.78f, 1f);
        hudConfig.HealthColor = new Color(1f, 0.32f, 0.24f, 1f);
        hudConfig.MissingHealthColor = new Color(0.12f, 0.14f, 0.17f, 1f);
        hudConfig.ChargeColor = new Color(0.35f, 0.95f, 1f, 1f);
        hudConfig.ChargeReadyColor = new Color(1f, 0.74f, 0.24f, 1f);
        return hudConfig;
    }

    public void Build(HudConfig hudConfig)
    {
        config = ResolveConfig(hudConfig);
        transform.localScale = Vector3.one * Mathf.Max(0.0001f, config.WorldScale);

        canvas = GetOrAddComponent<Canvas>(gameObject);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = config.WorldCamera;
        canvas.sortingOrder = 25;

        CanvasScaler scaler = GetOrAddComponent<CanvasScaler>(gameObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = config.Size;
        scaler.matchWidthOrHeight = 0.5f;

        GetOrAddComponent<GraphicRaycaster>(gameObject);
        canvasRect = GetComponent<RectTransform>();
        canvasRect.sizeDelta = config.Size;
        canvasRect.pivot = new Vector2(0.5f, 0.5f);

        BuildPhysicalBacking();
        BuildPanelImages();
        BuildTexts();
        EnsureHealthSegments(DefaultHealthSegments);
        EnsureChargeTicks();
        built = true;
        SetHealth(DefaultHealthSegments, DefaultHealthSegments);
        SetCharge(0f, false);
        SetCounters(0, 0, 0);
        SetStatus(string.Empty);
    }

    public void Present(HudState state)
    {
        EnsureBuilt();
        SetCounters(state.Score, state.Wave, state.ActiveEnemies);
        SetHealth(state.CurrentHealth, state.MaxHealth);
        SetCharge(state.ChargePercent, state.IsCharging);
        SetStatus(state.Status);
    }

    public void SetWorldCamera(Camera worldCamera)
    {
        config.WorldCamera = worldCamera;
        if (canvas != null)
        {
            canvas.worldCamera = worldCamera;
        }
    }

    public void SetCounters(int score, int wave, int activeEnemies)
    {
        EnsureBuilt();
        SetText(scoreText, "Score  " + Mathf.Max(0, score));
        SetText(waveText, "Wave  " + Mathf.Max(0, wave));
        SetText(targetText, "Targets  " + Mathf.Max(0, activeEnemies));
    }

    public void SetHealth(int currentHealth, int maxHealth)
    {
        EnsureBuilt();
        int resolvedMax = Mathf.Max(1, maxHealth);
        int resolvedCurrent = Mathf.Clamp(currentHealth, 0, resolvedMax);
        EnsureHealthSegments(resolvedMax);
        SetText(healthLabelText, "Core  " + resolvedCurrent + "/" + resolvedMax);

        for (int i = 0; i < healthSegments.Count; i++)
        {
            Image segment = healthSegments[i];
            if (segment == null)
            {
                continue;
            }

            bool inRange = i < resolvedMax;
            segment.gameObject.SetActive(inRange);
            if (inRange)
            {
                segment.color = i < resolvedCurrent ? config.HealthColor : config.MissingHealthColor;
            }
        }
    }

    public void SetCharge(float normalizedCharge, bool isCharging)
    {
        EnsureBuilt();
        float amount = Mathf.Clamp01(normalizedCharge);
        Color chargeColor = Color.Lerp(config.ChargeColor, config.ChargeReadyColor, amount);
        if (chargeFillRect != null)
        {
            chargeFillRect.sizeDelta = new Vector2(420f * amount, 20f);
        }
        if (chargeFillImage != null)
        {
            chargeFillImage.color = isCharging ? chargeColor : new Color(config.ChargeColor.r, config.ChargeColor.g, config.ChargeColor.b, 0.28f);
        }

        for (int i = 0; i < chargeTicks.Count; i++)
        {
            Image tick = chargeTicks[i];
            if (tick == null)
            {
                continue;
            }

            bool filled = amount >= (i + 1) / (float)ChargeSegments;
            tick.color = filled ? chargeColor : new Color(0.14f, 0.18f, 0.2f, 0.88f);
        }

        string label = isCharging ? "Draw  " + Mathf.RoundToInt(amount * 100f) + "%" : "Draw  ready";
        SetText(chargeLabelText, label);
    }

    public void SetStatus(string status)
    {
        EnsureBuilt();
        SetText(statusText, string.IsNullOrEmpty(status) ? "Hold the range" : status);
    }

    public void SetTheme(HudConfig hudConfig)
    {
        config = ResolveConfig(hudConfig);
        if (!built)
        {
            return;
        }

        Build(config);
    }

    private void Awake()
    {
        if (!built && canvas == null)
        {
            Build(CreateDefaultConfig(Camera.main, null));
        }
    }

    private void EnsureBuilt()
    {
        if (!built)
        {
            Build(CreateDefaultConfig(Camera.main, null));
        }
    }

    private void BuildPhysicalBacking()
    {
        Transform existing = FindDirectChild(transform, "Physical HUD Backing");
        if (existing != null)
        {
            physicalBacking = existing.gameObject;
        }
        else
        {
            physicalBacking = GameObject.CreatePrimitive(PrimitiveType.Cube);
            physicalBacking.name = "Physical HUD Backing";
            physicalBacking.transform.SetParent(transform, false);
        }

        physicalBacking.transform.localPosition = new Vector3(0f, 0f, 38f);
        physicalBacking.transform.localRotation = Quaternion.identity;
        physicalBacking.transform.localScale = new Vector3(config.Size.x + 42f, config.Size.y + 30f, 8f);
        Renderer renderer = physicalBacking.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = config.BackingMaterial != null
                ? config.BackingMaterial
                : MagicRangePropFactory.CreateRuntimeMaterial("Magic HUD Physical Backing", new Color(0.015f, 0.02f, 0.03f, 1f), 0.08f);
        }
        RemoveColliderIfPresent(physicalBacking);
    }

    private void BuildPanelImages()
    {
        RectTransform panel = CreateImage("HUD Panel", transform, config.PanelColor, Vector2.zero, config.Size);
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);

        BuildBracket("Top Left Bracket", new Vector2(-config.Size.x * 0.5f + 34f, config.Size.y * 0.5f - 28f), true, true);
        BuildBracket("Top Right Bracket", new Vector2(config.Size.x * 0.5f - 34f, config.Size.y * 0.5f - 28f), false, true);
        BuildBracket("Bottom Left Bracket", new Vector2(-config.Size.x * 0.5f + 34f, -config.Size.y * 0.5f + 28f), true, false);
        BuildBracket("Bottom Right Bracket", new Vector2(config.Size.x * 0.5f - 34f, -config.Size.y * 0.5f + 28f), false, false);

        RectTransform chargeBack = CreateImage("Charge Bar Back", transform, new Color(0.05f, 0.07f, 0.08f, 0.96f), new Vector2(220f, -105f), new Vector2(430f, 28f));
        chargeBack.anchorMin = new Vector2(0.5f, 0.5f);
        chargeBack.anchorMax = new Vector2(0.5f, 0.5f);
        chargeBack.pivot = new Vector2(0.5f, 0.5f);

        chargeFillRect = CreateImage("Charge Bar Fill", transform, config.ChargeColor, new Vector2(10f, -105f), new Vector2(0f, 20f));
        chargeFillRect.anchorMin = new Vector2(0.5f, 0.5f);
        chargeFillRect.anchorMax = new Vector2(0.5f, 0.5f);
        chargeFillRect.pivot = new Vector2(0f, 0.5f);
        chargeFillImage = chargeFillRect.GetComponent<Image>();
    }

    private void BuildTexts()
    {
        scoreText = CreateText("Score Text", new Vector2(-430f, 108f), new Vector2(240f, 34f), TextAnchor.MiddleLeft, 26, config.TextColor);
        waveText = CreateText("Wave Text", new Vector2(-430f, 70f), new Vector2(240f, 30f), TextAnchor.MiddleLeft, 22, config.MutedTextColor);
        targetText = CreateText("Targets Text", new Vector2(-430f, 36f), new Vector2(260f, 30f), TextAnchor.MiddleLeft, 22, config.MutedTextColor);
        healthLabelText = CreateText("Health Label Text", new Vector2(-430f, -10f), new Vector2(260f, 28f), TextAnchor.MiddleLeft, 22, config.TextColor);
        statusText = CreateText("Status Text", new Vector2(170f, 82f), new Vector2(560f, 58f), TextAnchor.MiddleCenter, 30, config.TextColor);
        chargeLabelText = CreateText("Charge Label Text", new Vector2(220f, -62f), new Vector2(420f, 28f), TextAnchor.MiddleCenter, 21, config.MutedTextColor);
    }

    private void EnsureHealthSegments(int maxHealth)
    {
        int count = Mathf.Clamp(maxHealth, 1, 20);
        RectTransform root = FindOrCreateRect("Health Segments", transform);
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0f, 0.5f);
        root.anchoredPosition = new Vector2(-430f, -46f);
        root.sizeDelta = new Vector2(300f, 26f);

        while (healthSegments.Count < count)
        {
            int index = healthSegments.Count;
            RectTransform segmentRect = CreateImage("Health Segment " + index, root, config.MissingHealthColor, Vector2.zero, new Vector2(24f, 22f));
            healthSegments.Add(segmentRect.GetComponent<Image>());
        }

        float gap = 4f;
        float width = Mathf.Max(8f, (300f - gap * (count - 1)) / count);
        for (int i = 0; i < healthSegments.Count; i++)
        {
            Image segment = healthSegments[i];
            if (segment == null)
            {
                continue;
            }

            RectTransform rect = segment.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(i * (width + gap), 0f);
            rect.sizeDelta = new Vector2(width, 22f);
            segment.gameObject.SetActive(i < count);
        }
    }

    private void EnsureChargeTicks()
    {
        RectTransform root = FindOrCreateRect("Charge Segments", transform);
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = new Vector2(220f, -105f);
        root.sizeDelta = new Vector2(430f, 32f);

        while (chargeTicks.Count < ChargeSegments)
        {
            int index = chargeTicks.Count;
            RectTransform tick = CreateImage("Charge Tick " + index, root, new Color(0.14f, 0.18f, 0.2f, 0.88f), Vector2.zero, new Vector2(32f, 20f));
            chargeTicks.Add(tick.GetComponent<Image>());
        }

        for (int i = 0; i < chargeTicks.Count; i++)
        {
            Image tick = chargeTicks[i];
            if (tick == null)
            {
                continue;
            }

            RectTransform rect = tick.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-189f + i * 42f, 0f);
            rect.sizeDelta = new Vector2(30f, 18f);
        }
    }

    private void BuildBracket(string name, Vector2 center, bool left, bool top)
    {
        RectTransform horizontal = CreateImage(name + " H", transform, config.BracketColor, center + new Vector2(left ? 24f : -24f, 0f), new Vector2(72f, 6f));
        RectTransform vertical = CreateImage(name + " V", transform, config.BracketColor, center + new Vector2(0f, top ? -24f : 24f), new Vector2(6f, 56f));
        horizontal.anchorMin = new Vector2(0.5f, 0.5f);
        horizontal.anchorMax = new Vector2(0.5f, 0.5f);
        vertical.anchorMin = new Vector2(0.5f, 0.5f);
        vertical.anchorMax = new Vector2(0.5f, 0.5f);
    }

    private Text CreateText(string name, Vector2 anchoredPosition, Vector2 size, TextAnchor alignment, int fontSize, Color color)
    {
        RectTransform rect = FindOrCreateRect(name, transform);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Text text = GetOrAddComponent<Text>(rect.gameObject);
        text.font = config.Font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(10, fontSize - 8);
        text.resizeTextMaxSize = fontSize;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateImage(string name, Transform parent, Color color, Vector2 anchoredPosition, Vector2 size)
    {
        RectTransform rect = FindOrCreateRect(name, parent);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Image image = GetOrAddComponent<Image>(rect.gameObject);
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform FindOrCreateRect(string name, Transform parent)
    {
        Transform existing = FindDirectChild(parent, name);
        if (existing != null)
        {
            RectTransform existingRect = existing as RectTransform;
            if (existingRect != null)
            {
                return existingRect;
            }
        }

        GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        if (parent != null)
        {
            child.transform.SetParent(parent, false);
        }
        return child.GetComponent<RectTransform>();
    }

    private static Transform FindDirectChild(Transform parent, string childName)
    {
        if (parent == null)
        {
            return null;
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    private static HudConfig ResolveConfig(HudConfig candidate)
    {
        HudConfig fallback = CreateDefaultConfig(candidate.WorldCamera != null ? candidate.WorldCamera : Camera.main, candidate.Font);
        if (candidate.Font != null) fallback.Font = candidate.Font;
        if (candidate.BackingMaterial != null) fallback.BackingMaterial = candidate.BackingMaterial;
        if (candidate.Size.x > 1f && candidate.Size.y > 1f) fallback.Size = candidate.Size;
        if (candidate.WorldScale > 0f) fallback.WorldScale = candidate.WorldScale;
        if (candidate.PanelColor.a > 0f) fallback.PanelColor = candidate.PanelColor;
        if (candidate.BracketColor.a > 0f) fallback.BracketColor = candidate.BracketColor;
        if (candidate.TextColor.a > 0f) fallback.TextColor = candidate.TextColor;
        if (candidate.MutedTextColor.a > 0f) fallback.MutedTextColor = candidate.MutedTextColor;
        if (candidate.HealthColor.a > 0f) fallback.HealthColor = candidate.HealthColor;
        if (candidate.MissingHealthColor.a > 0f) fallback.MissingHealthColor = candidate.MissingHealthColor;
        if (candidate.ChargeColor.a > 0f) fallback.ChargeColor = candidate.ChargeColor;
        if (candidate.ChargeReadyColor.a > 0f) fallback.ChargeReadyColor = candidate.ChargeReadyColor;
        fallback.WorldCamera = candidate.WorldCamera != null ? candidate.WorldCamera : fallback.WorldCamera;
        return fallback;
    }

    private static Font GetDefaultFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        if (font == null)
        {
            font = Font.CreateDynamicFontFromOSFont("Arial", 24);
        }
        return font;
    }

    private static void SetText(Text text, string value)
    {
        if (text != null)
        {
            text.text = value;
        }
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        if (component != null)
        {
            return component;
        }
        return target.AddComponent<T>();
    }

    private static void RemoveColliderIfPresent(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(collider);
        }
        else
        {
            Object.DestroyImmediate(collider);
        }
    }
}
