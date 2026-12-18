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
        bool isHold = PlayerPrefs.GetInt("HoldToCrouch", 0) == 1;
        toggleUI.isOn = isHold;

        // Listen for when the player clicks the toggle
        toggleUI.onValueChanged.AddListener(OnToggleChanged);
    }

    private void OnToggleChanged(bool isHold)
    {
        if (playerController != null)
        {
            playerController.SetHoldToCrouch(isHold);
        }
    }
}