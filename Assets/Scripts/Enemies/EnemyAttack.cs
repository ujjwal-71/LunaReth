using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Attached to an Enemy's single AttackHitbox child GameObject.
/// Keyframed on/off in attack animations; dynamically configured per swing by EnemyMeleeModule / EnemyBase.
/// </summary>
public class EnemyAttack : MonoBehaviour
{
    #region Shared Components & Lifecycle

    private EnemyBase ownerEnemy;
    private bool hasResolvedSwing;

    private void Awake()
    {
        ownerEnemy = GetComponentInParent<EnemyBase>();
    }

    private void OnEnable()
    {
        hasResolvedSwing = false;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryResolveHit(other);

    private void OnTriggerStay2D(Collider2D other) => TryResolveHit(other);

    #endregion

    #region Hitbox Stats & Deflect Resolution

    [Header("Active Attack Stats")]
    public int attackPower = 10;
    public float knockbackForceX = 8f;
    public float knockbackForceY = 3f;

    [Header("Parry Reaction")]
    [FormerlySerializedAs("stunPowerToSelfIfParried")]
    public int parryStunDamage = 20;

    /// <summary>
    /// Resets per-swing hit lock and sets active attack numbers before an animation fires.
    /// </summary>
    public void BeginSwing(int damage, float knockX, float knockY, int parryDamage)
    {
        SetAttackStats(damage, knockX, knockY, parryDamage);
        hasResolvedSwing = false;
    }

    public void SetAttackStats(int damage, float knockX, float knockY, int parryDamage)
    {
        attackPower = damage;
        knockbackForceX = knockX;
        knockbackForceY = knockY;
        parryStunDamage = parryDamage;
    }

    private void TryResolveHit(Collider2D other)
    {
        if (hasResolvedSwing || other == null || other.CompareTag("PlayerWeapons"))
            return;

        _attributes player = other.GetComponentInParent<_attributes>();
        if (player == null)
            return;

        float enemyX = ownerEnemy != null ? ownerEnemy.transform.position.x : transform.position.x;
        float pushDirection = Mathf.Sign(player.transform.position.x - enemyX);
        if (pushDirection == 0f)
            pushDirection = ownerEnemy != null ? Mathf.Sign(ownerEnemy.transform.localScale.x) : 1f;

        Vector2 knockback = new Vector2(pushDirection * knockbackForceX, knockbackForceY);
        _attributes.DefenseOutcome outcome = player.TakeDamage(attackPower, knockback);

        if (outcome == _attributes.DefenseOutcome.Ignored)
            return;

        hasResolvedSwing = true;

        if (outcome == _attributes.DefenseOutcome.Deflected && ownerEnemy != null)
        {
            ownerEnemy.TakePostureDamage(parryStunDamage);
            ownerEnemy.ApplyKnockback(-pushDirection * 8f, 3f, 0.4f);
        }
    }

    #endregion
}
