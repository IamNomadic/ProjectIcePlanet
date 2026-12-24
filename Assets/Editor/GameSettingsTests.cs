using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class GameSettingsTests
{
    private Movement input;
    private readonly Dictionary<string, string> savedStrings = new Dictionary<string, string>();
    private readonly Dictionary<string, float> savedFloats = new Dictionary<string, float>();
    private readonly Dictionary<string, int> savedInts = new Dictionary<string, int>();
    private float previousVolume;
    private int previousVsync;
    private int previousFrameLimit;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private static readonly string[] FloatKeys = { "Volume", "Sensitivity", "FOV" };
    private static readonly string[] IntKeys = { "InvertY", "Fullscreen", "VSync", "FrameLimit", "Resolution" };

    [SetUp]
    public void SetUp()
    {
        input = new Movement();
        if (PlayerPrefs.HasKey(CrosshairSettings.PreferenceKey))
            savedStrings[CrosshairSettings.PreferenceKey] = PlayerPrefs.GetString(CrosshairSettings.PreferenceKey);
        PlayerPrefs.DeleteKey(CrosshairSettings.PreferenceKey);
        previousVolume = AudioListener.volume;
        previousVsync = QualitySettings.vSyncCount;
        previousFrameLimit = Application.targetFrameRate;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        foreach (InputAction action in input.asset)
        {
            string key = action.id.ToString();
            if (PlayerPrefs.HasKey(key)) savedStrings[key] = PlayerPrefs.GetString(key);
            PlayerPrefs.DeleteKey(key);
        }
        foreach (string name in FloatKeys)
        {
            string key = "Permafrost.Options." + name;
            if (PlayerPrefs.HasKey(key)) savedFloats[key] = PlayerPrefs.GetFloat(key);
            PlayerPrefs.DeleteKey(key);
        }
        foreach (string name in IntKeys)
        {
            string key = "Permafrost.Options." + name;
            if (PlayerPrefs.HasKey(key)) savedInts[key] = PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
        }
        if (PlayerPrefs.HasKey("HoldToCrouch")) savedInts["HoldToCrouch"] = PlayerPrefs.GetInt("HoldToCrouch");
        PlayerPrefs.DeleteKey("HoldToCrouch");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (InputAction action in input.asset) PlayerPrefs.DeleteKey(action.id.ToString());
        PlayerPrefs.DeleteKey(CrosshairSettings.PreferenceKey);
        foreach (string name in FloatKeys) PlayerPrefs.DeleteKey("Permafrost.Options." + name);
        foreach (string name in IntKeys) PlayerPrefs.DeleteKey("Permafrost.Options." + name);
        PlayerPrefs.DeleteKey("HoldToCrouch");
        foreach (var pair in savedStrings) PlayerPrefs.SetString(pair.Key, pair.Value);
        foreach (var pair in savedFloats) PlayerPrefs.SetFloat(pair.Key, pair.Value);
        foreach (var pair in savedInts) PlayerPrefs.SetInt(pair.Key, pair.Value);
        savedStrings.Clear();
        savedFloats.Clear();
        savedInts.Clear();
        PlayerPrefs.Save();
        GameSettings.LoadBindings(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Scripts/Movement.inputactions"));
        Object.DestroyImmediate(input.asset);
        AudioListener.volume = previousVolume;
        QualitySettings.vSyncCount = previousVsync;
        Application.targetFrameRate = previousFrameLimit;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    [Test]
    public void CompositeAndButtonBindingsPersistIntoIndependentGameplayCopy()
    {
        InputAction move = input.asset.FindAction("Move/Move");
        move.ApplyBindingOverride(1, "<Keyboard>/upArrow");
        InputAction jump = input.asset.FindAction("Jump");
        jump.ApplyBindingOverride(0, "<Keyboard>/j");
        GameSettings.SaveBinding(move);
        GameSettings.SaveBinding(jump);
        InputAction comms = input.asset.FindAction("Menu/OpenComms");
        comms.ApplyBindingOverride(0, "<Keyboard>/l");
        GameSettings.SaveBinding(comms);
        var copy = new Movement();
        try
        {
            GameSettings.LoadBindings(copy.asset);
            Assert.That(copy.asset.FindAction("Move/Move").bindings[1].effectivePath, Is.EqualTo("<Keyboard>/upArrow"));
            Assert.That(copy.asset.FindAction("Jump").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/j"));
            Assert.That(copy.asset.FindAction("Jump").bindings[1].overridePath, Is.Null);
            Assert.That(copy.asset.FindAction("Menu/OpenComms").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/l"));
            GameSettings.Reset(input.asset);
            GameSettings.LoadBindings(copy.asset);
            Assert.That(copy.asset.FindAction("Jump").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/space"));
            Assert.That(copy.asset.FindAction("Move/Move").bindings[1].effectivePath, Is.EqualTo("<Keyboard>/w"));
            Assert.That(copy.asset.FindAction("Menu/OpenComms").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/c"));
        }
        finally
        {
            Object.DestroyImmediate(copy.asset);
        }
    }

    [Test]
    public void ConflictsIncludeMovementPartsButNotOwnBindingOrPointerMotion()
    {
        InputAction jump = input.asset.FindAction("Jump");
        Assert.That(GameSettings.HasConflict(input.asset, jump, 0, "<Keyboard>/w"), Is.True);
        Assert.That(GameSettings.HasConflict(input.asset, jump, 0, "<Keyboard>/space"), Is.False);
        Assert.That(GameSettings.HasConflict(input.asset, jump, 0, "<Keyboard>/leftShift"), Is.True);
        Assert.That(GameSettings.HasConflict(input.asset, jump, 0, "<Keyboard>/c"), Is.True);
        Assert.That(GameSettings.IsBindable(input.asset.FindAction("Look").bindings[0]), Is.False);
        Assert.That(GameSettings.IsBindable(input.asset.FindAction("RebindMenu").bindings[0]), Is.False);
    }

    [Test]
    public void InvalidSavedBindingFallsBackWithoutLosingDefaults()
    {
        InputAction jump = input.asset.FindAction("Jump");
        PlayerPrefs.SetString(jump.id.ToString(), "not json");
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Ignoring invalid saved binding"));
        GameSettings.LoadBinding(jump);
        Assert.That(jump.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/space"));
    }

    [Test]
    public void PreferencesReachPlayerCameraAndInputInsteadOfOnlyMenuLabels()
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player.prefab");
        PlayerController player = prefab.GetComponentInChildren<PlayerController>(true);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            PlayerInput playerInput = player.GetComponent<PlayerInput>();
            Camera camera = player.GetComponentInChildren<Camera>(true);
            typeof(PlayerController).GetMethod("Awake", flags).Invoke(player, null);
            GameSettings.SetFloat("Sensitivity", 0.12f);
            GameSettings.SetFloat("FOV", 97f);
            GameSettings.SetFloat("Volume", 0.35f);
            GameSettings.SetBool("InvertY", true);
            GameSettings.SetBool("HoldToCrouch", true);
            InputAction jump = input.asset.FindAction("Jump");
            jump.ApplyBindingOverride(0, "<Keyboard>/j");
            GameSettings.SaveBinding(jump);
            Assert.That(camera.fieldOfView, Is.EqualTo(97f));
            Assert.That(typeof(PlayerController).GetField("mouseSensitivity", flags).GetValue(player), Is.EqualTo(0.12f));
            Assert.That(typeof(PlayerController).GetField("invertY", flags).GetValue(player), Is.True);
            Assert.That(typeof(PlayerController).GetField("holdToCrouch", flags).GetValue(player), Is.True);
            Assert.That(playerInput.actions.FindAction("Jump").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/j"));
            Assert.That(AudioListener.volume, Is.EqualTo(0.35f).Within(0.001f));
            GameSettings.Reset(input.asset);
            Assert.That(camera.fieldOfView, Is.EqualTo(80f));
            Assert.That(playerInput.actions.FindAction("Jump").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/space"));
            Assert.That(GameSettings.FieldOfView, Is.EqualTo(80f));
            Assert.That(GameSettings.InvertY, Is.False);
        }
        finally
        {
            typeof(PlayerController).GetMethod("OnDestroy", flags).Invoke(player, null);
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    [Test]
    public void SharedOptionsExposeEveryKeyboardMovementPartAndToolAction()
    {
        GameObject panel = new GameObject("Options test", typeof(RectTransform), typeof(GameOptionsUI));
        try
        {
            panel.GetComponent<GameOptionsUI>().Build(panel.transform);
            var labels = new HashSet<string>();
            foreach (Text text in panel.GetComponentsInChildren<Text>()) labels.Add(text.text);
            Assert.That(labels, Has.Some.StartsWith("Move up:"));
            Assert.That(labels, Has.Some.StartsWith("Move down:"));
            Assert.That(labels, Has.Some.StartsWith("Move left:"));
            Assert.That(labels, Has.Some.StartsWith("Move right:"));
            Assert.That(labels, Has.Some.StartsWith("Grapple:"));
            Assert.That(labels, Has.Some.StartsWith("Retract:"));
            Assert.That(labels, Has.Some.StartsWith("Equip grapple:"));
            Assert.That(labels, Has.Some.StartsWith("Empty hands:"));
            Assert.That(labels, Has.Some.StartsWith("Communications:"));
            Assert.That(panel.GetComponentsInChildren<Slider>().Length, Is.EqualTo(3));
        }
        finally
        {
            Object.DestroyImmediate(panel);
        }
    }

    [Test]
    public void InteractiveRebindRejectsDuplicatesSavesAcceptedKeysAndCancelsCleanly()
    {
        GameObject panel = new GameObject("Rebinding test", typeof(RectTransform), typeof(GameOptionsUI));
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            GameOptionsUI ui = panel.GetComponent<GameOptionsUI>();
            ui.Build(panel.transform);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            InputActionAsset uiActions = (InputActionAsset)typeof(GameOptionsUI).GetField("actions", flags).GetValue(ui);
            InputAction jump = uiActions.FindAction("Jump");
            MethodInfo begin = typeof(GameOptionsUI).GetMethod("BeginRebind", flags);
            FieldInfo operationField = typeof(GameOptionsUI).GetField("operation", flags);
            begin.Invoke(ui, new object[] { jump, 0 });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            var operation = (InputActionRebindingExtensions.RebindingOperation)operationField.GetValue(ui);
            Assert.That(operation.selectedControl, Is.Not.Null);
            operation.Complete();
            Assert.That(jump.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/space"));
            Assert.That(GameOptionsUI.IsRebinding, Is.False);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            begin.Invoke(ui, new object[] { jump, 0 });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J));
            InputSystem.Update();
            operation = (InputActionRebindingExtensions.RebindingOperation)operationField.GetValue(ui);
            Assert.That(operation.selectedControl, Is.Not.Null);
            operation.Complete();
            GameSettings.LoadBinding(input.asset.FindAction("Jump"));
            Assert.That(input.asset.FindAction("Jump").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/j"));
            begin.Invoke(ui, new object[] { jump, 0 });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.Update();
            Assert.That(GameOptionsUI.IsRebinding, Is.False);
            Assert.That(GameOptionsUI.BlocksPauseInput, Is.True);
            Assert.That(jump.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/j"));
        }
        finally
        {
            Object.DestroyImmediate(panel);
            InputSystem.RemoveDevice(keyboard);
        }
    }

    [Test]
    public void PauseOptionsHaveIndependentScalingAndReturnWithoutResumingGameplay()
    {
        GameObject canvas = new GameObject("Pause canvas", typeof(RectTransform), typeof(Canvas));
        GameObject controller = new GameObject("Pause controller", typeof(RebindMenuUI));
        GameObject panel = new GameObject("Pause panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        GameObject options = null;
        float previousTimeScale = Time.timeScale;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            RebindMenuUI menu = controller.GetComponent<RebindMenuUI>();
            typeof(RebindMenuUI).GetField("menuPanel", flags).SetValue(menu, panel);
            typeof(RebindMenuUI).GetMethod("Start", flags).Invoke(menu, null);
            Assert.That(panel.activeSelf, Is.False, "Legacy menu remains disabled.");
            panel = menu.MenuPanel;
            options = (GameObject)typeof(RebindMenuUI).GetField("optionsPanel", flags).GetValue(menu);
            Assert.That(options.GetComponentInParent<Canvas>(true).isRootCanvas, Is.True);
            Assert.That(options.GetComponentInParent<CanvasScaler>(true).referenceResolution, Is.EqualTo(new Vector2(1920, 1080)));
            menu.OpenMenu();
            foreach (Button button in panel.GetComponentsInChildren<Button>())
                if (button.name == "Options & Keybindings")
                    button.onClick.Invoke();
            Assert.That(options.activeSelf, Is.True);
            Assert.That(panel.activeSelf, Is.False);
            options.GetComponentsInChildren<Slider>()[0].value = 0.25f;
            Assert.That(GameSettings.Volume, Is.EqualTo(0.25f).Within(0.001f));
            GameOptionsUI shared = options.GetComponent<GameOptionsUI>();
            shared.OpenCrosshairSettings();
            Assert.That(options.GetComponentInChildren<CrosshairSettingsUI>(true).gameObject.activeSelf, Is.True);
            menu.ToggleMenu();
            Assert.That(options.activeSelf, Is.True, "Escape must return from crosshair settings to options first.");
            Assert.That(options.GetComponentInChildren<CrosshairSettingsUI>(true).gameObject.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            menu.ToggleMenu();
            Assert.That(options.activeSelf, Is.False);
            Assert.That(panel.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            menu.CloseMenu();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(PauseMenu.GameIsPaused, Is.False);
        }
        finally
        {
            typeof(RebindMenuUI).GetMethod("OnDestroy", flags).Invoke(controller.GetComponent<RebindMenuUI>(), null);
            if (options != null) Object.DestroyImmediate(options);
            Object.DestroyImmediate(controller);
            Object.DestroyImmediate(canvas);
            Time.timeScale = previousTimeScale;
            PauseMenu.GameIsPaused = false;
        }
    }

    [TestCase("StarSkybox")]
    [TestCase("TitlePlanet")]
    public void GalaxyAndTitleShadersCompile(string name)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Shader compilation needs a graphics device.");
        Shader shader = Resources.Load<Shader>(name);
        Material material = new Material(shader);
        try
        {
            if (name == "TitlePlanet") material.mainTexture = Texture2D.whiteTexture;
            Assert.That(material.SetPass(0), Is.True);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(material);
        }
    }

    [TestCase("StarSkybox")]
    [TestCase("TitlePlanet")]
    public void AuroraDefaultsAreMuchNarrowerAndDimmer(string shader)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Rendering needs a graphics device.");
        Material material = shader == "StarSkybox" ? new Material(Resources.Load<Material>("StarSkybox"))
            : new Material(Resources.Load<Shader>(shader));
        RenderTexture target = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGBFloat);
        Texture2D pixels = new Texture2D(256, 256, TextureFormat.RGBAFloat, false, true);
        RenderTexture previous = RenderTexture.active;
        try
        {
            float intensity = material.GetFloat("_AuroraIntensity");
            float width = material.GetFloat("_AuroraWidth");
            Color[] withoutAurora = RenderAurora(material, target, pixels, 0f, width);
            // This legacy-width/intensity reference is conservative: the old veil was also broader/brighter.
            Color[] legacy = RenderAurora(material, target, pixels, 0.8f, 1f / 45f);
            Color[] reduced = RenderAurora(material, target, pixels, intensity, width);
            float legacyLight = 0f, reducedLight = 0f, legacyPeak = 0f, reducedPeak = 0f;
            int legacyCoverage = 0, reducedCoverage = 0;
            for (int i = 0; i < reduced.Length; i++)
            {
                float before = Mathf.Max(0, legacy[i].g - withoutAurora[i].g);
                float after = Mathf.Max(0, reduced[i].g - withoutAurora[i].g);
                legacyLight += before;
                reducedLight += after;
                legacyPeak = Mathf.Max(legacyPeak, before);
                reducedPeak = Mathf.Max(reducedPeak, after);
                if (before > 0.005f) legacyCoverage++;
                if (after > 0.005f) reducedCoverage++;
            }
            TestContext.WriteLine(shader + ": coverage ratio=" + (float)reducedCoverage / legacyCoverage
                + ", integrated light ratio=" + reducedLight / legacyLight + ", peak ratio=" + reducedPeak / legacyPeak);
            Assert.That(reducedPeak, Is.GreaterThan(0.005f), "The faint ribbon should still exist.");
            Assert.That(reducedCoverage, Is.LessThan(legacyCoverage * 0.35f));
            Assert.That(reducedLight, Is.LessThan(legacyLight * 0.15f));
            Assert.That(reducedPeak, Is.LessThan(legacyPeak * 0.3f));
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
        }
    }

    private static Color[] RenderAurora(Material material, RenderTexture target, Texture2D pixels, float intensity, float width)
    {
        material.SetFloat("_AuroraIntensity", intensity);
        material.SetFloat("_AuroraWidth", width);
        Graphics.Blit(Texture2D.blackTexture, target, material);
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        return pixels.GetPixels();
    }

    [TestCase("StarSkybox")]
    [TestCase("TitlePlanet")]
    public void SkyHasNoAmbientHazeAndGradientChangesOnlyTheNarrowAurora(string shader)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Rendering needs a graphics device.");
        Material material = new Material(Resources.Load<Shader>(shader));
        RenderTexture target = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGBFloat);
        Texture2D pixels = new Texture2D(256, 256, TextureFormat.RGBAFloat, false, true);
        RenderTexture previous = RenderTexture.active;
        try
        {
            if (shader == "TitlePlanet") material.SetVector("_PlanetOffset", new Vector4(100, 100, 0, 0));
            float width = material.GetFloat("_AuroraWidth");
            material.SetFloat("_GalaxyIntensity", 0f);
            Color[] plainStars = RenderAurora(material, target, pixels, 0, width);
            material.SetFloat("_GalaxyIntensity", 1.2f);
            Color[] galaxyStars = RenderAurora(material, target, pixels, 0, width);
            material.SetFloat("_AuroraColorPhase", 0);
            Color[] first = RenderAurora(material, target, pixels, 0.12f, width);
            material.SetFloat("_AuroraColorPhase", 2);
            Color[] later = RenderAurora(material, target, pixels, 0.12f, width);
            int black = 0, stars = 0, galaxyChanged = 0;
            float colorChange = 0;
            float offBandChange = 0;
            for (int i = 0; i < first.Length; i++)
            {
                if (Maximum(galaxyStars[i]) < 0.000001f) black++;
                else stars++;
                if (Maximum(galaxyStars[i] - plainStars[i]) > 0.000001f) galaxyChanged++;
                float delta = Maximum(Abs(later[i] - first[i]));
                colorChange = Mathf.Max(colorChange, delta);
                if (Maximum(first[i] - galaxyStars[i]) < 0.00001f)
                    offBandChange = Mathf.Max(offBandChange, delta);
            }
            TestContext.WriteLine(shader + ": black-sky fraction=" + (float)black / first.Length
                + ", star pixels=" + stars + ", galaxy-modified pixels=" + galaxyChanged + ", gradient change=" + colorChange);
            Assert.That(black, Is.GreaterThan(first.Length * 0.97f), "No diffuse fill or veil is allowed.");
            Assert.That(stars, Is.GreaterThan(0));
            Assert.That(galaxyChanged, Is.GreaterThan(0), "The galaxy must remain as colored star clusters.");
            Assert.That(colorChange, Is.GreaterThan(0.01f));
            Assert.That(offBandChange, Is.LessThan(0.00003f), "The moving gradient must not add off-ribbon fog.");
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
        }
    }

    private static float Maximum(Color color) => Mathf.Max(color.r, Mathf.Max(color.g, color.b));
    private static Color Abs(Color color) => new Color(Mathf.Abs(color.r), Mathf.Abs(color.g), Mathf.Abs(color.b));

    [Test]
    public void RenderedSkyAuroraFormsLocalizedCurtainsRatherThanACompleteHorizonLine()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Rendering needs a graphics device.");
        Material material = new Material(Resources.Load<Shader>("StarSkybox"));
        GameObject obj = new GameObject("Aurora cubemap test", typeof(Camera), typeof(Skybox));
        Camera camera = obj.GetComponent<Camera>();
        camera.enabled = false;
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.Skybox;
        obj.GetComponent<Skybox>().material = material;
        RenderTexture target = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGBFloat)
            { dimension = UnityEngine.Rendering.TextureDimension.Cube };
        Texture2D pixels = new Texture2D(128, 128, TextureFormat.RGBAFloat, false, true);
        RenderTexture previous = RenderTexture.active;
        try
        {
            var background = new Color[6][];
            material.SetFloat("_AuroraIntensity", 0);
            Assert.That(camera.RenderToCubemap(target), Is.True);
            for (int face = 0; face < 6; face++)
            {
                Graphics.SetRenderTarget(target, 0, (CubemapFace)face);
                pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                background[face] = pixels.GetPixels();
            }
            material.SetFloat("_AuroraIntensity", 0.12f);
            camera.RenderToCubemap(target);
            var occupied = new bool[360];
            int covered = 0;
            float peak = 0;
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                Graphics.SetRenderTarget(target, 0, face);
                pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                Color[] actual = pixels.GetPixels();
                for (int x = 0; x < 128; x++)
                {
                    float t = (x + 0.5f) / 64f - 1;
                    Vector2 direction = face == CubemapFace.PositiveX ? new Vector2(1, -t)
                        : face == CubemapFace.NegativeX ? new Vector2(-1, t)
                        : face == CubemapFace.PositiveZ ? new Vector2(t, 1) : new Vector2(-t, -1);
                    int angle = Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(direction.y, direction.x) + Mathf.PI)
                        / (Mathf.PI * 2) * 360), 0, 359);
                    for (int y = 0; y < 128; y++)
                    {
                        float light = Maximum(actual[y * 128 + x] - background[(int)face][y * 128 + x]);
                        peak = Mathf.Max(peak, light);
                        if (light <= 0.002f) continue;
                        occupied[angle] = true;
                        covered++;
                    }
                }
            }
            int columns = System.Array.FindAll(occupied, value => value).Length;
            TestContext.WriteLine("Localized aurora: occupied angular bins=" + columns + "/360, side-face coverage="
                + covered / (128f * 128 * 4) + ", peak=" + peak);
            Assert.That(columns, Is.InRange(40, 230), "Substantial empty sky sectors must separate localized arcs.");
            Assert.That(covered, Is.LessThan(128 * 128 * 4 * 0.05f));
            Assert.That(peak, Is.InRange(0.005f, 0.065f));
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(obj);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
        }
    }

    [TestCase("Title")]
    [TestCase("IceField")]
    [TestCase("Chase")]
    public void TitleAndBothLevelsUseSharedGalaxyMaterial(string name)
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Additive);
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            SceneManager.SetActiveScene(scene);
            Assert.That(RenderSettings.skybox, Is.SameAs(AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/StarSkybox.mat")));
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
