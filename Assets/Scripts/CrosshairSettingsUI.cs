using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CrosshairSettingsUI : MonoBehaviour
{
    private CrosshairSystem.CrosshairData data;
    private RectTransform presetContent, layerContent, editor, preview;
    private InputField presetName;
    private Text status;
    private Font font;
    private Material theme;
    private int selected;
    private bool initialized, saving;
    private bool needsRefresh = true;
    private readonly Dictionary<string, Texture2D> gradients = new Dictionary<string, Texture2D>();

    public void Build(UnityAction close)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        theme = Resources.Load<Material>("CommsSteel");
        Label("CROSSHAIR SETTINGS", transform, new Vector2(0, 420), new Vector2(1000, 60), 36);
        Button("BACK TO OPTIONS", transform, new Vector2(575, 420), new Vector2(280, 52), close);
        Label("PRESET NAME / SEARCH", transform, new Vector2(-540, 345), new Vector2(360, 35), 20);
        presetName = Input(transform, new Vector2(-585, 300), new Vector2(260, 42), "");
        presetName.onValueChanged.AddListener(_ => RefreshPresets());
        Button("SAVE", transform, new Vector2(-375, 300), new Vector2(130, 42), SavePreset);
        Scroll("Presets", transform, new Vector2(-540, 135), new Vector2(360, 230), out presetContent);
        preview = Rect("Crosshair Preview", transform, new Vector2(-540, -165), new Vector2(360, 300));
        preview.gameObject.AddComponent<Image>().color = new Color(0.01f, 0.025f, 0.04f);
        preview.gameObject.AddComponent<RectMask2D>();
        Label("LIVE PREVIEW", transform, new Vector2(-540, -335), new Vector2(360, 30), 20);
        Button("RESTORE STANDARD DOT", transform, new Vector2(-540, -385), new Vector2(360, 48),
            CrosshairSettings.Reset);
        Button("+ ADD LAYER", transform, new Vector2(-175, 340), new Vector2(240, 48), () =>
        {
            data.parts.Add(new CrosshairSystem.CrosshairPart());
            selected = data.parts.Count - 1;
            SaveCurrent();
            RefreshLayers();
            BuildEditor();
        });
        Scroll("Layers", transform, new Vector2(-175, 0), new Vector2(240, 590), out layerContent);
        editor = Rect("Layer Editor", transform, Vector2.zero, Vector2.zero);
        editor.anchorMin = Vector2.zero;
        editor.anchorMax = Vector2.one;
        editor.offsetMin = editor.offsetMax = Vector2.zero;
        status = Label("Changes save automatically. Presets are stored in your writable user data folder.",
            transform, new Vector2(220, -355), new Vector2(960, 65), 18);
        initialized = true;
        if (gameObject.activeInHierarchy) RefreshFromSavedSettings();
    }

    private void OnEnable()
    {
        CrosshairSettings.Changed += OnSettingsChanged;
        if (initialized) RefreshFromSavedSettings();
    }

    private void OnDisable()
    {
        CrosshairSettings.Changed -= OnSettingsChanged;
        needsRefresh = true;
        ReleaseResources();
        Clear(preview);
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
            && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDestroy()
    {
        CrosshairSettings.Changed -= OnSettingsChanged;
        ReleaseResources();
    }

    private void OnSettingsChanged()
    {
        if (!saving && initialized) RefreshAll();
    }

    public void RefreshFromSavedSettings()
    {
        if (!initialized || !needsRefresh) return;
        RefreshAll();
        needsRefresh = false;
    }

    public void ReleaseResources()
    {
        needsRefresh = true;
        if (data != null) CrosshairSystem.ReleaseTextures(data.parts);
        ReleaseGradients();
    }

    private void RefreshAll()
    {
        if (data != null) CrosshairSystem.ReleaseTextures(data.parts);
        data = CrosshairSettings.Load();
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, data.parts.Count - 1));
        RefreshPresets();
        RefreshLayers();
        BuildEditor();
        RefreshPreview();
    }

    private void SaveCurrent()
    {
        saving = true;
        try { CrosshairSettings.Save(data); }
        finally { saving = false; }
        RefreshPreview();
    }

    private void SavePreset()
    {
        try
        {
            CrosshairSettings.SavePreset(presetName.text, data);
            status.text = "Saved preset: " + presetName.text;
            RefreshPresets();
        }
        catch (Exception exception) { status.text = "Cannot save preset: " + exception.Message; }
    }

    private void RefreshPresets()
    {
        if (presetContent == null) return;
        Clear(presetContent);
        int row = 0;
        try
        {
            foreach (string name in CrosshairSettings.PresetNames())
            {
                if (name.IndexOf(presetName.text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string file = name;
                Button button = Button(name, presetContent, new Vector2(0, -row++ * 48 - 24),
                    new Vector2(336, 42), () =>
                    {
                        try
                        {
                            CrosshairSettings.LoadPreset(file);
                            presetName.SetTextWithoutNotify(file);
                            status.text = "Loaded preset: " + file;
                        }
                        catch (Exception exception) { status.text = "Cannot load preset: " + exception.Message; }
                    });
                ((RectTransform)button.transform).anchorMin = ((RectTransform)button.transform).anchorMax = new Vector2(0.5f, 1);
            }
            if (row == 0)
            {
                RectTransform empty = Label("No matching presets.", presetContent, new Vector2(0, -24),
                    new Vector2(330, 40), 18).rectTransform;
                empty.anchorMin = empty.anchorMax = new Vector2(0.5f, 1);
            }
            presetContent.sizeDelta = new Vector2(0, Mathf.Max(230, row * 48));
        }
        catch (Exception exception)
        {
            if (status != null) status.text = "Cannot list presets: " + exception.Message;
        }
    }

    private void RefreshLayers()
    {
        Clear(layerContent);
        for (int i = 0; i < data.parts.Count; i++)
        {
            int index = i;
            Button button = Button((selected == i ? "> " : "") + data.parts[i].name
                + (data.parts[i].isVisible ? "" : " [hidden]"), layerContent,
                new Vector2(0, -i * 54 - 27), new Vector2(220, 48), () =>
                {
                    selected = index;
                    RefreshLayers();
                    BuildEditor();
                });
            ((RectTransform)button.transform).anchorMin = ((RectTransform)button.transform).anchorMax = new Vector2(0.5f, 1);
        }
        layerContent.sizeDelta = new Vector2(0, Mathf.Max(590, data.parts.Count * 54));
    }

    private void BuildEditor()
    {
        Clear(editor);
        ReleaseGradients();
        if (data.parts.Count == 0)
        {
            Label("No layers. Add a layer or restore the standard dot.", editor,
                new Vector2(360, 50), new Vector2(700, 80), 22);
            return;
        }
        CrosshairSystem.CrosshairPart part = data.parts[selected];
        InputField name = Input(editor, new Vector2(275, 340), new Vector2(370, 42), part.name);
        name.onEndEdit.AddListener(value => { part.name = value; SaveCurrent(); RefreshLayers(); });
        Button("COPY", editor, new Vector2(545, 340), new Vector2(130, 42), () =>
        {
            var copy = JsonUtility.FromJson<CrosshairSystem.CrosshairPart>(JsonUtility.ToJson(part));
            data.parts.Insert(selected + 1, copy);
            selected++;
            SaveCurrent();
            RefreshLayers();
            BuildEditor();
        });
        Button("REMOVE", editor, new Vector2(685, 340), new Vector2(130, 42), () =>
        {
            CrosshairSystem.ReleaseTextures(new[] { part });
            data.parts.RemoveAt(selected);
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, data.parts.Count - 1));
            SaveCurrent();
            RefreshLayers();
            BuildEditor();
        });
        Button shape = null, visible = null, outline = null;
        shape = Button("SHAPE: " + part.shape, editor, new Vector2(210, 280), new Vector2(250, 42), () =>
        {
            part.shape = (CrosshairSystem.CrosshairShape)(((int)part.shape + 1) % 4);
            shape.GetComponentInChildren<Text>().text = "SHAPE: " + part.shape;
            SaveCurrent();
        });
        visible = Button(part.isVisible ? "VISIBLE: ON" : "VISIBLE: OFF", editor,
            new Vector2(455, 280), new Vector2(210, 42), () =>
            {
                part.isVisible = !part.isVisible;
                visible.GetComponentInChildren<Text>().text = part.isVisible ? "VISIBLE: ON" : "VISIBLE: OFF";
                SaveCurrent();
                RefreshLayers();
            });
        outline = Button(part.isOutline ? "OUTLINE: ON" : "OUTLINE: OFF", editor,
            new Vector2(675, 280), new Vector2(210, 42), () =>
            {
                part.isOutline = !part.isOutline;
                outline.GetComponentInChildren<Text>().text = part.isOutline ? "OUTLINE: ON" : "OUTLINE: OFF";
                SaveCurrent();
            });
        Number("Position X", 220, part.offset.x, -500, 500, value => part.offset.x = value);
        Number("Position Y", 174, part.offset.y, -500, 500, value => part.offset.y = value);
        Number("Width", 128, part.width, 0, 512, value => part.width = value);
        Number("Height", 82, part.height, 0, 512, value => part.height = value);
        Number("Rotation", 36, part.rotation, 0, 360, value => part.rotation = value);
        Number("Border", -10, part.outlineThickness, 0.5f, 100, value => part.outlineThickness = value);
        Number("Hue", -56, part.hue, 0, 1, value => part.hue = value);
        Number("Saturation", -102, part.saturation, 0, 1, value => part.saturation = value);
        Number("Brightness", -148, part.value, 0, 1, value => part.value = value);
        Number("Opacity", -194, part.cachedColor.a, 0, 1, value => part.cachedColor.a = value);
        Label("Sliders and numeric fields edit the same values. Position Y increases downwards.",
            editor, new Vector2(420, -275), new Vector2(720, 60), 18);
        UpdateGradients();
    }

    private void Number(string name, float y, float value, float min, float max, Action<float> set)
    {
        Label(name, editor, new Vector2(150, y), new Vector2(150, 34), 20);
        InputField field = Input(editor, new Vector2(680, y), new Vector2(130, 34), Format(value));
        RectTransform sliderRect = Rect(name + " Slider", editor, new Vector2(430, y), new Vector2(340, 16));
        sliderRect.gameObject.AddComponent<Image>().color = new Color(0.13f, 0.23f, 0.3f);
        if (name == "Hue" || name == "Saturation" || name == "Brightness")
        {
            var texture = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            gradients[name] = texture;
            RectTransform gradient = Rect("Gradient", sliderRect, Vector2.zero, Vector2.zero);
            gradient.anchorMin = Vector2.zero;
            gradient.anchorMax = Vector2.one;
            gradient.offsetMin = gradient.offsetMax = Vector2.zero;
            RawImage image = gradient.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
        }
        RectTransform handle = Rect("Handle", sliderRect, Vector2.zero, new Vector2(18, 26));
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(0.55f, 0.95f, 0.85f);
        Slider slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(number =>
        {
            value = number;
            field.SetTextWithoutNotify(Format(number));
            set(number);
            SaveCurrent();
        });
        field.onEndEdit.AddListener(text =>
        {
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                && !float.IsNaN(number) && !float.IsInfinity(number))
            {
                value = Mathf.Clamp(number, min, max);
                slider.SetValueWithoutNotify(value);
                set(value);
                SaveCurrent();
            }
            field.SetTextWithoutNotify(Format(value));
        });
    }

    private static string Format(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private void RefreshPreview()
    {
        Clear(preview);
        CrosshairSystem.ReleaseTextures(data.parts);
        UpdateGradients();
        foreach (CrosshairSystem.CrosshairPart part in data.parts)
        {
            float alpha = part.cachedColor.a;
            part.cachedColor = Color.HSVToRGB(part.hue, part.saturation, part.value);
            part.cachedColor.a = alpha;
            if (!part.isVisible || part.width <= 0 || part.height <= 0) continue;
            RectTransform rect = Rect(part.name, preview, new Vector2(part.offset.x, -part.offset.y),
                new Vector2(part.width, part.height));
            rect.localEulerAngles = new Vector3(0, 0, -part.rotation);
            RawImage image = rect.gameObject.AddComponent<RawImage>();
            image.texture = CrosshairSystem.BuildPartTexture(part);
            image.color = part.cachedColor;
            image.raycastTarget = false;
        }
    }

    private void UpdateGradients()
    {
        if (data.parts.Count == 0) return;
        CrosshairSystem.CrosshairPart part = data.parts[selected];
        foreach (var pair in gradients)
        {
            for (int i = 0; i < 128; i++)
            {
                float t = i / 127f;
                Color color = pair.Key == "Hue" ? Color.HSVToRGB(t, 1, 1)
                    : pair.Key == "Saturation" ? Color.HSVToRGB(part.hue, t, 1)
                    : Color.HSVToRGB(part.hue, part.saturation, t);
                pair.Value.SetPixel(i, 0, color);
            }
            pair.Value.Apply();
        }
    }

    private void ReleaseGradients()
    {
        foreach (Texture2D texture in gradients.Values)
        {
            if (Application.isPlaying) Destroy(texture);
            else DestroyImmediate(texture);
        }
        gradients.Clear();
    }

    private InputField Input(Transform parent, Vector2 position, Vector2 size, string value)
    {
        RectTransform rect = Rect("Input", parent, position, size);
        rect.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.08f, 0.12f);
        Text label = Label("", rect, Vector2.zero, size - new Vector2(16, 4), 20);
        InputField input = rect.gameObject.AddComponent<InputField>();
        input.textComponent = label;
        input.SetTextWithoutNotify(value);
        return input;
    }

    private Button Button(string text, Transform parent, Vector2 position, Vector2 size, UnityAction clicked)
    {
        RectTransform rect = Rect(text, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.material = theme;
        image.color = theme != null ? Color.white : new Color(0.13f, 0.23f, 0.3f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(clicked);
        Label(text, rect, Vector2.zero, size - new Vector2(16, 4), 20);
        return button;
    }

    private Text Label(string text, Transform parent, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Rect(text, parent, position, size);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        UIFontSettings.Bind(label, UIFontRole.Buttons);
        label.supportRichText = false;
        label.raycastTarget = false;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.85f, 0.95f, 1f);
        return label;
    }

    private static void Scroll(string name, Transform parent, Vector2 position, Vector2 size, out RectTransform content)
    {
        RectTransform viewport = Rect(name, parent, position, size);
        viewport.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.055f, 0.085f);
        viewport.gameObject.AddComponent<RectMask2D>();
        content = Rect("Content", viewport, Vector2.zero, new Vector2(0, size.y));
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)obj.transform;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static void Clear(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            child.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }
}
