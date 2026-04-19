using System.Collections.Generic;
using UnityEngine;

namespace PixelFlow.Architecture.Systems.WaitingSlots
{
    public class WaitingSlotManager : MonoBehaviour
    {
        [SerializeField] private Transform waitingSlotsRoot;

        public IReadOnlyList<PixelFlowWaitingSlot> CollectSlots()
        {
            List<PixelFlowWaitingSlot> slots = new();
            if (waitingSlotsRoot == null)
            {
                return slots;
            }

            for (int index = 0; index < waitingSlotsRoot.childCount; index++)
            {
                PixelFlowWaitingSlot slot = waitingSlotsRoot.GetChild(index).GetComponent<PixelFlowWaitingSlot>();
                if (slot != null)
                {
                    slots.Add(slot);
                }
            }

            return slots;
        }
    }
}
