using UnityEngine;

/// <summary>
/// Central player VFX router.
/// Routes state events (Jump, Land, Deflect, Hit, Dash Ghost Trail) into VFXManager
/// and exposes Animation Event hooks. Variables sit directly above their feature helpers.
/// </summary>
public class PlayerVFXController : MonoBehaviour
{
    #region Shared Components & Core Lifecycle

    private MasterState masterState;
    private Movement movement;
    private _attributes attributes;
    private PlayerAttack playerAttack;
    private SpriteRenderer playerSprite;

    private void Awake()
    {
        masterState = GetComponent<MasterState>();
        movement = GetComponent<Movement>();
        attributes = GetComponent<_attributes>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
        playerSprite = GetComponent<SpriteRenderer>();

        if (feetTransform == null && movement != null)
            feetTransform = movement.legs;

        if (weaponTransform == null && playerAttack != null)
            weaponTransform = playerAttack.transform;
    }

    private void OnEnable()
    {
        if (movement != null)
        {
            movement.OnGroundJump += HandleGroundJump;
            movement.OnWallJump += HandleWallJump;
            movement.OnLand += HandleLand;
        }

        if (masterState != null)
        {
            masterState.OnDashStarted += StartGhostTrail;
            masterState.OnDashEnded += StopGhostTrail;
        }

        if (attributes != null)
        {
            attributes.OnDeflected += HandleDeflected;
            attributes.OnBlocked += HandleBlocked;
            attributes.OnHitTaken += HandleHitTaken;
            attributes.OnPostureBroken += HandlePostureBroken;
        }

        if (playerAttack != null)
            playerAttack.OnAttackHitLanded += HandleAttackHitLanded;
    }

    private void OnDisable()
    {
        if (movement != null)
        {
            movement.OnGroundJump -= HandleGroundJump;
            movement.OnWallJump -= HandleWallJump;
            movement.OnLand -= HandleLand;
        }

        if (masterState != null)
        {
            masterState.OnDashStarted -= StartGhostTrail;
            masterState.OnDashEnded -= StopGhostTrail;
        }

        if (attributes != null)
        {
            attributes.OnDeflected -= HandleDeflected;
            attributes.OnBlocked -= HandleBlocked;
            attributes.OnHitTaken -= HandleHitTaken;
            attributes.OnPostureBroken -= HandlePostureBroken;
        }

        if (playerAttack != null)
            playerAttack.OnAttackHitLanded -= HandleAttackHitLanded;

        StopGhostTrail();
    }

    private void Update()
    {
        TickGhostTrail();
    }

    #endregion

    #region Movement & Dust VFX

    [Header("Feet Position for Dust")]
    [Tooltip("Reference to the feet transform for precise ground dust alignment.")]
    public Transform feetTransform;

    private void HandleGroundJump()
    {
        if (VFXManager.Instance == null) return;
        Vector3 pos = feetTransform != null ? feetTransform.position : transform.position;
        VFXManager.Instance.SpawnDustPuff(pos, Vector2.down * 0.4f, 0.75f, 0.22f);
    }

    private void HandleLand()
    {
        if (VFXManager.Instance == null) return;
        Vector3 pos = feetTransform != null ? feetTransform.position : transform.position;
        VFXManager.Instance.SpawnDustPuff(pos, Vector2.up * 0.2f, 1.15f, 0.28f);
    }

    private void HandleWallJump(Vector2 wallNormal)
    {
        if (VFXManager.Instance == null) return;
        VFXManager.Instance.SpawnDustPuff(transform.position, wallNormal * 2.5f, 0.9f, 0.25f);
    }

    #endregion

    #region Combat & Sparks VFX

    [Header("Weapon Transform for Sparks")]
    [Tooltip("Reference to the weapon transform for precise spark alignment.")]
    public Transform weaponTransform;

    private void HandleDeflected() => SpawnWeaponSparks();
    private void HandleBlocked() => SpawnWeaponSparks();

    private void SpawnWeaponSparks()
    {
        if (VFXManager.Instance == null) return;
        Vector3 pos = weaponTransform != null ? weaponTransform.position : transform.position + Vector3.up * 0.5f;
        int dir = transform.localScale.x > 0 ? 1 : -1;
        VFXManager.Instance.SpawnDeflectSparks(pos, dir);
    }

    private void HandleHitTaken()
    {
        if (VFXManager.Instance == null) return;
        VFXManager.Instance.SpawnHitImpact(transform.position, true);
    }

    private void HandlePostureBroken()
    {
        if (VFXManager.Instance == null) return;
        VFXManager.Instance.SpawnDeflectSparks(transform.position + Vector3.up * 1.5f, 1);
    }

    private void HandleAttackHitLanded(Vector2 enemyPos)
    {
        if (VFXManager.Instance == null) return;
        VFXManager.Instance.SpawnHitImpact(enemyPos, false);
    }

    #endregion

    #region Dash Ghost Trail VFX

    [Header("Ghost Trail Settings")]
    [Tooltip("Time in seconds between each ghost after-image spawn.")]
    [Range(0.01f, 0.1f)] public float spawnInterval = 0.035f;
    [Tooltip("How long each ghost stays visible before fully fading.")]
    [Range(0.1f, 0.5f)] public float fadeDuration = 0.22f;

    [Header("Ghost Trail Color Palette")]
    [Tooltip("Primary ghost tint (Crimson red matching the samurai haori).")]
    public Color primaryColor = new Color(0.85f, 0.18f, 0.18f, 0.65f);
    [Tooltip("Secondary ghost tint (Silver-white matching hair and blade).")]
    public Color secondaryColor = new Color(0.95f, 0.95f, 0.98f, 0.55f);
    [Tooltip("Alternate between crimson and silver ghost shadows during dash.")]
    public bool alternateColors = true;

    private float nextGhostSpawnTime;
    private bool isEmittingGhosts;
    private int ghostSpawnCount;

    public void StartGhostTrail()
    {
        isEmittingGhosts = true;
        nextGhostSpawnTime = Time.time;
        ghostSpawnCount = 0;
    }

    public void StopGhostTrail()
    {
        isEmittingGhosts = false;
    }

    private void TickGhostTrail()
    {
        if (!isEmittingGhosts || Time.time < nextGhostSpawnTime)
            return;

        SpawnGhostFrame();
        nextGhostSpawnTime = Time.time + spawnInterval;
    }

    private void SpawnGhostFrame()
    {
        if (playerSprite == null || playerSprite.sprite == null || VFXManager.Instance == null)
            return;

        Color chosenColor = (alternateColors && (ghostSpawnCount % 2 == 1)) ? secondaryColor : primaryColor;
        ghostSpawnCount++;

        VFXManager.Instance.SpawnGhost(playerSprite.sprite, transform.position, transform.localScale, chosenColor, fadeDuration);
    }

    #endregion

    #region Animation Event Hooks

    public void AnimEvent_FootstepDust()
    {
        if (VFXManager.Instance == null) return;
        Vector3 pos = feetTransform != null ? feetTransform.position : transform.position;
        VFXManager.Instance.SpawnDustPuff(pos, Vector2.zero, 0.5f, 0.18f);
    }

    public void AnimEvent_SlashEffect(int attackIndex)
    {
        // Reserved for slash arc prefab or sweep
    }

    #endregion
}
