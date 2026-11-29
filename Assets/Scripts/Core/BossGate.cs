using UnityEngine;

/// <summary>
/// Barrier or door that permanently unlocks once a designated One-Time Boss / enemy is defeated,
/// opening progression paths to new areas across scene reloads.
/// </summary>
public class BossGate : MonoBehaviour
{
    #region Shared Configuration & Lifecycle

    [Header("Unlock Condition")]
    [Tooltip("Exact persistentId of the OneTimeKill boss/enemy that unlocks this gate.")]
    public string requiredBossId;
    [Tooltip("Optional unique ID for this gate itself.")]
    public string gateId;

    [Header("Gate Visuals & Colliders")]
    [Tooltip("Colliders to disable when unlocked. If empty, searches this object and children.")]
    [SerializeField] private Collider2D[] gateColliders;
    [Tooltip("Objects to hide when unlocked (e.g. barrier door sprites).")]
    [SerializeField] private GameObject[] objectsToHideOnUnlock;
    [Tooltip("Objects to show when unlocked (e.g. open portal/shrine effects).")]
    [SerializeField] private GameObject[] objectsToShowOnUnlock;

    public bool IsUnlocked { get; private set; }

    private void Awake()
    {
        if (gateColliders == null || gateColliders.Length == 0)
            gateColliders = GetComponentsInChildren<Collider2D>(true);

        if (WorldPersistenceRegistry.IsGateOpened(gateId) || WorldPersistenceRegistry.IsEnemyDefeated(requiredBossId))
            UnlockGate();
    }

    private void OnEnable()
    {
        WorldPersistenceRegistry.OnPermanentEnemyDefeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        WorldPersistenceRegistry.OnPermanentEnemyDefeated -= HandleBossDefeated;
    }

    #endregion

    #region Unlock Logic

    private void HandleBossDefeated(string defeatedId)
    {
        if (!IsUnlocked && !string.IsNullOrEmpty(requiredBossId) && defeatedId == requiredBossId)
            UnlockGate();
    }

    public void UnlockGate()
    {
        if (IsUnlocked) return;
        IsUnlocked = true;

        if (gateColliders == null || gateColliders.Length == 0)
            gateColliders = GetComponentsInChildren<Collider2D>(true);

        WorldPersistenceRegistry.MarkGateOpened(gateId);

        if (gateColliders != null)
        {
            for (int i = 0; i < gateColliders.Length; i++)
            {
                if (gateColliders[i] != null)
                    gateColliders[i].enabled = false;
            }
        }

        if (objectsToHideOnUnlock != null)
        {
            for (int i = 0; i < objectsToHideOnUnlock.Length; i++)
            {
                if (objectsToHideOnUnlock[i] != null)
                    objectsToHideOnUnlock[i].SetActive(false);
            }
        }

        if (objectsToShowOnUnlock != null)
        {
            for (int i = 0; i < objectsToShowOnUnlock.Length; i++)
            {
                if (objectsToShowOnUnlock[i] != null)
                    objectsToShowOnUnlock[i].SetActive(true);
            }
        }
    }

    #endregion
}
