using UnityEngine;

public enum PixelFlowPathMarkerType
{
    EntryPoint,
    LapMarker,
    ReturnGate
}

public class PixelFlowPathMarker : MonoBehaviour
{
    [SerializeField] private PixelFlowPathMarkerType markerType;
    [SerializeField] [Min(0.05f)] private float triggerRadius = 0.5f;

    public PixelFlowPathMarkerType MarkerType => markerType;
    public float TriggerRadius => triggerRadius;

    private void OnDrawGizmos()
    {
        Gizmos.color = markerType switch
        {
            PixelFlowPathMarkerType.EntryPoint => new Color(0.45f, 0.85f, 0.60f, 0.6f),
            PixelFlowPathMarkerType.LapMarker => new Color(0.95f, 0.85f, 0.30f, 0.6f),
            _ => new Color(0.80f, 0.86f, 0.96f, 0.6f)
        };

        Gizmos.DrawSphere(transform.position, triggerRadius);
    }
}
