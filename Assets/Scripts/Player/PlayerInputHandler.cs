using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Central Input System access for the player. Other player components read
/// frame-state properties here instead of polling hardware or legacy Input.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class PlayerInputHandler : MonoBehaviour
{
    [Header("Input System")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private string actionMapName = "Gameplay";

    private InputActionMap gameplayMap;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction attackAction;
    private InputAction guardAction;
    private InputAction dashAction;
    private InputAction ninjutsuAction;
    private InputAction interactAction;

    public float Horizontal => moveAction != null ? moveAction.ReadValue<Vector2>().x : 0f;
    public float Vertical => moveAction != null ? moveAction.ReadValue<Vector2>().y : 0f;

    public bool JumpPressed => jumpAction != null && jumpAction.WasPressedThisFrame();
    public bool JumpHeld => jumpAction != null && jumpAction.IsPressed();
    public bool JumpReleased => jumpAction != null && jumpAction.WasReleasedThisFrame();

    public bool AttackPressed => attackAction != null && attackAction.WasPressedThisFrame();
    public bool AttackHeld => attackAction != null && attackAction.IsPressed();
    public bool AttackReleased => attackAction != null && attackAction.WasReleasedThisFrame();

    public bool GuardPressed => guardAction != null && guardAction.WasPressedThisFrame();
    public bool GuardHeld => guardAction != null && guardAction.IsPressed();

    public bool DashPressed => dashAction != null && dashAction.WasPressedThisFrame();
    public bool NinjutsuPressed => ninjutsuAction != null && ninjutsuAction.WasPressedThisFrame();
    public bool InteractPressed => interactAction != null && interactAction.WasPressedThisFrame();

    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogError("PlayerInputHandler requires an InputActionAsset reference.", this);
            enabled = false;
            return;
        }

        gameplayMap = inputActions.FindActionMap(actionMapName, throwIfNotFound: false);
        if (gameplayMap == null)
        {
            Debug.LogError($"Input action map '{actionMapName}' was not found in {inputActions.name}.", this);
            enabled = false;
            return;
        }

        moveAction = FindAction("Move");
        jumpAction = FindAction("Jump");
        attackAction = FindAction("Attack");
        guardAction = FindAction("Guard");
        dashAction = FindAction("Dash");
        ninjutsuAction = FindAction("Ninjutsu");
        interactAction = FindAction("Interact");

        if (moveAction == null || jumpAction == null || attackAction == null ||
            guardAction == null || dashAction == null || ninjutsuAction == null || interactAction == null)
        {
            Debug.LogError($"The '{actionMapName}' action map is missing one or more required player actions.", this);
            enabled = false;
        }
    }

    private InputAction FindAction(string actionName)
    {
        return gameplayMap.FindAction(actionName, throwIfNotFound: false);
    }

    private void OnEnable()
    {
        gameplayMap?.Enable();
    }

    private void OnDisable()
    {
        gameplayMap?.Disable();
    }
}
