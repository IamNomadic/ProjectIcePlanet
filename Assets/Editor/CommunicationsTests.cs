using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class CommunicationsTests
{
    [SetUp]
    public void SetUp() => Communications.ClearArchive();

    [TearDown]
    public void TearDown() => Communications.ClearArchive();

    [Test]
    public void AssetDeliveryRetainsActualClipAndDuplicateIdsPreserveReadState()
    {
        CommunicationLog log = ScriptableObject.CreateInstance<CommunicationLog>();
        AudioClip clip = AudioClip.Create("Test audio", 22050, 1, 22050, false);
        int received = 0;
        Action<CommunicationRecord> listener = _ => received++;
        Communications.Received += listener;
        try
        {
            log.id = "test-log";
            log.sender = "Test sender";
            log.title = "Test transmission";
            log.text = "Test payload.";
            log.audioClip = clip;
            CommunicationRecord record = Communications.Receive(log);
            Assert.That(record.AudioClip, Is.SameAs(clip));
            Assert.That(Communications.UnreadCount, Is.EqualTo(1));
            Communications.MarkRead(record.Id);
            log.text = "Repeated delivery must not replace the original.";
            Assert.That(Communications.Receive(log), Is.SameAs(record));
            Assert.That(record.Text, Is.EqualTo("Test payload."));
            Assert.That(record.IsRead, Is.True);
            Assert.That(Communications.Archive.Count, Is.EqualTo(1));
            Assert.That(Communications.UnreadCount, Is.Zero);
            Assert.That(received, Is.EqualTo(1));
        }
        finally
        {
            Communications.Received -= listener;
            Communications.ClearArchive();
            Object.DestroyImmediate(log);
            Object.DestroyImmediate(clip);
        }
    }

    [Test]
    public void EmptyOrInvalidDeliveryDoesNotCreateInventedLogs()
    {
        Assert.That(Communications.Archive, Is.Empty);
        Assert.Throws<ArgumentException>(() => Communications.Receive("", "", "Title", "Text"));
        Assert.Throws<ArgumentException>(() => Communications.Receive("id", "", "", "Text"));
        Assert.Throws<ArgumentException>(() => Communications.Receive("id", "", "Title", ""));
        Assert.That(Communications.Archive, Is.Empty);
    }
}

