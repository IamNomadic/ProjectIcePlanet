using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class UIFontSettingsTests
{
    private readonly Dictionary<string, string> saved = new Dictionary<string, string>();
    private readonly List<GameObject> objects = new List<GameObject>();
    private bool hadLegacy;
    private int legacy;

    [SetUp]
    public void SetUp()
    {
        foreach (UIFontRole role in Enum.GetValues(typeof(UIFontRole)))
        {
            string key = UIFontSettings.PreferenceKey(role);
            if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetString(key);
            PlayerPrefs.DeleteKey(key);
        }
        hadLegacy = PlayerPrefs.HasKey("Permafrost.TitleFontV4");
        legacy = PlayerPrefs.GetInt("Permafrost.TitleFontV4");
        PlayerPrefs.DeleteKey("Permafrost.TitleFontV4");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject obj in objects) if (obj != null) Object.DestroyImmediate(obj);
        objects.Clear();
        foreach (UIFontRole role in Enum.GetValues(typeof(UIFontRole))) PlayerPrefs.DeleteKey(UIFontSettings.PreferenceKey(role));
        foreach (var pair in saved) PlayerPrefs.SetString(pair.Key, pair.Value);
        saved.Clear();
        if (hadLegacy) PlayerPrefs.SetInt("Permafrost.TitleFontV4", legacy);
        else PlayerPrefs.DeleteKey("Permafrost.TitleFontV4");
        PlayerPrefs.Save();
    }

    private Text Label(UIFontRole role)
    {
        var obj = new GameObject("Role font test", typeof(RectTransform), typeof(Text));
        objects.Add(obj);
        Text label = obj.GetComponent<Text>();
        label.text = "PERMAFROST";
        label.fontSize = 24;
        UIFontSettings.Bind(label, role);
        return label;
    }

    [Test]
    public void IndependentRolesApplyLiveAndReloadIntoNewSceneLabels()
    {
        Text title = Label(UIFontRole.Title), console = Label(UIFontRole.Console), button = Label(UIFontRole.Buttons);
        UIFontSettings.Select(UIFontRole.Title, "UIFontFiles/CyberHorizon-ARAvL");
        UIFontSettings.Select(UIFontRole.Console, "UIFontFiles/NeotechRegular-YqpMv");
        UIFontSettings.Select(UIFontRole.Buttons, "Electrolize-Regular");
        Assert.That(title.font, Is.SameAs(UIFontSettings.Resolve(UIFontRole.Title, title.text)));
        Assert.That(console.font, Is.SameAs(UIFontSettings.Resolve(UIFontRole.Console, console.text)));
        Assert.That(button.font, Is.SameAs(Resources.Load<Font>("Electrolize-Regular")));
        UIFontSettings.Select(UIFontRole.Console, "ShareTechMono-Regular");
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Title), Is.EqualTo("UIFontFiles/CyberHorizon-ARAvL"));
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Buttons), Is.EqualTo("Electrolize-Regular"));
        Assert.That(PlayerPrefs.GetString(UIFontSettings.PreferenceKey(UIFontRole.Title)),
            Is.EqualTo("UIFontFiles/CyberHorizon-ARAvL"));
        Assert.That(Label(UIFontRole.Title).font, Is.SameAs(title.font));
        Assert.That(Label(UIFontRole.Console).font, Is.SameAs(console.font));
    }

    [Test]
    public void EverySuppliedFaceCanBeSelectedAndMissingGlyphsKeepOriginalText()
    {
        Text label = Label(UIFontRole.Console);
        int imported = 0;
        foreach (UIFontSettings.Choice choice in UIFontSettings.Available())
        {
            if (!choice.Id.StartsWith("UIFontFiles/", StringComparison.Ordinal)) continue;
            imported++;
            UIFontSettings.Select(UIFontRole.Console, choice.Id);
            Assert.That(label.font, Is.Not.Null);
            Assert.That(UIFontSettings.SelectedId(UIFontRole.Console), Is.EqualTo(choice.Id));
        }
        Assert.That(imported, Is.EqualTo(9), "Every supplied binary must import as a usable font choice.");
        UIFontSettings.Select(UIFontRole.Console, "ShareTechMono-Regular");
        label.text = "Archive \u7d42";
        label.GetComponent<UIFontBinding>().Refresh();
        Assert.That(UIFontSettings.Supports(Resources.Load<Font>("ShareTechMono-Regular"), label.text), Is.False);
        Assert.That(label.font, Is.SameAs(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")));
        Assert.That(label.text, Is.EqualTo("Archive \u7d42"));
    }

    [Test]
    public void InvalidSavedIdsFallBackAndLegacyTitleChoiceMigratesWithoutAffectingOtherRoles()
    {
        PlayerPrefs.SetInt("Permafrost.TitleFontV4", 2);
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Title), Is.EqualTo("VT323-Regular"));
        string invalid = "absent-" + Guid.NewGuid().ToString("N");
        PlayerPrefs.SetString(UIFontSettings.PreferenceKey(UIFontRole.Title), invalid);
        LogAssert.Expect(LogType.Warning, "Ignoring unavailable Title UI font: " + invalid);
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Title), Is.EqualTo("VT323-Regular"));
        Assert.That(UIFontSettings.Resolve(UIFontRole.Title, "OPTIONS"), Is.Not.Null);
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Console), Is.EqualTo("ShareTechMono-Regular"));
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Buttons), Is.EqualTo("default"));
    }

    [Test]
    public void CompressedOptionsKeepLargeSheetPanelAndReachableIndependentFontSelectors()
    {
        var obj = new GameObject("Options layout test", typeof(RectTransform), typeof(GameOptionsUI));
        objects.Add(obj);
        obj.GetComponent<GameOptionsUI>().Build(obj.transform);
        Image backplate = Array.Find(obj.GetComponentsInChildren<Image>(), image => image.name == "Settings Metal Sheets");
        Assert.That(backplate.rectTransform.rect.size, Is.EqualTo(new Vector2(1760, 1000)));
        Assert.That(backplate.material, Is.SameAs(Resources.Load<Material>("SettingsSteel")));
        Button console = null;
        foreach (Button button in obj.GetComponentsInChildren<Button>())
        {
            RectTransform rect = button.GetComponent<RectTransform>();
            Assert.That(rect.rect.width, Is.LessThanOrEqualTo(470));
            Assert.That(Mathf.Abs(rect.anchoredPosition.x) + rect.rect.width / 2, Is.LessThan(880));
            if (button.GetComponentInChildren<Text>().text.StartsWith("Console font:")) console = button;
        }
        Assert.That(console, Is.Not.Null);
        string oldConsole = UIFontSettings.SelectedId(UIFontRole.Console), oldTitle = UIFontSettings.SelectedId(UIFontRole.Title);
        console.onClick.Invoke();
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Console), Is.Not.EqualTo(oldConsole));
        Assert.That(UIFontSettings.SelectedId(UIFontRole.Title), Is.EqualTo(oldTitle));
        Assert.That(console.GetComponentInChildren<Text>().text, Does.Contain(UIFontSettings.SelectedName(UIFontRole.Console)));
    }

    [Test]
    public void LargeMetalPanelActuallyRendersRepeatedSeamsAndIndividualSheetDetails()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Rendering needs graphics.");
        Material tiled = new Material(Resources.Load<Material>("SettingsSteel"));
        Material single = new Material(tiled);
        single.SetVector("_SheetTiling", new Vector4(1, 1, 0, 0));
        var target = new RenderTexture(256, 128, 0, RenderTextureFormat.ARGBFloat);
        var pixels = new Texture2D(256, 128, TextureFormat.RGBAFloat, false, true);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(Texture2D.whiteTexture, target, single);
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 256, 128), 0, 0);
            Color[] one = pixels.GetPixels();
            Graphics.Blit(Texture2D.whiteTexture, target, tiled);
            pixels.ReadPixels(new Rect(0, 0, 256, 128), 0, 0);
            Color[] sheets = pixels.GetPixels();
            int changed = 0;
            float seam = 0, interior = 0;
            for (int i = 0; i < sheets.Length; i++)
            {
                if (Mathf.Abs(sheets[i].g - one[i].g) > 0.001f) changed++;
                int x = i % 256;
                int sheetWidth = 256 / Mathf.RoundToInt(tiled.GetVector("_SheetTiling").x);
                if (x % sheetWidth == 0) seam += sheets[i].g;
                if (x % sheetWidth == sheetWidth / 2) interior += sheets[i].g;
            }
            TestContext.WriteLine("Metal panel changed pixels=" + changed + ", seam/interior light=" + seam / interior);
            Assert.That(changed, Is.GreaterThan(sheets.Length / 3));
            Assert.That(seam, Is.LessThan(interior * 0.8f), "Sheet seams must be visible, not a stretched single button.");
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(tiled);
            Object.DestroyImmediate(single);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
        }
    }

    [Test]
    public void WeldedPanelUsesEightTimesLargerPlatesAndMuchSmallerRenderedBolts()
    {
    if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
        Assert.Ignore("Rendering needs graphics.");
    Material material = new Material(Resources.Load<Material>("SettingsSteel"));
    Vector4 grid = material.GetVector("_SheetTiling");
    Vector2 plate = new Vector2(1760 / grid.x, 1000 / grid.y);
    Assert.That(plate.x * plate.y, Is.GreaterThanOrEqualTo(220 * 250 * 8));
    var target = new RenderTexture(1024, 512, 0, RenderTextureFormat.ARGBFloat);
    var pixels = new Texture2D(1024, 512, TextureFormat.RGBAFloat, false, true);
    RenderTexture previous = RenderTexture.active;
    try
    {
        float tiny = material.GetFloat("_BoltScale");
        Color[][] samples = new Color[3][];
        float[] scales = { 0, 1, tiny };
        for (int i = 0; i < scales.Length; i++)
            {
            material.SetFloat("_BoltScale", scales[i]);
            Graphics.Blit(Texture2D.whiteTexture, target, material);
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1024, 512), 0, 0);
            samples[i] = pixels.GetPixels();
            }
        int oldBoltPixels = 0, tinyBoltPixels = 0;
        for (int i = 0; i < samples[0].Length; i++)
            {
            if (Mathf.Abs(samples[1][i].g - samples[0][i].g) > 0.001f) oldBoltPixels++;
            if (Mathf.Abs(samples[2][i].g - samples[0][i].g) > 0.001f) tinyBoltPixels++;
            }
        TestContext.WriteLine("Plate size=" + plate + ", rendered bolt pixels=" + tinyBoltPixels
            + "/" + oldBoltPixels + ", area ratio=" + (float)tinyBoltPixels / oldBoltPixels);
        Assert.That(tinyBoltPixels, Is.GreaterThan(4), "Tiny bolts must remain visible.");
        Assert.That(tinyBoltPixels, Is.LessThan(oldBoltPixels * 0.04f));
        Color[][] bevel = new Color[2][];
        for (int i = 0; i < bevel.Length; i++)
        {
            material.SetFloat("_BevelDepth", i);
            Graphics.Blit(Texture2D.whiteTexture, target, material);
            pixels.ReadPixels(new Rect(0, 0, 1024, 512), 0, 0);
            bevel[i] = pixels.GetPixels();
        }
        float shallowLight = 0, deepLight = 0;
        for (int i = 0; i < samples[2].Length; i++)
        {
            shallowLight += Mathf.Abs(samples[2][i].g - bevel[0][i].g);
            deepLight += Mathf.Abs(bevel[1][i].g - bevel[0][i].g);
        }
        TestContext.WriteLine("Rendered bevel contribution ratio=" + shallowLight / deepLight);
        Assert.That(deepLight, Is.GreaterThan(0.1f));
        Assert.That(shallowLight, Is.LessThan(deepLight * 0.2f));
    }
    finally
    {
        RenderTexture.active = previous;
        Object.DestroyImmediate(material);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(pixels);
    }
    }
}
