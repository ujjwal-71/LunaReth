using UnityEngine;

/// <summary>
/// Event-driven audio router for the Player stack.
/// Subscribes to Movement, MasterState, ActionState, PlayerAttributes, PlayerAttack, and PlayerNinjutsu
/// and plays randomized SFX via AudioManager without coupling gameplay scripts to AudioSources.
/// </summary>
public class PlayerAudioRouter : MonoBehaviour
{
    private MasterState masterState;
    private Movement movement;
    private ActionState actionState;
    private _attributes attributes;
    private PlayerAttack playerAttack;
    private PlayerNinjutsu playerNinjutsu;
    private KunaiProjectile trackedKunai;

    private void Awake()
    {
        masterState = GetComponent<MasterState>();
        movement = GetComponent<Movement>();
        actionState = GetComponent<ActionState>();
        attributes = GetComponent<_attributes>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
        playerNinjutsu = GetComponent<PlayerNinjutsu>();
    }

    private void OnEnable()
    {
        if (movement != null)
        {
            movement.OnGroundJump += HandleJump;
            movement.OnWallJump += HandleWallJump;
            movement.OnLand += HandleLand;
        }

        if (masterState != null)
        {
            masterState.OnDashStarted += HandleDash;
            masterState.OnDeath += HandleDeath;
        }

        if (actionState != null)
        {
            actionState.OnLightAttackStarted += HandleLightSwing;
            actionState.OnHeavyAttackStarted += HandleHeavySwing;
            actionState.OnCombatArtStarted += HandleCombatArt;
            actionState.OnFinisherExecuted += HandleFinisher;
        }

        if (attributes != null)
        {
            attributes.OnDeflected += HandleDeflect;
            attributes.OnBlocked += HandleBlock;
            attributes.OnHitTaken += HandleHitTaken;
            attributes.OnPostureBroken += HandlePostureBroken;
        }

        if (playerAttack != null)
            playerAttack.OnAttackHitLanded += HandleAttackHitLanded;

        if (playerNinjutsu != null)
        {
            playerNinjutsu.OnKunaiThrown += HandleKunaiThrown;
            playerNinjutsu.OnKunaiTeleported += HandleKunaiTeleported;
        }
    }

    private void OnDisable()
    {
        if (movement != null)
        {
            movement.OnGroundJump -= HandleJump;
            movement.OnWallJump -= HandleWallJump;
            movement.OnLand -= HandleLand;
        }

        if (masterState != null)
        {
            masterState.OnDashStarted -= HandleDash;
            masterState.OnDeath -= HandleDeath;
        }

        if (actionState != null)
        {
            actionState.OnLightAttackStarted -= HandleLightSwing;
            actionState.OnHeavyAttackStarted -= HandleHeavySwing;
            actionState.OnCombatArtStarted -= HandleCombatArt;
            actionState.OnFinisherExecuted -= HandleFinisher;
        }

        if (attributes != null)
        {
            attributes.OnDeflected -= HandleDeflect;
            attributes.OnBlocked -= HandleBlock;
            attributes.OnHitTaken -= HandleHitTaken;
            attributes.OnPostureBroken -= HandlePostureBroken;
        }

        if (playerAttack != null)
            playerAttack.OnAttackHitLanded -= HandleAttackHitLanded;

        if (playerNinjutsu != null)
        {
            playerNinjutsu.OnKunaiThrown -= HandleKunaiThrown;
            playerNinjutsu.OnKunaiTeleported -= HandleKunaiTeleported;
        }

        UntrackKunai();
    }

    /// <summary>
    /// Public hook for Animation Events on walk/run frames.
    /// </summary>
    public void AnimEvent_Footstep() => AudioManager.Play(SoundEventId.Footstep);

    private void HandleJump() => AudioManager.Play(SoundEventId.Jump);
    private void HandleWallJump(Vector2 _) => AudioManager.Play(SoundEventId.WallJump);
    private void HandleLand() => AudioManager.Play(SoundEventId.Land);
    private void HandleDash() => AudioManager.Play(SoundEventId.Dash);
    private void HandleDeath() => AudioManager.Play(SoundEventId.PlayerDeath);
    private void HandleLightSwing() => AudioManager.Play(SoundEventId.LightSwing);
    private void HandleHeavySwing() => AudioManager.Play(SoundEventId.HeavySwing);
    private void HandleCombatArt() => AudioManager.Play(SoundEventId.CombatArtSwing);
    private void HandleFinisher() => AudioManager.Play(SoundEventId.DeathblowFinisher);
    private void HandleDeflect() => AudioManager.Play(SoundEventId.Deflect);
    private void HandleBlock() => AudioManager.Play(SoundEventId.Block);
    private void HandleHitTaken() => AudioManager.Play(SoundEventId.PlayerHitTaken);
    private void HandlePostureBroken() => AudioManager.Play(SoundEventId.PlayerPostureBroken);
    private void HandleAttackHitLanded(Vector2 _) => AudioManager.Play(SoundEventId.SwordHitImpact);
    private void HandleKunaiTeleported(Vector2 _) => AudioManager.Play(SoundEventId.KunaiTeleport);

    private void HandleKunaiThrown(KunaiProjectile kunai)
    {
        AudioManager.Play(SoundEventId.KunaiThrow);

        UntrackKunai();
        if (kunai != null)
        {
            trackedKunai = kunai;
            trackedKunai.OnKunaiStuck += HandleKunaiStuck;
        }
    }

    private void HandleKunaiStuck(KunaiProjectile kunai)
    {
        AudioManager.Play(SoundEventId.KunaiStick);
        UntrackKunai();
    }

    private void UntrackKunai()
    {
        if (trackedKunai != null)
        {
            trackedKunai.OnKunaiStuck -= HandleKunaiStuck;
            trackedKunai = null;
        }
    }
}
