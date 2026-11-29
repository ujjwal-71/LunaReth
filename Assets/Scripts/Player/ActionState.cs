using UnityEngine;

/// <summary>
/// Manages player combat actions: light/heavy combos, guard/deflect timing with anti-spam,
/// Combat Arts via AnimatorOverrideController, and Sekiro Deathblow finishers.
/// Variables are grouped directly above the feature methods that use them.
/// </summary>
public class ActionState : MonoBehaviour
{
    #region Shared Components & Core Loop

    private Animator anim;
    private MasterState masterState;
    private _attributes attributes;
    private PlayerInputHandler playerInput;
    private PlayerAttack[] playerAttacks = new PlayerAttack[0];

    public event System.Action OnLightAttackStarted;
    public event System.Action OnHeavyAttackStarted;
    public event System.Action OnCombatArtStarted;
    public event System.Action OnFinisherExecuted;

    /// <summary>
    /// True when player is mid-swing or actively guarding.
    /// </summary>
    public bool IsActing => (anim != null) && (anim.GetInteger("AttackIndex") > 0 || anim.GetBool("isGUARDING"));

    private void Awake()
    {
        anim = GetComponent<Animator>();
        masterState = GetComponent<MasterState>();
        attributes = GetComponent<_attributes>();
        playerInput = GetComponent<PlayerInputHandler>();
        playerAttacks = GetComponentsInChildren<PlayerAttack>(true);

        overrideController = new AnimatorOverrideController(anim.runtimeAnimatorController);
        anim.runtimeAnimatorController = overrideController;
    }

    private void Update()
    {
        if (playerInput == null)
            return;

        UpdateInputBuffers();

        if (!masterState.CanAct)
        {
            CancelComboOnLockout();
            return;
        }

        HandleGuard();
        HandleAttack();
        HandleCombatArt();

        ResetComboIfFinished();
        SyncActingAnimations();
    }

    private void UpdateInputBuffers()
    {
        if (attackBufferTimer > 0f)
            attackBufferTimer -= Time.deltaTime;

        if (guardBufferTimer > 0f)
            guardBufferTimer -= Time.deltaTime;

        if (playerInput.AttackPressed)
            attackBufferTimer = inputBufferDuration;

        if (playerInput.GuardPressed)
            guardBufferTimer = inputBufferDuration;
    }

    private void CancelComboOnLockout()
    {
        if (comboStep > 0 && !isCharging)
        {
            comboStep = 0;
            anim.SetInteger("AttackIndex", 0);
        }
    }

    private void SyncActingAnimations()
    {
        if (!IsActing) return;
        anim.SetBool("isRUNNING", false);
        anim.SetBool("isJUMPING", false);
        anim.SetBool("isFALLING", false);
    }

    #endregion

    #region Defense & Deflect

    [Header("Defense & Deflect")]
    [Tooltip("Time window in seconds after pressing Guard that counts as a Perfect Deflect.")]
    public float perfectDeflectWindow = 0.2f;

    private const float MinDeflectWindowFloor = 0.08f;
    private const float GuardSpamThreshold = 0.35f;
    private const float GuardSpamResetDelay = 0.5f;

    private float guardStartTime = -100f;
    private float lastGuardPressTime = -100f;
    private int guardSpamCount = 0;
    private float guardBufferTimer = 0f;

    public bool IsInParryWindow
    {
        get
        {
            if (anim == null || !anim.GetBool("isGUARDING")) return false;

            // Smooth Sekiro anti-spam window decay while maintaining a playable minimum floor
            float activeWindow = guardSpamCount == 0
                ? perfectDeflectWindow
                : (guardSpamCount == 1
                    ? Mathf.Max(MinDeflectWindowFloor, perfectDeflectWindow * 0.55f)
                    : MinDeflectWindowFloor);

            return Time.time <= guardStartTime + activeWindow;
        }
    }

    public void OnSuccessfulDeflect()
    {
        guardSpamCount = 0;
    }

    private void HandleGuard()
    {
        // Sekiro Attack Feint / Startup Cancel
        bool isAttacking = anim.GetInteger("AttackIndex") > 0;
        bool canFeint = isAttacking && (Time.time <= lastAttackTime + attackCancelWindow);

        if ((playerInput.GuardPressed || guardBufferTimer > 0f) && canFeint)
        {
            comboStep = 0;
            isCharging = false;
            currentChargeTime = 0f;
            anim.SetInteger("AttackIndex", 0);
            guardBufferTimer = 0f;
            TriggerGuardPress(isFeint: true);
        }
        else if (playerInput.GuardPressed)
        {
            guardBufferTimer = 0f;
            TriggerGuardPress(isFeint: false);
        }

        if (playerInput.GuardHeld)
        {
            if (!anim.GetBool("isGUARDING") && anim.GetInteger("AttackIndex") == 0)
            {
                anim.SetInteger("GuardStance", Random.Range(1, 3));
                anim.SetBool("isGUARDING", true);
            }
        }
        else if (anim.GetBool("isGUARDING"))
        {
            anim.SetBool("isGUARDING", false);
            anim.SetInteger("GuardStance", 0);
        }
    }

    private void TriggerGuardPress(bool isFeint)
    {
        if (Time.time < lastGuardPressTime + GuardSpamThreshold)
            guardSpamCount++;
        else if (!isFeint && Time.time >= lastGuardPressTime + GuardSpamResetDelay)
            guardSpamCount = 0;

        lastGuardPressTime = Time.time;
        guardStartTime = Time.time;
    }

    #endregion

    #region Attacks & Combos

