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
        TryMarkLap(other);
    }

    //private void OnTriggerStay(Collider other)
    //{
    //    TryMarkLap(other);
    //}

    private void TryMarkLap(Collider other)
    {
        PixelFlowPigAgent pig = other.GetComponentInParent<PixelFlowPigAgent>();
        if (pig == null)
        {
            return;
        }

        Debug.Log($"LapMarker hit {pig.name} at {pig.transform.position}");
        pig.MarkLapComplete();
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
