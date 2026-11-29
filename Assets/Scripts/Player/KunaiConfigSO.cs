using UnityEngine;

/// <summary>
/// World-grounded configuration for Flying Raijin Kunai kinematics and teleportation.
/// Values derived directly from LunaReth character and arena scale.
/// </summary>
[CreateAssetMenu(fileName = "KunaiConfig", menuName = "LunaReth/Kunai Config")]
public class KunaiConfigSO : ScriptableObject
{
    [Header("Kinematics (World Grounded)")]
    [Tooltip("Forward velocity in world units/sec (34 m/s covers ~16.7m in ~0.49s).")]
    public float baseSpeed = 34f;

    [Tooltip("Upward arc loft in world units/sec (7 m/s reaches subtle +0.68m apex before smooth drop).")]
    public float baseArc = 7f;

    [Tooltip("Effective gravity scale (~3.67 produces g_eff ≈ 36 m/s²).")]
    public float gravityScale = 3.67f;

    [Header("Momentum Inheritance")]
    [Tooltip("Fraction of player horizontal speed added to throw (0.6 = +5.1m/s when walking).")]
    [Range(0f, 1f)] public float runInheritance = 0.6f;

    [Tooltip("Fraction of player upward velocity added to throw (0.4 = +9m/s on jump launch).")]
    [Range(0f, 1f)] public float jumpInheritance = 0.4f;

    [Header("Offsets & Clearance")]
    [Tooltip("Throw origin offset relative to player pivot (X=forward, Y=height above pivot).")]
    public Vector2 throwOffset = new Vector2(0.5f, 0.85f);

    [Tooltip("Extra clearance distance maintained outside walls upon teleportation.")]
    public float wallClearance = 0.15f;

    [Tooltip("Close-wall proximity threshold to trigger clean surface placement.")]
    public float closeWallThreshold = 0.45f;

    [Header("Lifetime & Limits")]
    [Tooltip("Max flight range in world units.")]
    public float maxRange = 22f;

    [Tooltip("Despawn time if not teleported.")]
    public float despawnTime = 4f;
}
