using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Passive Hollow Knight-style body contact damage.
/// Zero-GC cached player lookup; pauses cleanly when enemy is dead or open for Deathblow.
/// </summary>
public class EnemyContactDamage : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private EnemyBase ownerEnemy;
    private readonly Dictionary<Collider2D, _attributes> cachedPlayers = new Dictionary<Collider2D, _attributes>(4);

    private void Awake()
    {
        ownerEnemy = GetComponentInParent<EnemyBase>();
    }

    private void OnTriggerStay2D(Collider2D other) => CheckContact(other);

    private void OnCollisionStay2D(Collision2D collision)
    {
        CheckContact(collision.collider);
        CheckContact(collision.otherCollider);
    }

    #endregion

    #region Contact Damage Stats & Logic

    [Header("Damage Stats")]
    [Min(0)] public int contactDamage = 10;
    [Min(0f)] public float knockbackX = 7f;
    public float knockbackY = 5f;
    [Min(0f)] public float stunDuration = 0.25f;

    [Tooltip("Minimum time before this enemy can hurt the player again by touch.")]
    [Min(0f)] public float contactCooldown = 1.0f;

    private float nextContactTime;
    private int bonusRushDamage;
    private bool contactEnabled = true;

    public void SetContactEnabled(bool enabled) => contactEnabled = enabled;

    public void SetRushBonus(int extraDamage) => bonusRushDamage = Mathf.Max(0, extraDamage);

    private void CheckContact(Collider2D other)
    {
        if (!contactEnabled || other == null || other.CompareTag("PlayerWeapons") || Time.time < nextContactTime)
            return;

        if (ownerEnemy != null && (ownerEnemy.CurrentState == EnemyBase.State.dead || ownerEnemy.CanBeFinished))
            return;

        if (!cachedPlayers.TryGetValue(other, out _attributes player))
        {
            player = other.GetComponentInParent<_attributes>();
            cachedPlayers[other] = player; // Cache even nulls to prevent repeated parent walks
        }

        if (player == null)
            return;

        float direction = Mathf.Sign(player.transform.position.x - transform.position.x);
        if (direction == 0f)
            direction = ownerEnemy != null ? Mathf.Sign(ownerEnemy.transform.localScale.x) : 1f;

        Vector2 knockback = new Vector2(direction * knockbackX, knockbackY);
        int totalDamage = contactDamage + bonusRushDamage;
        _attributes.DefenseOutcome outcome = player.TakeDamage(totalDamage, knockback, stunDuration);

        // Do not consume contact cooldown if ignored by player i-frames
        if (outcome != _attributes.DefenseOutcome.Ignored)
            nextContactTime = Time.time + contactCooldown;
    }

    #endregion
}
