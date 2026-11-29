using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles hits from the player's active attack collider (attached to the weapon hitbox child).
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private MasterState playerState;
    private readonly Dictionary<EnemyBase, HashSet<Collider2D>> hitsByEnemy =
        new Dictionary<EnemyBase, HashSet<Collider2D>>();

    public event System.Action<Vector2> OnAttackHitLanded;

    private void Awake()
    {
        playerState = GetComponentInParent<MasterState>();
    }

    private void OnTriggerEnter2D(Collider2D targetCollider) => TryHit(targetCollider);

    private void OnTriggerStay2D(Collider2D targetCollider) => TryHit(targetCollider);

    private void OnTriggerExit2D(Collider2D targetCollider)
    {
        EnemyBase enemy = targetCollider.GetComponentInParent<EnemyBase>();
        if (enemy == null || !hitsByEnemy.TryGetValue(enemy, out HashSet<Collider2D> hits))
            return;

        hits.Remove(targetCollider);
        if (hits.Count == 0)
            hitsByEnemy.Remove(enemy);
    }

    private void OnDisable()
    {
        hitsByEnemy.Clear();
        ResetTimeScale();
    }

    private void OnDestroy()
    {
        ResetTimeScale();
    }

    public void ResetHitTargets()
    {
        hitsByEnemy.Clear();
    }

    #endregion

    #region Damage & Knockback Resolution

    [Header("Damage")]
    public int attackDamage = 10;
    public int postureDamage = 10;

    [Header("Impulse & Feel")]
    public float enemyKnockbackX = 5f;
    public float enemyKnockbackY = 2f;
    public float playerRecoilX = 2f;

    private const float EnemyHitstun = 0.15f;
    private const float PlayerRecoilY = 0f;

    private void TryHit(Collider2D targetCollider)
    {
        EnemyBase enemy = targetCollider.GetComponentInParent<EnemyBase>();
        if (enemy == null)
            return;

        if (!hitsByEnemy.TryGetValue(enemy, out HashSet<Collider2D> hits))
        {
            hits = new HashSet<Collider2D>();
            hitsByEnemy.Add(enemy, hits);
        }

        if (!hits.Add(targetCollider) || hits.Count > 1)
            return;

        ApplyHit(enemy);
    }

    private void ApplyHit(EnemyBase enemy)
    {
        if (enemy == null)
            return;

        enemy.TakeDamage(attackDamage);
        enemy.TakePostureDamage(postureDamage);
        OnAttackHitLanded?.Invoke(enemy.transform.position);

        float enemyDirection = Mathf.Sign(enemy.transform.position.x - playerState.transform.position.x);
        if (enemyDirection == 0f)
            enemyDirection = 1f;

        enemy.ApplyKnockback(enemyDirection * enemyKnockbackX, enemyKnockbackY, EnemyHitstun);
        playerState.ApplyRecoil(-enemyDirection * playerRecoilX, PlayerRecoilY);

        ApplySoftSeparation(enemy, enemyDirection);
        StartCoroutine(HitPause(hitPauseDuration));
    }

    private void ApplySoftSeparation(EnemyBase enemy, float enemyDirection)
    {
        float distance = Mathf.Abs(enemy.transform.position.x - playerState.transform.position.x);
        if (distance < 0.8f)
        {
            float push = (0.8f - distance) * 0.5f;
            enemy.transform.position += new Vector3(enemyDirection * push, 0f, 0f);
        }
    }

    #endregion

    #region Hit Pause

    [Header("Hit Freeze")]
    public float hitPauseDuration = 0.05f;

    private static int activeHitPauses;

    public static void ResetTimeScale()
    {
        activeHitPauses = 0;
        Time.timeScale = 1f;
    }

    /// <summary>
    /// Briefly slows the action on a confirmed hit using realtime duration.
    /// </summary>
    public IEnumerator HitPause(float duration)
    {
        activeHitPauses++;
        Time.timeScale = 0.1f;

        try
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, duration));
        }
        finally
        {
            activeHitPauses = Mathf.Max(0, activeHitPauses - 1);
            if (activeHitPauses == 0)
                Time.timeScale = 1f;
        }
    }

    #endregion
}
