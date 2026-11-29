using UnityEngine;

/// <summary>
/// Single persistent root hub (DontDestroyOnLoad) tying together AudioManager,
/// VFXManager, and GlobalShaderController so all game-wide tuning lives in one place.
/// </summary>
public class MainManager : MonoBehaviour
{
    public static MainManager Instance { get; private set; }

    [Header("Core Sub-Managers (Auto-Wired on Child/Self)")]
    public AudioManager audioManager;
    public VFXManager vfxManager;
    public GlobalShaderController shaderController;

    [Header("Global Audio Quick Controls")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Range(0f, 1f)] public float musicVolume = 0.65f;
    public bool muteAudio = false;

    [Header("Persistence")]
    [Tooltip("Keep MainManager and its sub-managers alive across scene loads.")]
    public bool persistAcrossScenes = true;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (persistAcrossScenes && Application.isPlaying)
            DontDestroyOnLoad(gameObject);

        CacheSubManagers();
        SyncAudioSettings();
    }

    private void OnValidate()
    {
        CacheSubManagers();
        SyncAudioSettings();
    }

    private void CacheSubManagers()
    {
        if (audioManager == null)
            audioManager = GetComponentInChildren<AudioManager>(true);
        if (vfxManager == null)
            vfxManager = GetComponentInChildren<VFXManager>(true);
        if (shaderController == null)
            shaderController = GetComponentInChildren<GlobalShaderController>(true);
    }

    public void SyncAudioSettings()
    {
        if (audioManager == null) return;
        audioManager.masterVolume = masterVolume;
        audioManager.sfxVolume = sfxVolume;
        audioManager.musicVolume = musicVolume;
        audioManager.muteAll = muteAudio;
        audioManager.ApplySettings();
    }
}
