using System;
using UnityEngine;

/// <summary>
/// Handles the Flying Raijin (Minato Teleportation) Ninjutsu technique.
/// Inputs are buffered in Update and executed in FixedUpdate under MasterState authority.
/// Layout: Shared Components & Lifecycle on top, followed by Kunai Throw and Teleport Shockwave sections.
/// </summary>
[RequireComponent(typeof(MasterState))]
[RequireComponent(typeof(_attributes))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerNinjutsu : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private MasterState masterState;
    private _attributes attributes;
    private Animator anim;
    private PlayerInputHandler playerInput;
    private Rigidbody2D playerRb;
    private Collider2D playerCol;

    private GameObject activeKunai;
    private bool pendingThrow;
    private bool pendingTeleport;

    public bool HasActiveKunai => activeKunai != null;

    public event Action<KunaiProjectile> OnKunaiThrown;
    public event Action<Vector2> OnKunaiTeleported;

    private void Awake()
    {
        masterState = GetComponent<MasterState>();
        attributes = GetComponent<_attributes>();
        anim = GetComponent<Animator>();
        playerInput = GetComponent<PlayerInputHandler>();
        playerRb = GetComponent<Rigidbody2D>();
        playerCol = GetComponent<Collider2D>();
    }

    private void Update()
    {
        CleanupDestroyedKunaiReference();
        BufferKunaiInput();
    }

    private void FixedUpdate()
    {
        ExecutePendingNinjutsu();
    }

    private void CleanupDestroyedKunaiReference()
    {
        if (activeKunai == null && !ReferenceEquals(activeKunai, null))
            activeKunai = null;
    }

    private void BufferKunaiInput()
    {
        if (playerInput == null || !playerInput.NinjutsuPressed)
            return;

        if (!HasActiveKunai)
            pendingThrow = true;
        else
            pendingTeleport = true;
    }

    private void ExecutePendingNinjutsu()
    {
        bool canAct = masterState != null && masterState.CanMove && masterState.CurrentState == MasterStateType.Free;

        if (pendingThrow)
        {
            if (canAct && Time.time >= lastKunaiTime + kunaiCooldown && attributes.currentSpirit >= kunaiSpiritCost)
                ExecuteThrow();
            pendingThrow = false;
        }
        else if (pendingTeleport)
        {
            if (canAct && HasActiveKunai)
                ExecuteTeleport();
            pendingTeleport = false;
        }
    }

    #endregion

    #region Kunai Throw & Kinematics

    [Header("Kunai Kinematic Config (Optional SO)")]
    public KunaiConfigSO kunaiConfig;

    [Header("Kunai Kinematics (Inspector Override)")]
    [Tooltip("Forward velocity in world units/sec (e.g. 34). If set to 0, reads from kunaiPrefab.speed.")]
    public float baseSpeed = 0f;
    [Tooltip("Upward arc loft in world units/sec (e.g. 7).")]
    public float baseArc = 7f;
    [Tooltip("Effective gravity scale (e.g. 3.67 produces g_eff ≈ 36 m/s²). If set to 0, reads from kunaiPrefab.")]
    public float gravityScale = 0f;

    [Header("Kunai Beacon")]
    public GameObject kunaiPrefab;
    [Tooltip("Optional throw point on hand. If unassigned, throwOffset from config is used.")]
    public Transform kunaiThrowPoint;
    public LayerMask kunaiBlockingLayers;
    public int kunaiSpiritCost = 2;
    public float kunaiCooldown = 1.0f;

    private const float DefaultBaseSpeed = 34f;
    private const float DefaultBaseArc = 7f;
    private const float DefaultGravityScale = 3.67f;
    private const float DefaultRunInheritance = 0.6f;
    private const float DefaultJumpInheritance = 0.4f;
    private static readonly Vector2 DefaultThrowOffset = new Vector2(0.5f, 0.85f);
    private const float DefaultWallClearance = 0.15f;
    private const float DefaultCloseWallThreshold = 0.45f;

    private float lastKunaiTime = -100f;

    public float BaseSpeed
    {
        get
        {
            if (kunaiConfig != null && kunaiConfig.baseSpeed > 0f) return kunaiConfig.baseSpeed;
            if (baseSpeed > 0f) return baseSpeed;
            if (kunaiPrefab != null)
            {
                var proj = kunaiPrefab.GetComponent<KunaiProjectile>();
                if (proj != null && proj.speed > 0f) return proj.speed;
            }
            return DefaultBaseSpeed;
        }
    }

    public float BaseArc
    {
        get
        {
            if (kunaiConfig != null && kunaiConfig.baseArc > 0f) return kunaiConfig.baseArc;
            if (baseArc > 0f) return baseArc;
            return DefaultBaseArc;
        }
    }

    public float KunaiGravityScale
    {
        get
        {
            if (kunaiConfig != null && kunaiConfig.gravityScale > 0f) return kunaiConfig.gravityScale;
            if (gravityScale > 0f) return gravityScale;
            if (kunaiPrefab != null)
            {
                var proj = kunaiPrefab.GetComponent<KunaiProjectile>();
                if (proj != null && proj.gravityScale > 0f) return proj.gravityScale;
            }
            return DefaultGravityScale;
        }
    }

    public float RunInheritance => kunaiConfig != null ? kunaiConfig.runInheritance : DefaultRunInheritance;
    public float JumpInheritance => kunaiConfig != null ? kunaiConfig.jumpInheritance : DefaultJumpInheritance;
    public Vector2 ThrowOffset => kunaiConfig != null ? kunaiConfig.throwOffset : DefaultThrowOffset;
    public float WallClearance => kunaiConfig != null ? kunaiConfig.wallClearance : DefaultWallClearance;
    public float CloseWallThreshold => kunaiConfig != null ? kunaiConfig.closeWallThreshold : DefaultCloseWallThreshold;
    public float KunaiThrowArc => BaseArc;

    public LayerMask EffectiveKunaiBlockingLayers
    {
        get
        {
            if (kunaiPrefab != null)
            {
                var proj = kunaiPrefab.GetComponent<KunaiProjectile>();
                if (proj != null && proj.stickableLayers.value != 0)
                    return proj.stickableLayers;
            }
            int ground = LayerMask.GetMask("Ground");
            int wall = LayerMask.GetMask("wall");
            if (wall == 0) wall = LayerMask.GetMask("Wall");
            return kunaiBlockingLayers.value != 0 ? (kunaiBlockingLayers | ground | wall) : (ground | wall);
        }
    }

    public Vector2 CalculateKunaiLaunchVelocity(Vector2 forward, Vector2 playerVelocity)
    {
        float forwardDir = Mathf.Sign(forward.x);
        float runBonus = playerVelocity.x * forwardDir * RunInheritance;
        float jumpBonus = Mathf.Max(0f, playerVelocity.y) * JumpInheritance;

        float effectiveSpeed = Mathf.Max(10f, BaseSpeed + runBonus);
        float effectiveArc = BaseArc + jumpBonus;

        return forward.normalized * effectiveSpeed + Vector2.up * effectiveArc;
    }

    public Vector2 GetKunaiSpawnPosition()
    {
        float direction = transform.localScale.x > 0 ? 1f : -1f;
        Vector2 offset = ThrowOffset;
        Vector2 origin = (Vector2)transform.position + new Vector2(0f, offset.y);

        if (kunaiThrowPoint != null && Mathf.Abs(kunaiThrowPoint.localPosition.y) > 0.2f)
            origin = kunaiThrowPoint.position;

        Vector2 forward = new Vector2(direction, 0f);
        Collider2D col = GetComponent<Collider2D>();
        float forwardDist = col != null ? col.bounds.extents.x + offset.x : offset.x + 0.35f;

        LayerMask mask = EffectiveKunaiBlockingLayers;
        if (mask.value != 0)
        {
            RaycastHit2D wallHit = Physics2D.Raycast(origin, forward, forwardDist + CloseWallThreshold, mask);
            if (wallHit.collider != null)
                return wallHit.point - forward * 0.12f;
        }

        return origin + forward * forwardDist;
    }

    private void ExecuteThrow()
    {
        if (kunaiPrefab == null) return;

        attributes.UseSpirit(kunaiSpiritCost);
        lastKunaiTime = Time.time;

        float direction = transform.localScale.x > 0 ? 1f : -1f;
        Vector2 forward = new Vector2(direction, 0f);
        Vector2 playerVel = playerRb != null ? playerRb.linearVelocity : Vector2.zero;
        Vector2 launchVel = CalculateKunaiLaunchVelocity(forward, playerVel);
        Vector2 spawnPos = GetKunaiSpawnPosition();

        activeKunai = Instantiate(kunaiPrefab, spawnPos, Quaternion.identity);
        activeKunai.transform.localScale = Vector3.one;

        Collider2D[] playerCols = GetComponentsInChildren<Collider2D>(true);
        Collider2D kunaiCol = activeKunai.GetComponent<Collider2D>();
        if (kunaiCol != null)
        {
            kunaiCol.isTrigger = false;
            for (int i = 0; i < playerCols.Length; i++)
            {
                if (playerCols[i] != null)
                    Physics2D.IgnoreCollision(kunaiCol, playerCols[i], true);
            }
        }

        KunaiProjectile projectile = activeKunai.GetComponent<KunaiProjectile>();
        if (projectile != null)
        {
            projectile.IgnorePlayerColliders(playerCols);
            projectile.Launch(spawnPos, launchVel, KunaiGravityScale);
            OnKunaiThrown?.Invoke(projectile);
        }
    }

    #endregion

    #region Teleport & Shockwave (AoE)

    [Header("Teleport Shockwave (AoE)")]
    public float aoeKnockbackRadius = 3f;
    public int aoeDamage = 10;
    public int aoeStunDamage = 10;

    private const float AoeKnockbackX = 8f;
    private const float AoeKnockbackY = 3f;
    private const float TeleportRecoil = 8f;

    private static readonly Collider2D[] _overlapBuffer = new Collider2D[16];
    private static readonly EnemyBase[] _hitEnemiesBuffer = new EnemyBase[16];

    private void ExecuteTeleport()
    {
        if (activeKunai == null) return;

        Vector2 safePos = CalculateSafeTeleportPosition();

        Destroy(activeKunai);
        activeKunai = null;

        transform.position = safePos;
        if (playerRb != null)
            playerRb.linearVelocity = Vector2.zero;

        anim.SetTrigger("specialAttack");
        OnKunaiTeleported?.Invoke(safePos);

        ApplyTeleportShockwave();

        float pushDir = transform.localScale.x > 0 ? -1f : 1f;
        masterState.ApplyRecoil(pushDir * TeleportRecoil, 4f);
    }

    private Vector2 CalculateSafeTeleportPosition()
    {
        KunaiProjectile projectile = activeKunai.GetComponent<KunaiProjectile>();
        Vector2 targetPos = activeKunai.transform.position;
        Vector2 normal = projectile != null && projectile.StickNormal.sqrMagnitude > 0.01f
            ? projectile.StickNormal
            : Vector2.up;

        Vector2 playerExtents = playerCol != null ? (Vector2)playerCol.bounds.extents : new Vector2(0.41f, 1.16f);
        Vector2 safeOffset = Vector2.zero;

        if (Mathf.Abs(normal.x) > 0.35f)
            safeOffset.x = Mathf.Sign(normal.x) * (playerExtents.x + WallClearance);
        if (normal.y > 0.4f)
            safeOffset.y = playerExtents.y + 0.05f;
        else if (normal.y < -0.4f)
            safeOffset.y = -(playerExtents.y + 0.05f);

        Vector2 safePos = targetPos + safeOffset;

        LayerMask mask = EffectiveKunaiBlockingLayers;
        if (mask.value != 0)
        {
            ContactFilter2D filter = new ContactFilter2D { layerMask = mask, useLayerMask = true };
            int overlapCount = Physics2D.OverlapBox(safePos, playerExtents * 1.7f, 0f, filter, _overlapBuffer);
            if (overlapCount > 0)
                safePos += normal * (playerExtents.x + WallClearance);
            Array.Clear(_overlapBuffer, 0, overlapCount);
        }

        return safePos;
    }

    private void ApplyTeleportShockwave()
    {
        ContactFilter2D hitFilter = new ContactFilter2D();
        hitFilter.useTriggers = true;
        int hitCount = Physics2D.OverlapCircle(transform.position, aoeKnockbackRadius, hitFilter, _overlapBuffer);
        int affectedCount = 0;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = _overlapBuffer[i];
            if (hit == null) continue;

            EnemyBase target = hit.GetComponentInParent<EnemyBase>();
            if (target == null) continue;

            bool alreadyHit = false;
            for (int j = 0; j < affectedCount; j++)
            {
                if (_hitEnemiesBuffer[j] == target)
                {
                    alreadyHit = true;
                    break;
                }
            }
            if (alreadyHit) continue;

            if (affectedCount < _hitEnemiesBuffer.Length)
                _hitEnemiesBuffer[affectedCount++] = target;

            target.TakeDamage(aoeDamage);
            target.TakePostureDamage(aoeStunDamage);

            float enemyDir = Mathf.Sign(target.transform.position.x - transform.position.x);
            if (enemyDir == 0f)
                enemyDir = transform.localScale.x > 0f ? 1f : -1f;

            target.ApplyKnockback(enemyDir * AoeKnockbackX, AoeKnockbackY, 0.2f);
        }

        Array.Clear(_overlapBuffer, 0, hitCount);
        Array.Clear(_hitEnemiesBuffer, 0, affectedCount);
    }

    #endregion
}