    [Header("Attacks & Combos")]
    [Tooltip("Duration (in seconds) the Attack button must be held to trigger Heavy Attack instead of Light Attack.")]
    public float heavyChargeDuration = 0.5f;
    [Tooltip("Window at start of an attack (in seconds) where pressing Guard cancels the swing into a Deflect.")]
    public float attackCancelWindow = 0.18f;
    [Tooltip("Input buffer window (in seconds) to queue attacks or guards during recovery.")]
    public float inputBufferDuration = 0.15f;
    [Tooltip("Idle duration (in seconds) after swinging before combo sequence resets back to step 1.")]
    public float comboResetTimeout = 1.0f;

    private float lastAttackTime;
    private int comboStep = 0;
    private float currentChargeTime = 0f;
    private bool isCharging = false;
    private float attackBufferTimer = 0f;

    private void HandleAttack()
    {
        if (anim.GetBool("isGUARDING"))
            return;

        if (playerInput.AttackPressed || attackBufferTimer > 0f)
        {
            if (TryFinisher())
            {
                attackBufferTimer = 0f;
                return;
            }
        }

        if (playerInput.AttackPressed)
        {
            isCharging = true;
            currentChargeTime = 0f;
        }

        if (playerInput.AttackHeld && isCharging)
            currentChargeTime += Time.deltaTime;

        if (playerInput.AttackReleased && isCharging)
        {
            isCharging = false;
            if (currentChargeTime >= heavyChargeDuration)
                PerformHeavyAttack();
            else
                PerformLightAttack();

            attackBufferTimer = 0f;
            currentChargeTime = 0f;
        }
        else if (attackBufferTimer > 0f && comboStep == 0 && !isCharging)
        {
            attackBufferTimer = 0f;
            PerformLightAttack();
        }
    }

    private void PerformLightAttack()
    {
        ResetHitTargets();
        lastAttackTime = Time.time;

        comboStep = comboStep == 1 ? 2 : 1;
        anim.SetInteger("AttackIndex", comboStep);
        OnLightAttackStarted?.Invoke();
    }

    private void PerformHeavyAttack()
    {
        ResetHitTargets();
        comboStep = 3;
        anim.SetInteger("AttackIndex", comboStep);
        lastAttackTime = Time.time;
        OnHeavyAttackStarted?.Invoke();
    }

    private void ResetHitTargets()
    {
        if (playerAttacks.Length == 0)
            playerAttacks = GetComponentsInChildren<PlayerAttack>(true);

        for (int i = 0; i < playerAttacks.Length; i++)
            playerAttacks[i].ResetHitTargets();
    }

    private void ResetComboIfFinished()
    {
        if (comboStep == 0 || isCharging)
            return;

        AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
        bool isAttackState = state.IsName("Attack1") || state.IsName("Attack2") || state.IsName("HeavyAttack") || state.IsName("ActiveCombatArt");

        if ((isAttackState && state.normalizedTime >= 1.0f && !anim.IsInTransition(0)) ||
            Time.time > lastAttackTime + comboResetTimeout)
        {
            comboStep = 0;
            anim.SetInteger("AttackIndex", 0);
        }
    }

    #endregion

    #region Deathblow Execution

    [Header("Deathblow Execution")]
    public float executionRange = 2f;
    public int finisherDamage = 999;

    private const float FinisherOffset = 0.8f;
    private static readonly Collider2D[] _finisherOverlapBuffer = new Collider2D[16];

    private bool TryFinisher()
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;
        int hitCount = Physics2D.OverlapCircle(transform.position, executionRange, filter, _finisherOverlapBuffer);

        try
        {
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = _finisherOverlapBuffer[i];
                if (col == null) continue;

                EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || !enemy.CanBeFinished)
                    continue;

                float direction = Mathf.Sign(enemy.transform.position.x - transform.position.x);
                if (direction == 0f) direction = 1f;

                transform.localScale = new Vector3(direction, 1f, 1f);

                Vector3 targetSnapPos = enemy.transform.position - new Vector3(direction * FinisherOffset, 0f, 0f);
                targetSnapPos.y = transform.position.y;
                transform.position = targetSnapPos;

                anim.SetTrigger("specialAttack");
                enemy.ExecuteFinisher(finisherDamage);
                OnFinisherExecuted?.Invoke();

                attributes.TakeDamage(0, Vector2.zero, 0f);

                PlayerAttack attack = GetComponentInChildren<PlayerAttack>();
                if (attack != null)
                    StartCoroutine(attack.HitPause(0.12f));

                return true;
            }
        }
        finally
        {
            System.Array.Clear(_finisherOverlapBuffer, 0, hitCount);
        }

        return false;
    }

    #endregion

    #region Combat Arts

    [Header("Combat Arts")]
    public AnimationClip equippedCombatArt;
    public int combatArtSpiritCost = 5;

    private AnimatorOverrideController overrideController;

    private void HandleCombatArt()
    {
        if (playerInput.GuardHeld && playerInput.AttackPressed)
        {
            if (attributes.currentSpirit >= combatArtSpiritCost)
            {
                attributes.UseSpirit(combatArtSpiritCost);
                ResetHitTargets();
                SetCombatArt();
                anim.SetTrigger("TriggerCombatArt");
                OnCombatArtStarted?.Invoke();

                comboStep = 0;
                anim.SetInteger("AttackIndex", 0);
            }
        }
    }

    public void SetCombatArt()
    {
        overrideController["CombatArtPlaceholder"] = equippedCombatArt;
    }

    #endregion
}
