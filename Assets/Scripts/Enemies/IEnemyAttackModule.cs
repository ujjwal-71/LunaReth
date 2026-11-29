using UnityEngine;

/// <summary>
/// Value-type description of a prepared attack selected from a composable enemy attack module.
/// Zero-GC: passed by value/out without heap allocations.
/// </summary>
public struct EnemyAttackPlan
{
    public IEnemyAttackModule module;
    public int moveIndex;
    public string animationTrigger;
    public float telegraphDuration;
    public float activeDuration;
    public float cooldown;
    public bool lockHorizontalMovement;
    public bool isParryable;
    public bool isPerilous;
}

/// <summary>
/// Composable attack capability interface. Attach one, two, or all three modules
/// (Melee, Projectile, Contact/Rush) on any enemy alongside EnemyBase.
/// </summary>
public interface IEnemyAttackModule
{
    int Priority { get; }
    float GetMaxAttackRange(int currentPhase);
    bool TrySelectAttack(EnemyBase owner, Transform target, float distToTarget, int currentPhase, out EnemyAttackPlan plan);
    void OnTelegraphBegin(EnemyBase owner, in EnemyAttackPlan plan);
    void OnAttackExecute(EnemyBase owner, Transform target, in EnemyAttackPlan plan);
    void OnAttackCancelled(EnemyBase owner);
}
