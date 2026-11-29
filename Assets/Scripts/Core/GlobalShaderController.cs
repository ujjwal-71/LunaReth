using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Central hub for global shaders, 2D ambient lighting, and post-processing parameters.
/// Marked ExecuteAlways so Inspector tweaks update Scene and Game view live without entering Play Mode.
/// </summary>
[ExecuteAlways]
public class GlobalShaderController : MonoBehaviour
{
    public static GlobalShaderController Instance { get; private set; }

    [Header("Global Shader Properties (Read by Custom/URP Shaders)")]
    public Color globalTint = Color.white;
    [Range(0f, 3f)] public float windSpeed = 1f;
    [Range(0f, 2f)] public float windStrength = 0.25f;
    [Range(0f, 2f)] public float silhouetteRimIntensity = 1f;
    public Color hitFlashColor = new Color(1f, 0.92f, 0.85f, 1f);

    [Header("Scene Lighting & Post-FX Overrides (Optional Links)")]
    [Tooltip("Auto-finds Global Light2D in scene if left unassigned.")]
    public Light2D globalAmbientLight;
    public bool overrideAmbientLight = false;
    public Color ambientLightColor = new Color(0.858f, 1f, 0.886f, 1f);
    [Range(0f, 3f)] public float ambientLightIntensity = 1f;

    [Tooltip("Auto-finds PostEffects Volume in scene if left unassigned.")]
    public Volume globalPostVolume;
    [Range(0f, 1f)] public float postProcessingWeight = 1f;

    private static readonly int GlobalTintId = Shader.PropertyToID("_LunaRethGlobalTint");
    private static readonly int WindSpeedId = Shader.PropertyToID("_LunaRethWindSpeed");
    private static readonly int WindStrengthId = Shader.PropertyToID("_LunaRethWindStrength");
    private static readonly int RimIntensityId = Shader.PropertyToID("_LunaRethRimIntensity");
    private static readonly int HitFlashColorId = Shader.PropertyToID("_LunaRethHitFlashColor");

    private void Awake()
    {
        if (Application.isPlaying && Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        ApplyGlobals();
    }

    private void OnEnable()
    {
        ApplyGlobals();
    }

    private void OnValidate()
    {
        ApplyGlobals();
    }

    /// <summary>
    /// Pushes all Inspector values to global shader uniforms and linked lighting/post-FX objects.
    /// </summary>
    [ContextMenu("Apply Global Shader & Lighting Settings")]
    public void ApplyGlobals()
    {
        Shader.SetGlobalColor(GlobalTintId, globalTint);
        Shader.SetGlobalFloat(WindSpeedId, windSpeed);
        Shader.SetGlobalFloat(WindStrengthId, windStrength);
        Shader.SetGlobalFloat(RimIntensityId, silhouetteRimIntensity);
        Shader.SetGlobalColor(HitFlashColorId, hitFlashColor);

        if (overrideAmbientLight && globalAmbientLight != null)
        {
            globalAmbientLight.color = ambientLightColor;
            globalAmbientLight.intensity = ambientLightIntensity;
        }

        if (globalPostVolume != null)
        {
            globalPostVolume.weight = postProcessingWeight;
        }
    }
}
