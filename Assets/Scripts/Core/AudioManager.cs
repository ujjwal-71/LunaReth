using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Centralized pooled AudioManager supporting randomized multi-clip playback via SoundBankSO.
/// Safe no-op when clips are unassigned so gameplay runs cleanly while art/audio are placeholders.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Sound Bank")]
    [Tooltip("Assign SoundBankSO holding all SFX clip variations and ambience.")]
    public SoundBankSO soundBank;

    [Header("Master Volume Controls")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Range(0f, 1f)] public float musicVolume = 0.65f;
    public bool muteAll = false;

    [Header("Pooling")]
    [Range(4, 32)] public int sfxPoolSize = 16;

    private readonly List<AudioSource> sfxPool = new List<AudioSource>();
    private AudioSource musicSource;
    private int nextPoolIndex = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (soundBank == null)
            soundBank = Resources.Load<SoundBankSO>("SoundBank");

        InitializeAudioPool();
        ApplySettings();

        if (soundBank != null && soundBank.defaultAmbience != null)
            PlayMusic(soundBank.defaultAmbience, true);
    }

    private void OnValidate()
    {
        ApplySettings();
    }

    private void InitializeAudioPool()
    {
        if (musicSource == null)
        {
            var musicGo = new GameObject("Music_Source");
            musicGo.transform.SetParent(transform);
            musicSource = musicGo.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.spatialBlend = 0f;
        }

        if (sfxPool.Count == 0)
        {
            var poolGo = new GameObject("SFX_Pool_Container");
            poolGo.transform.SetParent(transform);

            for (int i = 0; i < sfxPoolSize; i++)
            {
                var srcGo = new GameObject("SFX_Source_" + i);
                srcGo.transform.SetParent(poolGo.transform);
                var src = srcGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                sfxPool.Add(src);
            }
        }
    }

    public void ApplySettings()
    {
        if (musicSource != null)
        {
            float bankVol = soundBank != null ? soundBank.ambienceVolume : 1f;
            musicSource.mute = muteAll;
            musicSource.volume = muteAll ? 0f : masterVolume * musicVolume * bankVol;
        }
    }

    /// <summary>
    /// Plays a randomized clip for the given SoundEventId.
    /// Safe no-op if AudioManager or clips are unassigned.
    /// </summary>
    public static void Play(SoundEventId eventId, float volumeScale = 1f)
    {
        if (Instance != null)
            Instance.PlayInternal(eventId, volumeScale);
    }

    public void PlayInternal(SoundEventId eventId, float volumeScale = 1f)
    {
        if (muteAll || soundBank == null)
            return;

        if (!soundBank.TryGetGroup(eventId, out SoundBankSO.SoundGroup group))
            return;

        float now = Time.unscaledTime;
        if (now < group.lastPlayTime + group.minCooldown)
            return;

        AudioClip clip = group.PickRandomClip();
        if (clip == null)
            return;

        if (sfxPool.Count == 0)
            InitializeAudioPool();

        AudioSource src = AcquireSource();
        if (src == null)
            return;

        group.lastPlayTime = now;

        float jitter = group.volumeJitter > 0f ? Random.Range(-group.volumeJitter, group.volumeJitter) : 0f;
        float finalVol = Mathf.Clamp01((group.baseVolume + jitter) * volumeScale * sfxVolume * masterVolume);

        float minPitch = Mathf.Min(group.pitchRange.x, group.pitchRange.y);
        float maxPitch = Mathf.Max(group.pitchRange.x, group.pitchRange.y);
        src.pitch = Mathf.Approximately(minPitch, maxPitch) ? minPitch : Random.Range(minPitch, maxPitch);
        src.volume = finalVol;
        src.clip = clip;
        src.Play();
    }

    public void PlayMusic(AudioClip clip, bool loop = true)
    {
        if (clip == null) return;
        if (musicSource == null) InitializeAudioPool();

        if (musicSource.clip == clip && musicSource.isPlaying)
            return;

        musicSource.clip = clip;
        musicSource.loop = loop;
        ApplySettings();
        musicSource.Play();
    }

    private AudioSource AcquireSource()
    {
        for (int i = 0; i < sfxPool.Count; i++)
        {
            int idx = (nextPoolIndex + i) % sfxPool.Count;
            if (!sfxPool[idx].isPlaying)
            {
                nextPoolIndex = (idx + 1) % sfxPool.Count;
                return sfxPool[idx];
            }
        }

        // All busy: round-robin steal oldest channel cleanly
        AudioSource stolen = sfxPool[nextPoolIndex];
        nextPoolIndex = (nextPoolIndex + 1) % sfxPool.Count;
        return stolen;
    }
}
