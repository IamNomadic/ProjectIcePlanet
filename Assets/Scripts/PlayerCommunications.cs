using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerCommunications : MonoBehaviour
{
    public static PlayerCommunications Instance { get; private set; }
    private static float suppressPauseUntil;
    public static bool BlocksPauseInput => (Instance != null && Instance.IsArchiveOpen)
        || Time.unscaledTime < suppressPauseUntil;
    public bool IsArchiveOpen => archivePanel != null && archivePanel.activeSelf;
    public CommunicationRecord SelectedLog { get; private set; }
    public bool IsPlaying => audioSource != null && audioSource.isPlaying;

    private Movement input;
    private InputAction openAction;
    private AudioSource audioSource;
    private Canvas canvas;
    private Font font;
    private Texture2D radioCircleTexture;
    private Sprite radioCircleSprite;
    private Material radioHousing;
    private Image radioStatus;
    private RectTransform volumeDial;
    private Material steel;
    private GameObject archivePanel;
    private RectTransform listContent;
    private ScrollRect listScroll;
    private RectTransform textContent;
    private ScrollRect textScroll;
    private Text hudHeading, hudPreview, logHeading, logText;
    private Button replayButton, closeButton;
    private CommunicationRecord notification;
    private float notificationUntil;
    private float previousTimeScale;
    private bool previousPaused, previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private GameObject previousSelection;

    public static bool ShouldShowInScene(string name) => name == "IceField" || name == "Chase";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        Instance = null;
        suppressPauseUntil = 0f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene == SceneManager.GetActiveScene()) InstallForScene(scene);
    }

    private static void OnActiveSceneChanged(Scene previous, Scene next) => InstallForScene(next);

    public static void InstallForScene(Scene scene)
    {
        if (Instance != null && Instance.gameObject.scene == scene && ShouldShowInScene(scene.name)) return;
        if (Instance != null)
        {
            Instance.CloseArchive();
            Instance.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(Instance.gameObject);
            else DestroyImmediate(Instance.gameObject);
            Instance = null;
        }
        if (!scene.IsValid() || !scene.isLoaded || !ShouldShowInScene(scene.name)) return;
        GameObject obj = new GameObject("Player Communications");
        obj.SetActive(false);
        SceneManager.MoveGameObjectToScene(obj, scene);
        obj.AddComponent<PlayerCommunications>();
        obj.SetActive(true);
    }

    private void Awake()
    {
        if (!ShouldShowInScene(gameObject.scene.name) || (Instance != null && Instance != this))
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        input = new Movement();
        openAction = input.asset.FindAction("Menu/OpenComms", true);
        font = Resources.Load<Font>("ShareTechMono-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        steel = Resources.Load<Material>("CommsSteel");
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = true;
        if (EventSystem.current == null)
        {
            GameObject events = new GameObject("Comms EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        BuildHud();
        BuildArchive();
        RefreshArchive();
        UpdateHud();
    }

    private void OnEnable()
    {
        if (openAction == null) return;
        GameSettings.BindingsChanged += ApplyBinding;
        Communications.Received += OnReceived;
        Communications.Changed += RefreshArchive;
        UIFontSettings.Changed += RefreshArchive;
        ApplyBinding();
        openAction.performed += OnOpenAction;
        openAction.Enable();
    }

    private void OnDisable()
    {
        GameSettings.BindingsChanged -= ApplyBinding;
        Communications.Received -= OnReceived;
        Communications.Changed -= RefreshArchive;
        UIFontSettings.Changed -= RefreshArchive;
        if (openAction != null)
        {
            openAction.performed -= OnOpenAction;
            openAction.Disable();
        }
        CloseArchive();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (radioHousing != null) Destroy(radioHousing);
        if (radioCircleSprite != null) Destroy(radioCircleSprite);
        if (radioCircleTexture != null) Destroy(radioCircleTexture);
        if (input == null) return;
        if (Application.isPlaying) input.Dispose();
        else DestroyImmediate(input.asset);
    }

    private void ApplyBinding()
    {
        GameSettings.LoadBinding(openAction);
        if (hudHeading != null) UpdateHud();
    }

    private void OnOpenAction(InputAction.CallbackContext context)
    {
        if (GameOptionsUI.BlocksPauseInput || RebindButton.BlocksPauseInput) return;
        if (IsArchiveOpen) CloseArchive();
        else if (Time.timeScale > 0f && !PauseMenu.GameIsPaused) OpenArchive();
    }

    private void Update()
    {
        if (IsArchiveOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            CloseArchive();
        UpdateHud();
        if (replayButton != null)
            replayButton.GetComponentInChildren<Text>().text = IsPlaying ? "STOP AUDIO" : "REPLAY AUDIO";
    }

    private void OnReceived(CommunicationRecord record)
    {
        notification = record;
        notificationUntil = Time.unscaledTime + 8f;
        if (IsArchiveOpen && SelectedLog == null) SelectLog(record.Id);
        UpdateHud();
    }

    private void UpdateHud()
    {
        if (hudHeading == null) return;
        string key = openAction.GetBindingDisplayString(0);
        hudHeading.text = "COMMS [" + key + "]  |  " + Communications.UnreadCount + " UNREAD";
        if (notification != null && !notification.IsRead && Time.unscaledTime < notificationUntil)
        {
            string preview = notification.Text.Length > 110 ? notification.Text.Substring(0, 110) + "..." : notification.Text;
            hudPreview.text = "INCOMING: " + notification.Title + "\n" + preview;
        }
        else hudPreview.text = Communications.Archive.Count == 0 ? "No communications received."
            : "Open archive  |  " + Communications.Archive.Count + " logs";
        if (radioStatus != null)
            radioStatus.color = Communications.UnreadCount > 0 ? new Color(0.15f, 1, 0.5f)
                : IsPlaying ? new Color(0.15f, 0.7f, 1) : new Color(0.06f, 0.2f, 0.13f);
        if (volumeDial != null) volumeDial.localEulerAngles = new Vector3(0, 0, 135 - GameSettings.Volume * 270);
    }

    public void OpenArchive()
    {
        if (archivePanel == null || IsArchiveOpen || GameOptionsUI.IsRebinding || RebindButton.IsRebinding) return;
        previousTimeScale = Time.timeScale;
        previousPaused = PauseMenu.GameIsPaused;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        Time.timeScale = 0f;
        PauseMenu.GameIsPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        canvas.sortingOrder = 150;
        archivePanel.SetActive(true);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayOpenSound();
        CommunicationRecord preferred = SelectedLog;
        for (int i = Communications.Archive.Count - 1; i >= 0; i--)
            if (!Communications.Archive[i].IsRead) { preferred = Communications.Archive[i]; break; }
        if (preferred == null && Communications.Archive.Count > 0)
            preferred = Communications.Archive[Communications.Archive.Count - 1];
        if (preferred != null) SelectLog(preferred.Id);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
    }

    public void CloseArchive()
    {
        if (!IsArchiveOpen) return;
        StopPlayback();
        archivePanel.SetActive(false);
        canvas.sortingOrder = 20;
        Time.timeScale = previousTimeScale;
        PauseMenu.GameIsPaused = previousPaused;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        suppressPauseUntil = Time.unscaledTime + 0.2f;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(previousSelection);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayCloseSound();
    }

    public void SelectLog(string id)
    {
        CommunicationRecord record = Communications.Find(id);
        if (record == null) return;
        if (SelectedLog != record) StopPlayback();
        SelectedLog = record;
        Communications.MarkRead(id);
        ShowSelected();
    }

    public bool ReplaySelected()
    {
        if (!IsArchiveOpen || SelectedLog == null || SelectedLog.AudioClip == null) return false;
        audioSource.Stop();
        audioSource.clip = SelectedLog.AudioClip;
        audioSource.Play();
        return true;
    }

    public void StopPlayback()
    {
        if (audioSource == null) return;
        audioSource.Stop();
        audioSource.clip = null;
    }

    private void RefreshArchive()
    {
        if (listContent == null) return;
        if (notification != null && Communications.Find(notification.Id) != notification) notification = null;
        if (SelectedLog != null && Communications.Find(SelectedLog.Id) != SelectedLog)
        {
            StopPlayback();
            SelectedLog = null;
        }
        foreach (Transform child in listContent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        int row = 0;
        for (int i = Communications.Archive.Count - 1; i >= 0; i--)
        {
            CommunicationRecord record = Communications.Archive[i];
            Button button = Button((record.IsRead ? "" : "[NEW] ") + record.Title + "\n" + record.Sender,
                listContent, new Vector2(0, -row++ * 80 - 36), new Vector2(336, 72), () => SelectLog(record.Id));
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        }
        listContent.sizeDelta = new Vector2(0, Mathf.Max(500, row * 80));
        ShowSelected();
        UpdateHud();
    }

    private void ShowSelected()
    {
        if (logHeading == null) return;
        logHeading.text = SelectedLog == null ? "COMMUNICATIONS ARCHIVE" : SelectedLog.Title
            + (string.IsNullOrEmpty(SelectedLog.Sender) ? "" : "\n" + SelectedLog.Sender);
        logText.text = SelectedLog == null ? "No communications received.\n\nReceived messages and audio logs will appear here."
            : SelectedLog.Text;
        logHeading.GetComponent<UIFontBinding>().Refresh();
        logText.GetComponent<UIFontBinding>().Refresh();
        float height = Mathf.Max(460, logText.preferredHeight + 32);
        logText.rectTransform.sizeDelta = new Vector2(740, height);
        textContent.sizeDelta = new Vector2(0, height);
        textScroll.verticalNormalizedPosition = 1f;
        replayButton.interactable = SelectedLog != null && SelectedLog.AudioClip != null;
    }

    private void BuildHud()
    {
        RectTransform unit = Rect("Comms HUD", transform, Vector2.zero, new Vector2(254, 244));
        unit.anchorMin = unit.anchorMax = unit.pivot = new Vector2(0, 1);
        unit.anchoredPosition = new Vector2(28, -58);
        radioHousing = new Material(Resources.Load<Material>("SettingsSteel"));
        radioHousing.SetVector("_SheetTiling", new Vector4(1, 1, 0, 0));
        Image housing = unit.gameObject.AddComponent<Image>();
        housing.material = radioHousing;
        housing.color = Color.white;
        Button button = unit.gameObject.AddComponent<Button>();
        button.onClick.AddListener(OpenArchive);
        RectTransform display = Decoration("Radio Display", unit, new Vector2(0, 47), new Vector2(218, 106),
            new Color(0.005f, 0.015f, 0.012f));
        hudHeading = Label("", display, new Vector2(0, 34), new Vector2(202, 24), 13);
        hudPreview = Label("", display, new Vector2(0, -12), new Vector2(202, 66), 12);
        hudPreview.alignment = TextAnchor.UpperLeft;
        RectTransform speaker = Decoration("Speaker Grille", unit, new Vector2(0, -42), new Vector2(146, 54),
            new Color(0.035f, 0.042f, 0.045f));
        for (int i = 0; i < 9; i++)
            Decoration("Speaker Slot", speaker, new Vector2(0, -24 + i * 6), new Vector2(132, 2),
                new Color(0.004f, 0.006f, 0.008f));
        radioCircleTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[64 * 64];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                pixels[y * 64 + x] = new Color(1, 1, 1, Mathf.Clamp01((32 - distance) * 0.5f));
            }
        radioCircleTexture.SetPixels(pixels);
        radioCircleTexture.Apply();
        radioCircleSprite = Sprite.Create(radioCircleTexture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
        foreach (float x in new[] { -80f, 80f })
        {
            RectTransform knob = Decoration("Physical Knob", unit, new Vector2(x, -96), new Vector2(32, 32),
                new Color(0.2f, 0.22f, 0.23f));
            knob.GetComponent<Image>().sprite = radioCircleSprite;
            RectTransform inset = Decoration("Knob Face", knob, Vector2.zero, new Vector2(25, 25),
                new Color(0.025f, 0.035f, 0.04f));
            inset.GetComponent<Image>().sprite = radioCircleSprite;
            RectTransform needle = Decoration("Knob Indicator", inset, new Vector2(0, 6), new Vector2(2, 9),
                new Color(0.6f, 0.68f, 0.7f));
            if (x > 0) volumeDial = inset;
        }
        radioStatus = Decoration("Radio Status", unit, new Vector2(0, -96), new Vector2(9, 9), Color.green).GetComponent<Image>();
        radioStatus.sprite = radioCircleSprite;
        Decoration("Antenna Foot", unit, new Vector2(84, 120), new Vector2(10, 8), new Color(0.12f, 0.15f, 0.16f));
        RectTransform antenna = Decoration("Radio Antenna", unit, new Vector2(87, 141), new Vector2(4, 42),
            new Color(0.24f, 0.28f, 0.3f));
        antenna.localEulerAngles = new Vector3(0, 0, -8);
    }

    private static RectTransform Decoration(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Rect(name, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private void BuildArchive()
    {
        RectTransform overlay = Rect("Comms Archive", transform, Vector2.zero, Vector2.zero);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color(0.008f, 0.025f, 0.04f, 0.97f);
        archivePanel = overlay.gameObject;
        RectTransform panel = Rect("Archive Panel", overlay, Vector2.zero, new Vector2(1260, 800));
        Label("COMMS  /  ARCHIVE", panel, new Vector2(-350, 345), new Vector2(500, 52), 30);
        closeButton = Button("CLOSE [ESC]", panel, new Vector2(510, 345), new Vector2(210, 52), CloseArchive);
        listScroll = Scroll("Log List", panel, new Vector2(-420, -10), new Vector2(360, 560), out listContent);
        textScroll = Scroll("Log Text", panel, new Vector2(180, -10), new Vector2(780, 460), out textContent);
        logHeading = Label("", panel, new Vector2(180, 275), new Vector2(780, 100), 24);
        logText = Label("", textContent, new Vector2(20, -16), new Vector2(740, 460), 22);
        logText.rectTransform.anchorMin = logText.rectTransform.anchorMax = new Vector2(0, 1);
        logText.rectTransform.pivot = new Vector2(0, 1);
        logText.alignment = TextAnchor.UpperLeft;
        replayButton = Button("REPLAY AUDIO", panel, new Vector2(180, -295), new Vector2(330, 54),
            () => { if (IsPlaying) StopPlayback(); else ReplaySelected(); });
        Label("Audio plays only on request. Closing the archive stops playback.", panel,
            new Vector2(0, -365), new Vector2(1180, 30), 18);
        archivePanel.SetActive(false);
    }

    private ScrollRect Scroll(string name, Transform parent, Vector2 position, Vector2 size, out RectTransform content)
    {
        RectTransform viewport = Rect(name, parent, position, size);
        viewport.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.1f, 0.14f, 0.9f);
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
        return scroll;
    }

    private Button Button(string text, Transform parent, Vector2 position, Vector2 size, UnityAction action)
    {
        RectTransform rect = Rect(text, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.material = steel;
        image.color = steel != null ? Color.white : new Color(0.15f, 0.25f, 0.3f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(action);
        Text label = Label(text, rect, Vector2.zero, size - new Vector2(16, 4), 20);
        UIFontSettings.Bind(label, UIFontRole.Buttons);
        return button;
    }

    private Text Label(string text, Transform parent, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Rect("Label", parent, position, size);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.supportRichText = false;
        label.fontSize = fontSize;
        UIFontSettings.Bind(label, UIFontRole.Console);
        label.color = new Color(0.8f, 0.94f, 0.97f);
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)obj.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
