using System;
using UnityEngine;

[Serializable]
public class EnemyAttackData
{
    [Tooltip("Trigger name in the Animator Controller (e.g. 'Attack1', 'JumpSlam', 'Thrust').")]
    public string animationTrigger = "Attack1";
    [Tooltip("Maximum distance from target to select this attack.")]
    public float attackRange = 2.0f;
    [Tooltip("Windup telegraph before active hit frames.")]
    public float telegraphDuration = 0.25f;
    [Tooltip("Health damage dealt on hit.")]
    public int damage = 15;
    [Tooltip("Horizontal knockback force applied to player on hit.")]
    public float knockbackX = 6.0f;
    [Tooltip("Vertical lift force applied to player on hit.")]
    public float knockbackY = 2.0f;
    [Tooltip("Posture damage taken by THIS enemy if the player perfect deflects.")]
    public int parrySelfDamage = 20;
    [Tooltip("Cooldown delay before this specific attack can be used again.")]
    public float cooldown = 2.0f;
    [Tooltip("Boss phase required to unlock this attack (1 = default, 2 = phase 2).")]
    public int minPhaseRequired = 1;

    [HideInInspector] public float lastUsedTime = -100f;
}

/// <summary>
/// Modular Enemy Coordinator: manages Archetype locomotion, Respawn Policy (Respawnable vs OneTimeKill),
/// Sekiro Posture & Deathblows, Boss Phases, and any attached IEnemyAttackModule components
/// (EnemyMeleeModule, EnemyProjectileModule, EnemyContactRushModule).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyBase : MonoBehaviour
{
    public enum State
    {
        idle,
        patrol,
        chase,
        attack,
        stun,
        executionVulnerable,
        phaseTransition,
        healing,
        dead,
        telegraph
    }

    #region Shared Components & Core Lifecycle

    [Header("State (Read Only)")]
    [SerializeField] private State currentState = State.patrol;

    private Rigidbody2D rb;
    private Animator anim;
    private Collider2D bodyCollider;
    private IEnemyAttackModule[] attackModules = Array.Empty<IEnemyAttackModule>();

    private Vector2 targetVelocity;
    private float stateTimer;
    private float jumpTimer;
    private bool forcedVelocityActive;
    private bool isFlying;

    public State CurrentState => currentState;
    public bool CanBeFinished => currentState == State.executionVulnerable;
    public bool IsDeadOrVulnerable => currentState == State.dead || currentState == State.executionVulnerable;

    public event Action<int, int> OnDamaged;
    public event Action<int, int> OnPostureChanged;
    public event Action<EnemyAttackPlan> OnTelegraphStarted;
    public event Action<float> OnFinisherWindowOpened;
    public event Action<int> OnPhaseChanged;
    public event Action OnDefeated;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        bodyCollider = GetComponent<Collider2D>();

        if (activeHitbox == null)
            activeHitbox = GetComponentInChildren<EnemyAttack>(true);

        DiscoverAttackModules();

        if (EffectiveRespawnPolicy == EnemyRespawnPolicy.OneTimeKill &&
            WorldPersistenceRegistry.IsEnemyDefeated(EffectivePersistentId))
        {
            gameObject.SetActive(false);
            return;
        }

        isFlying = EffectiveArchetype == EnemyArchetype.Flying;
        if (isFlying && rb != null)
            rb.gravityScale = 0f;

        currentHealth = MaxHealth;
        currentStun = MaxPosture;
        currentPhase = 1;
        currentState = EffectiveArchetype == EnemyArchetype.StationaryTurret ? State.idle : State.patrol;
    }

    private void FixedUpdate()
    {
        if (currentState == State.dead)
            return;

        float dt = Time.fixedDeltaTime;
        RecoverPosture(dt);
        UpdateTargetLockOn(dt);
        CheckPhaseProgression();
        TickStateMachine(dt);
        ApplyFixedMotion();
    }

    private void DiscoverAttackModules()
    {
        attackModules = GetComponents<IEnemyAttackModule>();
        if (attackModules != null && attackModules.Length > 1)
        {
            Array.Sort(attackModules, (a, b) => b.Priority.CompareTo(a.Priority));
        }
    }

    private void TickStateMachine(float dt)
    {
        switch (currentState)
        {
            case State.idle: TickIdle(dt); break;
            case State.patrol: TickPatrol(dt); break;
            case State.chase: TickChase(dt); break;
            case State.telegraph: TickTelegraph(dt); break;
            case State.attack: TickAttack(dt); break;
            case State.stun: TickStun(dt); break;
            case State.executionVulnerable: TickExecutionVulnerable(dt); break;
            case State.phaseTransition: TickPhaseTransition(dt); break;
            case State.healing: TickHealing(dt); break;
        }
    }

    private void ApplyFixedMotion()
    {
        if (rb == null || currentState == State.stun || currentState == State.dead || currentState == State.executionVulnerable)
            return;

        if (forcedVelocityActive)
        {
            targetVelocity.y = isFlying ? targetVelocity.y : rb.linearVelocity.y;
            rb.linearVelocity = targetVelocity;
            return;
        }

        if (isFlying)
        {
            rb.linearVelocity = targetVelocity;
        }
        else
        {
            targetVelocity.y = rb.linearVelocity.y;
            rb.linearVelocity = targetVelocity;
        }
    }

    public void TriggerAnimator(string triggerName)
    {
        if (anim != null && !string.IsNullOrEmpty(triggerName))
            anim.SetTrigger(triggerName);
    }

    public void SetForcedHorizontalVelocity(float vx)
    {
        forcedVelocityActive = true;
        targetVelocity.x = vx;
    }

    #endregion

    #region Preset, Identity & Respawn Policy

    [Header("Preset & Respawn Policy")]
    [Tooltip("Optional ScriptableObject preset. If assigned, overrides base archetype, vitals, and respawn policy.")]
    public EnemyPresetSO presetConfig;
    public EnemyArchetype preset = EnemyArchetype.GroundPatrol;
    public EnemyRespawnPolicy respawnPolicy = EnemyRespawnPolicy.RespawnableMob;
    [Tooltip("Unique ID required for OneTimeKill bosses to stay dead and unlock BossGates across reloads.")]
    public string persistentId;

    public EnemyArchetype EffectiveArchetype => presetConfig != null ? presetConfig.archetype : preset;
    public EnemyRespawnPolicy EffectiveRespawnPolicy => presetConfig != null ? presetConfig.respawnPolicy : respawnPolicy;
    public string EffectivePersistentId => !string.IsNullOrEmpty(persistentId)
        ? persistentId
        : $"{gameObject.scene.name}_{name}_{Mathf.RoundToInt(transform.position.x)}_{Mathf.RoundToInt(transform.position.y)}";

    #endregion

    #region Vitals, Posture & Deathblow

    [Header("Vitals & Posture (Sekiro)")]
    public int maxHealth = 100;
    public int maxStun = 100;
    [Min(0f)] public float postureRate = 12f;
    [Min(0f)] public float postureDelay = 1.5f;

    private int currentHealth;
    private int currentStun;
    private float lastStunTime;
    private float postureRemainder;

    public int MaxHealth => presetConfig != null ? presetConfig.maxHealth : maxHealth;
    public int MaxPosture => presetConfig != null ? presetConfig.maxPosture : maxStun;
    public int CurrentHealth => currentHealth;
    public int CurrentPosture => currentStun;

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || currentState == State.dead)
            return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        OnDamaged?.Invoke(amount, currentHealth);

        if (currentHealth <= 0 && currentState != State.executionVulnerable)
            OpenFinisherWindow(5.0f);
    }

    public void TakePostureDamage(int amount)
    {
        if (amount <= 0 || currentState == State.dead || currentState == State.executionVulnerable)
            return;

        currentStun = Mathf.Max(0, currentStun - amount);
        lastStunTime = Time.time;
        postureRemainder = 0f;
        OnPostureChanged?.Invoke(currentStun, MaxPosture);

        if (currentStun <= 0)
            OpenFinisherWindow(4.0f);
    }

    private void RecoverPosture(float dt)
    {
        float delay = presetConfig != null ? presetConfig.postureDelay : postureDelay;
        float rate = presetConfig != null ? presetConfig.postureRecoveryRate : postureRate;

        if (currentStun >= MaxPosture || currentState == State.executionVulnerable
            || currentState == State.dead || Time.time < lastStunTime + delay)
            return;

        postureRemainder += rate * dt;
        int recovered = Mathf.FloorToInt(postureRemainder);
        if (recovered <= 0) return;

        currentStun = Mathf.Min(MaxPosture, currentStun + recovered);
        postureRemainder -= recovered;
        OnPostureChanged?.Invoke(currentStun, MaxPosture);

        if (currentStun >= MaxPosture)
            postureRemainder = 0f;
    }

    public void OpenFinisherWindow(float duration)
    {
        CancelActiveAttack();
        ResetAnim();
        stateTimer = duration;
        currentState = State.executionVulnerable;
        if (anim != null) anim.SetBool("isStunned", true);
        targetVelocity = Vector2.zero;
        OnFinisherWindowOpened?.Invoke(duration);
    }

    private void TickExecutionVulnerable(float dt)
    {
        targetVelocity = Vector2.zero;
        stateTimer -= dt;
        if (stateTimer > 0f) return;

        // Prevent 0 HP walking-corpse bug if Deathblow window expires
        if (currentHealth <= 0)
        {
            if (EffectiveRespawnPolicy == EnemyRespawnPolicy.RespawnableMob)
            {
                FinalizeDeath();
                return;
            }
            currentHealth = Mathf.Max(1, Mathf.RoundToInt(MaxHealth * 0.15f));
        }

        currentStun = MaxPosture / 2;
        ResetAnim();
        currentState = State.chase;
    }

    public void ExecuteFinisher(int fatalDamage)
    {
        if (currentState != State.executionVulnerable)
            return;

        FinalizeDeath();
    }

    private void FinalizeDeath()
    {
        CancelActiveAttack();
        currentHealth = 0;
        currentStun = 0;
        ResetAnim();
        currentState = State.dead;
        targetVelocity = Vector2.zero;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (anim != null) anim.SetBool("isDead", true);

        if (bodyCollider != null) bodyCollider.enabled = false;
        if (activeHitbox != null) activeHitbox.gameObject.SetActive(false);

        if (EffectiveRespawnPolicy == EnemyRespawnPolicy.OneTimeKill)
            WorldPersistenceRegistry.MarkEnemyDefeated(EffectivePersistentId);

        OnDefeated?.Invoke();
    }

    public void ApplyKnockback(float velocityX, float velocityY, float stunDuration)
    {
        if (currentState == State.dead || currentState == State.executionVulnerable || rb == null)
            return;

        CancelActiveAttack();
        currentState = State.stun;
        stateTimer = Mathf.Max(0f, stunDuration);
        targetVelocity = Vector2.zero;

        ResetAnim();
        if (anim != null) anim.SetBool("isStunned", true);
        rb.linearVelocity = new Vector2(velocityX, velocityY);
    }

    private void TickStun(float dt)
    {
        stateTimer -= dt;
        if (stateTimer <= 0f)
        {
            ResetAnim();
            currentState = State.chase;
        }
    }

    #endregion

    #region Locomotion & Perception

    [Header("Locomotion")]
    public float walkSpeed = 3.0f;
    public float chaseSpeed = 5.5f;
    public float detectionRange = 8.0f;
    public float attackRange = 2.0f;

    [Header("Heavy Jumper & Flying")]
    public Vector2 jumpForce = new Vector2(6.0f, 12.0f);
    public float jumpCooldown = 3.0f;
    public float hoverHeight = 3.5f;
    public float swoopSpeed = 7.0f;

    [Header("Raycast Anchors & Layers")]
    public Transform groundRay;
    public Transform frontRay;
    public LayerMask groundLayer;
    public LayerMask wallLayer;
    public LayerMask playerLayer;

    [Header("Target Memory")]
    public Transform currentTarget;
    public float targetMemoryDuration = 5.0f;
    private float targetLostTimer;

    private float WalkSpeed => presetConfig != null ? presetConfig.walkSpeed : walkSpeed;
    private float ChaseSpeed => presetConfig != null ? presetConfig.chaseSpeed : chaseSpeed;
    private float DetectionRange => presetConfig != null ? presetConfig.detectionRange : detectionRange;

    private void UpdateTargetLockOn(float dt)
    {
        Vector2 eyePos = frontRay != null ? (Vector2)frontRay.position : (Vector2)transform.position + Vector2.up * 0.8f;
        float facingDir = Mathf.Sign(transform.localScale.x);
        RaycastHit2D hit = Physics2D.Raycast(eyePos, Vector2.right * facingDir, DetectionRange, playerLayer | wallLayer);

        if (hit.collider != null && ((1 << hit.collider.gameObject.layer) & wallLayer) == 0)
        {
            if (currentTarget == null)
                currentTarget = hit.transform;
            else if (currentTarget != hit.transform)
            {
                _attributes lockedAttr = currentTarget.GetComponentInParent<_attributes>();
                if (lockedAttr != null && lockedAttr.CurrentHealth <= 0)
                    currentTarget = hit.transform;
            }
            targetLostTimer = presetConfig != null ? presetConfig.targetMemoryDuration : targetMemoryDuration;
        }
        else if (currentTarget != null)
        {
            targetLostTimer -= dt;
            if (targetLostTimer <= 0f)
                currentTarget = null;
        }

        if (currentTarget != null)
        {
            _attributes targetAttr = currentTarget.GetComponentInParent<_attributes>();
            if (targetAttr != null && targetAttr.CurrentHealth <= 0)
                currentTarget = null;
        }
    }

    private bool HasLedgeAhead()
    {
        if (groundRay == null) return true;
        return Physics2D.Raycast(groundRay.position, Vector2.down, 2.0f, groundLayer);
    }

    private bool PathBlockedByWall()
    {
        if (frontRay == null) return false;
        return Physics2D.Raycast(frontRay.position, Vector2.right * Mathf.Sign(transform.localScale.x), 1.0f, wallLayer | groundLayer);
    }

    private void TickIdle(float dt)
    {
        targetVelocity = Vector2.zero;
        stateTimer -= dt;

        if (currentTarget != null)
        {
            currentState = State.chase;
            return;
        }

        if (EffectiveArchetype == EnemyArchetype.StationaryTurret)
            return;

        if (stateTimer <= 0f)
        {
            transform.localScale = new Vector3(transform.localScale.x * -1f, transform.localScale.y, 1f);
            currentState = State.patrol;
        }
    }

    private void TickPatrol(float dt)
    {
        if (currentTarget != null)
        {
            currentState = State.chase;
            return;
        }

        if (EffectiveArchetype == EnemyArchetype.StationaryTurret)
        {
            currentState = State.idle;
            return;
        }

        if (!isFlying && (!HasLedgeAhead() || PathBlockedByWall()))
        {
            stateTimer = 2.0f;
            targetVelocity.x = 0f;
            currentState = State.idle;
            return;
        }

        targetVelocity.x = WalkSpeed * Mathf.Sign(transform.localScale.x);
    }

    private void TickChase(float dt)
    {
        if (currentTarget == null)
        {
            currentState = EffectiveArchetype == EnemyArchetype.StationaryTurret ? State.idle : State.patrol;
            return;
        }

        float dirToTarget = Mathf.Sign(currentTarget.position.x - transform.position.x);
        float distToTarget = Vector2.Distance(transform.position, currentTarget.position);

        if (dirToTarget != 0f)
            transform.localScale = new Vector3(dirToTarget, transform.localScale.y, 1f);

        if (EffectiveCanHeal && ShouldHeal(distToTarget))
        {
            StartHealing();
            return;
        }

        SteerTowardTarget(dt, dirToTarget);

        if (distToTarget <= GetMaxAvailableAttackRange())
            TryInitiateAttack(distToTarget);
    }

    private void SteerTowardTarget(float dt, float dirToTarget)
    {
        EnemyArchetype arch = EffectiveArchetype;
        if (arch == EnemyArchetype.StationaryTurret)
        {
            targetVelocity = Vector2.zero;
        }
        else if (arch == EnemyArchetype.HeavyJumper)
        {
            Vector2 jf = presetConfig != null ? presetConfig.jumpForce : jumpForce;
            float jcd = presetConfig != null ? presetConfig.jumpCooldown : jumpCooldown;
            jumpTimer -= dt;
            if (jumpTimer <= 0f && HasLedgeAhead() && rb != null)
            {
                jumpTimer = jcd;
                rb.linearVelocity = new Vector2(dirToTarget * jf.x, jf.y);
            }
        }
        else if (isFlying && rb != null)
        {
            float hh = presetConfig != null ? presetConfig.hoverHeight : hoverHeight;
            Vector2 hoverTarget = (Vector2)currentTarget.position + Vector2.up * hh;
            targetVelocity = Vector2.MoveTowards(rb.linearVelocity, (hoverTarget - (Vector2)transform.position).normalized * ChaseSpeed, 10f * dt);
        }
        else
        {
            targetVelocity.x = HasLedgeAhead() ? ChaseSpeed * dirToTarget : 0f;
        }
    }

    #endregion

    #region Composable Attacks & Telegraph

    [Header("Legacy Fallback Attacks (Used Only When No Attack Modules Attached)")]
    public EnemyAttack activeHitbox;
    public EnemyAttackData[] attacks = new EnemyAttackData[]
    {
        new EnemyAttackData()
    };

    private EnemyAttackPlan activePlan;
    private EnemyAttackData activeLegacyAttack;
    private bool usingModularAttack;

    private float GetMaxAvailableAttackRange()
    {
        float maxRange = attackRange;
        if (attackModules != null && attackModules.Length > 0)
        {
            for (int i = 0; i < attackModules.Length; i++)
                maxRange = Mathf.Max(maxRange, attackModules[i].GetMaxAttackRange(currentPhase));
            return maxRange;
        }

        for (int i = 0; i < attacks.Length; i++)
        {
            if (attacks[i].minPhaseRequired <= currentPhase && attacks[i].attackRange > maxRange)
                maxRange = attacks[i].attackRange;
        }
        return maxRange;
    }

    private void TryInitiateAttack(float distToTarget)
    {
        if (attackModules != null && attackModules.Length > 0)
        {
            for (int i = 0; i < attackModules.Length; i++)
            {
                if (attackModules[i].TrySelectAttack(this, currentTarget, distToTarget, currentPhase, out EnemyAttackPlan plan))
                {
                    BeginModularTelegraph(plan);
                    return;
                }
            }
            return;
        }

        TryInitiateLegacyAttack(distToTarget);
    }

    private void BeginModularTelegraph(in EnemyAttackPlan plan)
    {
        usingModularAttack = true;
        activePlan = plan;
        currentState = State.telegraph;
        stateTimer = Mathf.Max(0f, plan.telegraphDuration);
        targetVelocity = Vector2.zero;
        forcedVelocityActive = false;

        plan.module.OnTelegraphBegin(this, in plan);
        OnTelegraphStarted?.Invoke(plan);
    }

    private void TryInitiateLegacyAttack(float distToTarget)
    {
        EnemyAttackData chosen = null;
        for (int i = 0; i < attacks.Length; i++)
        {
            EnemyAttackData atk = attacks[i];
            if (atk.minPhaseRequired <= currentPhase
                && distToTarget <= atk.attackRange
                && Time.time >= atk.lastUsedTime + atk.cooldown)
            {
                chosen = atk;
                break;
            }
        }
        if (chosen == null) return;

        usingModularAttack = false;
        activeLegacyAttack = chosen;
        currentState = State.telegraph;
        stateTimer = Mathf.Max(0f, chosen.telegraphDuration);
        targetVelocity = Vector2.zero;
        OnTelegraphStarted?.Invoke(new EnemyAttackPlan
        {
            animationTrigger = chosen.animationTrigger,
            telegraphDuration = chosen.telegraphDuration,
            isParryable = true
        });
    }

    private void TickTelegraph(float dt)
    {
        targetVelocity.x = 0f;
        stateTimer -= dt;
        if (stateTimer > 0f) return;

        currentState = State.attack;
        if (usingModularAttack && activePlan.module != null)
        {
            stateTimer = Mathf.Max(0.1f, activePlan.activeDuration);
            activePlan.module.OnAttackExecute(this, currentTarget, in activePlan);
        }
        else if (activeLegacyAttack != null)
        {
            activeLegacyAttack.lastUsedTime = Time.time;
            stateTimer = activeLegacyAttack.cooldown * 0.5f;
            if (activeHitbox != null)
                activeHitbox.BeginSwing(activeLegacyAttack.damage, activeLegacyAttack.knockbackX, activeLegacyAttack.knockbackY, activeLegacyAttack.parrySelfDamage);
            ResetAnim();
            TriggerAnimator(activeLegacyAttack.animationTrigger);
        }
        else
        {
            currentState = State.chase;
        }
    }

    private void TickAttack(float dt)
    {
        if (!forcedVelocityActive)
            targetVelocity.x = 0f;

        if (forcedVelocityActive && PathBlockedByWall())
            targetVelocity.x = 0f;

        stateTimer -= dt;
        if (stateTimer <= 0f)
        {
            CancelActiveAttack();
            currentState = State.chase;
        }
    }

    private void CancelActiveAttack()
    {
        forcedVelocityActive = false;
        if (usingModularAttack && activePlan.module != null)
        {
            activePlan.module.OnAttackCancelled(this);
            activePlan = default;
        }
        usingModularAttack = false;
        activeLegacyAttack = null;
    }

    #endregion

    #region Boss Phases & Self-Healing

    [Header("Boss Phases & Transitions")]
    public int totalPhases = 1;
    public int currentPhase = 1;
    [Range(0.1f, 0.9f)] public float phase2HpThreshold = 0.5f;

    [Header("Self-Healing (Optional)")]
    public bool canHeal = false;
    public int healAmount = 25;
    public float healCooldown = 15.0f;
    [Range(0.1f, 0.9f)] public float healHpThreshold = 0.35f;
    private float lastHealTime = -100f;

    private bool EffectiveCanHeal => presetConfig != null ? presetConfig.canHeal : canHeal;

    private void CheckPhaseProgression()
    {
        int phases = presetConfig != null ? presetConfig.totalPhases : totalPhases;
        float threshold = presetConfig != null ? presetConfig.phase2HpThreshold : phase2HpThreshold;

        if (phases > 1 && currentPhase == 1 && currentHealth > 0 && currentHealth <= MaxHealth * threshold)
        {
            CancelActiveAttack();
            currentPhase = 2;
            currentState = State.phaseTransition;
            stateTimer = 2.0f;
            currentStun = MaxPosture;
            targetVelocity = Vector2.zero;

            ResetAnim();
            TriggerAnimator("PhaseTransition");
            OnPhaseChanged?.Invoke(currentPhase);
        }
    }

    private void TickPhaseTransition(float dt)
    {
        targetVelocity = Vector2.zero;
        stateTimer -= dt;
        if (stateTimer <= 0f)
            currentState = State.chase;
    }

    private bool ShouldHeal(float distToTarget)
    {
        float hpThresh = presetConfig != null ? presetConfig.healHpThreshold : healHpThreshold;
        float cd = presetConfig != null ? presetConfig.healCooldown : healCooldown;

        return currentHealth <= MaxHealth * hpThresh
            && Time.time >= lastHealTime + cd
            && distToTarget >= attackRange * 2f;
    }

    private void StartHealing()
    {
        CancelActiveAttack();
        currentState = State.healing;
        stateTimer = 2.0f;
        lastHealTime = Time.time;
        targetVelocity = Vector2.zero;

        ResetAnim();
        TriggerAnimator("Heal");
    }

    private void TickHealing(float dt)
    {
        targetVelocity = Vector2.zero;
        stateTimer -= dt;
        if (stateTimer <= 0f)
        {
            int amt = presetConfig != null ? presetConfig.healAmount : healAmount;
            currentHealth = Mathf.Min(MaxHealth, currentHealth + amt);
            currentState = State.chase;
        }
    }

    private void ResetAnim()
    {
        if (anim == null) return;
        anim.SetBool("isStunned", false);
        anim.SetBool("isDead", false);
    }

    #endregion
}
