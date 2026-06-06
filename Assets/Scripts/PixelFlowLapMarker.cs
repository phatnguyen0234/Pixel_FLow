using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class PixelFlowLapMarker : MonoBehaviour
{
    private BoxCollider markerCollider;

    private void Awake()
    {
        CacheCollider();
        ConfigureCollider();
    }

    private void Reset()
    {
        CacheCollider();
        ConfigureCollider();
    }

    private void OnValidate()
    {
        CacheCollider();
        ConfigureCollider();
    }

    private void OnTriggerEnter(Collider other)
    {
        UpdateLapMarkerState(other, true);
    }

    private void OnTriggerExit(Collider other)
    {
        UpdateLapMarkerState(other, false);
    }

    private void UpdateLapMarkerState(Collider other, bool isInside)
    {
        PixelFlowPigAgent pig = other.GetComponentInParent<PixelFlowPigAgent>();
        if (pig == null)
        {
            return;
        }

        if (isInside)
        {
            Debug.Log($"LapMarker hit {pig.name} at {pig.transform.position}");
            pig.MarkLapComplete();
        }

        pig.SetInsideLapMarker(isInside);
    }

    private void CacheCollider()
    {
        markerCollider = GetComponent<BoxCollider>();
    }

    private void ConfigureCollider()
    {
        if (markerCollider == null)
        {
            return;
        }

        markerCollider.isTrigger = true;
        markerCollider.center = Vector3.zero;
        markerCollider.size = new Vector3(1.2f, 1.2f, 1.2f);
    }
}
