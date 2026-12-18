
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MovementStyleUI : MonoBehaviour
{
    [Header("Feature Toggles")]
    [Tooltip("Toggle the speed and stance indicators")]
    [SerializeField] private bool enableSpeedometer = true;
    [Tooltip("Toggle the style points, rank letter, and rank bar")]
    [SerializeField] private bool enableStyleRank = true;
    [Tooltip("Toggle the vertical chain of technique badges")]
    [SerializeField] private bool enableStyleFeed = true;
    [Tooltip("Toggle the double jump cooldown bar and flash")]
    [SerializeField] private bool enableDoubleJumpHUD = true;

    [Header("Controller Reference")]
    [SerializeField] private PlayerController player;

    [Header("HUD Appearance")]
    [SerializeField] private Texture2D steelTexture;

    [Header("Speedometer")]
    [SerializeField] private TextMeshProUGUI speedText;
    [SerializeField] private TextMeshProUGUI stanceBadgeText;
    [SerializeField] private Color speedometerColor = new Color(0.9f, 0.92f, 0.91f);
    [SerializeField] private float speedFontSize = 32f;

    [Header("Dynamic Style Decay")]
    [Tooltip("Base score drained per second")]
    [SerializeField] private float baseScoreDrainRate = 100f;
    [Tooltip("Drain multiplier when standing still / slow (slower speed = faster decay)")]
    [SerializeField] private float stationaryDrainMultiplier = 2.5f;
    [Tooltip("Drain multiplier when moving fast (faster speed = slower decay)")]
    [SerializeField] private float highSpeedDrainMultiplier = 0.4f;
    [Tooltip("Speed in M/S considered 'top speed' for minimum drain rate")]
    [SerializeField] private float highSpeedThreshold = 18f;
    [Tooltip("Extra decay multiplier applied while on the ground and NOT sliding")]
    [SerializeField] private float groundedNotSlidingPenalty = 1.8f;

    [Header("Style Feed (Top-Right Vertical Chain)")]
    [Tooltip("Container for move badges. Automatically anchored to top-right with a VerticalLayoutGroup.")]
    [SerializeField] private RectTransform styleFeedContainer;
    [SerializeField] private GameObject styleTagPrefab;
    [SerializeField] private int maxFeedItems = 5;
    [SerializeField] private float tagSpacing = 8f;
    [SerializeField] private float tagDisplayDuration = 2.0f;
    [SerializeField] private bool newestTagAtTop = true;

    [Header("Style Rank")]
    [SerializeField] private TextMeshProUGUI rankLetterText;
    [SerializeField] private Image rankMeterBar;
    [SerializeField] private TextMeshProUGUI totalScoreText;

    [Header("Double Jump HUD (Scrollbar / Slider)")]
    [Tooltip("Drag your native UI Scrollbar component here.")]
    [SerializeField] private Scrollbar doubleJumpScrollbar;
    [Tooltip("Or, if you are using a native UI Slider, drag it here.")]
    [SerializeField] private Slider doubleJumpSlider;
    
    [SerializeField] private CanvasGroup doubleJumpFlashGlow;
    [SerializeField] private Color jumpReadyColor = new Color(0f, 1f, 0.45f, 1f);            // Neon Lime
    [SerializeField] private Color jumpCooldownColor = new Color(1f, 0.6f, 0f, 1f);          // Electric Orange

    // Internal State
    private readonly List<GameObject> activeTags = new List<GameObject>();
    private float currentStylePoints = 0f;
    private int totalLifetimeScore = 0;
    private Coroutine flashRoutine;
    private Material hudMetal;
    private Material hudFillMetal;
    private TMP_FontAsset hudFont;
    private Image speedPlate;
    private GameObject speedDisplay;
    private GameObject jumpLabel;
    private bool sharedBottomPanel;
    private Image rankPlate;

    // Toggle states for runtime checking
    private bool _prevEnableSpeedometer;
    private bool _prevEnableStyleRank;
    private bool _prevEnableStyleFeed;
    private bool _prevEnableDoubleJumpHUD;

    // Grounded detection caching (Supports PlayerController.IsGrounded, CharacterController, and Raycast)
    private PropertyInfo isGroundedProp;
    private CharacterController cachedCharController;

    private readonly struct RankTier
    {
        public readonly string rank;
        public readonly float threshold;
        public readonly Color color;

        public RankTier(string rank, float threshold, Color color)
        {
            this.rank = rank;
            this.threshold = threshold;
            this.color = color;
        }
    }

    private readonly RankTier[] rankTiers = new RankTier[]
    {
        new RankTier("D", 0f,     new Color(0.75f, 0.75f, 0.75f, 1f)),
        new RankTier("C", 200f,   new Color(0f, 0.85f, 1f, 1f)),
        new RankTier("B", 500f,   new Color(0.2f, 1f, 0.35f, 1f)),
        new RankTier("A", 900f,   new Color(1f, 0.92f, 0.05f, 1f)),
        new RankTier("S", 1500f,  new Color(1f, 0.5f, 0f, 1f)),
        new RankTier("SS", 2300f, new Color(1f, 0.1f, 0.4f, 1f)),
        new RankTier("ULTRA", 3300f, new Color(0.85f, 0.15f, 1f, 1f))
    };

    private void Awake()
    {
        if (player == null) 
            player = FindFirstObjectByType<PlayerController>();

        _prevEnableSpeedometer = enableSpeedometer;
        _prevEnableStyleRank = enableStyleRank;
        _prevEnableStyleFeed = enableStyleFeed;
        _prevEnableDoubleJumpHUD = enableDoubleJumpHUD;

        CacheGroundedReferences();
        SetupSpeedText();
        SetupHudAppearance();
        ConfigureVerticalFeed();
        ConfigureDoubleJumpBar();

        if (doubleJumpFlashGlow != null) doubleJumpFlashGlow.alpha = 0f;

        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        if (speedText != null) speedText.gameObject.SetActive(enableSpeedometer);
        if (stanceBadgeText != null) stanceBadgeText.gameObject.SetActive(enableSpeedometer);
        if (speedPlate != null) speedPlate.gameObject.SetActive(enableSpeedometer || (sharedBottomPanel && enableDoubleJumpHUD));
        if (speedDisplay != null) speedDisplay.SetActive(enableSpeedometer);
        if (jumpLabel != null) jumpLabel.SetActive(enableDoubleJumpHUD);

        if (styleFeedContainer != null) styleFeedContainer.gameObject.SetActive(enableStyleFeed);

        if (rankLetterText != null) rankLetterText.gameObject.SetActive(enableStyleRank);
        if (rankMeterBar != null) rankMeterBar.gameObject.SetActive(enableStyleRank);
        if (totalScoreText != null) totalScoreText.gameObject.SetActive(enableStyleRank);
        if (rankPlate != null) rankPlate.gameObject.SetActive(enableStyleRank);

        if (doubleJumpScrollbar != null) doubleJumpScrollbar.gameObject.SetActive(enableDoubleJumpHUD);
        if (doubleJumpSlider != null) doubleJumpSlider.gameObject.SetActive(enableDoubleJumpHUD);
        if (doubleJumpFlashGlow != null) doubleJumpFlashGlow.gameObject.SetActive(enableDoubleJumpHUD);
    }

    private void SetupHudAppearance()
    {
        Shader shader = Resources.Load<Shader>("TitleSteelButton");
        if (shader == null || !shader.isSupported)
            Debug.LogError("The HUD steel shader is missing or unsupported.", this);
        else
        {
            hudMetal = new Material(shader);
            hudMetal.SetFloat("_HudMode", 1f);
            hudFillMetal = new Material(shader);
            hudFillMetal.SetFloat("_HudMode", 2f);
            if (steelTexture != null)
            {
                hudMetal.SetTexture("_SteelTex", steelTexture);
                hudFillMetal.SetTexture("_SteelTex", steelTexture);
            }
            else
                Debug.LogWarning("The HUD steel texture is not assigned.", this);
        }

        Font font = Resources.Load<Font>("Jersey10-Regular");
        if (font == null)
            Debug.LogError("The HUD Jersey 10 font could not be loaded.", this);
        else
        {
            hudFont = TMP_FontAsset.CreateFontAsset(font);
            if (hudFont == null)
                Debug.LogError("The HUD Jersey 10 font asset could not be created.", this);
            else if (hudFont.atlasTexture != null)
                hudFont.atlasTexture.filterMode = FilterMode.Point;
        }

        if (speedometerColor == Color.black)
            speedometerColor = new Color(0.9f, 0.92f, 0.91f);
        StyleHudText(speedText);
        StyleHudText(stanceBadgeText);
        StyleHudText(rankLetterText);
        StyleHudText(totalScoreText);
        if (stanceBadgeText != null)
            stanceBadgeText.color = new Color(0.54f, 0.83f, 0.76f);

        if (hudMetal != null && speedText != null)
        {
            Transform panel = speedText.transform.parent;
            Transform existing = panel != transform ? panel.Find("SpeedGlow") : null;
            speedPlate = existing != null ? existing.GetComponent<Image>() : null;
            if (speedPlate == null)
                speedPlate = CreateHudPlate(speedText.rectTransform, panel != transform);
            StyleMetalImage(speedPlate);
            ConfigureBottomPanel(panel);
        }

        if (hudMetal != null && rankLetterText != null)
        {
            rankPlate = CreateHudPlate(rankLetterText.rectTransform, rankLetterText.transform.parent != transform);
            StyleMetalImage(rankPlate);
        }

        if (doubleJumpSlider != null)
            StyleBarBackground(doubleJumpSlider.transform);
        if (doubleJumpScrollbar != null)
            StyleBarBackground(doubleJumpScrollbar.transform);
    }

    private void ConfigureBottomPanel(Transform panel)
    {
        if (panel == transform || panel.name != "SpeedPanel") return;

        RectTransform panelRect = (RectTransform)panel;
        panelRect.anchorMin = panelRect.anchorMax = Vector2.zero;
        panelRect.pivot = Vector2.zero;
        panelRect.anchoredPosition = new Vector2(28f, 30f);
        panelRect.sizeDelta = new Vector2(260f, 100f);

        RectTransform displayRect = CreatePanelImage("RadioDisplay", panel, new Color(0.13f, 0.18f, 0.18f));
        displayRect.SetSiblingIndex(speedPlate.transform.GetSiblingIndex() + 1);
        displayRect.anchorMin = Vector2.zero;
        displayRect.anchorMax = Vector2.one;
        displayRect.offsetMin = new Vector2(40f, 9f);
        displayRect.offsetMax = new Vector2(-40f, -9f);
        speedDisplay = displayRect.gameObject;

        RectTransform glass = CreatePanelImage("DisplayGlass", displayRect, new Color(0.012f, 0.035f, 0.032f));
        glass.anchorMin = Vector2.zero;
        glass.anchorMax = Vector2.one;
        glass.offsetMin = new Vector2(2f, 2f);
        glass.offsetMax = new Vector2(-2f, -2f);

        RectTransform speedRect = speedText.rectTransform;
        speedRect.anchorMin = new Vector2(0f, 0.4f);
        speedRect.anchorMax = Vector2.one;
        speedRect.offsetMin = new Vector2(48f, 0f);
        speedRect.offsetMax = new Vector2(-48f, -13f);
        speedText.fontStyle = FontStyles.Normal;
        speedText.alignment = TextAlignmentOptions.Right;

        if (stanceBadgeText != null && stanceBadgeText.transform.parent == panel)
        {
            RectTransform stanceRect = stanceBadgeText.rectTransform;
            stanceRect.anchorMin = Vector2.zero;
            stanceRect.anchorMax = new Vector2(1f, 0.4f);
            stanceRect.offsetMin = new Vector2(48f, 12f);
            stanceRect.offsetMax = new Vector2(-48f, 0f);
        }

        Transform meter = doubleJumpSlider != null ? doubleJumpSlider.transform :
            doubleJumpScrollbar != null ? doubleJumpScrollbar.transform : null;
        if (meter == null || meter.parent == null || meter.parent.name != "DoubleJumpPanel" ||
            meter.parent.parent != panel.parent) return;

        sharedBottomPanel = true;
        speedPlate.rectTransform.offsetMax = new Vector2(100f, 0f);
        RectTransform meterPanel = (RectTransform)meter.parent;
        meterPanel.anchorMin = meterPanel.anchorMax = Vector2.zero;
        meterPanel.pivot = new Vector2(0.5f, 0.5f);
        meterPanel.anchoredPosition = panelRect.anchoredPosition + new Vector2(302f, 50f);
        meterPanel.sizeDelta = new Vector2(18f, 70f);
        RectTransform meterRect = (RectTransform)meter;
        meterRect.anchorMin = Vector2.zero;
        meterRect.anchorMax = Vector2.one;
        meterRect.offsetMin = meterRect.offsetMax = Vector2.zero;
        GameObject label = new GameObject("JumpLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = label.GetComponent<RectTransform>();
        labelRect.SetParent(panel, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(1f, 0.5f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.anchoredPosition = new Vector2(-18f, 0f);
        labelRect.sizeDelta = new Vector2(44f, 45f);
        TextMeshProUGUI labelText = label.GetComponent<TextMeshProUGUI>();
        StyleHudText(labelText);
        labelText.text = "JUMP";
        labelText.fontSize = 17f;
        labelText.color = new Color(0.54f, 0.83f, 0.76f);
        labelText.alignment = TextAlignmentOptions.Center;
        jumpLabel = label;
    }

    private static RectTransform CreatePanelImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Image CreateHudPlate(RectTransform target, bool fillParent)
    {
        GameObject plate = new GameObject("SteelPlate", typeof(RectTransform), typeof(Image));
        RectTransform rect = plate.GetComponent<RectTransform>();
        rect.SetParent(target.parent, false);
        rect.SetAsFirstSibling();
        if (fillParent)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
        else
        {
            rect.anchorMin = target.anchorMin;
            rect.anchorMax = target.anchorMax;
            rect.pivot = target.pivot;
            rect.anchoredPosition = target.anchoredPosition;
            rect.sizeDelta = target.sizeDelta;
        }
        Image image = plate.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private void StyleBarBackground(Transform bar)
    {
        Transform background = bar.Find("Background");
        if (background != null)
        {
            StyleMetalImage(background.GetComponent<Image>());
            if (sharedBottomPanel)
            {
                RectTransform frame = background as RectTransform;
                frame.anchorMin = Vector2.zero;
                frame.anchorMax = Vector2.one;
                frame.offsetMin = new Vector2(-4f, -3f);
                frame.offsetMax = new Vector2(4f, 3f);
            }
        }
        RectTransform fill = doubleJumpSlider != null && bar == doubleJumpSlider.transform
            ? doubleJumpSlider.fillRect
            : doubleJumpScrollbar != null && bar == doubleJumpScrollbar.transform
                ? doubleJumpScrollbar.handleRect : null;
        if (fill != null && hudFillMetal != null)
        {
            Image image = fill.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = null;
                image.type = Image.Type.Simple;
                image.material = hudFillMetal;
            }
        }
        if (sharedBottomPanel && doubleJumpSlider != null && bar == doubleJumpSlider.transform &&
            doubleJumpSlider.handleRect != null)
        {
            RectTransform handle = doubleJumpSlider.handleRect;
            Image image = handle.GetComponent<Image>();
            StyleMetalImage(image);
            handle.sizeDelta = new Vector2(handle.sizeDelta.x, 5f);
        }
    }

    private void StyleMetalImage(Image image)
    {
        if (image == null || hudMetal == null) return;
        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        image.material = hudMetal;
    }

    private void StyleHudText(TextMeshProUGUI text)
    {
        if (text == null) return;
        if (hudFont != null) text.font = hudFont;
        text.raycastTarget = false;
    }

    private void OnDestroy()
    {
        if (hudMetal != null) Destroy(hudMetal);
        if (hudFillMetal != null) Destroy(hudFillMetal);
        if (hudFont != null)
        {
            if (hudFont.material != null) Destroy(hudFont.material);
            foreach (Texture2D atlas in hudFont.atlasTextures)
                if (atlas != null) Destroy(atlas);
            Destroy(hudFont);
        }
    }

    private void CacheGroundedReferences()
    {
        if (player == null) return;

        var type = player.GetType();
        isGroundedProp = type.GetProperty("IsGrounded", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase)
                      ?? type.GetProperty("Grounded", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase);

        cachedCharController = player.GetComponent<CharacterController>();
    }

    private bool IsPlayerGrounded()
    {
        if (player == null) return false;

        // 1. Check PlayerController property
        if (isGroundedProp != null)
        {
            try { return (bool)isGroundedProp.GetValue(player); } catch { }
        }

        // 2. Check CharacterController
        if (cachedCharController != null)
        {
            return cachedCharController.isGrounded;
        }

        // 3. Check Stance Name
        if (!string.IsNullOrEmpty(player.CurrentStanceName))
        {
            string stance = player.CurrentStanceName.ToLower();
            if (stance.Contains("air") || stance.Contains("jump") || stance.Contains("fall"))
                return false;
        }

        // 4. Downward raycast fallback
        return Physics.Raycast(player.transform.position + Vector3.up * 0.1f, Vector3.down, 0.35f);
    }

    // ==========================================
    // DYNAMIC STYLE DECAY (SPEED & GROUND CHECKS)
    // ==========================================
    private void UpdateStylePoints()
    {
        if (currentStylePoints > 0f)
        {
            float speed = (player != null) ? player.CurrentSpeed : 0f;
            bool isSliding = (player != null) && player.IsSliding;
            bool isGrounded = IsPlayerGrounded();

            float speedNorm = Mathf.Clamp01(speed / Mathf.Max(1f, highSpeedThreshold));
            float speedMultiplier = Mathf.Lerp(stationaryDrainMultiplier, highSpeedDrainMultiplier, speedNorm);
            float groundPenalty = (isGrounded && !isSliding) ? groundedNotSlidingPenalty : 1.0f;
            float effectiveDrainRate = baseScoreDrainRate * speedMultiplier * groundPenalty;

            currentStylePoints -= effectiveDrainRate * Time.deltaTime;
            if (currentStylePoints < 0f) currentStylePoints = 0f;
        }

        if (!enableStyleRank) return;

        int tierIndex = 0;
        for (int i = rankTiers.Length - 1; i >= 0; i--)
        {
            if (currentStylePoints >= rankTiers[i].threshold)
            {
                tierIndex = i;
                break;
            }
        }

        RankTier currentTier = rankTiers[tierIndex];
        RankTier nextTier = (tierIndex < rankTiers.Length - 1) ? rankTiers[tierIndex + 1] : currentTier;

        if (rankLetterText != null)
        {
            rankLetterText.text = currentTier.rank;
            rankLetterText.color = currentTier.color;
        }

        if (rankMeterBar != null)
        {
            if (tierIndex == rankTiers.Length - 1)
            {
                rankMeterBar.fillAmount = 1f;
                rankMeterBar.color = currentTier.color;
            }
            else
            {
                float range = nextTier.threshold - currentTier.threshold;
                float progress = (currentStylePoints - currentTier.threshold) / Mathf.Max(1f, range);
                rankMeterBar.fillAmount = Mathf.Clamp01(progress);
                rankMeterBar.color = currentTier.color;
            }
        }
    }

    // ==========================================
    // SPEEDOMETER
    // ==========================================
    private void SetupSpeedText()
    {
        if (speedText == null)
        {
            foreach (var tmp in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp.name.ToLower().Contains("speed"))
                {
                    speedText = tmp;
                    break;
                }
            }
        }

        if (speedText == null)
        {
            var allTmps = GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var tmp in allTmps)
            {
                if (tmp != rankLetterText && tmp != totalScoreText && tmp != stanceBadgeText)
                {
                    speedText = tmp;
                    break;
                }
            }
        }

        if (speedText == null)
        {
            GameObject go = new GameObject("SpeedometerText_Auto", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            speedText = go.GetComponent<TextMeshProUGUI>();
        }

        speedText.enabled = true;
        speedText.maskable = false;
        speedText.canvasRenderer.cull = false;
        speedText.raycastTarget = false;

        speedText.richText = true;
        speedText.enableWordWrapping = false;
        speedText.overflowMode = TextOverflowModes.Overflow;
        speedText.enableAutoSizing = false;
        speedText.fontSize = speedFontSize;
        speedText.fontStyle = FontStyles.Bold;
        speedText.alignment = TextAlignmentOptions.Right;

        speedText.color = speedometerColor;
        speedText.faceColor = Color.white;
        speedText.alpha = 1f;
        speedText.enableVertexGradient = false;

        var rt = speedText.rectTransform;
        rt.anchorMin = new Vector2(1f, rt.anchorMin.y);
        rt.anchorMax = new Vector2(1f, rt.anchorMax.y);
        rt.pivot = new Vector2(1f, rt.pivot.y);
        rt.sizeDelta = new Vector2(280f, 60f);
        rt.localScale = Vector3.one;
        Vector3 pos = rt.localPosition;
        pos.z = 0f;
        rt.localPosition = pos;

        speedText.text = "0.0 M/S";
    }

    private TMP_Text lastSpeedText;
    private int lastDisplayedSpeed = int.MinValue;

    private void UpdateSpeedometer()
    {
        if (!enableSpeedometer) return;

        if (speedText == null) SetupSpeedText();
        if (speedText == null) return;

        float speed = (player != null) ? player.CurrentSpeed : 0f;

        speedText.color = speedometerColor;
        int displayedSpeed = Mathf.RoundToInt(speed * 10f);
        if (lastSpeedText != speedText || displayedSpeed != lastDisplayedSpeed)
        {
            speedText.SetText("{0:1} M/S", displayedSpeed * 0.1f);
            lastDisplayedSpeed = displayedSpeed;
            lastSpeedText = speedText;
        }
        speedText.alignment = TextAlignmentOptions.Right;
        speedText.alpha = 1f;

        if (stanceBadgeText != null && player != null)
        {
            stanceBadgeText.text = player.CurrentStanceName;
        }
    }

    // ==========================================
    // STYLE FEED (TOP-RIGHT VERTICAL CHAIN)
    // ==========================================
    private void ConfigureVerticalFeed()
    {
        if (styleFeedContainer == null) return;

        var oldHorizontal = styleFeedContainer.GetComponent<HorizontalLayoutGroup>();
        if (oldHorizontal != null) Destroy(oldHorizontal);

        styleFeedContainer.anchorMin = new Vector2(1f, 1f);
        styleFeedContainer.anchorMax = new Vector2(1f, 1f);
        styleFeedContainer.pivot = new Vector2(1f, 1f);

        var vlg = styleFeedContainer.GetComponent<VerticalLayoutGroup>();
        if (vlg == null) vlg = styleFeedContainer.gameObject.AddComponent<VerticalLayoutGroup>();

        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        vlg.spacing = tagSpacing;
        vlg.childAlignment = TextAnchor.UpperRight;

        var csf = styleFeedContainer.GetComponent<ContentSizeFitter>();
        if (csf == null) csf = styleFeedContainer.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private void HandleTechniqueUsed(PlayerController.TechniqueInfo tech)
    {
        currentStylePoints += tech.stylePoints;
        totalLifetimeScore += tech.stylePoints;
        
        if (enableStyleRank && totalScoreText != null) 
            totalScoreText.text = $"{totalLifetimeScore:N0} PTS";

        if (enableStyleFeed)
            SpawnVerticalTag(tech);
    }

    private void SpawnVerticalTag(PlayerController.TechniqueInfo tech)
    {
        if (styleFeedContainer == null) return;

        GameObject tagObj = (styleTagPrefab != null) 
            ? Instantiate(styleTagPrefab, styleFeedContainer) 
            : CreateDefaultVerticalTag(styleFeedContainer);

        if (newestTagAtTop)
            tagObj.transform.SetAsFirstSibling();

        var textComp = tagObj.GetComponentInChildren<TextMeshProUGUI>();
        if (textComp != null)
        {
            StyleHudText(textComp);
            textComp.richText = true;
            textComp.alignment = TextAlignmentOptions.Right;
            textComp.text = $"<size=65%><color=#FFE600>+{tech.stylePoints}</color></size>  <b><color=#{ColorUtility.ToHtmlStringRGB(tech.color)}>{tech.name}</color></b>";
        }
        StyleMetalImage(tagObj.GetComponent<Image>());

        activeTags.Add(tagObj);

        if (activeTags.Count > maxFeedItems)
        {
            var oldest = activeTags[0];
            activeTags.RemoveAt(0);
            if (oldest != null) StartCoroutine(CollapseAndDestroyTag(oldest, 0.15f));
        }

        StartCoroutine(AnimateTagLifecycle(tagObj));
    }

    private IEnumerator AnimateTagLifecycle(GameObject tagObj)
    {
        if (tagObj == null) yield break;

        var cg = tagObj.GetComponent<CanvasGroup>();
        var rt = tagObj.GetComponent<RectTransform>();

        cg.alpha = 1f;
        Vector3 initialScale = new Vector3(1.15f, 1.15f, 1f);
        Vector3 targetScale = Vector3.one;
        float elapsed = 0f;
        float punchDuration = 0.12f;

        while (elapsed < punchDuration)
        {
            if (tagObj == null) yield break;
            elapsed += Time.deltaTime;
            rt.localScale = Vector3.Lerp(initialScale, targetScale, elapsed / punchDuration);
            yield return null;
        }
        rt.localScale = targetScale;

        yield return new WaitForSeconds(tagDisplayDuration);

        if (activeTags.Contains(tagObj))
        {
            activeTags.Remove(tagObj);
            yield return StartCoroutine(CollapseAndDestroyTag(tagObj, 0.22f));
        }
    }

    private IEnumerator CollapseAndDestroyTag(GameObject tagObj, float duration)
    {
        if (tagObj == null) yield break;

        var cg = tagObj.GetComponent<CanvasGroup>();
        var layoutElem = tagObj.GetComponent<LayoutElement>();
        var rt = tagObj.GetComponent<RectTransform>();

        var csf = tagObj.GetComponent<ContentSizeFitter>();
        if (csf != null) Destroy(csf);

        float startHeight = layoutElem != null && layoutElem.preferredHeight > 0 
            ? layoutElem.preferredHeight 
            : (rt.rect.height > 0 ? rt.rect.height : 36f);

        if (layoutElem != null) layoutElem.preferredHeight = startHeight;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (tagObj == null) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            if (cg != null) cg.alpha = Mathf.Lerp(1f, 0f, t);
            if (layoutElem != null) layoutElem.preferredHeight = Mathf.Lerp(startHeight, 0f, t);

            yield return null;
        }

        if (tagObj != null) Destroy(tagObj);
    }

    private GameObject CreateDefaultVerticalTag(Transform parent)
    {
        GameObject go = new GameObject("StyleBadge", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(LayoutElement), typeof(ContentSizeFitter));
        go.transform.SetParent(parent, false);

        var bg = go.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.08f, 0.12f, 0.92f);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);

        var layout = go.GetComponent<LayoutElement>();
        layout.preferredHeight = 36f;
        layout.minHeight = 36f;
        layout.flexibleWidth = 1f;

        var csf = go.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(go.transform, false);

        var text = textObj.GetComponent<TextMeshProUGUI>();
        text.fontSize = 20;
        text.alignment = TextAlignmentOptions.MidlineRight;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.fontStyle = FontStyles.Bold;
        text.richText = true;
        text.raycastTarget = false;

        var textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(14f, 0f);
        textRt.offsetMax = new Vector2(-14f, 0f);

        return go;
    }

    // ==========================================
    // DOUBLE JUMP HUD (SCROLLBAR / SLIDER)
    // ==========================================
    private void ConfigureDoubleJumpBar()
    {
        if (doubleJumpSlider != null)
        {
            doubleJumpSlider.minValue = 0f;
            doubleJumpSlider.maxValue = 1f;
        }
    }

    private void HandleDoubleJumpRestored()
    {
        if (!enableDoubleJumpHUD) return;

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(TriggerJumpFlashGlow());
    }

    private IEnumerator TriggerJumpFlashGlow()
    {
        if (doubleJumpFlashGlow == null) yield break;

        var rt = doubleJumpFlashGlow.GetComponent<RectTransform>();
        doubleJumpFlashGlow.alpha = 1f;

        Vector3 startScale = Vector3.one * 1.5f;
        Vector3 endScale = Vector3.one;

        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.deltaTime;
            if (rt != null) rt.localScale = Vector3.Lerp(startScale, endScale, t / 0.18f);
            yield return null;
        }

        yield return new WaitForSeconds(0.25f);

        t = 0f;
        while (t < 0.3f)
        {
            t += Time.deltaTime;
            doubleJumpFlashGlow.alpha = 1f - (t / 0.3f);
            yield return null;
        }
        doubleJumpFlashGlow.alpha = 0f;
    }

    private void UpdateDoubleJumpVisuals()
    {
        if (!enableDoubleJumpHUD) return;

        bool ready = player.CanDoubleJump;
        float fill = ready ? 1f : (1f - player.DoubleJumpCooldownNormalized);
        fill = Mathf.Clamp01(fill);

        // Apply to Scrollbar if assigned
        if (doubleJumpScrollbar != null)
        {
            doubleJumpScrollbar.size = fill;
            
            if (doubleJumpScrollbar.handleRect != null)
            {
                var img = doubleJumpScrollbar.handleRect.GetComponent<Image>();
                if (img != null) img.color = ready ? jumpReadyColor : jumpCooldownColor;
            }
        }

        // Apply to Slider if assigned instead
        if (doubleJumpSlider != null)
        {
            doubleJumpSlider.value = fill;

            if (doubleJumpSlider.fillRect != null)
            {
                var img = doubleJumpSlider.fillRect.GetComponent<Image>();
                if (img != null) img.color = ready ? jumpReadyColor : jumpCooldownColor;
            }
        }
    }

    private void OnEnable()
    {
        if (player != null)
        {
            player.OnTechniqueUsed += HandleTechniqueUsed;
            player.OnDoubleJumpRestored += HandleDoubleJumpRestored;
        }
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.OnTechniqueUsed -= HandleTechniqueUsed;
            player.OnDoubleJumpRestored -= HandleDoubleJumpRestored;
        }
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                CacheGroundedReferences();
                player.OnTechniqueUsed += HandleTechniqueUsed;
                player.OnDoubleJumpRestored += HandleDoubleJumpRestored;
            }
        }

        // Apply visual updates instantly if toggled from the inspector during Play Mode
        if (_prevEnableSpeedometer != enableSpeedometer ||
            _prevEnableStyleRank != enableStyleRank ||
            _prevEnableStyleFeed != enableStyleFeed ||
            _prevEnableDoubleJumpHUD != enableDoubleJumpHUD)
        {
            UpdateVisibility();
            
            _prevEnableSpeedometer = enableSpeedometer;
            _prevEnableStyleRank = enableStyleRank;
            _prevEnableStyleFeed = enableStyleFeed;
            _prevEnableDoubleJumpHUD = enableDoubleJumpHUD;
        }

        UpdateSpeedometer();

        if (player != null)
        {
            UpdateStylePoints();
            UpdateDoubleJumpVisuals();
        }
    }
}
