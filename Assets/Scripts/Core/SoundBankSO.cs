using System;
using System.Collections.Generic;
using UnityEngine;

public enum SoundEventId
{
    LightSwing,
    HeavySwing,
    CombatArtSwing,
    SwordHitImpact,
    Deflect,
    Block,
    PlayerHitTaken,
    PlayerPostureBroken,
    DeathblowFinisher,
    Footstep,
    Jump,
    WallJump,
    Land,
    Dash,
    KunaiThrow,
    KunaiStick,
    KunaiTeleport,
    PlayerDeath,
    CheckpointActivate,
    HazardHit
}

/// <summary>
/// Centralized sound bank holding randomized multi-clip SoundGroups per gameplay event.
/// Upload 1 or multiple AudioClips per event to eliminate audio repetition automatically.
/// </summary>
[CreateAssetMenu(fileName = "SoundBank", menuName = "LunaReth/Sound Bank")]
public class SoundBankSO : ScriptableObject
{
    [Serializable]
    public class SoundGroup
    {
        public SoundEventId eventId;
        [Tooltip("Upload 1 or more clip variations. Played randomly without back-to-back repeats.")]
        public AudioClip[] clips = Array.Empty<AudioClip>();

        [Range(0f, 1.5f)] public float baseVolume = 1f;
        [Range(0f, 0.35f)] public float volumeJitter = 0.08f;

        [Tooltip("Min/Max playback pitch randomization (1,1 = fixed pitch).")]
        public Vector2 pitchRange = new Vector2(0.94f, 1.06f);

        [Tooltip("Minimum seconds between triggers of this same event (prevents AoE volume spikes).")]
        [Min(0f)] public float minCooldown = 0.03f;

        [NonSerialized] public int lastClipIndex = -1;
        [NonSerialized] public float lastPlayTime = -100f;

        /// <summary>
        /// Picks a random valid clip index, avoiding the previous clip when multiple valid clips exist.
        /// Pure method suitable for deterministic unit testing and zero-GC runtime playback.
        /// </summary>
        public AudioClip PickRandomClip(System.Func<int, int, int> randomRange = null)
        {
            if (clips == null || clips.Length == 0)
                return null;

            // Count non-null clips without heap allocations
            int validCount = 0;
            int singleValidIndex = -1;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    validCount++;
                    singleValidIndex = i;
                }
            }

            if (validCount == 0)
                return null;

            if (validCount == 1)
            {
                lastClipIndex = singleValidIndex;
                return clips[singleValidIndex];
            }

            int pickMax = validCount;
            // Exclude previous valid clip when >= 2 valid clips exist
            bool canExcludeLast = lastClipIndex >= 0 && lastClipIndex < clips.Length && clips[lastClipIndex] != null;
            int targetOrdinal = (randomRange ?? DefaultRandomRange)(0, canExcludeLast ? pickMax - 1 : pickMax);

            int ordinal = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                if (canExcludeLast && i == lastClipIndex) continue;

                if (ordinal == targetOrdinal)
                {
                    lastClipIndex = i;
                    return clips[i];
                }
                ordinal++;
            }

            return clips[singleValidIndex];
        }

        private static int DefaultRandomRange(int minInclusive, int maxExclusive)
        {
            return UnityEngine.Random.Range(minInclusive, maxExclusive);
        }
    }

    [Header("Background Music / Ambience")]
    public AudioClip defaultAmbience;
    [Range(0f, 1f)] public float ambienceVolume = 0.45f;

    [Header("Gameplay SFX Groups (All Events Pre-Listed)")]
    public List<SoundGroup> soundGroups = new List<SoundGroup>();

    private readonly Dictionary<SoundEventId, SoundGroup> lookup = new Dictionary<SoundEventId, SoundGroup>();

    private void OnEnable()
    {
        EnsureAllEventsPresent();
        RebuildLookup();
    }

    private void OnValidate()
    {
        EnsureAllEventsPresent();
        RebuildLookup();
    }

    [ContextMenu("Populate Missing Sound Events")]
    public void EnsureAllEventsPresent()
    {
        if (soundGroups == null)
            soundGroups = new List<SoundGroup>();

        Array values = Enum.GetValues(typeof(SoundEventId));
        foreach (SoundEventId id in values)
        {
            bool exists = false;
            for (int i = 0; i < soundGroups.Count; i++)
            {
                if (soundGroups[i] != null && soundGroups[i].eventId == id)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                soundGroups.Add(new SoundGroup { eventId = id });
            }
        }
    }

    public void RebuildLookup()
    {
        lookup.Clear();
        if (soundGroups == null) return;

        for (int i = 0; i < soundGroups.Count; i++)
        {
            SoundGroup g = soundGroups[i];
            if (g != null && !lookup.ContainsKey(g.eventId))
                lookup.Add(g.eventId, g);
        }
    }

    public bool TryGetGroup(SoundEventId id, out SoundGroup group)
    {
        if (lookup.Count == 0 && soundGroups != null && soundGroups.Count > 0)
            RebuildLookup();
        return lookup.TryGetValue(id, out group);
    }
}
