using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Toggle))]
public class CrouchSettingUI : MonoBehaviour
{
    [Tooltip("Drag your Player object here so we can call the SetHoldToCrouch method.")]
    [SerializeField] private PlayerController playerController;
    private Toggle toggleUI;

    private void Start()
    {
        toggleUI = GetComponent<Toggle>();

        // Set the UI Toggle visual to match the saved preference
        toggleUI.SetIsOnWithoutNotify(GameSettings.HoldToCrouch);
        GameSettings.Changed += Refresh;

        // Listen for when the player clicks the toggle
        toggleUI.onValueChanged.AddListener(OnToggleChanged);
    }

    private void OnToggleChanged(bool isHold)
    {
        GameSettings.SetBool("HoldToCrouch", isHold);
    }

    private void Refresh() => toggleUI.SetIsOnWithoutNotify(GameSettings.HoldToCrouch);
    private void OnDestroy() => GameSettings.Changed -= Refresh;
}