using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Runtime day/night toggle for Gardien Furtif.
/// Controls the scene's selected directional light and ambient environment.
/// Interior point lights remain active so the office stays readable at night.
/// </summary>
public sealed class DayNightController : MonoBehaviour
{
    [Header("Scene Lighting")]
    public Light sunLight;
    public bool startAtNight;
    [Min(0.1f)] public float transitionDuration = 1.4f;

    [Header("Night Look")]
    [Range(0.02f, 0.4f)] public float nightSunIntensity = 0.10f;
    [Range(0.05f, 0.5f)] public float nightAmbientIntensity = 0.18f;
    public Color nightSunColor = new Color(0.42f, 0.52f, 0.78f, 1f);
    public Color nightSkyColor = new Color(0.035f, 0.055f, 0.12f, 1f);
    public Color nightEquatorColor = new Color(0.045f, 0.055f, 0.095f, 1f);
    public Color nightGroundColor = new Color(0.018f, 0.024f, 0.045f, 1f);

    [Header("HUD Button")]
    public bool createOnScreenButton = true;
    public KeyCode toggleKey = KeyCode.N;

    private bool isNight;
    private Coroutine transitionRoutine;

    private float daySunIntensity;
    private Color daySunColor;
    private Quaternion daySunRotation;

    private AmbientMode dayAmbientMode;
    private Color dayAmbientLight;
    private Color dayAmbientSky;
    private Color dayAmbientEquator;
    private Color dayAmbientGround;
    private float dayAmbientIntensity;
    private float dayReflectionIntensity;
    private Color dayFogColor;

    private Material originalSkybox;
    private Material runtimeSkybox;
    private Color? daySkyTint;
    private Color? daySkyGround;
    private float? daySkyExposure;
    private string skyTintProperty;
    private bool originalFogEnabled;
    private bool environmentCached;

    private Text buttonLabel;
    private Button toggleButton;

    public bool IsNight => isNight;

    private void Awake()
    {
        ResolveSunLight();
        CacheDayEnvironment();
    }

