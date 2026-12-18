using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class RebindButton : MonoBehaviour
{
    [Header("Target Action")]
    [Tooltip("The Input Action you want to rebind with this button.")]
    [SerializeField] private InputActionReference actionToRebind;

    [Header("UI References")]
    [Tooltip("The text element that displays the current key (e.g., 'G' or 'Space').")]
    [SerializeField] private TMP_Text bindingDisplayNameText;
    [Tooltip("Optional: A text object that says 'Waiting for input...' when clicked.")]
    [SerializeField] private GameObject waitingForInputPrompt;

    private InputActionRebindingExtensions.RebindingOperation rebindingOperation;

    private void OnEnable()
    {
        if (actionToRebind != null)
        {
            LoadBindingOverride();
            UpdateUI();
        }
    }

    private void OnDisable()
    {
        rebindingOperation?.Dispose();
    }

    // Call this method from the Unity UI Button's OnClick() event
    public void StartRebinding()
    {
        if (actionToRebind == null) return;

        actionToRebind.action.Disable();

        if (waitingForInputPrompt != null) waitingForInputPrompt.SetActive(true);
        bindingDisplayNameText.gameObject.SetActive(false);

        // Start listening for the new keypress
        rebindingOperation = actionToRebind.action.PerformInteractiveRebinding()
            // Optional: Exclude mouse positions so looking around doesn't map to a key
            .WithControlsExcluding("Mouse/position")
            .WithControlsExcluding("Mouse/delta")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(operation => RebindComplete())
            .Start();
    }

    private void RebindComplete()
    {
        if (waitingForInputPrompt != null) waitingForInputPrompt.SetActive(false);
        bindingDisplayNameText.gameObject.SetActive(true);

        rebindingOperation.Dispose();

        actionToRebind.action.Enable();
        UpdateUI();
        SaveBindingOverride();
    }

    private void UpdateUI()
    {
        if (actionToRebind != null)
        {
            // Gets the human-readable name of the bound key (e.g., "Left Shift")
            bindingDisplayNameText.text = InputControlPath.ToHumanReadableString(
                actionToRebind.action.bindings[0].effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice);
        }
    }

    private void SaveBindingOverride()
    {
        // Saves the new keybinding to PlayerPrefs using the Action's unique ID
        string overrideJson = actionToRebind.action.SaveBindingOverridesAsJson();
        PlayerPrefs.SetString(actionToRebind.action.id.ToString(), overrideJson);
        PlayerPrefs.Save();
    }

    private void LoadBindingOverride()
    {
        // Loads the customized keybinding if it exists
        string overrideJson = PlayerPrefs.GetString(actionToRebind.action.id.ToString(), string.Empty);
        if (!string.IsNullOrEmpty(overrideJson))
        {
            actionToRebind.action.LoadBindingOverridesFromJson(overrideJson);
        }
    }
}