using System;
using UnityEngine;

/// <summary>
/// Composable Projectile Attack module (bow, kunai, darts, fireballs).
/// Uses a pre-warmed Zero-GC pool and supports Linear or Parabolic aim + Sekiro deflection.
/// </summary>
[RequireComponent(typeof(EnemyBase))]
public class EnemyProjectileModule : MonoBehaviour, IEnemyAttackModule
{
    public enum AimMode
    {
        Linear,
        Parabolic
    }

    [Serializable]
    public class ProjectileMove
    {
        public string animationTrigger = "Attack1";
        [Min(0.5f)] public float attackRange = 12f;
        [Min(0.5f)] public float minPreferredRange = 2.5f;
        [Min(0f)] public float telegraphDuration = 0.35f;
        [Min(0.1f)] public float activeDuration = 0.4f;
        [Min(0.2f)] public float cooldown = 2.5f;
        [Min(1)] public int minPhaseRequired = 1;

        [Header("Ballistics")]
        public AimMode aimMode = AimMode.Linear;
        [Min(1f)] public float projectileSpeed = 16f;
        public float parabolicGravityScale = 2.0f;
        [Min(0)] public int damage = 12;
        public Vector2 knockback = new Vector2(5f, 2f);
        public bool reflectOnDeflect = true;
        public int parryReflectPostureDamage = 20;
        [Min(1)] public int burstCount = 1;
        public float spreadAngleStep = 8f;

        [HideInInspector] public float lastUsedTime = -100f;
    }

    #region Shared Configuration & Pool Lifecycle

    [Header("Projectile Pool")]
    [Tooltip("Prefab with EnemyProjectile.cs attached.")]
    public EnemyProjectile projectilePrefab;
    [Tooltip("Fire point transform. Falls back to enemy front chest if unassigned.")]
    public Transform muzzlePoint;
    public LayerMask blockingLayers;
    [Range(2, 24)] public int poolSize = 8;
    public int modulePriority = 5;

    [Header("Ranged Moves")]
    public ProjectileMove[] moves = new ProjectileMove[]
    {
        new ProjectileMove()
    };

    private EnemyProjectile[] pool;
    private int poolCursor;
    private GameObject poolContainer;
    private static readonly int[] _validIndicesBuffer = new int[16];

    public int Priority => modulePriority;

    private void Awake()
    {
        WarmPool();
    }

    private void OnDestroy()
    {
        if (poolContainer != null)
            Destroy(poolContainer);
    }

    private void WarmPool()
    {
        if (projectilePrefab == null || pool != null) return;

        poolContainer = new GameObject($"{name}_ProjectilePool");
        pool = new EnemyProjectile[poolSize];

        for (int i = 0; i < poolSize; i++)
        {
            EnemyProjectile p = Instantiate(projectilePrefab, poolContainer.transform);
            p.gameObject.SetActive(false);
            pool[i] = p;
        }
    }

    #endregion

    #region Selection & Firing

    public float GetMaxAttackRange(int currentPhase)
    {
        float max = 0f;
        if (moves == null || projectilePrefab == null) return max;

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
        if (projectilePrefab == null || moves == null || moves.Length == 0)
            return false;

        int validCount = 0;
        for (int i = 0; i < moves.Length && validCount < _validIndicesBuffer.Length; i++)
        {
            ProjectileMove m = moves[i];
            if (m != null
                && m.minPhaseRequired <= currentPhase
                && distToTarget <= m.attackRange
                && distToTarget >= m.minPreferredRange
                && Time.time >= m.lastUsedTime + m.cooldown)
            {
                _validIndicesBuffer[validCount++] = i;
            }
        }

        if (validCount == 0)
            return false;

        int chosenIndex = _validIndicesBuffer[UnityEngine.Random.Range(0, validCount)];
        ProjectileMove chosen = moves[chosenIndex];

        plan = new EnemyAttackPlan
        {
            module = this,
            moveIndex = chosenIndex,
            animationTrigger = chosen.animationTrigger,
            telegraphDuration = chosen.telegraphDuration,
            activeDuration = chosen.activeDuration,
            cooldown = chosen.cooldown,
            lockHorizontalMovement = true,
            isParryable = chosen.reflectOnDeflect,
            isPerilous = false
        };
        return true;
    }