    private void Start()
    {
        ApplyModeImmediately(startAtNight);

        if (createOnScreenButton)
            CreateOnScreenButton();
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && toggleKey == KeyCode.N && keyboard.nKey.wasPressedThisFrame)
            ToggleDayNight();
        else if (keyboard != null && toggleKey == KeyCode.M && keyboard.mKey.wasPressedThisFrame)
            ToggleDayNight();
#else
        if (Input.GetKeyDown(toggleKey))
            ToggleDayNight();
#endif
    }

    public void ToggleDayNight()
    {
        SetNight(!isNight);
    }

    public void SetNight(bool night)
    {
        if (!environmentCached)
        {
            ResolveSunLight();
            CacheDayEnvironment();
        }

        isNight = night;

        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        transitionRoutine = StartCoroutine(TransitionEnvironment(night));
        RefreshButtonLabel();
    }

    private void ResolveSunLight()
    {
        if (sunLight != null)
            return;

        if (RenderSettings.sun != null && RenderSettings.sun.gameObject.scene.IsValid())
        {
            sunLight = RenderSettings.sun;
            return;
        }

        Light[] lights = Resources.FindObjectsOfTypeAll<Light>();
        Light fallback = null;
        for (int i = 0; i < lights.Length; i++)
        {
            Light candidate = lights[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid() ||
                candidate.gameObject.scene != gameObject.scene ||
                candidate.type != LightType.Directional)
                continue;

            if (candidate.name.IndexOf("sun", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                sunLight = candidate;
                return;
            }

            if (fallback == null)
                fallback = candidate;
        }

        sunLight = fallback;
        if (sunLight != null)
            RenderSettings.sun = sunLight;
    }

    private void CacheDayEnvironment()
    {
        dayAmbientMode = RenderSettings.ambientMode;
        dayAmbientLight = RenderSettings.ambientLight;
        dayAmbientSky = RenderSettings.ambientSkyColor;
        dayAmbientEquator = RenderSettings.ambientEquatorColor;
        dayAmbientGround = RenderSettings.ambientGroundColor;
        dayAmbientIntensity = RenderSettings.ambientIntensity;
        dayReflectionIntensity = RenderSettings.reflectionIntensity;
        dayFogColor = RenderSettings.fogColor;
        originalFogEnabled = RenderSettings.fog;

        if (sunLight != null)
        {
            daySunIntensity = sunLight.intensity;
            daySunColor = sunLight.color;
            daySunRotation = sunLight.transform.rotation;
            RenderSettings.sun = sunLight;
        }

        CacheRuntimeSkybox();
        environmentCached = true;
    }

    private void CacheRuntimeSkybox()
    {
        originalSkybox = RenderSettings.skybox;
        if (originalSkybox == null)
            return;

        runtimeSkybox = new Material(originalSkybox);
        runtimeSkybox.name = originalSkybox.name + " (DayNight Runtime)";
        RenderSettings.skybox = runtimeSkybox;

        if (runtimeSkybox.HasProperty("_SkyTint"))
            skyTintProperty = "_SkyTint";
        else if (runtimeSkybox.HasProperty("_Tint"))
            skyTintProperty = "_Tint";

        if (!string.IsNullOrEmpty(skyTintProperty))
            daySkyTint = runtimeSkybox.GetColor(skyTintProperty);

        if (runtimeSkybox.HasProperty("_GroundColor"))
            daySkyGround = runtimeSkybox.GetColor("_GroundColor");

        if (runtimeSkybox.HasProperty("_Exposure"))
            daySkyExposure = runtimeSkybox.GetFloat("_Exposure");
    }

    private IEnumerator TransitionEnvironment(bool night)
    {
        float duration = Mathf.Max(0.1f, transitionDuration);

        float fromSunIntensity = sunLight != null ? sunLight.intensity : 0f;
        Color fromSunColor = sunLight != null ? sunLight.color : Color.white;
        Quaternion fromSunRotation = sunLight != null ? sunLight.transform.rotation : Quaternion.identity;

        float fromAmbientIntensity = RenderSettings.ambientIntensity;
        Color fromAmbientSky = RenderSettings.ambientSkyColor;
        Color fromAmbientEquator = RenderSettings.ambientEquatorColor;
        Color fromAmbientGround = RenderSettings.ambientGroundColor;
        Color fromFog = RenderSettings.fogColor;
        float fromReflection = RenderSettings.reflectionIntensity;

        RenderSettings.ambientMode = night ? AmbientMode.Trilight : dayAmbientMode;

        float toSunIntensity = night ? Mathf.Max(nightSunIntensity, daySunIntensity * 0.12f) : daySunIntensity;
        Color toSunColor = night ? nightSunColor : daySunColor;
        Quaternion toSunRotation = night
            ? Quaternion.Euler(12f, 150f, 0f)
            : daySunRotation;

        float toAmbientIntensity = night ? nightAmbientIntensity : dayAmbientIntensity;
        Color toAmbientSky = night ? nightSkyColor : dayAmbientSky;
        Color toAmbientEquator = night ? nightEquatorColor : dayAmbientEquator;
        Color toAmbientGround = night ? nightGroundColor : dayAmbientGround;
        Color toFog = night ? new Color(0.035f, 0.05f, 0.10f, 1f) : dayFogColor;
        float toReflection = night ? dayReflectionIntensity * 0.35f : dayReflectionIntensity;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = Mathf.SmoothStep(0f, 1f, t);

            if (sunLight != null)
            {
                sunLight.intensity = Mathf.Lerp(fromSunIntensity, toSunIntensity, t);
                sunLight.color = Color.Lerp(fromSunColor, toSunColor, t);
                sunLight.transform.rotation = Quaternion.Slerp(fromSunRotation, toSunRotation, t);
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(fromAmbientIntensity, toAmbientIntensity, t);
            RenderSettings.ambientSkyColor = Color.Lerp(fromAmbientSky, toAmbientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(fromAmbientEquator, toAmbientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(fromAmbientGround, toAmbientGround, t);
            RenderSettings.ambientLight = Color.Lerp(dayAmbientLight, night ? nightSkyColor : dayAmbientLight, t);
            RenderSettings.fogColor = Color.Lerp(fromFog, toFog, t);
            RenderSettings.reflectionIntensity = Mathf.Lerp(fromReflection, toReflection, t);

            ApplySkyboxMode(night, t);
            yield return null;
        }

        ApplyEnvironmentFinal(night);
        transitionRoutine = null;
        DynamicGI.UpdateEnvironment();
        RefreshButtonLabel();
    }

    private void ApplyModeImmediately(bool night)
    {
        isNight = night;
        RenderSettings.ambientMode = night ? AmbientMode.Trilight : dayAmbientMode;

        if (sunLight != null)
        {
            sunLight.intensity = night ? Mathf.Max(nightSunIntensity, daySunIntensity * 0.12f) : daySunIntensity;
            sunLight.color = night ? nightSunColor : daySunColor;
            sunLight.transform.rotation = night ? Quaternion.Euler(12f, 150f, 0f) : daySunRotation;
        }

        RenderSettings.ambientIntensity = night ? nightAmbientIntensity : dayAmbientIntensity;
        RenderSettings.ambientSkyColor = night ? nightSkyColor : dayAmbientSky;
        RenderSettings.ambientEquatorColor = night ? nightEquatorColor : dayAmbientEquator;
        RenderSettings.ambientGroundColor = night ? nightGroundColor : dayAmbientGround;
        RenderSettings.ambientLight = night ? nightSkyColor : dayAmbientLight;
        RenderSettings.reflectionIntensity = night ? dayReflectionIntensity * 0.35f : dayReflectionIntensity;
        RenderSettings.fogColor = night ? new Color(0.035f, 0.05f, 0.10f, 1f) : dayFogColor;

        ApplySkyboxFinal(night);
        RefreshButtonLabel();
    }

    private void ApplyEnvironmentFinal(bool night)
    {
        RenderSettings.ambientMode = night ? AmbientMode.Trilight : dayAmbientMode;
        RenderSettings.ambientIntensity = night ? nightAmbientIntensity : dayAmbientIntensity;
        RenderSettings.ambientSkyColor = night ? nightSkyColor : dayAmbientSky;
        RenderSettings.ambientEquatorColor = night ? nightEquatorColor : dayAmbientEquator;
        RenderSettings.ambientGroundColor = night ? nightGroundColor : dayAmbientGround;
        RenderSettings.ambientLight = night ? nightSkyColor : dayAmbientLight;
        RenderSettings.reflectionIntensity = night ? dayReflectionIntensity * 0.35f : dayReflectionIntensity;
        RenderSettings.fogColor = night ? new Color(0.035f, 0.05f, 0.10f, 1f) : dayFogColor;

        if (sunLight != null)
        {
            sunLight.intensity = night ? Mathf.Max(nightSunIntensity, daySunIntensity * 0.12f) : daySunIntensity;
            sunLight.color = night ? nightSunColor : daySunColor;
            sunLight.transform.rotation = night ? Quaternion.Euler(12f, 150f, 0f) : daySunRotation;
        }

        ApplySkyboxFinal(night);
    }

    private void ApplySkyboxMode(bool night, float t)
    {
        if (runtimeSkybox == null)
            return;

        if (!string.IsNullOrEmpty(skyTintProperty) && daySkyTint.HasValue)
        {
            Color target = night ? new Color(0.16f, 0.22f, 0.40f, 1f) : daySkyTint.Value;
            runtimeSkybox.SetColor(skyTintProperty, Color.Lerp(runtimeSkybox.GetColor(skyTintProperty), target, t));
        }

        if (daySkyGround.HasValue && runtimeSkybox.HasProperty("_GroundColor"))
        {
            Color target = night ? new Color(0.018f, 0.025f, 0.055f, 1f) : daySkyGround.Value;
            runtimeSkybox.SetColor("_GroundColor", Color.Lerp(runtimeSkybox.GetColor("_GroundColor"), target, t));
        }

        if (daySkyExposure.HasValue && runtimeSkybox.HasProperty("_Exposure"))
        {
            float target = night ? daySkyExposure.Value * 0.38f : daySkyExposure.Value;
            runtimeSkybox.SetFloat("_Exposure", Mathf.Lerp(runtimeSkybox.GetFloat("_Exposure"), target, t));
        }
    }

    private void ApplySkyboxFinal(bool night)
    {
        if (runtimeSkybox == null)
            return;

        if (!string.IsNullOrEmpty(skyTintProperty) && daySkyTint.HasValue)
            runtimeSkybox.SetColor(skyTintProperty, night ? new Color(0.16f, 0.22f, 0.40f, 1f) : daySkyTint.Value);

        if (daySkyGround.HasValue && runtimeSkybox.HasProperty("_GroundColor"))
            runtimeSkybox.SetColor("_GroundColor", night ? new Color(0.018f, 0.025f, 0.055f, 1f) : daySkyGround.Value);

        if (daySkyExposure.HasValue && runtimeSkybox.HasProperty("_Exposure"))
            runtimeSkybox.SetFloat("_Exposure", night ? daySkyExposure.Value * 0.38f : daySkyExposure.Value);
    }

    private void CreateOnScreenButton()
    {
        if (toggleButton != null)
            return;

        GameObject existingCanvas = GameObject.Find("DayNightToggleCanvas");
        if (existingCanvas != null)
        {
            DayNightButtonBinder existingBinder = existingCanvas.GetComponentInChildren<DayNightButtonBinder>(true);
            if (existingBinder != null)
            {
                existingBinder.Bind(this);
                toggleButton = existingBinder.GetComponent<Button>();
                buttonLabel = existingBinder.GetComponentInChildren<Text>(true);
                RefreshButtonLabel();
                return;
            }
            Destroy(existingCanvas);
        }

        GameObject canvasObject = new GameObject("DayNightToggleCanvas");
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 220;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject eventSystemObject = new GameObject("DayNightEventSystem");
            eventSystemObject.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
#else
            eventSystemObject.AddComponent<StandaloneInputModule>();
#endif
        }

        GameObject buttonObject = new GameObject("DayNightToggleButton");
        buttonObject.transform.SetParent(canvasObject.transform, false);
        RectTransform buttonRect = buttonObject.AddComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0f, 1f);
        buttonRect.anchorMax = new Vector2(0f, 1f);
        buttonRect.pivot = new Vector2(0f, 1f);
        buttonRect.anchoredPosition = new Vector2(28f, -28f);
        buttonRect.sizeDelta = new Vector2(210f, 58f);

        Image background = buttonObject.AddComponent<Image>();
        background.color = new Color(0.055f, 0.085f, 0.13f, 0.94f);

        toggleButton = buttonObject.AddComponent<Button>();
        toggleButton.targetGraphic = background;
        ColorBlock colors = toggleButton.colors;
        colors.normalColor = new Color(0.12f, 0.18f, 0.24f, 0.96f);
        colors.highlightedColor = new Color(0.22f, 0.32f, 0.40f, 1f);
        colors.pressedColor = new Color(0.08f, 0.12f, 0.17f, 1f);
        toggleButton.colors = colors;
        toggleButton.onClick.AddListener(ToggleDayNight);

        GameObject textObject = new GameObject("ButtonLabel");
        textObject.transform.SetParent(buttonObject.transform, false);
        RectTransform textRect = textObject.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(8f, 4f);
        textRect.offsetMax = new Vector2(-8f, -4f);

        buttonLabel = textObject.AddComponent<Text>();
        buttonLabel.font = LoadBuiltinFont();
        buttonLabel.fontSize = 18;
        buttonLabel.fontStyle = FontStyle.Bold;
        buttonLabel.alignment = TextAnchor.MiddleCenter;
        buttonLabel.color = Color.white;
        buttonLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        buttonLabel.verticalOverflow = VerticalWrapMode.Overflow;
        buttonLabel.raycastTarget = false;

        RefreshButtonLabel();
    }

    private static Font LoadBuiltinFont()
    {
        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch { }
        if (font == null)
        {
            try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch { }
        }
        return font;
    }

    private void RefreshButtonLabel()
    {
        if (buttonLabel != null)
            buttonLabel.text = isNight ? "SWITCH TO DAY  [N]" : "SWITCH TO NIGHT  [N]";
    }

    private void OnDestroy()
    {
        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        if (runtimeSkybox != null)
        {
            if (RenderSettings.skybox == runtimeSkybox)
                RenderSettings.skybox = originalSkybox;

            if (Application.isPlaying)
                Destroy(runtimeSkybox);
            else
                DestroyImmediate(runtimeSkybox);
        }
    }
}

/// <summary>
/// Allows an editor-created or pre-existing UI button to bind to the controller.
/// </summary>
public sealed class DayNightButtonBinder : MonoBehaviour
{
    private DayNightController controller;

    public void Bind(DayNightController value)
    {
        controller = value;
        Button button = GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(controller.ToggleDayNight);
        }
    }
}
