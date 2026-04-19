using UnityEngine;

public class PixelFlowBlockSlot : MonoBehaviour
{
    [SerializeField] private PixelFlowColor blockColor = PixelFlowColor.Red;
    [SerializeField] [Min(1)] private int health = 1;

    public PixelFlowColor BlockColor => blockColor;
    public int Health => health;
}
