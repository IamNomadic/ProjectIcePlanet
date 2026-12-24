using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class RebindButton : MonoBehaviour
{
    [SerializeField] private InputActionReference actionToRebind;
    [SerializeField] private TMP_Text bindingDisplayNameText;
    [SerializeField] private GameObject waitingForInputPrompt;
    private InputActionRebindingExtensions.RebindingOperation operation;
    private bool wasEnabled;
    private static float suppressPauseUntil;
    public static bool IsRebinding { get; private set; }
    public static bool BlocksPauseInput => IsRebinding || Time.unscaledTime < suppressPauseUntil;

    private void OnEnable()
    {
        GameSettings.BindingsChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        GameSettings.BindingsChanged -= Refresh;
        operation?.Cancel();
    }

    private void Refresh()
    {
        if (actionToRebind == null || bindingDisplayNameText == null) return;
        GameSettings.LoadBinding(actionToRebind.action);
        bindingDisplayNameText.text = actionToRebind.action.GetBindingDisplayString(0);
    }

    public void StartRebinding()
    {
        if (actionToRebind == null || IsRebinding || GameOptionsUI.IsRebinding) return;
        InputAction action = actionToRebind.action;
        if (!GameSettings.IsBindable(action.bindings[0])) return;
        wasEnabled = action.enabled;
        action.Disable();
        string previous = action.bindings[0].overridePath;
        IsRebinding = true;
        if (waitingForInputPrompt != null) waitingForInputPrompt.SetActive(true);
        if (bindingDisplayNameText != null) bindingDisplayNameText.gameObject.SetActive(false);
        operation = action.PerformInteractiveRebinding(0)
            .WithExpectedControlType("Button")
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsHavingToMatchPath("<Mouse>")
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnCancel(_ => Finish())
            .OnComplete(_ =>
            {
                if (GameSettings.HasConflict(action.actionMap.asset, action, 0, action.bindings[0].effectivePath))
                {
                    if (previous == null) action.RemoveBindingOverride(0);
                    else action.ApplyBindingOverride(0, previous);
                }
                else GameSettings.SaveBinding(action);
                Finish();
            }).Start();
    }

    private void Finish()
    {
        operation?.Dispose();
        operation = null;
        IsRebinding = false;
        suppressPauseUntil = Time.unscaledTime + 0.2f;
        if (wasEnabled) actionToRebind.action.Enable();
        if (waitingForInputPrompt != null) waitingForInputPrompt.SetActive(false);
        if (bindingDisplayNameText != null) bindingDisplayNameText.gameObject.SetActive(true);
        Refresh();
    }
}
