using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class PixelFlowReturnGate : MonoBehaviour
{
    private BoxCollider gateCollider;
    private PixelFlowPathMarker marker;

    private void Awake()
    {
        CacheComponents();
        ConfigureCollider();
    }

    private void Reset()
    {
        CacheComponents();
        ConfigureCollider();
    }

    private void OnValidate()
    {
        CacheComponents();
        ConfigureCollider();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryReturn(other);
    }


    private void CacheComponents()
    {
        gateCollider = GetComponent<BoxCollider>();
        marker = GetComponent<PixelFlowPathMarker>();
    }

    private void ConfigureCollider()
    {
        if (gateCollider == null)
        {
            return;
        }

        gateCollider.isTrigger = true;
        float radius = marker != null ? Mathf.Max(0.3f, marker.TriggerRadius) : 0.6f;
        gateCollider.center = Vector3.zero;
        gateCollider.size = new Vector3(radius * 0.9f, 1.2f, radius * 0.9f);
    }

    private void TryReturn(Collider other)
    {
        if (gateCollider == null)
        {
            return;
        }

        PixelFlowPigAgent pig = other.GetComponentInParent<PixelFlowPigAgent>();
        if (pig == null)
        {
            return;
        }

        Debug.Log($"ReturnGate(gray) saw {pig.name} at {pig.transform.position}");
        pig.TryReturnToWaitingSlot();
    }
}
