using System;
using System.Collections.Generic;

/// <summary>
/// Runtime registry persisting defeated One-Time Bosses and unlocked BossGates
/// across PlayerRespawn scene reloads.
/// </summary>
public static class WorldPersistenceRegistry
{
    private static readonly HashSet<string> DefeatedPermanentEnemies = new HashSet<string>();
    private static readonly HashSet<string> OpenedGates = new HashSet<string>();

    public static event Action<string> OnPermanentEnemyDefeated;
    public static event Action<string> OnGateOpened;

    public static bool IsEnemyDefeated(string persistentId)
    {
        return !string.IsNullOrEmpty(persistentId) && DefeatedPermanentEnemies.Contains(persistentId);
    }

    public static void MarkEnemyDefeated(string persistentId)
    {
        if (string.IsNullOrEmpty(persistentId))
            return;

        if (DefeatedPermanentEnemies.Add(persistentId))
            OnPermanentEnemyDefeated?.Invoke(persistentId);
    }

    public static bool IsGateOpened(string gateId)
    {
        return !string.IsNullOrEmpty(gateId) && OpenedGates.Contains(gateId);
    }

    public static void MarkGateOpened(string gateId)
    {
        if (string.IsNullOrEmpty(gateId))
            return;

        if (OpenedGates.Add(gateId))
            OnGateOpened?.Invoke(gateId);
    }

    /// <summary>
    /// Clears all persisted world deaths and gates (used when starting a brand-new run or in unit tests).
    /// </summary>
    public static void ResetAll()
    {
        DefeatedPermanentEnemies.Clear();
        OpenedGates.Clear();
    }
}
