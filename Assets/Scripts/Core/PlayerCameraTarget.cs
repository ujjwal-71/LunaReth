using UnityEngine;

/// <summary>
/// Produces a stable Hollow Knight-style camera target without moving the
/// camera or the player. Cinemachine follows this transform.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class PlayerCameraTarget : MonoBehaviour
{
    [Header("Base Framing")]
    [SerializeField] private float baseHeight = 0.45f;
    [SerializeField] private float horizontalLookAhead = 1.5f;
    [SerializeField] private float horizontalSmoothTime = 0.22f;

    [Header("Dash")]
    [SerializeField] private float dashLookAhead = 2.25f;

    [Header("Falling")]
    [SerializeField] private float fallVelocityThreshold = -8f;
    [SerializeField] private float fallLookDown = 1.75f;
    [SerializeField] private float fallSmoothTime = 0.28f;

    [Header("Manual Up / Down Look")]
    [SerializeField] private float lookHoldDelay = 0.35f;
    [SerializeField] private float verticalLookDistance = 2.5f;
    [SerializeField] private float verticalLookSmoothTime = 0.3f;

    private Transform playerRoot;
    private Rigidbody2D playerBody;
    private PlayerInputHandler playerInput;
    private MasterState masterState;
    private Movement movement;

    private float horizontalOffset;
    private float horizontalVelocity;
    private float fallOffset;
    private float fallVelocity;
    private float manualOffset;
    private float manualVelocity;
    private float lookHoldTimer;

    private void Awake()
    {
        playerRoot = transform.parent;
        if (playerRoot == null)
        {
            enabled = false;
            return;
        }

        playerBody = playerRoot.GetComponent<Rigidbody2D>();
        playerInput = playerRoot.GetComponent<PlayerInputHandler>();
        masterState = playerRoot.GetComponent<MasterState>();
        movement = playerRoot.GetComponent<Movement>();
    }

    private void LateUpdate()
    {
        if (playerRoot == null || playerBody == null)
            return;

        float horizontalInput = playerInput != null ? playerInput.Horizontal : 0f;
        float facing = Mathf.Abs(horizontalInput) > 0.1f
            ? Mathf.Sign(horizontalInput)
            : Mathf.Sign(playerRoot.localScale.x);

        bool isDashing = masterState != null && masterState.CurrentState == MasterStateType.Dashing;
        float lookDistance = isDashing ? dashLookAhead : horizontalLookAhead;
        float desiredHorizontal = facing * lookDistance;
        horizontalOffset = Mathf.SmoothDamp(
            horizontalOffset,
            desiredHorizontal,
            ref horizontalVelocity,
            horizontalSmoothTime);

        UpdateManualLook();
        UpdateFallOffset();

        Vector3 targetPosition = playerRoot.position;
        targetPosition.x += horizontalOffset;
        targetPosition.y += baseHeight + fallOffset + manualOffset;
        transform.position = targetPosition;
    }

    private void UpdateManualLook()
    {
        float verticalInput = playerInput != null ? playerInput.Vertical : 0f;
        bool canLook = movement != null && movement.IsGrounded &&
                       masterState != null && masterState.CanMove &&
                       Mathf.Abs(verticalInput) > 0.5f;

        if (canLook)
            lookHoldTimer += Time.deltaTime;
        else
            lookHoldTimer = 0f;

        float desiredManual = canLook && lookHoldTimer >= lookHoldDelay
            ? Mathf.Sign(verticalInput) * verticalLookDistance
            : 0f;

        manualOffset = Mathf.SmoothDamp(
            manualOffset,
            desiredManual,
            ref manualVelocity,
            verticalLookSmoothTime);
    }

    private void UpdateFallOffset()
    {
        bool isFalling = movement != null && !movement.IsGrounded &&
                         playerBody.linearVelocity.y <= fallVelocityThreshold &&
                         Mathf.Abs(manualOffset) < 0.1f;
        float desiredFall = isFalling ? -fallLookDown : 0f;
        fallOffset = Mathf.SmoothDamp(
            fallOffset,
            desiredFall,
            ref fallVelocity,
            fallSmoothTime);
    }
}
