using UnityEngine;

public enum EnemyArchetype
{
    Custom,
    GroundPatrol,
    HeavyJumper,
    Flying,
    StationaryTurret,
    Boss
}

public enum EnemyRespawnPolicy
{
    RespawnableMob,
    OneTimeKill
}

/// <summary>
/// Shareable Enemy Preset asset defining archetype behavior, respawn policy,
/// Sekiro vitals/posture, locomotion, and boss phases.
/// Attack capabilities are composed modularly on the enemy prefab (Melee, Projectile, Contact/Rush).
/// </summary>
[CreateAssetMenu(fileName = "EnemyPreset", menuName = "LunaReth/Enemy Preset")]
public class EnemyPresetSO : ScriptableObject
{
    [Header("Identity & Respawn Policy")]
    public EnemyArchetype archetype = EnemyArchetype.GroundPatrol;
    [Tooltip("RespawnableMob resets on scene reload/bench. OneTimeKill (Boss/Gatekeeper) stays dead permanently.")]
    public EnemyRespawnPolicy respawnPolicy = EnemyRespawnPolicy.RespawnableMob;

    [Header("Vitals & Sekiro Posture")]
    [Min(1)] public int maxHealth = 100;
    [Min(1)] public int maxPosture = 100;
    [Min(0f)] public float postureRecoveryRate = 12f;
    [Min(0f)] public float postureDelay = 1.5f;

    [Header("Locomotion & Detection")]
    [Min(0f)] public float walkSpeed = 3.0f;
    [Min(0f)] public float chaseSpeed = 5.5f;
    [Min(0f)] public float detectionRange = 8.0f;
    [Min(0f)] public float targetMemoryDuration = 5.0f;

    [Header("Archetype Specific (Jumper / Flying)")]
    public Vector2 jumpForce = new Vector2(6.0f, 12.0f);
    [Min(0.2f)] public float jumpCooldown = 3.0f;
    [Min(0f)] public float hoverHeight = 3.5f;
    [Min(0f)] public float swoopSpeed = 7.0f;

    [Header("Boss Phases & Optional Healing")]
    [Min(1)] public int totalPhases = 1;
    [Range(0.1f, 0.9f)] public float phase2HpThreshold = 0.5f;
    public bool canHeal = false;
    public int healAmount = 25;
    public float healCooldown = 15.0f;
    [Range(0.1f, 0.9f)] public float healHpThreshold = 0.35f;
}
