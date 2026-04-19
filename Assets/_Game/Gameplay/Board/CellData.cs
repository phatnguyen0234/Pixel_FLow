using UnityEngine;

namespace PixelFlow.Architecture.Gameplay.Board
{
    [System.Serializable]
    public class CellData
    {
        public Vector2Int gridPosition;
        public bool playable;
        public PixelFlowColor color;
        public int hp;
        public CellOccupancy occupancy;
        public Vector3 worldPosition;
    }
}
