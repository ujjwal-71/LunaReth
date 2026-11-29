using UnityEngine;

public enum MasterStateType
{
    Free,
    Dashing,
    Stunned,
    Dead,
    KnockedBack
}

/// <summary>
/// Central physics-authority state machine (Free / Dashing / Stunned / Dead / KnockedBack).
/// Uses FixedUpdate timers for frame-rate-independent dash distance and recovery on all hardware.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class MasterState : MonoBehaviour
{
    #region Shared Components & Core State

    [Header("Current Master State")]
    [SerializeField] private MasterStateType currentState = MasterStateType.Free;

    private Rigidbody2D rb;
    private Animator anim;
    private ActionState actionScript;
    private PlayerInputHandler playerInput;

    private string originalTag;
    private float storedGravity;
    private float stateTimerRemaining;

    public MasterStateType CurrentState => currentState;

    /// <summary>
    /// True when player is allowed to move horizontally and jump.
    /// False during Dash, Stun, Knockback, Death, and active Attack/Guard actions.
    /// </summary>
    public bool CanMove => currentState == MasterStateType.Free && (actionScript == null || !actionScript.IsActing);

    /// <summary>
    /// True when player can initiate new attacks, guards, or combat arts.
    /// </summary>
    public bool CanAct => currentState == MasterStateType.Free;

    public event System.Action OnDashStarted;
    public event System.Action OnDashEnded;
    public event System.Action OnStunned;
    public event System.Action OnDeath;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        actionScript = GetComponent<ActionState>();
        playerInput = GetComponent<PlayerInputHandler>();

        originalTag = gameObject.tag;
        storedGravity = rb.gravityScale;

        SetState(MasterStateType.Free);
    }

    private void Update()
    {
        HandleDashInput();
    }

    private void FixedUpdate()
    {
        switch (currentState)
        {
            case MasterStateType.Dashing:
                TickDashPhysics();
                break;
            case MasterStateType.KnockedBack:
                TickTimedRecovery();
                break;
            case MasterStateType.Stunned:
                TickTimedRecovery();
                break;
            case MasterStateType.Dead:
                TickDeathTimer();
                break;
        }
    }

    public void SetState(MasterStateType newState)
    {
        // Always release horizontal dash's Y-freeze, including interrupted dashes.
        if (currentState == MasterStateType.Dashing && newState != MasterStateType.Dashing)
        {
            rb.constraints = constraintsBeforeDash;
            if (anim != null) anim.SetBool("isDASHING", false);
        }

        currentState = newState;

        if (currentState == MasterStateType.Free)
        {
            gameObject.tag = originalTag;
            rb.gravityScale = storedGravity;
        }
        else
        {
            ResetAnim();
        }
    }

    #endregion

    #region Dash

    [Header("Dash Settings")]
    public float dashSpeed = 25f;
    [Tooltip("Total Dash Lockout Time: Set to (Dash Animation Length + Extra Recovery Pause).")]
    public float dashTimer = 0.4f;
    [Tooltip("Active forward slide duration before momentum stops (e.g. 0.2s).")]
    public float dashSlideDuration = 0.2f;
    public float dashCooldown = 0.5f;

    private float lastDashTime = -100f;
    private float dashSlideRemaining;
    private float dashDirection;
    private RigidbodyConstraints2D constraintsBeforeDash;

    private void HandleDashInput()
    {
        if (CanAct && playerInput != null && playerInput.DashPressed && Time.time >= lastDashTime + dashCooldown)
        {
            TriggerDash();
        }
    }

    public void TriggerDash()
    {
        constraintsBeforeDash = rb.constraints;
        SetState(MasterStateType.Dashing);

        // Lock vertical position only inside physics step so corner contacts cannot lift the player.
        rb.constraints = constraintsBeforeDash | RigidbodyConstraints2D.FreezePositionY;
        rb.gravityScale = 0f;

        dashDirection = transform.localScale.x > 0 ? 1f : -1f;
        dashSlideRemaining = Mathf.Min(dashSlideDuration, dashTimer);
        stateTimerRemaining = Mathf.Max(dashTimer, dashSlideRemaining);
        lastDashTime = Time.time;

        rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);

        if (anim != null) anim.SetBool("isDASHING", true);
        OnDashStarted?.Invoke();
    }

    private void TickDashPhysics()
    {
        float dt = Time.fixedDeltaTime;
        stateTimerRemaining -= dt;

        if (dashSlideRemaining > 0f)
        {
            dashSlideRemaining -= dt;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }

        if (stateTimerRemaining <= 0f)
        {
            lastDashTime = Time.time;
            if (anim != null) anim.SetBool("isDASHING", false);
            OnDashEnded?.Invoke();
            SetState(MasterStateType.Free);
        }
    }

    #endregion

    #region Recoil & Knockback

    /// <summary>
    /// Applies a physics recoil pushback WITHOUT interrupting attack states or combos.
    /// </summary>
    public void ApplyRecoil(float velocityX, float velocityY)
    {
        if (currentState == MasterStateType.Dead)
            return;

        rb.linearVelocity = new Vector2(velocityX, velocityY);
    }

    /// <summary>
    /// Locks player into KnockedBack state for recoveryTime.
    /// </summary>
    public void ApplyKnockback(float velocityX, float velocityY, float recoveryTime = 0.2f)
    {
        if (currentState == MasterStateType.Dead)
            return;

        SetState(MasterStateType.KnockedBack);
        rb.gravityScale = storedGravity;
        rb.linearVelocity = new Vector2(velocityX, velocityY);
        stateTimerRemaining = Mathf.Max(0.01f, recoveryTime);
    }

    private void TickTimedRecovery()
    {
        stateTimerRemaining -= Time.fixedDeltaTime;
        if (stateTimerRemaining <= 0f)
            SetState(MasterStateType.Free);
    }

    #endregion

    #region Stun & Death

    public void TriggerStun(float duration)
    {
        if (currentState == MasterStateType.Dead)
            return;

        SetState(MasterStateType.Stunned);
        OnStunned?.Invoke();
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = storedGravity;
        stateTimerRemaining = Mathf.Max(0.01f, duration);
    }

    public void TriggerDeath(float duration)
    {
        if (currentState == MasterStateType.Dead)
            return;

        SetState(MasterStateType.Dead);
        if (anim != null) anim.SetBool("isDEAD", true);
        OnDeath?.Invoke();
        rb.linearVelocity = Vector2.zero;
        stateTimerRemaining = Mathf.Max(0.01f, duration);
    }

    private void TickDeathTimer()
    {
        if (stateTimerRemaining > 0f)
            stateTimerRemaining -= Time.fixedDeltaTime;
    }

    #endregion

    #region Animator Cleanup

    public void ResetAnim()
    {
        if (anim == null) return;
        anim.SetBool("isGUARDING", false);
        anim.SetBool("isRUNNING", false);
        anim.SetBool("isJUMPING", false);
        anim.SetBool("isFALLING", false);
        anim.SetBool("isDEAD", false);
        anim.SetBool("isDASHING", false);
        anim.SetBool("isWALLSTUCK", false);
        anim.SetInteger("AttackIndex", 0);
    }

    #endregion
}
