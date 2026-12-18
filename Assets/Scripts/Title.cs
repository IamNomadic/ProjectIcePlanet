using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Title : MonoBehaviour
{
    [SerializeField] private Texture2D steelTexture;
    [Header("Title Asteroids")]
    [Tooltip("Number of foreground asteroids. Higher counts increase the spawn frequency.")]
    [SerializeField, Range(0, 16)] private int nearAsteroidCount = 4;
    [Tooltip("Asteroids per distant depth group. Higher counts increase the spawn frequency.")]
    [SerializeField, Range(0, 32)] private int asteroidsPerDistantGroup = 8;
    [Tooltip("Number of larger asteroids moving behind the planet.")]
    [SerializeField, Range(0, 16)] private int largeBackgroundAsteroidCount = 5;
    [Tooltip("Number of the largest asteroids moving behind the planet.")]
    [SerializeField, Range(0, 16)] private int largerBackgroundAsteroidCount = 5;
    [Tooltip("Seconds between a foreground asteroid leaving and its next spawn.")]
    [SerializeField, Min(0f)] private float nearAsteroidRespawnDelay;
    [Tooltip("Seconds between a distant asteroid leaving and its next spawn.")]
    [SerializeField, Min(0f)] private float distantAsteroidRespawnDelay;
    private GameObject mainMenuPanel;
    private GameObject optionsPanel;
    private GameObject hiddenTitlePanel;
    private Font defaultFont;
    private Font titleFont;
    private Material backgroundMaterial;
    private readonly Material[] buttonMaterials = new Material[5];
    private Text titleLabel;
    private Text titlePreview;
    private Text fontSelectionLabel;
    private Text titleUiToggleLabel;
    private readonly List<Text> buttonLabels = new List<Text>();
    private readonly Dictionary<Texture, FilterMode> fontTextureFilters = new Dictionary<Texture, FilterMode>();
    private static readonly string[] FontNames = { "Press Start 2P", "Silkscreen", "VT323", "DotGothic16", "Jersey 10" };
    private static readonly string[] FontResources = { "PressStart2P-Regular", "Silkscreen-Regular", "VT323-Regular", "DotGothic16-Regular", "Jersey10-Regular" };
    private readonly Font[] titleFonts = new Font[FontResources.Length];
    private const string TitleFontKey = "Permafrost.TitleFontV4";
    private const int DefaultTitleFont = 4;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        for (int i = 0; i < titleFonts.Length; i++)
        {
            titleFonts[i] = Resources.Load<Font>(FontResources[i]);
            if (titleFonts[i] == null)
                Debug.LogError("The title font could not be loaded: " + FontResources[i]);
        }
        Font.textureRebuilt += OnFontTextureRebuilt;
        foreach (Font font in titleFonts)
            SetCrispFontFiltering(font);
        titleFont = titleFonts[DefaultTitleFont] != null ? titleFonts[DefaultTitleFont] : defaultFont;
        int selectedFont = Mathf.Clamp(PlayerPrefs.GetInt(TitleFontKey, DefaultTitleFont), 0, titleFonts.Length - 1);
        if (titleFonts[selectedFont] == null)
            selectedFont = DefaultTitleFont;

        Shader buttonShader = Resources.Load<Shader>("TitleSteelButton");
        if (buttonShader != null && buttonShader.isSupported)
        {
            if (steelTexture == null)
                Debug.LogError("The title button steel texture is not assigned.");
            for (int i = 0; i < buttonMaterials.Length; i++)
            {
                buttonMaterials[i] = new Material(buttonShader);
                buttonMaterials[i].SetFloat("_Finish", i);
                if (steelTexture != null)
                    buttonMaterials[i].SetTexture("_SteelTex", steelTexture);
            }
        }
        else
            Debug.LogError("The title button steel shader is missing or unsupported.");

        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }

        GameObject canvasObj = new GameObject("GeneratedCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        GameObject background = CreateBackground(canvasObj.transform);
        TitleAsteroidField asteroidField = canvasObj.AddComponent<TitleAsteroidField>();
        asteroidField.Configure(nearAsteroidCount, asteroidsPerDistantGroup,
            nearAsteroidRespawnDelay, distantAsteroidRespawnDelay, largeBackgroundAsteroidCount,
            largerBackgroundAsteroidCount);
        background.AddComponent<TitleBackgroundDrag>().Configure(asteroidField, backgroundMaterial, buttonMaterials);

        mainMenuPanel = CreatePanel("MainMenuPanel", canvasObj.transform, Color.clear);
        titleLabel = CreateText("PERMAFROST", new Vector2(0, 250), new Vector2(1100, 140), 92,
            mainMenuPanel.transform, new Color(0.9f, 0.97f, 1f), titleFont);
        CreateButton("Play", new Vector2(0, 60), mainMenuPanel.transform, PlayGame, 0);
        CreateButton("Play Runner", new Vector2(0, -10), mainMenuPanel.transform, PlayRunner, 1);
        CreateButton("Options", new Vector2(0, -80), mainMenuPanel.transform, OpenOptions, 2);
        CreateButton("Exit", new Vector2(0, -150), mainMenuPanel.transform, ExitGame, 3);

        optionsPanel = CreatePanel("OptionsPanel", canvasObj.transform, new Color(0.01f, 0.03f, 0.07f, 0.84f));
        CreateText("OPTIONS", new Vector2(0, 150), new Vector2(700, 80), 48,
            optionsPanel.transform, Color.white, titleFont);
        titlePreview = CreateText("PERMAFROST", new Vector2(0, 65), new Vector2(800, 70), 42,
            optionsPanel.transform, new Color(0.9f, 0.97f, 1f), titleFont);
        fontSelectionLabel = CreateText("", new Vector2(0, 18), new Vector2(600, 35), 18,
            optionsPanel.transform, Color.white, defaultFont);
        for (int i = 0; i < titleFonts.Length; i++)
        {
            int index = i;
            Vector2 position = i < 3
                ? new Vector2((i - 1) * 340, -45)
                : new Vector2((i - 3.5f) * 340, -115);
            GameObject fontButton = CreateButton(FontNames[i], position, optionsPanel.transform,
                () => SelectTitleFont(index), index);
            if (titleFonts[i] == null)
                fontButton.GetComponent<Button>().interactable = false;
        }
        CreateButton("Back to Menu", new Vector2(0, -200), optionsPanel.transform, CloseOptions, 0);
        SelectTitleFont(selectedFont);
        optionsPanel.SetActive(false);

        GameObject titleUiToggle = CreateButton("×", Vector2.zero, canvasObj.transform, ToggleTitleUi, 0);
        RectTransform toggleRect = titleUiToggle.GetComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(0, 1);
        toggleRect.anchorMax = new Vector2(0, 1);
        toggleRect.pivot = new Vector2(0, 1);
        toggleRect.sizeDelta = new Vector2(48, 48);
        toggleRect.anchoredPosition = new Vector2(16, -16);
        titleUiToggleLabel = titleUiToggle.GetComponentInChildren<Text>();
    }

    private void OnDestroy()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
        foreach (KeyValuePair<Texture, FilterMode> entry in fontTextureFilters)
            if (entry.Key != null)
                entry.Key.filterMode = entry.Value;
        if (backgroundMaterial != null)
            Destroy(backgroundMaterial);
        foreach (Material material in buttonMaterials)
            if (material != null)
                Destroy(material);
    }

    private void OnFontTextureRebuilt(Font font)
    {
        foreach (Font titleOption in titleFonts)
        {
            if (font == titleOption)
            {
                SetCrispFontFiltering(font);
                break;
            }
        }
    }

    private void SetCrispFontFiltering(Font font)
    {
        if (font == null || font.material == null || font.material.mainTexture == null)
            return;

        Texture texture = font.material.mainTexture;
        if (!fontTextureFilters.ContainsKey(texture))
            fontTextureFilters.Add(texture, texture.filterMode);
        texture.filterMode = FilterMode.Point;
    }

    private void SelectTitleFont(int index)
    {
        Font selected = titleFonts[index] != null ? titleFonts[index] : defaultFont;
        titleFont = selected;
        titleLabel.font = selected;
        titlePreview.font = selected;
        foreach (Text label in buttonLabels)
            label.font = selected;
        fontSelectionLabel.text = "TITLE FONT: " + FontNames[index].ToUpperInvariant();
        PlayerPrefs.SetInt(TitleFontKey, index);
        PlayerPrefs.Save();
    }

    private void PlayGame()
    {
        Debug.Log("Loading Main Game...");
        SceneManager.LoadScene("IceField");
    }

    private void PlayRunner()
    {
        Debug.Log("Loading Runner Game...");
        SceneManager.LoadScene("Chase");
    }

    private void OpenOptions()
    {
        mainMenuPanel.SetActive(false);
        optionsPanel.SetActive(true);
    }

    private void CloseOptions()
    {
        optionsPanel.SetActive(false);
        mainMenuPanel.SetActive(true);
    }

    private void ToggleTitleUi()
    {
        if (hiddenTitlePanel == null)
        {
            hiddenTitlePanel = optionsPanel.activeSelf ? optionsPanel : mainMenuPanel;
            mainMenuPanel.SetActive(false);
            optionsPanel.SetActive(false);
            titleUiToggleLabel.text = "+";
            return;
        }

        hiddenTitlePanel.SetActive(true);
        hiddenTitlePanel = null;
        titleUiToggleLabel.text = "×";
    }

    private void ExitGame()
    {
        Debug.Log("Exiting Game...");
        Application.Quit();
    }

    private GameObject CreateBackground(Transform parent)
    {
        GameObject background = CreatePanel("PlanetBackground", parent, Color.white);
        Image image = background.GetComponent<Image>();
        image.raycastTarget = true;
        Shader shader = Resources.Load<Shader>("TitlePlanet");
        if (shader == null)
        {
            Debug.LogError("The title planet shader could not be loaded.");
            image.color = new Color(0.01f, 0.03f, 0.07f);
            return background;
        }

        backgroundMaterial = new Material(shader);
        image.material = backgroundMaterial;
        return background;
    }

    private GameObject CreatePanel(string name, Transform parent, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);

        RectTransform rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image bg = panel.AddComponent<Image>();
        bg.color = color;
        bg.raycastTarget = false;
        return panel;
    }

    private GameObject CreateButton(string text, Vector2 position, Transform parent, UnityEngine.Events.UnityAction onClickAction, int finish)
    {
        GameObject buttonObj = new GameObject(text + "_Button");
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(320, 54);
        rect.anchoredPosition = position;

        Image image = buttonObj.AddComponent<Image>();
        Material buttonMaterial = buttonMaterials[finish];
        image.color = buttonMaterial != null ? Color.white : new Color(0.16f, 0.17f, 0.18f);
        image.material = buttonMaterial;
        Button button = buttonObj.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.85f, 0.92f, 1f);
        colors.pressedColor = new Color(0.55f, 0.65f, 0.75f);
        button.colors = colors;
        button.onClick.AddListener(onClickAction);

        Text label = CreateText(text.ToUpperInvariant(), Vector2.zero, rect.sizeDelta, 19, buttonObj.transform,
            new Color(0.9f, 0.92f, 0.91f), titleFont);
        buttonLabels.Add(label);
        Shadow shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(1, -2);
        return buttonObj;
    }

    private Text CreateText(string text, Vector2 position, Vector2 size, int fontSize, Transform parent, Color color, Font font)
    {
        GameObject textObj = new GameObject("Text_" + text);
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        Text label = textObj.AddComponent<Text>();
        label.text = text;
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = fontSize / 2;
        label.resizeTextMaxSize = fontSize;
        return label;
    }
}
