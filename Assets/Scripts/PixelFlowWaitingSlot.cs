using UnityEngine;

public class PixelFlowWaitingSlot : MonoBehaviour
{
    [SerializeField] private PixelFlowPigAgent currentPig;

    public bool IsOccupied => currentPig != null;
    public PixelFlowPigAgent CurrentPig => currentPig;

    public Vector3 GetStandPosition()
    {
        return transform.position + Vector3.up * 0.35f;
    }

    public void AssignPig(PixelFlowPigAgent pig)
    {
        currentPig = pig;
    }

    public void ClearSlot()
    {
        currentPig = null;
    }
}
