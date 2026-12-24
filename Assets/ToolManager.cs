using UnityEngine;
using UnityEngine.InputSystem;

public class ToolManager : MonoBehaviour
{
    public enum ToolSlot
    {
        Empty,
        Grapple
        // Add future tools here
    }

    [Header("Current State")]
    [SerializeField] private ToolSlot currentSlot = ToolSlot.Empty;

    [Header("Tool Unlocks")]
    public bool hasGrappleUnlocked = false;

    [Header("Tool References")]
    [SerializeField] private GrapplingGun grapplingGun;

    [Header("Inputs")]
    [SerializeField] private InputActionReference toggleGrappleAction;
    [SerializeField] private InputActionReference emptyHandsAction;

    private void Start()
    {
        // Force the game to start exactly in the state defined in the inspector
        EquipTool(currentSlot);
    }

    private void OnEnable()
    {
        GameSettings.BindingsChanged += ApplyBindings;
        ApplyBindings();
        if (toggleGrappleAction != null)
        {
            toggleGrappleAction.action.Enable();
            toggleGrappleAction.action.performed += OnToggleGrapple;
        }

        if (emptyHandsAction != null)
        {
            emptyHandsAction.action.Enable();
            emptyHandsAction.action.performed += OnEmptyHands;
        }
    }

    private void OnDisable()
    {
        GameSettings.BindingsChanged -= ApplyBindings;
        if (toggleGrappleAction != null)
        {
            toggleGrappleAction.action.performed -= OnToggleGrapple;
            toggleGrappleAction.action.Disable();
        }

        if (emptyHandsAction != null)
        {
            emptyHandsAction.action.performed -= OnEmptyHands;
            emptyHandsAction.action.Disable();
        }
    }

    private void ApplyBindings()
    {
        if (toggleGrappleAction != null) GameSettings.LoadBinding(toggleGrappleAction.action);
        if (emptyHandsAction != null) GameSettings.LoadBinding(emptyHandsAction.action);
    }

    private void OnToggleGrapple(InputAction.CallbackContext context)
    {
        if (Time.timeScale == 0f) return;
        if (hasGrappleUnlocked)
        {
            ToggleTool(ToolSlot.Grapple);
        }
    }

    private void OnEmptyHands(InputAction.CallbackContext context)
    {
        if (Time.timeScale == 0f) return;
        EquipTool(ToolSlot.Empty);
    }

    public void UnlockGrapple()
    {
        hasGrappleUnlocked = true;
        EquipTool(ToolSlot.Grapple);
        Debug.Log("<color=green>Grapple Unlocked & Equipped!</color>");
    }

    private void ToggleTool(ToolSlot toolToToggle)
    {
        // If we press the hotkey for the tool we are already holding, put it away (Empty). Otherwise, equip it.
        if (currentSlot == toolToToggle)
        {
            EquipTool(ToolSlot.Empty);
        }
        else
        {
            EquipTool(toolToToggle);
        }
    }

    private void EquipTool(ToolSlot newSlot)
    {
        // 1. Unequip the current tool cleanly
        UnequipCurrentTool();

        // 2. Set the new state
        currentSlot = newSlot;

        // 3. Equip the new tool
        switch (currentSlot)
        {
            case ToolSlot.Empty:
                Debug.Log("<color=cyan>Empty Hands</color>");
                break;
            case ToolSlot.Grapple:
                if (grapplingGun != null) grapplingGun.Equip();
                Debug.Log("<color=cyan>Grapple Equipped</color>");
                break;
        }
    }

    private void UnequipCurrentTool()
    {
        switch (currentSlot)
        {
            case ToolSlot.Grapple:
                if (grapplingGun != null) grapplingGun.Unequip();
                break;
        }
    }
}