    public void OnTelegraphBegin(EnemyBase owner, in EnemyAttackPlan plan) { }

    public void OnAttackExecute(EnemyBase owner, Transform target, in EnemyAttackPlan plan)
    {
        if (moves == null || plan.moveIndex < 0 || plan.moveIndex >= moves.Length)
            return;

        ProjectileMove move = moves[plan.moveIndex];
        move.lastUsedTime = Time.time;

        owner.TriggerAnimator(move.animationTrigger);

        if (pool == null) WarmPool();
        if (pool == null) return;

        Vector2 origin = muzzlePoint != null
            ? (Vector2)muzzlePoint.position
            : (Vector2)owner.transform.position + new Vector2(Mathf.Sign(owner.transform.localScale.x) * 0.6f, 0.5f);

        Vector2 baseVel = ComputeLaunchVelocity(origin, owner, target, move);
        float baseAngle = Mathf.Atan2(baseVel.y, baseVel.x) * Mathf.Rad2Deg;
        float speedMag = baseVel.magnitude;
        float gravScale = move.aimMode == AimMode.Parabolic ? move.parabolicGravityScale : 0f;

        int count = Mathf.Max(1, move.burstCount);
        float startAngle = baseAngle - (count - 1) * 0.5f * move.spreadAngleStep;

        LayerMask mask = blockingLayers.value != 0 ? blockingLayers : (owner.groundLayer | owner.wallLayer);

        for (int i = 0; i < count; i++)
        {
            float rad = (startAngle + i * move.spreadAngleStep) * Mathf.Deg2Rad;
            Vector2 shotVel = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * speedMag;

            EnemyProjectile proj = AcquirePooledProjectile();
            if (proj != null)
            {
                proj.Launch(
                    owner.gameObject,
                    origin,
                    shotVel,
                    gravScale,
                    move.damage,
                    move.knockback,
                    move.parryReflectPostureDamage,
                    move.reflectOnDeflect,
                    4.0f,
                    mask);
            }
        }
    }

    public void OnAttackCancelled(EnemyBase owner) { }

    private Vector2 ComputeLaunchVelocity(Vector2 origin, EnemyBase owner, Transform target, ProjectileMove move)
    {
        Vector2 dir = target != null
            ? ((Vector2)target.position - origin).normalized
            : new Vector2(Mathf.Sign(owner.transform.localScale.x), 0f);

        if (move.aimMode == AimMode.Linear || target == null)
            return dir * move.projectileSpeed;

        // Parabolic gravity compensation so arrows arc naturally toward target X/Y
        Vector2 delta = (Vector2)target.position - origin;
        float speed = Mathf.Max(2f, move.projectileSpeed);
        float flightTime = Mathf.Clamp(Mathf.Abs(delta.x) / speed, 0.1f, 1.8f);
        float gravity = Mathf.Abs(Physics2D.gravity.y) * move.parabolicGravityScale;

        float vx = delta.x / flightTime;
        float vy = (delta.y + 0.5f * gravity * flightTime * flightTime) / flightTime;
        return new Vector2(vx, vy);
    }

    private EnemyProjectile AcquirePooledProjectile()
    {
        if (pool == null || pool.Length == 0) return null;

        for (int i = 0; i < pool.Length; i++)
        {
            int idx = (poolCursor + i) % pool.Length;
            if (pool[idx] != null && !pool[idx].gameObject.activeSelf)
            {
                poolCursor = (idx + 1) % pool.Length;
                return pool[idx];
            }
        }

        EnemyProjectile recycled = pool[poolCursor];
        poolCursor = (poolCursor + 1) % pool.Length;
        return recycled;
    }

    #endregion
}
