using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RebindMenuUI : MonoBehaviour
{
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private bool allowExitToMenu = true;
    [SerializeField] private InputActionReference toggleMenuAction;
    private GameObject runtimeRoot, optionsPanel, exitConfirmation;
    private Button resumeButton, exitButton, cancelExitButton;
    private bool isMenuOpen, previousPaused;
    private float previousTimeScale;
    private CursorLockMode previousLock;
    private bool previousVisible;
    private GameObject previousSelection;
    private CanvasGroup menuGroup;

    public GameObject MenuPanel => menuPanel;
    public GameObject OptionsPanel => optionsPanel;
    public bool IsMenuOpen => isMenuOpen;

    private void Start()
    {
        if (runtimeRoot != null) return;
        if (menuPanel != null)
        {
            if (!transform.IsChildOf(menuPanel.transform)) menuPanel.SetActive(false);
            else
            {
                foreach (Graphic graphic in menuPanel.GetComponentsInChildren<Graphic>(true)) graphic.enabled = false;
                foreach (Selectable control in menuPanel.GetComponentsInChildren<Selectable>(true)) control.enabled = false;
            }
        }
        foreach (PauseMenu legacy in Object.FindObjectsByType<PauseMenu>(FindObjectsInactive.Include))
            if (legacy.gameObject.scene == gameObject.scene) legacy.UseRuntimeMenu(this);
        runtimeRoot = new GameObject("Runtime Pause UI", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
        SceneManager.MoveGameObjectToScene(runtimeRoot, gameObject.scene);
        Canvas canvas = runtimeRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = runtimeRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        runtimeRoot.GetComponent<Image>().color = new Color(0.005f, 0.01f, 0.02f, 0.8f);
        if (EventSystem.current == null)
        {
            GameObject events = new GameObject("Pause EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        menuPanel = Rect("Pause Panel", runtimeRoot.transform, Vector2.zero, new Vector2(720, 580)).gameObject;
        Image backplate = menuPanel.AddComponent<Image>();
        backplate.material = Resources.Load<Material>("SettingsSteel");
        backplate.color = Color.white;
        menuGroup = menuPanel.AddComponent<CanvasGroup>();
        Label("PAUSED", menuPanel.transform, new Vector2(0, 200), new Vector2(600, 64), 42);
        resumeButton = Button("Resume", menuPanel.transform, new Vector2(0, 85), new Vector2(470, 58), CloseMenu);
        Button("Options & Keybindings", menuPanel.transform, new Vector2(0, 0), new Vector2(470, 58), OpenOptions);
        if (allowExitToMenu)
        {
            exitButton = Button("Exit to Menu", menuPanel.transform, new Vector2(0, -85), new Vector2(470, 58), RequestExit);
            BuildConfirmation();
        }
        Label("ESCAPE  /  BACK", menuPanel.transform, new Vector2(0, -215), new Vector2(600, 36), 18);
        BuildOptions();
        runtimeRoot.SetActive(false);
    }

    private void OnEnable()
    {
        if (toggleMenuAction == null) return;
        toggleMenuAction.action.Enable();
        toggleMenuAction.action.performed += OnToggleMenu;
    }

    private void OnDisable()
    {
        if (toggleMenuAction != null)
        {
            toggleMenuAction.action.performed -= OnToggleMenu;
            toggleMenuAction.action.Disable();
        }
        CloseMenu();
    }

    private void Update()
    {
        if (BlocksInput()) return;
        if (toggleMenuAction == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            ToggleMenu();
    }

    private static bool BlocksInput() => GameOptionsUI.BlocksPauseInput || RebindButton.BlocksPauseInput
        || PlayerCommunications.BlocksPauseInput;

    private void OnToggleMenu(InputAction.CallbackContext context)
    {
        if (!BlocksInput()) ToggleMenu();
    }

    public void ToggleMenu()
    {
        if (GameOptionsUI.IsRebinding || RebindButton.IsRebinding) return;
        if (!isMenuOpen) { OpenMenu(); return; }
        if (optionsPanel.activeSelf)
        {
            if (optionsPanel.GetComponent<GameOptionsUI>().TryCloseCrosshairSettings()) return;
            optionsPanel.SetActive(false);
            menuPanel.SetActive(true);
            Select(resumeButton.gameObject);
            return;
        }
        if (exitConfirmation != null && exitConfirmation.activeSelf) { CancelExit(); return; }
        CloseMenu();
    }

    public void OpenMenu()
    {
        if (isMenuOpen || GameOptionsUI.IsRebinding || RebindButton.IsRebinding) return;
        if (runtimeRoot == null) Start();
        previousTimeScale = Time.timeScale;
        previousPaused = PauseMenu.GameIsPaused;
        previousLock = Cursor.lockState;
        previousVisible = Cursor.visible;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        isMenuOpen = true;
        Time.timeScale = 0;
        PauseMenu.GameIsPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        runtimeRoot.SetActive(true);
        menuPanel.SetActive(true);
        optionsPanel.SetActive(false);
        if (exitConfirmation != null) exitConfirmation.SetActive(false);
        menuGroup.interactable = true;
        Select(resumeButton.gameObject);
    }

    public void CloseMenu()
    {
        if (!isMenuOpen) return;
        isMenuOpen = false;
        if (menuPanel != null) menuPanel.SetActive(false);
        if (runtimeRoot != null) runtimeRoot.SetActive(false);
        if (exitConfirmation != null) exitConfirmation.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (menuGroup != null) menuGroup.interactable = true;
        Time.timeScale = previousTimeScale;
        PauseMenu.GameIsPaused = previousPaused;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisible;
        Select(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
        previousSelection = null;
    }

    private void OpenOptions()
    {
        menuPanel.SetActive(false);
        optionsPanel.SetActive(true);
        optionsPanel.transform.SetAsLastSibling();
        Select(optionsPanel.GetComponentInChildren<Button>().gameObject);
    }

    private void BuildOptions()
    {
        optionsPanel = Rect("Shared Options", runtimeRoot.transform, Vector2.zero, Vector2.zero).gameObject;
        Stretch((RectTransform)optionsPanel.transform);
        optionsPanel.AddComponent<Image>().color = new Color(0.01f, 0.03f, 0.07f, 0.98f);
        optionsPanel.AddComponent<GameOptionsUI>().Build(optionsPanel.transform);
        Label("OPTIONS", optionsPanel.transform, new Vector2(0, 430), new Vector2(600, 64), 42);
        Button("Back to Pause", optionsPanel.transform, new Vector2(0, -440), new Vector2(440, 54), ToggleMenu);
        optionsPanel.SetActive(false);
    }

    private void BuildConfirmation()
    {
        exitConfirmation = Rect("Exit Confirmation", menuPanel.transform, Vector2.zero, Vector2.zero).gameObject;
        Stretch((RectTransform)exitConfirmation.transform);
        Image backplate = exitConfirmation.AddComponent<Image>();
        backplate.material = Resources.Load<Material>("SettingsSteel");
        backplate.color = Color.white;
        exitConfirmation.AddComponent<CanvasGroup>().ignoreParentGroups = true;
        Label("EXIT TO TITLE?", exitConfirmation.transform, new Vector2(0, 95), new Vector2(640, 64), 32);
        Label("Your current run will end.", exitConfirmation.transform, new Vector2(0, 30), new Vector2(640, 44), 20);
        Button confirm = Button("Yes, exit", exitConfirmation.transform, new Vector2(-145, -70), new Vector2(240, 58), ConfirmExit);
        cancelExitButton = Button("Cancel", exitConfirmation.transform, new Vector2(145, -70), new Vector2(240, 58), CancelExit);
        confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = cancelExitButton };
        cancelExitButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = confirm };
        exitConfirmation.SetActive(false);
    }

    public void RequestExit()
    {
        if (!allowExitToMenu || GameOptionsUI.IsRebinding || RebindButton.IsRebinding) return;
        OpenMenu();
        optionsPanel.SetActive(false);
        menuPanel.SetActive(true);
        menuGroup.interactable = false;
        exitConfirmation.SetActive(true);
        exitConfirmation.transform.SetAsLastSibling();
        Select(cancelExitButton.gameObject);
    }

    private void CancelExit()
    {
        exitConfirmation.SetActive(false);
        menuGroup.interactable = true;
        Select(exitButton.gameObject);
    }

    private void ConfirmExit()
    {
        if (!Application.CanStreamedLevelBeLoaded("Title"))
        {
            Debug.LogError("Cannot return to menu: the Title scene is not in the build settings.", this);
            return;
        }
        CloseMenu();
        Time.timeScale = 1;
        PauseMenu.GameIsPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("Title");
    }

    private void OnDestroy()
    {
        CloseMenu();
        if (runtimeRoot == null) return;
        if (Application.isPlaying) Destroy(runtimeRoot);
        else DestroyImmediate(runtimeRoot);
    }

    private static void Select(GameObject target)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target);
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Button Button(string text, Transform parent, Vector2 position, Vector2 size, UnityAction action)
    {
        RectTransform rect = Rect(text, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.material = Resources.Load<Material>("CommsSteel");
        image.color = Color.white;
        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(action);
        Label(text.ToUpperInvariant(), rect, Vector2.zero, size - new Vector2(20, 4), 20);
        return button;
    }

    private static void Label(string text, Transform parent, Vector2 position, Vector2 size, int fontSize)
    {
        RectTransform rect = Rect("Label", parent, position, size);
        Text label = rect.gameObject.AddComponent<Text>();
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = Mathf.Min(14, fontSize);
        label.resizeTextMaxSize = fontSize;
        UIFontSettings.Bind(label, text == "PAUSED" || text == "OPTIONS" ? UIFontRole.Title : UIFontRole.Buttons);
    }
}