public class CommunicationsPlayTests
{
    private readonly List<Scene> scenes = new List<Scene>();
    private readonly Dictionary<string, string> savedFonts = new Dictionary<string, string>();
    private Scene previousScene;
    private AudioClip clip;
    private Keyboard keyboard;
    private string bindingKey, savedBinding;
    private bool hadBinding, previousPaused, previousVisible, previousAudioPause;
    private bool hadCrosshair;
    private string savedCrosshair;
    private CursorLockMode previousLock;
    private float previousTimeScale, previousVolume;
    private int previousVsync, previousFrameLimit;
    private InputSettings.EditorInputBehaviorInPlayMode previousInputBehavior;
    private InputSettings.BackgroundBehavior previousBackgroundBehavior;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return new EnterPlayMode();
        previousScene = SceneManager.GetActiveScene();
        previousTimeScale = Time.timeScale;
        previousPaused = PauseMenu.GameIsPaused;
        previousLock = Cursor.lockState;
        previousVisible = Cursor.visible;
        previousAudioPause = AudioListener.pause;
        previousVolume = AudioListener.volume;
        previousVsync = QualitySettings.vSyncCount;
        previousFrameLimit = Application.targetFrameRate;
        hadCrosshair = PlayerPrefs.HasKey(CrosshairSettings.PreferenceKey);
        savedCrosshair = PlayerPrefs.GetString(CrosshairSettings.PreferenceKey);
        PlayerPrefs.DeleteKey(CrosshairSettings.PreferenceKey);
        foreach (UIFontRole role in Enum.GetValues(typeof(UIFontRole)))
        {
            string key = UIFontSettings.PreferenceKey(role);
            if (PlayerPrefs.HasKey(key)) savedFonts[key] = PlayerPrefs.GetString(key);
            PlayerPrefs.DeleteKey(key);
        }
        previousInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        // Batch mode has no focused Game View; keep synthetic keyboard events in the player state.
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var input = new Movement();
        bindingKey = input.asset.FindAction("Menu/OpenComms").id.ToString();
        hadBinding = PlayerPrefs.HasKey(bindingKey);
        savedBinding = PlayerPrefs.GetString(bindingKey);
        PlayerPrefs.DeleteKey(bindingKey);
        input.Dispose();
        Communications.ClearArchive();
        Time.timeScale = 1f;
        PauseMenu.GameIsPaused = false;
        GameSettings.Apply(false);
        CreateScene("IceField");
        yield return null;
        Assert.That(PlayerCommunications.Instance, Is.Not.Null);
        if (Object.FindAnyObjectByType<AudioListener>() == null)
            PlayerCommunications.Instance.gameObject.AddComponent<AudioListener>();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (PlayerCommunications.Instance != null) PlayerCommunications.Instance.CloseArchive();
        Communications.ClearArchive();
        SceneManager.SetActiveScene(previousScene);
        foreach (Scene scene in scenes)
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        scenes.Clear();
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
        if (clip != null) Object.Destroy(clip);
        if (hadBinding) PlayerPrefs.SetString(bindingKey, savedBinding);
        else PlayerPrefs.DeleteKey(bindingKey);
        PlayerPrefs.Save();
        if (hadCrosshair) PlayerPrefs.SetString(CrosshairSettings.PreferenceKey, savedCrosshair);
        else PlayerPrefs.DeleteKey(CrosshairSettings.PreferenceKey);
        foreach (UIFontRole role in Enum.GetValues(typeof(UIFontRole))) PlayerPrefs.DeleteKey(UIFontSettings.PreferenceKey(role));
        foreach (var pair in savedFonts) PlayerPrefs.SetString(pair.Key, pair.Value);
        savedFonts.Clear();
        PlayerPrefs.Save();
        Time.timeScale = previousTimeScale;
        PauseMenu.GameIsPaused = previousPaused;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisible;
        AudioListener.pause = previousAudioPause;
        AudioListener.volume = previousVolume;
        QualitySettings.vSyncCount = previousVsync;
        Application.targetFrameRate = previousFrameLimit;
        InputSystem.settings.editorInputBehaviorInPlayMode = previousInputBehavior;
        InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
        yield return new ExitPlayMode();
    }

    private Scene CreateScene(string name)
    {
        Scene scene = SceneManager.CreateScene(name);
        scenes.Add(scene);
        SceneManager.SetActiveScene(scene);
        PlayerCommunications.InstallForScene(scene);
        return scene;
    }

    private AudioClip CreateClip()
    {
        clip = AudioClip.Create("Replay test signal", 44100, 1, 22050, false);
        float[] samples = new float[44100];
        for (int i = 0; i < samples.Length; i++) samples[i] = 0.1f * Mathf.Sin(i * 0.2f);
        clip.SetData(samples, 0);
        return clip;
    }

    [UnityTest]
    public IEnumerator IncomingLogsReadAndReplayRealAudioWithoutStealingUnderlyingPause()
    {
        PlayerCommunications hud = PlayerCommunications.Instance;
        RectTransform radio = (RectTransform)hud.transform.Find("Comms HUD");
        Assert.That(radio.rect.width / radio.rect.height, Is.InRange(0.95f, 1.1f));
        Assert.That(radio.rect.width, Is.LessThan(300), "The square radio must remain compact.");
        Assert.That(radio.Find("Speaker Grille").childCount, Is.EqualTo(9));
        Assert.That(radio.Find("Radio Antenna"), Is.Not.Null);
        Transform knob = radio.Find("Physical Knob");
        Assert.That(knob, Is.Not.Null);
        Texture2D dial = knob.GetComponent<Image>().sprite.texture;
        Assert.That(dial.GetPixel(32, 32).a, Is.GreaterThan(0.9f), "Physical dial faces must actually render.");
        Assert.That(dial.GetPixel(0, 0).a, Is.Zero);
        Assert.That(Communications.Archive, Is.Empty);
        Assert.That(hud.IsArchiveOpen, Is.False);
        CommunicationRecord record = Communications.Receive("test-audio", "Test sender", "Test title",
            "Full test transmission text.", CreateClip());
        Assert.That(hud.IsPlaying, Is.False, "Incoming clips must not autoplay.");
        Assert.That(Communications.UnreadCount, Is.EqualTo(1));
        Assert.That(radio.Find("Radio Status").GetComponent<Image>().color.g, Is.GreaterThan(0.9f));
        Assert.That(Array.Exists(hud.GetComponentsInChildren<Text>(), text => text.text.Contains("INCOMING: Test title")), Is.True);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        CursorLockMode capturedLock = Cursor.lockState;
        bool capturedVisible = Cursor.visible;
        AudioListener.pause = true;
        hud.OpenArchive();
        Material theme = Resources.Load<Material>("CommsSteel");
        Assert.That(theme, Is.Not.Null);
        Assert.That(theme.shader, Is.SameAs(Resources.Load<Shader>("TitleSteelButton")));
        Assert.That(Array.Exists(hud.GetComponentsInChildren<Image>(), image => image.material == theme), Is.True);
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(Cursor.visible, Is.True);
        Assert.That(record.IsRead, Is.True);
        Assert.That(hud.SelectedLog, Is.SameAs(record));
        Assert.That(hud.ReplaySelected(), Is.True);
        yield return null;
        Assert.That(hud.IsPlaying, Is.True);
        Assert.That(hud.GetComponent<AudioSource>().clip, Is.SameAs(clip));
        Assert.That(hud.GetComponent<AudioSource>().ignoreListenerPause, Is.True);
        Assert.That(AudioListener.volume, Is.EqualTo(GameSettings.Volume));
        hud.CloseArchive();
        Assert.That(hud.IsPlaying, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        Assert.That(Cursor.lockState, Is.EqualTo(capturedLock));
        Assert.That(Cursor.visible, Is.EqualTo(capturedVisible));

        Communications.Receive("test-text", "", "Text-only test", new string('x', 6000));
        Time.timeScale = 0f;
        PauseMenu.GameIsPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        hud.OpenArchive();
        Assert.That(hud.SelectedLog.Id, Is.EqualTo("test-text"));
        Assert.That(hud.ReplaySelected(), Is.False);
        Assert.That(Array.Exists(hud.GetComponentsInChildren<ScrollRect>(),
            scroll => scroll.content.rect.height > scroll.viewport.rect.height), Is.True);
        hud.CloseArchive();
        Assert.That(Time.timeScale, Is.Zero, "Closing must not resume an underlying pause menu.");
        Assert.That(PauseMenu.GameIsPaused, Is.True);
        Assert.That(Cursor.visible, Is.True);
    }

    [UnityTest]
    public IEnumerator ReboundKeyAndEscapeOwnFocusAndArchiveSurvivesTitleAndChase()
    {
        PlayerCommunications firstHud = PlayerCommunications.Instance;
        UIFontSettings.Select(UIFontRole.Console, "UIFontFiles/NeotechRegular-YqpMv");
        UIFontSettings.Select(UIFontRole.Buttons, "Electrolize-Regular");
        CommunicationRecord record = Communications.Receive("scene-test", "", "Scene test", "Test body.", CreateClip());
        var crosshairData = CrosshairSettings.Standard();
        crosshairData.parts[0].shape = CrosshairSystem.CrosshairShape.Diamond;
        CrosshairSettings.Save(crosshairData);
        CrosshairSystem crosshair = firstHud.gameObject.AddComponent<CrosshairSystem>();
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C));
        InputSystem.Update();
        Assert.That(firstHud.IsArchiveOpen, Is.True, "Default C belongs only to communications.");
        Assert.That(crosshair.parts[0].shape, Is.EqualTo(CrosshairSystem.CrosshairShape.Diamond));
        Assert.That(crosshair.enabled, Is.True);
        firstHud.CloseArchive();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        var input = new Movement();
        try
        {
            InputAction action = input.asset.FindAction("Menu/OpenComms");
            action.ApplyBindingOverride(0, "<Keyboard>/l");
            GameSettings.SaveBinding(action);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            InputAction hudAction = (InputAction)typeof(PlayerCommunications).GetField("openAction", flags).GetValue(firstHud);
            Assert.That(hudAction.enabled, Is.True);
            Assert.That(hudAction.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/l"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C));
            InputSystem.Update();
            Assert.That(firstHud.IsArchiveOpen, Is.False);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.L));
            InputSystem.Update();
            Assert.That(firstHud.IsArchiveOpen, Is.True, "Input triggered=" + hudAction.triggered + ", timeScale="
                + Time.timeScale + ", paused=" + PauseMenu.GameIsPaused + ", options block="
                + GameOptionsUI.BlocksPauseInput + ", rebind block=" + RebindButton.BlocksPauseInput
                + ", keyboard enabled=" + keyboard.enabled + ", key pressed=" + keyboard.lKey.isPressed
                + ", controls=" + hudAction.controls.Count + ", updateMode=" + InputSystem.settings.updateMode
                + ", focused=" + Application.isFocused);
            GameObject controller = new GameObject("Comms pause focus test", typeof(RebindMenuUI));
            GameObject panel = new GameObject("Pause panel", typeof(RectTransform));
            panel.transform.SetParent(controller.transform, false);
            RebindMenuUI menu = controller.GetComponent<RebindMenuUI>();
            typeof(RebindMenuUI).GetField("menuPanel", flags).SetValue(menu, panel);
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.Update();
            typeof(PlayerCommunications).GetMethod("Update", flags).Invoke(firstHud, null);
            typeof(RebindMenuUI).GetMethod("Update", flags).Invoke(menu, null);
            Assert.That(firstHud.IsArchiveOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(PauseMenu.GameIsPaused, Is.False);
            Object.Destroy(controller);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            CreateScene("Title");
            yield return null;
            Assert.That(PlayerCommunications.Instance, Is.Null, "Title must not display a gameplay comms unit.");
            Assert.That(Communications.Find(record.Id), Is.SameAs(record));
            CreateScene("Chase");
            yield return null;
            PlayerCommunications chaseHud = PlayerCommunications.Instance;
            Assert.That(chaseHud, Is.Not.Null);
            Assert.That(chaseHud, Is.Not.SameAs(firstHud));
            Assert.That(record.IsRead, Is.True);
            Assert.That(UIFontSettings.SelectedId(UIFontRole.Console), Is.EqualTo("UIFontFiles/NeotechRegular-YqpMv"));
            Text chaseConsole = Array.Find(chaseHud.GetComponentsInChildren<Text>(),
                label => label.GetComponent<UIFontBinding>() != null && label.GetComponent<UIFontBinding>().Role == UIFontRole.Console);
            Assert.That(chaseConsole.font, Is.SameAs(UIFontSettings.Resolve(UIFontRole.Console, chaseConsole.text)));
            Text chaseButton = Array.Find(chaseHud.GetComponentsInChildren<Text>(true),
                label => label.GetComponent<UIFontBinding>() != null && label.GetComponent<UIFontBinding>().Role == UIFontRole.Buttons);
            Assert.That(chaseButton.font, Is.SameAs(Resources.Load<Font>("Electrolize-Regular")));
            CrosshairSystem chaseCrosshair = chaseHud.gameObject.AddComponent<CrosshairSystem>();
            Assert.That(chaseCrosshair.parts[0].shape, Is.EqualTo(CrosshairSystem.CrosshairShape.Diamond));
            if (Object.FindAnyObjectByType<AudioListener>() == null) chaseHud.gameObject.AddComponent<AudioListener>();
            chaseHud.OpenArchive();
            Assert.That(chaseHud.SelectedLog.AudioClip, Is.SameAs(clip));
            Assert.That(chaseHud.ReplaySelected(), Is.True);
            yield return null;
            Assert.That(chaseHud.IsPlaying, Is.True);
            chaseHud.CloseArchive();
        }
        finally
        {
            input.Dispose();
        }
    }
}
