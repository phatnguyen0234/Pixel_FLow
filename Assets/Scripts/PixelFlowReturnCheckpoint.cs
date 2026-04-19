using UnityEngine;

public class PixelFlowReturnCheckpoint : MonoBehaviour
{
    [SerializeField] [Min(0.05f)] private float triggerRadius = 0.4f;

    public float TriggerRadius => triggerRadius;

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.80f, 0.86f, 0.96f, 0.55f);
        Gizmos.DrawSphere(transform.position, triggerRadius);
    }
}
