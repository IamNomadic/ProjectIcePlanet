using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class CrosshairSettingsTests
{
    private bool hadPreference;
    private string savedPreference;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        hadPreference = PlayerPrefs.HasKey(CrosshairSettings.PreferenceKey);
        savedPreference = PlayerPrefs.GetString(CrosshairSettings.PreferenceKey);
        PlayerPrefs.DeleteKey(CrosshairSettings.PreferenceKey);
    }

    [TearDown]
    public void TearDown()
    {
        if (hadPreference) PlayerPrefs.SetString(CrosshairSettings.PreferenceKey, savedPreference);
        else PlayerPrefs.DeleteKey(CrosshairSettings.PreferenceKey);
        PlayerPrefs.Save();
    }

    private static CrosshairSystem.CrosshairData Layers()
    {
        var data = new CrosshairSystem.CrosshairData();
        foreach (CrosshairSystem.CrosshairShape shape in Enum.GetValues(typeof(CrosshairSystem.CrosshairShape)))
            data.parts.Add(new CrosshairSystem.CrosshairPart
            {
                name = "Test " + shape, shape = shape, width = 24, height = 18, rotation = 37,
                offset = new Vector2(-10, 7), hue = 0.22f, saturation = 0.7f, value = 0.8f,
                cachedColor = new Color(1, 1, 1, 0.4f), isOutline = true, outlineThickness = 2,
                isVisible = shape != CrosshairSystem.CrosshairShape.Circle
            });
        return data;
    }

    [Test]
    public void SavedLayersApplyLiveAndReloadIntoAnIndependentGameplayRenderer()
    {
        GameObject first = new GameObject("First crosshair renderer", typeof(CrosshairSystem));
        GameObject next = new GameObject("Next scene crosshair renderer", typeof(CrosshairSystem));
        try
        {
            CrosshairSystem live = first.GetComponent<CrosshairSystem>();
            typeof(CrosshairSystem).GetMethod("Awake", Private).Invoke(live, null);
            typeof(CrosshairSystem).GetMethod("OnEnable", Private).Invoke(live, null);
            CrosshairSystem.CrosshairData data = Layers();
            CrosshairSettings.Save(data);
            data.parts[0].width = 999;
            Assert.That(live.parts.Count, Is.EqualTo(4));
            Assert.That(live.parts[0].width, Is.EqualTo(24));
            Assert.That(live.parts[0].height, Is.EqualTo(18));
            Assert.That(live.parts[0].rotation, Is.EqualTo(37));
            Assert.That(live.parts[0].offset, Is.EqualTo(new Vector2(-10, 7)));
            Assert.That(live.parts[0].isOutline, Is.True);
            Assert.That(live.parts[1].isVisible, Is.False);
            Color expected = Color.HSVToRGB(0.22f, 0.7f, 0.8f);
            Assert.That(live.parts[0].cachedColor.r, Is.EqualTo(expected.r).Within(0.001f));
            Assert.That(live.parts[0].cachedColor.a, Is.EqualTo(0.4f));
            CrosshairSystem reload = next.GetComponent<CrosshairSystem>();
            typeof(CrosshairSystem).GetMethod("Awake", Private).Invoke(reload, null);
            Assert.That(reload.parts[0], Is.Not.SameAs(live.parts[0]));
            Assert.That(reload.parts[3].shape, Is.EqualTo(CrosshairSystem.CrosshairShape.Diamond));
            Assert.That(reload.parts[0].width, Is.EqualTo(24));
            CrosshairSettings.Reset();
            Assert.That(live.parts.Count, Is.EqualTo(1));
            Assert.That(live.parts[0].shape, Is.EqualTo(CrosshairSystem.CrosshairShape.Circle));
        }
        finally
        {
            typeof(CrosshairSystem).GetMethod("OnDisable", Private).Invoke(first.GetComponent<CrosshairSystem>(), null);
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(next);
        }
    }

    [Test]
    public void NamedPresetsRoundTripAndBundledLegacyDotStillLoads()
    {
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "CrosshairPreset-" + Guid.NewGuid().ToString("N")));
        try
        {
            CrosshairSettings.SavePreset("Custom test", Layers(), directory);
            CrosshairSettings.Reset();
            CrosshairSettings.LoadPreset("Custom test", directory);
            Assert.That(CrosshairSettings.Load().parts.Count, Is.EqualTo(4));
            Assert.That(CrosshairSettings.Load().parts[0].rotation, Is.EqualTo(37));
            Assert.Throws<ArgumentException>(() => CrosshairSettings.SavePreset("..\\bad", Layers(), directory));
            CrosshairSettings.LoadPreset("dot", Path.Combine(Application.streamingAssetsPath, "Crosshairs"));
            Assert.That(CrosshairSettings.Load().parts[0].shape, Is.EqualTo(CrosshairSystem.CrosshairShape.Circle));
            Assert.That(CrosshairSettings.Load().parts[0].width, Is.EqualTo(4));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Test]
    public void UnifiedThemedEditorKeepsLayerShapeColorNumericAndCopyDeleteFeatures()
    {
        CrosshairSettings.Save(Layers());
        GameObject root = new GameObject("Unified options", typeof(RectTransform), typeof(GameOptionsUI));
        try
        {
            GameOptionsUI options = root.GetComponent<GameOptionsUI>();
            options.Build(root.transform);
            options.OpenCrosshairSettings();
            CrosshairSettingsUI ui = root.GetComponentInChildren<CrosshairSettingsUI>(true);
            Assert.That(ui.gameObject.activeSelf, Is.True);
            Assert.That(root.GetComponent<CanvasGroup>().interactable, Is.False,
                "Keyboard navigation must not reach the covered display and keybinding controls.");
            Assert.That(ui.GetComponent<CanvasGroup>().ignoreParentGroups, Is.True);
            typeof(CrosshairSettingsUI).GetMethod("OnEnable", Private).Invoke(ui, null);
            Slider width = Array.Find(ui.GetComponentsInChildren<Slider>(), slider => slider.name == "Width Slider");
            width.value = 33;
            Slider hue = Array.Find(ui.GetComponentsInChildren<Slider>(), slider => slider.name == "Hue Slider");
            hue.value = 0.61f;
            InputField layerName = Array.Find(ui.GetComponentsInChildren<InputField>(), field => field.text == "Test Square");
            layerName.onEndEdit.Invoke("Renamed layer");
            Click(ui, "SHAPE:");
            Click(ui, "VISIBLE:");
            Click(ui, "OUTLINE:");
            CrosshairSystem.CrosshairPart edited = CrosshairSettings.Load().parts[0];
            Assert.That(edited.width, Is.EqualTo(33));
            Assert.That(edited.hue, Is.EqualTo(0.61f).Within(0.001f));
            Assert.That(edited.name, Is.EqualTo("Renamed layer"));
            Assert.That(edited.shape, Is.EqualTo(CrosshairSystem.CrosshairShape.Circle));
            Assert.That(edited.isVisible, Is.False);
            Assert.That(edited.isOutline, Is.False);
            Click(ui, "COPY");
            Assert.That(CrosshairSettings.Load().parts.Count, Is.EqualTo(5));
            Assert.That(CrosshairSettings.Load().parts[1].width, Is.EqualTo(33));
            Click(ui, "REMOVE");
            Assert.That(CrosshairSettings.Load().parts.Count, Is.EqualTo(4));
            Material theme = Resources.Load<Material>("CommsSteel");
            Assert.That(Array.Exists(ui.GetComponentsInChildren<Image>(), image => image.material == theme), Is.True);
            float timeScale = Time.timeScale;
            Assert.That(options.TryCloseCrosshairSettings(), Is.True);
            Assert.That(root.GetComponent<CanvasGroup>().interactable, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(timeScale));
            Assert.That(options.TryCloseCrosshairSettings(), Is.False);
            options.OpenCrosshairSettings();
            Click(ui, "RESTORE STANDARD DOT");
            Assert.That(CrosshairSettings.Load().parts.Count, Is.EqualTo(1));
            Assert.That(CrosshairSettings.Load().parts[0].width, Is.EqualTo(4));
        }
        finally
        {
            CrosshairSettingsUI ui = root.GetComponentInChildren<CrosshairSettingsUI>(true);
            if (ui != null) typeof(CrosshairSettingsUI).GetMethod("OnDisable", Private).Invoke(ui, null);
            Object.DestroyImmediate(root);
        }
    }

    private static void Click(CrosshairSettingsUI ui, string prefix)
    {
        Button button = Array.Find(ui.GetComponentsInChildren<Button>(),
            candidate => candidate.GetComponentInChildren<Text>().text.StartsWith(prefix, StringComparison.Ordinal));
        Assert.That(button, Is.Not.Null, prefix);
        button.onClick.Invoke();
    }

    [TestCase(CrosshairSystem.CrosshairShape.Square)]
    [TestCase(CrosshairSystem.CrosshairShape.Circle)]
    [TestCase(CrosshairSystem.CrosshairShape.Triangle)]
    [TestCase(CrosshairSystem.CrosshairShape.Diamond)]
    public void AllExistingShapesKeepTransparentOutlineCenters(CrosshairSystem.CrosshairShape shape)
    {
        var part = new CrosshairSystem.CrosshairPart { shape = shape, isOutline = true, outlineThickness = 2 };
        try
        {
            Texture2D texture = CrosshairSystem.BuildPartTexture(part);
            Assert.That(texture.GetPixel(64, 64).a, Is.Zero);
            Assert.That(Array.Exists(texture.GetPixels(), pixel => pixel.a > 0.5f), Is.True);
        }
        finally
        {
            CrosshairSystem.ReleaseTextures(new[] { part });
        }
    }
}
