using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class GameOptionsUI : MonoBehaviour
{
    private InputActionAsset actions;
    private Movement ownedInput;
    private Font font;
    private Func<string, Vector2, Transform, UnityAction, int, GameObject> createButton;
    private readonly List<Action> refreshers = new List<Action>();
    private InputActionRebindingExtensions.RebindingOperation operation;
    private InputAction rebindingAction;
    private bool wasEnabled;
    private Text status;
    private GameObject crosshairPanel;
    private CanvasGroup optionsGroup;
    private GameObject previousSelection;
    private bool ownsCrosshairFocus, previousInteractable;
    private static float suppressPauseUntil;
    public static bool IsRebinding { get; private set; }
    public static bool BlocksPauseInput => IsRebinding || Time.unscaledTime < suppressPauseUntil;

    public void Build(Transform parent,
        Func<string, Vector2, Transform, UnityAction, int, GameObject> buttonFactory = null)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        createButton = buttonFactory ?? CreatePlainButton;
        GameObject background = new GameObject("Settings Metal Sheets", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(parent, false);
        background.transform.SetAsFirstSibling();
        background.GetComponent<RectTransform>().sizeDelta = new Vector2(1760, 1000);
        background.GetComponent<Image>().material = Resources.Load<Material>("SettingsSteel");
        background.GetComponent<Image>().color = Color.white;
        background.GetComponent<Image>().raycastTarget = false;
        // Use a disposable copy in the menu, never mutate the imported asset.
        ownedInput = new Movement();
        actions = ownedInput.asset;
        GameSettings.LoadBindings(actions);
        Label("DISPLAY & GAMEPLAY", parent, new Vector2(-280, 255), 26);
        Label("KEYBINDINGS", parent, new Vector2(280, 255), 26);
        foreach (UIFontRole role in Enum.GetValues(typeof(UIFontRole)))
        {
            UIFontRole target = role;
            Button selector = Button(parent, new Vector2(((int)role - 1) * 550, 335), new Vector2(460, 52), () =>
            {
                UIFontSettings.Cycle(target);
                Refresh();
            });
            Text text = selector.GetComponentInChildren<Text>();
            text.fontSize = 18;
            refreshers.Add(() => text.text = target + " font: " + UIFontSettings.SelectedName(target));
        }
        int row = 0;
        Setting(parent, row++, () => "Fullscreen: " + OnOff(GameSettings.Fullscreen),
            () => GameSettings.SetBool("Fullscreen", !GameSettings.Fullscreen));
        Setting(parent, row++, () => "Resolution: " + GameSettings.Resolutions[GameSettings.ResolutionIndex].x
            + " × " + GameSettings.Resolutions[GameSettings.ResolutionIndex].y,
            () => GameSettings.SetInt("Resolution", (GameSettings.ResolutionIndex + 1) % 3));
        Setting(parent, row++, () => "VSync: " + OnOff(GameSettings.VSync),
            () => GameSettings.SetBool("VSync", !GameSettings.VSync));
        Setting(parent, row++, () => "FPS cap: " + GameSettings.FrameLimit + " (VSync off)",
            () => GameSettings.SetInt("FrameLimit", GameSettings.FrameLimit >= 240 ? 60 :
                GameSettings.FrameLimit >= 120 ? 240 : 120));
        SliderSetting(parent, row++, "Master volume", 0, 1, () => GameSettings.Volume,
            value => GameSettings.SetFloat("Volume", value), value => Mathf.RoundToInt(value * 100) + "%");
        SliderSetting(parent, row++, "Mouse sensitivity", 0.01f, 0.2f, () => GameSettings.Sensitivity,
            value => GameSettings.SetFloat("Sensitivity", value), value => value.ToString("F3"));
        SliderSetting(parent, row++, "Field of view", 60, 110, () => GameSettings.FieldOfView,
            value => GameSettings.SetFloat("FOV", value), value => Mathf.RoundToInt(value) + "°");
        Setting(parent, row++, () => "Invert look Y: " + OnOff(GameSettings.InvertY),
            () => GameSettings.SetBool("InvertY", !GameSettings.InvertY));
        Setting(parent, row, () => "Crouch: " + (GameSettings.HoldToCrouch ? "Hold" : "Toggle"),
            () => GameSettings.SetBool("HoldToCrouch", !GameSettings.HoldToCrouch));
        int bindingRow = 0;
        foreach (InputAction action in actions)
            for (int i = 0; i < action.bindings.Count; i++)
            {
                if (!GameSettings.IsBindable(action.bindings[i])) continue;
                InputAction target = action;
                int index = i;
                string name = action.name == "Move" ? "Move " + action.bindings[i].name : ActionLabel(action.name);
                Button button = Button(parent, new Vector2(280, 205 - bindingRow++ * 40), new Vector2(470, 36),
                    () => BeginRebind(target, index));
                Text text = button.GetComponentInChildren<Text>();
                refreshers.Add(() => text.text = name + ": " + target.GetBindingDisplayString(index));
            }
        status = Label("Select a key. Escape cancels. Duplicate keys are rejected.", parent, new Vector2(0, -285), 18);
        Button(parent, new Vector2(280, -340), new Vector2(470, 48), () =>
        {
            CancelRebind();
            GameSettings.Reset(actions);
            status.text = "Defaults restored.";
            Refresh();
        }).GetComponentInChildren<Text>().text = "RESET SETTINGS & KEYS";
        BuildCrosshairPanel(parent);
        Button(parent, new Vector2(-280, -340), new Vector2(470, 48), OpenCrosshairSettings)
            .GetComponentInChildren<Text>().text = "CROSSHAIR SETTINGS";
        Refresh();
    }

    private static string OnOff(bool value) => value ? "On" : "Off";

    private static string ActionLabel(string name)
    {
        switch (name)
        {
            case "Crouch": return "Crouch / Slide";
            case "ToggleGrapple": return "Equip grapple";
            case "UnEquip": return "Empty hands";
            case "OpenComms": return "Communications";
            default: return name;
        }
    }

    private void Setting(Transform parent, int row, Func<string> text, UnityAction clicked)
    {
        Button button = Button(parent, new Vector2(-280, 205 - row * 49), new Vector2(470, 43), () =>
        {
            clicked();
            Refresh();
        });
        refreshers.Add(() => button.GetComponentInChildren<Text>().text = text());
    }

    private void SliderSetting(Transform parent, int row, string name, float min, float max,
        Func<float> get, UnityAction<float> set, Func<float, string> format)
    {
        Vector2 position = new Vector2(-280, 205 - row * 49);
        Text label = Label("", parent, position + new Vector2(-50, 9), 19);
        label.rectTransform.sizeDelta = new Vector2(370, 25);
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Slider));
        obj.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)obj.transform;
        rect.sizeDelta = new Vector2(410, 14);
        rect.anchoredPosition = position + new Vector2(0, -12);
        Image("Track", rect, new Color(0.16f, 0.25f, 0.32f));
        Image handle = Image("Handle", rect, new Color(0.5f, 0.95f, 0.85f));
        handle.rectTransform.sizeDelta = new Vector2(18, 24);
        Slider slider = obj.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.SetValueWithoutNotify(get());
        slider.onValueChanged.AddListener(value => { set(value); label.text = name + ": " + format(get()); });
        refreshers.Add(() => { slider.SetValueWithoutNotify(get()); label.text = name + ": " + format(get()); });
    }

    private void BeginRebind(InputAction action, int index)
    {
        CancelRebind();
        rebindingAction = action;
        wasEnabled = action.enabled;
        action.Disable();
        string previous = action.bindings[index].overridePath;
        IsRebinding = true;
        status.text = "Press a key or mouse button for " + action.name + ". Escape cancels.";
        operation = action.PerformInteractiveRebinding(index)
            .WithExpectedControlType("Button")
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsHavingToMatchPath("<Mouse>")
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnCancel(_ => FinishRebind("Binding unchanged."))
            .OnComplete(_ =>
            {
                string path = action.bindings[index].effectivePath;
                if (GameSettings.HasConflict(actions, action, index, path))
                {
                    if (previous == null) action.RemoveBindingOverride(index);
                    else action.ApplyBindingOverride(index, previous);
                    FinishRebind("That key is already in use. Choose another.");
                }
                else
                {
                    GameSettings.SaveBinding(action);
                    FinishRebind("Binding saved.");
                }
            }).Start();
    }

    private void FinishRebind(string message)
    {
        operation?.Dispose();
        operation = null;
        if (wasEnabled && rebindingAction != null) rebindingAction.Enable();
        rebindingAction = null;
        IsRebinding = false;
        suppressPauseUntil = Time.unscaledTime + 0.2f;
        if (status != null) status.text = message;
        Refresh();
    }

    private void CancelRebind()
    {
        if (operation != null) operation.Cancel();
    }

    private void BuildCrosshairPanel(Transform parent)
    {
        optionsGroup = parent.GetComponent<CanvasGroup>();
        if (optionsGroup == null) optionsGroup = parent.gameObject.AddComponent<CanvasGroup>();
        crosshairPanel = new GameObject("Crosshair Settings", typeof(RectTransform), typeof(Image));
        crosshairPanel.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)crosshairPanel.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        crosshairPanel.GetComponent<Image>().color = new Color(0.01f, 0.03f, 0.07f, 0.99f);
        crosshairPanel.GetComponent<Image>().material = Resources.Load<Material>("SettingsSteel");
        crosshairPanel.GetComponent<Image>().color = Color.white;
        crosshairPanel.AddComponent<CanvasGroup>().ignoreParentGroups = true;
        crosshairPanel.SetActive(false);
        crosshairPanel.AddComponent<CrosshairSettingsUI>().Build(() => TryCloseCrosshairSettings());
    }

    public void OpenCrosshairSettings()
    {
        if (crosshairPanel == null || crosshairPanel.activeSelf || IsRebinding || RebindButton.IsRebinding) return;
        previousInteractable = optionsGroup.interactable;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        optionsGroup.interactable = false;
        ownsCrosshairFocus = true;
        crosshairPanel.transform.SetAsLastSibling();
        crosshairPanel.SetActive(true);
        crosshairPanel.GetComponent<CrosshairSettingsUI>().RefreshFromSavedSettings();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(crosshairPanel.GetComponentInChildren<Button>().gameObject);
    }

    public bool TryCloseCrosshairSettings()
    {
        if (crosshairPanel == null || !crosshairPanel.activeSelf) return false;
        crosshairPanel.SetActive(false);
        crosshairPanel.GetComponent<CrosshairSettingsUI>().ReleaseResources();
        RestoreOptionsFocus();
        suppressPauseUntil = Time.unscaledTime + 0.2f;
        return true;
    }

    private void RestoreOptionsFocus()
    {
        if (!ownsCrosshairFocus) return;
        ownsCrosshairFocus = false;
        if (optionsGroup != null) optionsGroup.interactable = previousInteractable;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                ? previousSelection : null);
        previousSelection = null;
    }

    private void Update()
    {
        if (crosshairPanel != null && crosshairPanel.activeSelf && UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            TryCloseCrosshairSettings();
    }

    private void OnEnable()
    {
        if (actions != null) GameSettings.LoadBindings(actions);
        Refresh();
    }

    private void OnDisable()
    {
        CancelRebind();
        if (crosshairPanel != null)
        {
            crosshairPanel.SetActive(false);
            crosshairPanel.GetComponent<CrosshairSettingsUI>().ReleaseResources();
        }
        RestoreOptionsFocus();
    }
    private void OnDestroy()
    {
        CancelRebind();
        if (crosshairPanel != null) crosshairPanel.GetComponent<CrosshairSettingsUI>().ReleaseResources();
        RestoreOptionsFocus();
        if (ownedInput == null) return;
        if (Application.isPlaying) ownedInput.Dispose();
        else DestroyImmediate(ownedInput.asset);
    }

    private void Refresh()
    {
        foreach (Action refresh in refreshers) refresh();
    }

    private Button Button(Transform parent, Vector2 position, Vector2 size, UnityAction clicked)
    {
        GameObject obj = createButton("", position, parent, clicked, 2);
        obj.GetComponent<RectTransform>().sizeDelta = size;
        Text text = obj.GetComponentInChildren<Text>();
        text.rectTransform.sizeDelta = size - new Vector2(16, 4);
        text.fontSize = 20;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 13;
        text.resizeTextMaxSize = 20;
        UIFontSettings.Bind(text, UIFontRole.Buttons);
        return obj.GetComponent<Button>();
    }

    private GameObject CreatePlainButton(string text, Vector2 position, Transform parent, UnityAction clicked, int finish)
    {
        GameObject obj = new GameObject("Option", typeof(RectTransform), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);
        ((RectTransform)obj.transform).anchoredPosition = position;
        Image image = obj.GetComponent<Image>();
        image.material = Resources.Load<Material>("CommsSteel");
        image.color = image.material != null ? Color.white : new Color(0.12f, 0.2f, 0.26f);
        obj.GetComponent<Button>().onClick.AddListener(clicked);
        Label(text, obj.transform, Vector2.zero, 20);
        return obj;
    }

    private Text Label(string text, Transform parent, Vector2 position, int size)
    {
        GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        Text label = obj.GetComponent<Text>();
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = new Vector2(650, 32);
        label.font = font;
        label.fontSize = size;
        label.text = text;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        UIFontSettings.Bind(label, UIFontRole.Buttons);
        return label;
    }

    private static Image Image(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.sizeDelta = Vector2.zero;
        return image;
    }
}
