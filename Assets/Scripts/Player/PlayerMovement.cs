using UnityEngine;

public enum MovementStates
{
    Idle,
    Walking,
    Jumping,
    Falling,
    WallStuck
}

/// <summary>
/// Hollow Knight-style 2D platformer movement under MasterState physics authority.
/// Layout: Shared Components & Core Loops on top, followed by feature-grouped sections
/// where each feature's variables sit directly above the helpers that use them.
/// </summary>
public class Movement : MonoBehaviour
{
    #region Shared Components & Core Loops

    [Header("State (Read Only)")]
    [SerializeField] private MovementStates currentMovementState = MovementStates.Idle;

    private Rigidbody2D playerBody;
    private Animator playerAnim;
    private Collider2D playerCol;
    private MasterState masterState;
    private PlayerInputHandler playerInput;

    private float baseGravityScale;
    private bool masterStateWasLocked;

    public bool IsGrounded => isGrounded;
    public bool IsWallSliding => isWallSliding;
    public float JumpVelocity => 2f * jumpHeight / timeToJumpApex;
    public float CoyoteTimer => coyoteTimer;
    public Vector2 WallNormal => wallNormal;

    /// <summary>
    /// Effective base gravity scale derived from jumpHeight and timeToJumpApex.
    /// Works in both Edit Mode and Play Mode.
    /// </summary>
    public float BaseGravityScale
    {
        get
        {
            if (baseGravityScale > 0.001f)
                return baseGravityScale;
            float g = Mathf.Abs(Physics2D.gravity.y);
            float desiredGravity = 2f * jumpHeight / (timeToJumpApex * timeToJumpApex);
            return g > 0.001f ? desiredGravity / g : 0f;
        }
    }

    public event System.Action OnGroundJump;
    public event System.Action<Vector2> OnWallJump;
    public event System.Action OnLand;
    public event System.Action OnWallCling;

    private void Awake()
    {
        playerBody = GetComponent<Rigidbody2D>();
        playerAnim = GetComponent<Animator>();
        playerCol = GetComponent<Collider2D>();
        masterState = GetComponent<MasterState>();
        playerInput = GetComponent<PlayerInputHandler>();

        float gravity = Mathf.Abs(Physics2D.gravity.y);
        float desiredGravity = 2f * jumpHeight / (timeToJumpApex * timeToJumpApex);
        baseGravityScale = gravity > 0.001f ? desiredGravity / gravity : 0f;
        playerBody.gravityScale = baseGravityScale;
    }

    private void Update()
    {
        moveHorizontal = playerInput != null ? playerInput.Horizontal : 0f;

        if (HandleMasterStateTransitions())
        {
            UpdateAnimations();
            return;
        }

        ReadJumpInputsAndTimers();
        UpdateFacing();
        ResolveMovementState();
        UpdateAnimations();
    }

    private void FixedUpdate()
    {
        if (masterState != null && masterState.CurrentState != MasterStateType.Free)
            return;

        CheckSurroundings();
        UpdateWallSlideState();
        TryConsumeBufferedJump();
        ApplyQueuedJumpRelease();
        ApplyHorizontalMotion();
        ApplyVerticalMotion();
    }

    private bool HandleMasterStateTransitions()
    {
        bool isLocked = masterState != null && masterState.CurrentState != MasterStateType.Free;
        if (isLocked)
        {
            if (!masterStateWasLocked)
            {
                masterStateWasLocked = true;
                ResetTransientMovementState();
            }
            return true;
        }

        if (masterStateWasLocked)
        {
            masterStateWasLocked = false;
            ResetTransientMovementState();
            isGrounded = false;
            wasGrounded = true; // Prevent duplicate OnLand emit on dash/knockback exit.
        }
        return false;
    }

    private void ResetTransientMovementState()
    {
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        jumpReleaseQueued = false;
        jumpCutApplied = false;
        isWallSliding = false;
        isWall = false;
        wallNormal = Vector2.zero;
        wallSide = 0;
        wallJumpControlLockUntil = 0f;
        nextWallAllowedTime = Time.time + 0.05f;
        animStateHash = -1;
    }

    #endregion

    #region Environment Detection (Ground & Wall)

