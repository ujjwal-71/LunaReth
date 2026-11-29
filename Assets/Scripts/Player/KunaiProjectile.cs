using UnityEngine;

/// <summary>
/// Kinematic/Continuous Flying Raijin Kunai projectile.
/// Layout: Shared Components & Lifecycle on top, followed by Launch & Flight and Impact & Stick sections.
/// </summary>
public class KunaiProjectile : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private Rigidbody2D rb;
    private Collider2D col;
    private bool isStuck;

    public Vector2 StickNormal { get; private set; } = Vector2.up;
    public bool IsStuck => isStuck;

    public event System.Action<KunaiProjectile> OnKunaiStuck;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        ConfigureSolidFlightPhysics();
    }

    private void Start()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (col == null) col = GetComponent<Collider2D>();
        ConfigureSolidFlightPhysics();
        Destroy(gameObject, despawnTime);
    }

    private void FixedUpdate()
    {
        AlignSpriteToVelocity();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        HandleHit(collision.gameObject, collision.transform, collision);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        Vector2 contactNormal = collision.contactCount > 0 ? collision.GetContact(0).normal : Vector2.up;
        HandleHit(collision.gameObject, collision.transform, collision.collider, contactNormal);
    }

    private void ConfigureSolidFlightPhysics()
    {
        if (rb != null)
        {
            rb.gravityScale = gravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        if (col != null && !isStuck)
            col.isTrigger = false;
    }

    #endregion

    #region Launch & Flight

    [Header("Flight Settings")]
    public float speed = 34f;
    public float despawnTime = 4f;
    public float gravityScale = 3.67f;

    /// <summary>
    /// Explicitly ignores all player colliders so solid kunai never interferes with player hitboxes/body.
    /// </summary>
    public void IgnorePlayerColliders(Collider2D[] playerColliders)
    {
        if (col == null) col = GetComponent<Collider2D>();
        if (col == null || playerColliders == null) return;

        for (int i = 0; i < playerColliders.Length; i++)
        {
            if (playerColliders[i] != null)
                Physics2D.IgnoreCollision(col, playerColliders[i], true);
        }
    }

    public void Launch(Vector2 origin, Vector2 launchVelocity, float gravScale)
    {
        transform.position = origin;
        gravityScale = gravScale;

        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (rb == null || isStuck) return;

        if (col == null) col = GetComponent<Collider2D>();
        ConfigureSolidFlightPhysics();
        rb.linearVelocity = launchVelocity;

        float angle = Mathf.Atan2(launchVelocity.y, launchVelocity.x) * Mathf.Rad2Deg;
        transform.localScale = Vector3.one;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void Launch(Vector2 direction, float upwardArc = 0f)
    {
        direction = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        Vector2 vel = direction * speed + Vector2.up * upwardArc;
        Launch((Vector2)transform.position, vel, gravityScale);
    }

    private void AlignSpriteToVelocity()
    {
        if (!isStuck && rb != null && rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            float angle = Mathf.Atan2(rb.linearVelocity.y, rb.linearVelocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    #endregion

    #region Impact & Stick

    [Header("Impact Layers")]
    public LayerMask stickableLayers;

    private void HandleHit(GameObject hitObj, Transform hitTransform, Collider2D hitCollider, Vector2 explicitNormal = default)
    {
        if (isStuck) return;

        if (hitObj.CompareTag("Player") || hitObj.layer == LayerMask.NameToLayer("Player"))
        {
            if (col != null && hitCollider != null)
                Physics2D.IgnoreCollision(col, hitCollider, true);
            return;
        }

        if (!IsStickableTarget(hitObj))
            return;

        Vector2 normal = explicitNormal != default ? explicitNormal : EstimateImpactNormal(hitObj, hitCollider);
        Stick(hitTransform, normal);
    }

    private bool IsStickableTarget(GameObject hitObj)
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        int wallLayer = LayerMask.NameToLayer("wall");
        if (wallLayer == -1) wallLayer = LayerMask.NameToLayer("Wall");

        return hitObj.layer == groundLayer ||
               hitObj.layer == wallLayer ||
               (stickableLayers.value & (1 << hitObj.layer)) > 0 ||
               hitObj.CompareTag("Enemies");
    }

    private Vector2 EstimateImpactNormal(GameObject hitObj, Collider2D hitCollider)
    {
        Vector2 moveDir = rb != null && rb.linearVelocity.sqrMagnitude > 0.01f
            ? rb.linearVelocity.normalized
            : (Vector2)transform.right;

        RaycastHit2D hit = Physics2D.Raycast((Vector2)transform.position - moveDir * 0.3f, moveDir, 0.8f, 1 << hitObj.layer);
        if (hit.collider != null)
            return hit.normal;

        Vector2 closest = hitCollider != null ? hitCollider.ClosestPoint(transform.position) : (Vector2)transform.position;
        Vector2 normal = ((Vector2)transform.position - closest).normalized;
        return normal.sqrMagnitude >= 0.01f ? normal : -moveDir;
    }

    public void Stick(Transform targetTransform, Vector2 normal)
    {
        if (isStuck) return;
        isStuck = true;
        StickNormal = normal;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.simulated = false;
        }

        if (col != null)
        {
            col.isTrigger = true;
            col.enabled = false;
        }

        transform.SetParent(targetTransform);
        transform.Rotate(0, 0, Random.Range(-5f, 5f));

        OnKunaiStuck?.Invoke(this);
    }

    #endregion
}
