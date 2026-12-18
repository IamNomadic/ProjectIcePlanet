using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RebindMenuUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The parent GameObject of your settings menu/panel.")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private bool allowExitToMenu;

    [Header("Input")]
    [Tooltip("Optional: Input action to toggle the menu (e.g., Escape).")]
    [SerializeField] private InputActionReference toggleMenuAction;

    private bool isMenuOpen = false;
    private GameObject exitConfirmation;
    private Button exitButton;
    private Button cancelExitButton;

    private void Start()
    {
        // Ensure the menu starts closed
        if (menuPanel != null)
        {
            if (allowExitToMenu)
                CreateExitControls();
            menuPanel.SetActive(false);
        }
        else if (allowExitToMenu)
            Debug.LogError("Exit to menu requires a pause menu panel.", this);
    }

    private void OnEnable()
    {
        if (toggleMenuAction != null)
        {
            toggleMenuAction.action.Enable();
            toggleMenuAction.action.performed += OnToggleMenu;
        }
    }

    private void OnDisable()
    {
        if (toggleMenuAction != null)
        {
            toggleMenuAction.action.performed -= OnToggleMenu;
            toggleMenuAction.action.Disable();
        }
    }

    private void Update()
    {
        // Fallback: If no input action is assigned, use the Escape key directly
        if (toggleMenuAction == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ToggleMenu();
        }
    }

    private void OnToggleMenu(InputAction.CallbackContext context)
    {
        ToggleMenu();
    }

    public void ToggleMenu()
    {
        if (isMenuOpen && exitConfirmation != null && exitConfirmation.activeSelf)
        {
            CancelExit();
            return;
        }

        isMenuOpen = !isMenuOpen;

        if (menuPanel != null)
        {
            menuPanel.SetActive(isMenuOpen);
        }

        if (isMenuOpen)
        {
            // Pause the physics/gameplay and free the cursor to click buttons
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            // Resume the game and lock the cursor back to the game window
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // Helper methods if you want to hook up a dedicated "Close" or "Resume" UI button
    public void OpenMenu()
    {
        if (!isMenuOpen) ToggleMenu();
    }

    public void CloseMenu()
    {
        if (!isMenuOpen) return;
        if (exitConfirmation != null) exitConfirmation.SetActive(false);
        ToggleMenu();
    }

    private void CreateExitControls()
    {
        RectTransform panel = menuPanel.transform as RectTransform;
        if (panel == null)
        {
            Debug.LogError("Exit to menu requires a UI RectTransform panel.", this);
            return;
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        exitButton = CreateButton("Exit to Menu", panel, new Vector2(0f, 35f),
            new Vector2(180f, 40f), ShowExitConfirmation);
        RectTransform exitRect = (RectTransform)exitButton.transform;
        exitRect.anchorMin = exitRect.anchorMax = new Vector2(0.5f, 0f);
        exitButton.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        exitConfirmation = new GameObject("Exit Confirmation", typeof(RectTransform), typeof(Image),
            typeof(LayoutElement));
        exitConfirmation.transform.SetParent(panel, false);
        exitConfirmation.GetComponent<LayoutElement>().ignoreLayout = true;
        RectTransform overlay = (RectTransform)exitConfirmation.transform;
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        exitConfirmation.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.07f, 0.97f);
        CreateLabel("Are you sure you want to exit to the main menu?", overlay,
            new Vector2(0f, 35f), new Vector2(420f, 90f), font);
        Button confirmButton = CreateButton("Yes, exit", overlay, new Vector2(-85f, -45f), new Vector2(150f, 40f),
            ConfirmExit);
        cancelExitButton = CreateButton("Cancel", overlay, new Vector2(85f, -45f),
            new Vector2(150f, 40f), CancelExit);
        Navigation confirmNavigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = cancelExitButton };
        Navigation cancelNavigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = confirmButton };
        confirmButton.navigation = confirmNavigation;
        cancelExitButton.navigation = cancelNavigation;
        exitConfirmation.SetActive(false);
    }

    private Button CreateButton(string label, Transform parent, Vector2 position, Vector2 size, UnityAction action)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)buttonObject.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.2f, 0.24f, 0.28f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        CreateLabel(label, rect, Vector2.zero, size, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        return button;
    }

    private static void CreateLabel(string text, Transform parent, Vector2 position, Vector2 size, Font font)
    {
        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)labelObject.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Text label = labelObject.GetComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = 20;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    private void ShowExitConfirmation()
    {
        exitConfirmation.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(cancelExitButton.gameObject);
    }

    private void CancelExit()
    {
        exitConfirmation.SetActive(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(exitButton.gameObject);
    }

    private void ConfirmExit()
    {
        if (!Application.CanStreamedLevelBeLoaded("Title"))
        {
            Debug.LogError("Cannot return to menu: the Title scene is not in the build settings.", this);
            return;
        }

        Time.timeScale = 1f;
        PauseMenu.GameIsPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("Title");
    }
}