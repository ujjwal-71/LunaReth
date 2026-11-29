using UnityEngine;

/// <summary>
/// Shared configuration for trajectory simulation and preview.
/// Create via: Assets > Create > LunaReth > Trajectory Config
/// </summary>
[CreateAssetMenu(fileName = "TrajectoryConfig", menuName = "LunaReth/Trajectory Config")]
public class TrajectoryConfigSO : ScriptableObject
{
    [Header("Simulation")]
    [Tooltip("Maximum simulation steps per trajectory (each step = fixedDeltaTime).")]
    [Range(16, 128)] public int maxSteps = 64;

    [Tooltip("Maximum simulation time in seconds.")]
    [Range(0.5f, 3f)] public float maxTime = 2f;

    [Tooltip("Global gravity multiplier applied to all simulated bodies.")]
    [Range(0.5f, 5f)] public float gravityScale = 3f;

    [Tooltip("Coyote time window (matches Movement.coyoteTime).")]
    [Range(0f, 0.2f)] public float coyoteTime = 0.1f;

    [Tooltip("LayerMask for ground collision (matches Movement.ground).")]
    public LayerMask groundMask;

    [Tooltip("LayerMask for projectile blocking (matches PlayerNinjutsu.kunaiBlockingLayers).")]
    public LayerMask projectileMask;

    [Header("Visuals")]
    [Tooltip("Color for full jump arc in Scene View.")]
    public Color jumpArcColor = Color.white;

    [Tooltip("Color for short hop arc (dashed).")]
    public Color shortHopArcColor = new Color(1f, 1f, 1f, 0.45f);

    [Tooltip("Color for wall jump arc.")]
    public Color wallJumpArcColor = new Color(1f, 0f, 1f, 0.85f);

    [Tooltip("Color for kunai arc.")]
    public Color kunaiArcColor = new Color(1f, 0.92f, 0.016f, 0.9f);

    [Tooltip("Color for dash line.")]
    public Color dashLineColor = new Color(0.2f, 0.8f, 1f, 0.7f);

    [Tooltip("Color for impact markers.")]
    public Color impactColor = new Color(0.2f, 1f, 0.4f, 0.9f);

    [Tooltip("Color for apex marker.")]
    public Color apexMarkerColor = new Color(1f, 0.85f, 0.2f, 1f);

    [Tooltip("Color for coyote ghost segment.")]
    public Color coyoteGhostColor = new Color(0f, 1f, 1f, 0.25f);

    [Tooltip("Color for deflect window zone.")]
    public Color deflectWindowColor = new Color(1f, 0.5f, 0f, 0.35f);

    [Header("Scene Gizmos")]
    [Range(1f, 8f)] public float gizmoLineWidth = 3.5f;

    [Header("LineRenderer")]
    [Range(1, 4)] public int lineWidth = 2;
    public Material lineMaterial; // Optional: assign a custom material
}