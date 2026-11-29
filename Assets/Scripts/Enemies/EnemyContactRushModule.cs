using UnityEngine;

/// <summary>
/// Composable Contact & Body-Rush attack module.
/// Enables enemies that actively telegraph, charge/lunge at the player, and deal body-contact damage.
/// Auto-links EnemyContactDamage if present on the GameObject.
/// </summary>
[RequireComponent(typeof(EnemyBase))]
public class EnemyContactRushModule : MonoBehaviour, IEnemyAttackModule
{
    #region Shared Configuration & Core Lifecycle

    [Header("Rush / Charge Attack")]
    [Tooltip("Animator trigger for charge windup/rush (leave empty if enemy slides directly).")]
    public string rushAnimTrigger = "Attack1";
    [Min(1f)] public float triggerRange = 6.5f;
    [Min(0.05f)] public float telegraphDuration = 0.4f;
    [Min(0.1f)] public float rushDuration = 0.55f;
    [Min(2f)] public float rushSpeed = 13f;
    [Min(0.5f)] public float rushCooldown = 3.5f;
    [Min(1)] public int minPhaseRequired = 1;

    [Header("Rush Bonus Contact Damage")]
    public int rushBonusDamage = 8;
    public int modulePriority = 3;

    private EnemyContactDamage contactDamage;
    private float lastRushTime = -100f;
    private float rushDirection;

    public int Priority => modulePriority;

    private void Awake()
    {
        contactDamage = GetComponent<EnemyContactDamage>();
        if (contactDamage == null)
            contactDamage = GetComponentInChildren<EnemyContactDamage>(true);
    }

    #endregion

    #region Selection & Execution

    public float GetMaxAttackRange(int currentPhase)
    {
        return minPhaseRequired <= currentPhase ? triggerRange : 0f;
    }

    public bool TrySelectAttack(EnemyBase owner, Transform target, float distToTarget, int currentPhase, out EnemyAttackPlan plan)
    {
        plan = default;
        if (currentPhase < minPhaseRequired || distToTarget > triggerRange || Time.time < lastRushTime + rushCooldown)
            return false;

        plan = new EnemyAttackPlan
        {
            module = this,
            moveIndex = 0,
            animationTrigger = rushAnimTrigger,
            telegraphDuration = telegraphDuration,
            activeDuration = rushDuration,
            cooldown = rushCooldown,
            lockHorizontalMovement = false, // Rush overrides velocity explicitly
            isParryable = false,
            isPerilous = true
        };
        return true;
    }

    public void OnTelegraphBegin(EnemyBase owner, in EnemyAttackPlan plan)
    {
        // Lock facing toward player before launching forward
        if (owner.currentTarget != null)
        {
            float dir = Mathf.Sign(owner.currentTarget.position.x - owner.transform.position.x);
            rushDirection = dir != 0f ? dir : Mathf.Sign(owner.transform.localScale.x);
        }
        else
        {
            rushDirection = Mathf.Sign(owner.transform.localScale.x);
        }
    }

    public void OnAttackExecute(EnemyBase owner, Transform target, in EnemyAttackPlan plan)
    {
        lastRushTime = Time.time;

        if (contactDamage != null)
            contactDamage.SetRushBonus(rushBonusDamage);

        if (!string.IsNullOrEmpty(rushAnimTrigger))
            owner.TriggerAnimator(rushAnimTrigger);

        owner.SetForcedHorizontalVelocity(rushDirection * rushSpeed);
    }

    public void OnAttackCancelled(EnemyBase owner)
    {
        if (contactDamage != null)
            contactDamage.SetRushBonus(0);
    }

    #endregion
}
