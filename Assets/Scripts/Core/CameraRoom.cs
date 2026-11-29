using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// A trigger volume that assigns its PolygonCollider2D to the gameplay
/// CinemachineConfiner2D while occupied by the player.
/// </summary>
[RequireComponent(typeof(PolygonCollider2D))]
public sealed class CameraRoom : MonoBehaviour
{
    private static readonly List<CameraRoom> ActiveRooms = new List<CameraRoom>();

    [SerializeField] private PolygonCollider2D boundingShape;
    [SerializeField] private CinemachineConfiner2D confiner;
    [SerializeField] private int priority;

    private readonly HashSet<Collider2D> playerColliders = new HashSet<Collider2D>();

    private void Awake()
    {
        if (boundingShape == null)
            boundingShape = GetComponent<PolygonCollider2D>();

        if (confiner == null)
            Debug.LogError("CameraRoom requires a reference to the gameplay CinemachineConfiner2D.", this);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerInputHandler>() == null)
            return;

        if (playerColliders.Add(other) && playerColliders.Count == 1)
        {
            ActiveRooms.Add(this);
            ApplyBestRoom();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!playerColliders.Remove(other))
            return;

        if (playerColliders.Count == 0)
        {
            ActiveRooms.Remove(this);
            ApplyBestRoom();
        }
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        ActiveRooms.Remove(this);
        ApplyBestRoom();
    }

    private static void ApplyBestRoom()
    {
        CameraRoom best = null;
        for (int i = 0; i < ActiveRooms.Count; i++)
        {
            CameraRoom candidate = ActiveRooms[i];
            if (candidate == null)
                continue;

            if (best == null || candidate.priority >= best.priority)
                best = candidate;
        }

        if (best == null || best.confiner == null || best.boundingShape == null)
            return;

        best.confiner.BoundingShape2D = best.boundingShape;
        best.confiner.InvalidateBoundingShapeCache();
    }
}
