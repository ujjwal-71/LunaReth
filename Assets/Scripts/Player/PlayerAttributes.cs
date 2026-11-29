using UnityEngine;

/// <summary>
/// Player vitals (Health, Spirit, Sekiro Posture), i-frames, and Guard/Deflect resolution.
/// Layout: Shared Components & Core Loop on top, followed by Health/Spirit/Posture sections
/// with feature variables placed directly above the functions that use them.
/// </summary>
public class _attributes : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private MasterState masterState;
    private ActionState actionState;
    private Animator anim;

    public enum DefenseOutcome
    {
        Hit,
        Blocked,
        Deflected,
        Ignored
    }

    public event System.Action OnDeflected;
    public event System.Action OnBlocked;
    public event System.Action OnHitTaken;
    public event System.Action OnPostureBroken;

    private void Awake()
    {
        currentHealth = maxHealth;
        currentSpirit = maxSpirit;
        currentPosture = 0;

        masterState = GetComponent<MasterState>();
        actionState = GetComponent<ActionState>();
        anim = GetComponent<Animator>();
    }

    private void Update()
    {
        RecoverPosture();
    }

    #endregion

    #region Health & Defense Resolution

    [Header("Health")]
    public int maxHealth = 100;
    [Tooltip("Brief invulnerability window after a direct hit to prevent multi-hit shredding.")]
    [Min(0f)] public float iFrameDuration = 0.65f;

    private int currentHealth;
    private float nextDamageTime;

    public int CurrentHealth => currentHealth;

    /// <summary>
    /// Applies guard, deflect, and damage rules, then reports the result to the attacker.
    /// </summary>
    public DefenseOutcome TakeDamage(int damageAmount, Vector2 knockbackForce, float stunDuration = 0.2f)
    {
        if (masterState.CurrentState == MasterStateType.Dead || Time.time < nextDamageTime)
            return DefenseOutcome.Ignored;

        if (anim.GetBool("isGUARDING"))
            return ResolveGuardedHit(damageAmount, knockbackForce);

        ApplyDirectHit(damageAmount, knockbackForce, stunDuration);
        return DefenseOutcome.Hit;
    }

    private DefenseOutcome ResolveGuardedHit(int damageAmount, Vector2 knockbackForce)
    {
        if (actionState.IsInParryWindow)
        {
            actionState.OnSuccessfulDeflect();
            masterState.ApplyRecoil(knockbackForce.x * 0.1f, 0f);
            OnDeflected?.Invoke();
            return DefenseOutcome.Deflected;
        }

        int postureDamage = damageAmount * 2;
        GainPosture(postureDamage, knockbackForce);
        OnBlocked?.Invoke();
        return DefenseOutcome.Blocked;
    }

    private void ApplyDirectHit(int damageAmount, Vector2 knockbackForce, float stunDuration)
    {
        currentHealth = Mathf.Max(0, currentHealth - damageAmount);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        nextDamageTime = Time.time + iFrameDuration;
        masterState.ApplyKnockback(knockbackForce.x, knockbackForce.y, stunDuration);
        OnHitTaken?.Invoke();
    }

    private void Die()
    {
        currentHealth = 0;
        masterState.TriggerDeath(3f);

        PlayerRespawn respawn = GetComponent<PlayerRespawn>();
        if (respawn != null)
            respawn.TriggerDeathRespawn(2.5f);
    }

    #endregion

    #region Spirit

    [Header("Spirit (Combat Arts & Ninjutsu)")]
    public int maxSpirit = 20;
    public int currentSpirit { get; private set; }

    public void UseSpirit(int amount)
    {
        currentSpirit = Mathf.Max(0, currentSpirit - amount);
    }

    #endregion

    #region Posture & Guard Meter (Sekiro)

    [Header("Posture / Guard Meter (Sekiro)")]
    public int maxPosture = 100;
    [Tooltip("Posture points recovered per second when calm.")]
    public float postureRecoveryRate = 20f;
    [Tooltip("Duration player is stunned when posture shatters.")]
    public float postureStunDuration = 2f;

    private const float PostureRecoveryDelay = 1.5f;
    private int currentPosture;
    private float lastPostureTime;
    private float postureRemainder;

    private void RecoverPosture()
    {
        if (currentPosture <= 0 || Time.time < lastPostureTime + PostureRecoveryDelay)
            return;

        postureRemainder += postureRecoveryRate * Time.deltaTime;
        int recovered = Mathf.FloorToInt(postureRemainder);
        if (recovered <= 0)
            return;

        currentPosture = Mathf.Max(0, currentPosture - recovered);
        postureRemainder -= recovered;

        if (currentPosture == 0)
            postureRemainder = 0f;
    }

    public void GainPosture(int amount, Vector2 knockbackForce)
    {
        currentPosture += amount;
        lastPostureTime = Time.time;
        postureRemainder = 0f;

        if (currentPosture >= maxPosture)
            BreakPosture();
        else
            masterState.ApplyKnockback(knockbackForce.x * 0.3f, 0f, 0.1f);
    }

    private void BreakPosture()
    {
        currentPosture = 0;
        postureRemainder = 0f;
        anim.SetBool("isGUARDING", false);
        OnPostureBroken?.Invoke();
        masterState.TriggerStun(postureStunDuration);
    }

    #endregion
}