    [Header("Visuals & Raycast Checks")]
    [Tooltip("Visual dust position only. Physics checks use the player collider bounds.")]
    public Transform legs;
    public LayerMask ground;
    public LayerMask wall;
    [Min(0.02f)] public float groundCheckDistance = 0.12f;
    [Min(0.02f)] public float wallCheckDistance = 0.14f;

    private const float GroundNormalMinimum = 0.55f;
    private const float WallHorizontalNormalMinimum = 0.8f;
    private const float WallVerticalNormalMaximum = 0.35f;

    private bool isGrounded;
    private bool wasGrounded;
    private bool isWall;
    private Vector2 wallNormal;
    private int wallSide;

    private void CheckSurroundings()
    {
        isGrounded = CheckGroundWithDownwardRays();
        CheckWallWithVerticalNormalFilter();

        if (isGrounded)
        {
            coyoteTimer = coyoteTime;
            nextWallAllowedTime = 0f;
            jumpCutApplied = false;
        }

        if (!wasGrounded && isGrounded && playerBody.linearVelocity.y <= 0.1f)
            OnLand?.Invoke();

        wasGrounded = isGrounded;
    }

    private bool CheckGroundWithDownwardRays()
    {
        if (playerCol == null)
            return false;

        Bounds bounds = playerCol.bounds;
        float rayLength = groundCheckDistance + 0.08f;
        float originY = bounds.min.y + 0.05f;
        float horizontalOffset = bounds.extents.x * 0.75f;

        for (int i = 0; i < 3; i++)
        {
            float offsetX = (i - 1) * horizontalOffset;
            Vector2 origin = new Vector2(bounds.center.x + offsetX, originY);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, rayLength, ground);
            if (hit.collider != null && hit.normal.y >= GroundNormalMinimum)
                return true;
        }
        return false;
    }

    private void CheckWallWithVerticalNormalFilter()
    {
        isWall = false;
        wallNormal = Vector2.zero;
        wallSide = 0;
        if (playerCol == null)
            return;

        Bounds bounds = playerCol.bounds;
        Vector2 direction = Vector2.right * playerDirection;
        float rayLength = bounds.extents.x + wallCheckDistance;

        for (int i = 0; i < 2; i++)
        {
            float verticalOffset = (i == 0 ? -0.5f : 0.5f) * bounds.extents.y;
            Vector2 origin = new Vector2(bounds.center.x, bounds.center.y + verticalOffset);
            RaycastHit2D hit = Physics2D.Raycast(origin, direction, rayLength, wall);
            if (hit.collider == null)
                continue;

            // Floors, ceilings, and corner seams are not walls.
            if (Mathf.Abs(hit.normal.x) < WallHorizontalNormalMinimum ||
                Mathf.Abs(hit.normal.y) > WallVerticalNormalMaximum)
                continue;

            isWall = true;
            wallNormal = hit.normal;
            wallSide = hit.normal.x > 0f ? -1 : 1;
            return;
        }
    }

    #endregion

    #region Horizontal Locomotion & Facing

    [Header("Horizontal Locomotion")]
    public float walkSpeed = 8.5f;
    public float groundAcceleration = 120f;
    public float groundDeceleration = 100f;
    public float airAcceleration = 90f;

    private float moveHorizontal;
    private int playerDirection = 1;

    private void UpdateFacing()
    {
        if (Time.time < wallJumpControlLockUntil || isWallSliding)
            return;

        if (moveHorizontal > 0.05f)
            SetFacing(1);
        else if (moveHorizontal < -0.05f)
            SetFacing(-1);
    }

    private void SetFacing(int direction)
    {
        if (direction == 0)
            return;

        playerDirection = direction > 0 ? 1 : -1;
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * playerDirection;
        transform.localScale = scale;
    }

    private void ApplyHorizontalMotion()
    {
        Vector2 velocity = playerBody.linearVelocity;
        bool actionLocked = masterState != null && !masterState.CanMove;
        float targetSpeed;

        if (actionLocked)
            targetSpeed = isGrounded ? 0f : velocity.x;
        else if (Time.time < wallJumpControlLockUntil)
            targetSpeed = velocity.x;
        else
            targetSpeed = moveHorizontal * walkSpeed;

        float acceleration = isGrounded
            ? (Mathf.Abs(targetSpeed) > 0.01f ? groundAcceleration : groundDeceleration)
            : airAcceleration;

        velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, acceleration * Time.fixedDeltaTime);

        if (isWallSliding)
            velocity.x = 0f;

        playerBody.linearVelocity = velocity;
    }

    #endregion

    #region Hollow Knight Jump & Vertical Motion

    [Header("Hollow Knight Jump")]
    [Tooltip("Full-held jump height in world units. Initial velocity and gravity are derived from this and timeToJumpApex.")]
    [Min(0.25f)] public float jumpHeight = 4.5f;
    [Tooltip("Time to reach the apex when Jump is held.")]
    [Min(0.1f)] public float timeToJumpApex = 0.4f;
    [Tooltip("Upward velocity retained when Jump is released early.")]
    [Range(0.05f, 1f)] public float jumpCutVelocityMultiplier = 0.35f;
    [Tooltip("Extra gravity after an early jump release, producing a short hop.")]
    [Min(1f)] public float jumpCutGravityMultiplier = 2.2f;
    [Tooltip("Gravity multiplier while falling normally.")]
    [Min(1f)] public float fallGravityMultiplier = 1.7f;
    [Tooltip("Reduced gravity near the apex for control without an indefinite hover.")]
    [Range(0.25f, 1f)] public float apexGravityMultiplier = 0.75f;
    [Min(0.1f)] public float apexVelocityThreshold = 1.5f;
    [Min(1f)] public float maxFallSpeed = 30f;
    [Min(0f)] public float coyoteTime = 0.12f;
    [Min(0f)] public float jumpBufferTime = 0.12f;

    private bool jumpCutApplied;
    private bool jumpReleaseQueued;
    private float coyoteTimer;
    private float jumpBufferTimer;

    private void ReadJumpInputsAndTimers()
    {
        // Freeze decay during HitPause (Time.timeScale near 0) so buffered jumps are never eaten.
        float dt = Time.timeScale > 0.25f ? Time.deltaTime : 0f;

        coyoteTimer = isGrounded
            ? coyoteTime
            : Mathf.Max(0f, coyoteTimer - dt);

        if (playerInput != null && playerInput.JumpPressed)
            jumpBufferTimer = jumpBufferTime;
        else
            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);

        if (playerInput != null && playerInput.JumpReleased)
            jumpReleaseQueued = true;
    }

    private void TryConsumeBufferedJump()
    {
        if (jumpBufferTimer <= 0f || (masterState != null && !masterState.CanMove))
            return;

        if (isWallSliding)
            ExecuteWallJump();
        else if (coyoteTimer > 0f)
            ExecuteGroundJump();
    }

    private void ExecuteGroundJump()
    {
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        jumpCutApplied = false;
        isGrounded = false;
        isWallSliding = false;

        Vector2 velocity = playerBody.linearVelocity;
        velocity.y = JumpVelocity;
        playerBody.linearVelocity = velocity;

        currentMovementState = MovementStates.Jumping;
        OnGroundJump?.Invoke();
    }

    private void ApplyQueuedJumpRelease()
    {
        if (!jumpReleaseQueued)
            return;

        jumpReleaseQueued = false;
        if (jumpCutApplied || isGrounded || isWallSliding)
            return;

        Vector2 velocity = playerBody.linearVelocity;
        if (velocity.y > 0f)
        {
            velocity.y *= jumpCutVelocityMultiplier;
            playerBody.linearVelocity = velocity;
            jumpCutApplied = true;
        }
    }

    private void ApplyVerticalMotion()
    {
        Vector2 velocity = playerBody.linearVelocity;

        if (isGrounded && velocity.y <= 0f)
        {
            velocity.y = 0f;
            playerBody.gravityScale = baseGravityScale;
        }
        else if (isWallSliding)
        {
            // Controlled slide, never a zero-velocity wall freeze.
            playerBody.gravityScale = 0f;
            velocity.y = Mathf.MoveTowards(
                velocity.y,
                -wallSlideSpeed,
                wallSlideAcceleration * Time.fixedDeltaTime);
        }
        else
        {
            float gravityMultiplier = 1f;
            if (velocity.y > 0f && jumpCutApplied)
                gravityMultiplier = jumpCutGravityMultiplier;
            else if (Mathf.Abs(velocity.y) <= apexVelocityThreshold)
                gravityMultiplier = apexGravityMultiplier;
            else if (velocity.y < 0f)
                gravityMultiplier = fallGravityMultiplier;

            playerBody.gravityScale = baseGravityScale * gravityMultiplier;
        }

        // Only downward speed is capped. No collision code can add upward velocity.
        velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
        playerBody.linearVelocity = velocity;
    }

    #endregion

    #region Wall Slide & Wall Jump

    [Header("Wall Slide & Wall Jump")]
    [Tooltip("Downward slide speed. There is no frozen wall-stick state.")]
    [Min(0f)] public float wallSlideSpeed = 2f;
    public float wallSlideAcceleration = 30f;
    public Vector2 wallJumpForce = new Vector2(11f, 20f);
    [Min(0.05f)] public float wallJumpControlLock = 0.14f;
    [Min(0.05f)] public float wallReStickCooldown = 0.18f;

    private bool isWallSliding;
    private float wallJumpControlLockUntil;
    private float nextWallAllowedTime;

    private void UpdateWallSlideState()
    {
        bool wasSliding = isWallSliding;
        isWallSliding = isWall && !isGrounded &&
                        playerBody.linearVelocity.y <= 0.5f &&
                        Time.time >= nextWallAllowedTime;

        if (isWallSliding)
        {
            SetFacing(wallSide);
            if (!wasSliding)
                OnWallCling?.Invoke();
        }
    }

    private void ExecuteWallJump()
    {
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        jumpCutApplied = false;
        isGrounded = false;
        isWallSliding = false;

        float launchDirection = Mathf.Abs(wallNormal.x) > 0.01f
            ? Mathf.Sign(wallNormal.x)
            : -playerDirection;

        playerBody.linearVelocity = new Vector2(
            launchDirection * wallJumpForce.x,
            wallJumpForce.y);

        SetFacing(launchDirection > 0f ? 1 : -1);
        wallJumpControlLockUntil = Time.time + wallJumpControlLock;
        nextWallAllowedTime = Time.time + wallReStickCooldown;
        currentMovementState = MovementStates.Jumping;
        OnWallJump?.Invoke(wallNormal);
    }

    #endregion

    #region Animations & Gizmos

    private int animStateHash = -1;

    private void ResolveMovementState()
    {
        if (isWallSliding)
            currentMovementState = MovementStates.WallStuck;
        else if (isGrounded)
            currentMovementState = Mathf.Abs(moveHorizontal) > 0.05f
                ? MovementStates.Walking
                : MovementStates.Idle;
        else
            currentMovementState = playerBody.linearVelocity.y > 0.05f
                ? MovementStates.Jumping
                : MovementStates.Falling;
    }

    private void UpdateAnimations()
    {
        if (playerAnim == null)
            return;

        bool animationLocked = masterState != null &&
            (masterState.CurrentState != MasterStateType.Free || !masterState.CanMove);
        if (animationLocked)
        {
            animStateHash = -1;
            return;
        }

        int newHash = (int)currentMovementState;
        if (newHash == animStateHash)
            return;
        animStateHash = newHash;

        playerAnim.SetBool("isRUNNING", currentMovementState == MovementStates.Walking);
        playerAnim.SetBool("isJUMPING", currentMovementState == MovementStates.Jumping);
        playerAnim.SetBool("isFALLING", currentMovementState == MovementStates.Falling);
        playerAnim.SetBool("isWALLSTUCK", currentMovementState == MovementStates.WallStuck);
    }

    private void OnDrawGizmosSelected()
    {
        if (playerCol == null)
            playerCol = GetComponent<Collider2D>();
        if (playerCol == null)
            return;

        Bounds bounds = playerCol.bounds;
        float horizontalOffset = bounds.extents.x * 0.75f;
        Gizmos.color = isGrounded ? Color.green : Color.red;
        for (int i = 0; i < 3; i++)
        {
            Vector2 origin = new Vector2(bounds.center.x + (i - 1) * horizontalOffset, bounds.min.y + 0.05f);
            Gizmos.DrawRay(origin, Vector2.down * (groundCheckDistance + 0.08f));
        }

        Gizmos.color = isWall ? Color.cyan : Color.yellow;
        for (int i = 0; i < 2; i++)
        {
            float verticalOffset = (i == 0 ? -0.5f : 0.5f) * bounds.extents.y;
            Vector2 origin = new Vector2(bounds.center.x, bounds.center.y + verticalOffset);
            Gizmos.DrawRay(origin, Vector2.right * playerDirection * (bounds.extents.x + wallCheckDistance));
        }
    }

    #endregion
}
