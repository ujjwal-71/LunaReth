using System;
using UnityEngine;

/// <summary>
/// Composable Melee / On-Body Weapon attack module (sword, spear, claws, slam).
/// Attach alongside EnemyBase — works independently or combined with Projectile & ContactRush modules.
/// </summary>
[RequireComponent(typeof(EnemyBase))]
public class EnemyMeleeModule : MonoBehaviour, IEnemyAttackModule
{
    #region Shared Configuration & Interface Lifecycle

    [Serializable]
    public class MeleeMove
    {
        public string animationTrigger = "Attack1";
        [Min(0.2f)] public float attackRange = 2.0f;
        [Min(0f)] public float telegraphDuration = 0.25f;
        [Min(0.1f)] public float activeDuration = 0.45f;
        [Min(0)] public int damage = 15;
        public float knockbackX = 6.0f;
        public float knockbackY = 2.0f;
        [Min(0)] public int parrySelfDamage = 20;
        [Min(0.1f)] public float cooldown = 1.5f;
        [Min(1)] public int minPhaseRequired = 1;
        public bool isPerilous = false;

        [HideInInspector] public float lastUsedTime = -100f;
    }

    [Header("Melee Hitbox & Priority")]
    [Tooltip("Single dynamic hitbox child with EnemyAttack.cs. Auto-found if unassigned.")]
    public EnemyAttack hitbox;
    [Tooltip("Higher priority modules are checked first when multiple attacks are in range.")]
    public int modulePriority = 10;

    [Header("Melee Moves")]
    public MeleeMove[] moves = new MeleeMove[]
    {
        new MeleeMove()
    };

    private static readonly int[] _validIndicesBuffer = new int[16];

    public int Priority => modulePriority;

    private void Awake()
    {
        if (hitbox == null)
            hitbox = GetComponentInChildren<EnemyAttack>(true);
    }

    #endregion

    #region Selection & Execution

    public float GetMaxAttackRange(int currentPhase)
    {
        float max = 0f;
        if (moves == null) return max;

        for (int i = 0; i < moves.Length; i++)
        {
            if (moves[i] != null && moves[i].minPhaseRequired <= currentPhase && moves[i].attackRange > max)
                max = moves[i].attackRange;
        }
        return max;
    }

    public bool TrySelectAttack(EnemyBase owner, Transform target, float distToTarget, int currentPhase, out EnemyAttackPlan plan)
    {
        plan = default;
        if (moves == null || moves.Length == 0)
            return false;

        int validCount = 0;
        for (int i = 0; i < moves.Length && validCount < _validIndicesBuffer.Length; i++)
        {
            MeleeMove m = moves[i];
            if (m != null
                && m.minPhaseRequired <= currentPhase
                && distToTarget <= m.attackRange
                && Time.time >= m.lastUsedTime + m.cooldown)
            {
                _validIndicesBuffer[validCount++] = i;
            }
        }

        if (validCount == 0)
            return false;

        int chosenIndex = _validIndicesBuffer[UnityEngine.Random.Range(0, validCount)];
        MeleeMove chosen = moves[chosenIndex];

        plan = new EnemyAttackPlan
        {
            module = this,
            moveIndex = chosenIndex,
            animationTrigger = chosen.animationTrigger,
            telegraphDuration = chosen.telegraphDuration,
            activeDuration = chosen.activeDuration,
            cooldown = chosen.cooldown,
            lockHorizontalMovement = true,
            isParryable = !chosen.isPerilous,
            isPerilous = chosen.isPerilous
        };
        return true;
    }

    public void OnTelegraphBegin(EnemyBase owner, in EnemyAttackPlan plan)
    {
        // Telegraph visuals/audio handled via EnemyBase.OnTelegraphStarted event
    }

    public void OnAttackExecute(EnemyBase owner, Transform target, in EnemyAttackPlan plan)
    {
        if (moves == null || plan.moveIndex < 0 || plan.moveIndex >= moves.Length)
            return;

        MeleeMove move = moves[plan.moveIndex];
        move.lastUsedTime = Time.time;

        if (hitbox != null)
            hitbox.BeginSwing(move.damage, move.knockbackX, move.knockbackY, move.parrySelfDamage);

        owner.TriggerAnimator(move.animationTrigger);
    }

    public void OnAttackCancelled(EnemyBase owner)
    {
        // Animation state reset is handled by EnemyBase
    }

    #endregion
}
