using System.Collections.Generic;
using UnityEngine;

namespace PixelFlow.Architecture.Gameplay.Board
{
    public class BoardManager : MonoBehaviour
    {
        [SerializeField] private Transform blockSlotsRoot;

        public IReadOnlyList<CellData> BuildCellsFromScene()
        {
            List<CellData> cells = new();
            if (blockSlotsRoot == null)
            {
                return cells;
            }

            PixelFlowBlockSlot[] slots = blockSlotsRoot.GetComponentsInChildren<PixelFlowBlockSlot>(true);
            for (int index = 0; index < slots.Length; index++)
            {
                PixelFlowBlockSlot slot = slots[index];
                cells.Add(new CellData
                {
                    gridPosition = new Vector2Int(index, 0),
                    playable = true,
                    color = slot.BlockColor,
                    hp = slot.Health,
                    occupancy = CellOccupancy.Filled,
                    worldPosition = slot.transform.position
                });
            }

            return cells;
        }
    }
}
