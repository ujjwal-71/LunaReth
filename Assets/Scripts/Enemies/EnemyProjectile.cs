using UnityEngine;

/// <summary>
/// Pooled enemy projectile supporting Linear and Parabolic arcs plus Sekiro deflect reflection.
/// Zero-GC: returns cleanly to pool instead of Destroy().
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class EnemyProjectile : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private Rigidbody2D rb;
    private Collider2D col;
    private GameObject ownerObject;

    private int damage;
    private Vector2 knockback;
    private int parrySelfDamage;
    private bool reflectOnDeflect;
    private LayerMask blockingLayers;
    private float despawnAtTime;
    private bool isReflected;
    private bool isActiveProjectile;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    private void FixedUpdate()
    {
        if (!isActiveProjectile) return;

        if (Time.time >= despawnAtTime)
        {
            ReturnToPool();
            return;
        }

        AlignToVelocity();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other);
    }

    #endregion

    #region Launch & Flight

    public void Launch(
        GameObject owner,
        Vector2 origin,
        Vector2 initialVelocity,
        float gravityScale,
        int projDamage,
        Vector2 projKnockback,
        int deflectPostureDamage,
        bool canReflect,
        float maxLifetime,
        LayerMask obstacleMask)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (col == null) col = GetComponent<Collider2D>();

        ownerObject = owner;
        damage = projDamage;
        knockback = projKnockback;
        parrySelfDamage = deflectPostureDamage;
        reflectOnDeflect = canReflect;
        blockingLayers = obstacleMask;
        despawnAtTime = Time.time + maxLifetime;
        isReflected = false;
        isActiveProjectile = true;

        transform.position = origin;
        gameObject.SetActive(true);

        if (col != null)
        {
            col.enabled = true;
            col.isTrigger = true;
        }

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = gravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.linearVelocity = initialVelocity;
        }

        AlignToVelocity();
    }

    private void AlignToVelocity()
    {
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.05f)
        {
            float angle = Mathf.Atan2(rb.linearVelocity.y, rb.linearVelocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    #endregion

    #region Impact & Deflect Reflection

    private void HandleHit(Collider2D other)
    {
        if (!isActiveProjectile || other == null)
            return;

        if (!isReflected && ownerObject != null && other.transform.IsChildOf(ownerObject.transform))
            return;

        if (!isReflected)
        {
            if (other.CompareTag("PlayerWeapons"))
                return;

            _attributes player = other.GetComponentInParent<_attributes>();
            if (player != null)
            {
                ResolvePlayerHit(player);
                return;
            }
        }
        else
        {
            EnemyBase enemy = other.GetComponentInParent<EnemyBase>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
                enemy.TakePostureDamage(parrySelfDamage);
                ReturnToPool();
                return;
            }
        }

        int layerBit = 1 << other.gameObject.layer;
        if ((blockingLayers.value & layerBit) != 0)
            ReturnToPool();
    }

    private void ResolvePlayerHit(_attributes player)
    {
        float dirX = rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.01f
            ? Mathf.Sign(rb.linearVelocity.x)
            : Mathf.Sign(player.transform.position.x - transform.position.x);
        if (dirX == 0f) dirX = 1f;

        Vector2 hitKnockback = new Vector2(dirX * knockback.x, knockback.y);
        _attributes.DefenseOutcome outcome = player.TakeDamage(damage, hitKnockback);

        if (outcome == _attributes.DefenseOutcome.Ignored)
            return;

        if (outcome == _attributes.DefenseOutcome.Deflected && reflectOnDeflect && rb != null)
        {
            isReflected = true;
            despawnAtTime = Time.time + 2.5f;
            rb.linearVelocity = -rb.linearVelocity * 1.35f;
            AlignToVelocity();
            return;
        }

        ReturnToPool();
    }

    public void ReturnToPool()
    {
        isActiveProjectile = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }
        gameObject.SetActive(false);
    }

    #endregion
}
