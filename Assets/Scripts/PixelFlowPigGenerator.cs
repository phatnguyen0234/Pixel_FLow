using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class PixelFlowPigGenerator : MonoBehaviour
{
    [SerializeField] private PixelFlowPigAgent pigPrefab;
    [SerializeField] [Min(0f)] private float dispatchInterval = 0.35f;
    [SerializeField] private bool autoRefillFromRemainingBlocks = true;

    private readonly List<PixelFlowWaitingSlot> waitingSlots = new();
    private readonly Dictionary<PixelFlowWaitingSlot, PixelFlowPigAgent> reservedReturnSlots = new();

    private Transform runtimeRoot;
    private PixelFlowGameController controller;
    private PixelFlowConveyorLoop conveyor;
    private PixelFlowQueuePreviewManager previewManager;
    private float nextDispatchAllowedTime;
    private PixelFlowPigAgent pendingTrackEntryPig;

    public int RemainingQueueCount
    {
        get
        {
            int waitingCount = 0;
            foreach (PixelFlowWaitingSlot slot in waitingSlots)
            {
                if (slot != null && slot.CurrentPig != null)
                {
                    waitingCount++;
                }
            }

            return waitingCount + (previewManager != null ? previewManager.RemainingCount : 0);
        }
    }

    public PixelFlowPigAgent PigPrefab
    {
        get
        {
            if (pigPrefab == null && controller != null)
            {
                pigPrefab = controller.PigPrefab;
            }

            return pigPrefab;
        }
    }

    public Transform RuntimeRoot => runtimeRoot;
    public PixelFlowConveyorLoop Conveyor => conveyor;

    public bool AreWaitingSlotsFull()
    {
        if (waitingSlots.Count == 0)
        {
            return false;
        }

        foreach (PixelFlowWaitingSlot slot in waitingSlots)
        {
            if (slot == null || !slot.IsOccupied)
            {
                return false;
            }
        }

        return true;
    }

    public IReadOnlyList<PixelFlowPigAgent> GetWaitingPigs()
    {
        return waitingSlots
            .Where(slot => slot != null && slot.CurrentPig != null)
            .Select(slot => slot.CurrentPig)
            .ToList();
    }

    public void Configure(
        Transform waitingSlotsRoot,
        Transform targetRuntimeRoot,
        PixelFlowGameController targetController,
        PixelFlowConveyorLoop targetConveyor)
    {
        runtimeRoot = targetRuntimeRoot;
        controller = targetController;
        conveyor = targetConveyor;

        if (pigPrefab == null && controller != null)
        {
            pigPrefab = controller.PigPrefab;
        }

        waitingSlots.Clear();
        reservedReturnSlots.Clear();
        pendingTrackEntryPig = null;

        if (waitingSlotsRoot != null)
        {
            for (int index = 0; index < waitingSlotsRoot.childCount; index++)
            {
                PixelFlowWaitingSlot slot = waitingSlotsRoot.GetChild(index).GetComponent<PixelFlowWaitingSlot>();
                if (slot != null)
                {
                    waitingSlots.Add(slot);
                    slot.ClearSlot();
                }
            }
        }
    }

    public void SetPreviewManager(PixelFlowQueuePreviewManager manager)
    {
        previewManager = manager;
    }

    public bool TryDispatchPig(PixelFlowPigAgent pig)
    {
        if (pig == null || !CanDispatchAnotherPig())
        {
            return false;
        }

        if (pig.IsWaiting)
        {
            PixelFlowWaitingSlot slot = pig.CurrentSlot;
            if (slot == null || slot.CurrentPig != pig)
            {
                return false;
            }

            slot.ClearSlot();
        }
        else if (pig.IsInQueue)
        {
            if (previewManager == null || !previewManager.TryTakePig(pig))
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        pendingTrackEntryPig = pig;
        pig.Dispatch(controller);
        nextDispatchAllowedTime = Time.time + dispatchInterval;
        return true;
    }

    public void NotifyPigEnteredConveyor(PixelFlowPigAgent pig)
    {
        if (pendingTrackEntryPig == pig)
        {
            pendingTrackEntryPig = null;
        }
    }

    public void NotifyPigDispatchCancelled(PixelFlowPigAgent pig)
    {
        if (pendingTrackEntryPig == pig)
        {
            pendingTrackEntryPig = null;
        }
    }

    public bool TryAutoDispatch()
    {
        if (controller == null || !controller.AutoFinishMode || !controller.CanDispatchMorePigs())
        {
            return false;
        }

        PixelFlowColor? onlyRemainingColor = GetSingleRemainingBlockColor();
        if (!onlyRemainingColor.HasValue)
        {
            return false;
        }

        foreach (PixelFlowWaitingSlot slot in waitingSlots)
        {
            PixelFlowPigAgent pig = slot.CurrentPig;
            if (pig != null && pig.PigColor == onlyRemainingColor.Value)
            {
                return TryDispatchPig(pig);
            }
        }

        return false;
    }

    public void NotifyPigDepleted(PixelFlowPigAgent pig, PixelFlowWaitingSlot slot)
    {
        ReleaseReservedWaitingSlot(pig);

        if (slot != null && slot.CurrentPig == pig)
        {
            slot.ClearSlot();
        }

        controller.UnregisterPig(pig);
    }

    public bool TryReturnPigToWaitingSlot(PixelFlowPigAgent pig)
    {
        if (pig == null)
        {
            return false;
        }

        foreach (PixelFlowWaitingSlot slot in waitingSlots)
        {
            if (slot.IsOccupied)
            {
                continue;
            }

            controller.UnregisterPig(pig);
            slot.AssignPig(pig);
            pig.BeginReturnToWaitingSlot(slot);
            return true;
        }

        return false;
    }

    public bool TryReserveWaitingSlot(PixelFlowPigAgent pig, out PixelFlowWaitingSlot reservedSlot)
    {
        reservedSlot = null;
        if (pig == null)
        {
            return false;
        }

        foreach (PixelFlowWaitingSlot slot in waitingSlots)
        {
            if (slot.IsOccupied || reservedReturnSlots.ContainsKey(slot))
            {
                continue;
            }

            reservedReturnSlots[slot] = pig;
            reservedSlot = slot;
            return true;
        }

        return false;
    }

    public void CompleteReservedReturn(PixelFlowPigAgent pig, PixelFlowWaitingSlot slot)
    {
        if (pig == null || slot == null)
        {
            return;
        }

        controller.UnregisterPig(pig);
        if (reservedReturnSlots.TryGetValue(slot, out PixelFlowPigAgent reservedPig) && reservedPig == pig)
        {
            reservedReturnSlots.Remove(slot);
        }

        slot.AssignPig(pig);
    }

    public void ReleaseReservedWaitingSlot(PixelFlowPigAgent pig)
    {
        if (pig == null || reservedReturnSlots.Count == 0)
        {
            return;
        }

        PixelFlowWaitingSlot matchedSlot = null;
        foreach (KeyValuePair<PixelFlowWaitingSlot, PixelFlowPigAgent> pair in reservedReturnSlots)
        {
            if (pair.Value == pig)
            {
                matchedSlot = pair.Key;
                break;
            }
        }

        if (matchedSlot != null)
        {
            reservedReturnSlots.Remove(matchedSlot);
        }
    }

    public bool IsDeadlocked(IReadOnlyList<PixelFlowBlock> blocks)
    {
        if (blocks == null || blocks.Count == 0)
        {
            return false;
        }

        if (autoRefillFromRemainingBlocks && controller != null && controller.HasAnyBlocks)
        {
            return false;
        }

        HashSet<PixelFlowColor> availableColors = new();
        foreach (PixelFlowWaitingSlot slot in waitingSlots)
        {
            if (slot.CurrentPig != null)
            {
                availableColors.Add(slot.CurrentPig.PigColor);
            }
        }

        previewManager?.CollectAvailableColors(availableColors);

        foreach (PixelFlowBlock block in blocks)
        {
            if (block != null && availableColors.Contains(block.BlockColor))
            {
                return false;
            }
        }

        return true;
    }

    public bool IsGuaranteedWinPossible(IReadOnlyList<BlockSpawnData> blocks, IReadOnlyList<PigSpawnData> pigs)
    {
        HashSet<PixelFlowColor> pigColors = new();
        if (pigs != null)
        {
            foreach (PigSpawnData pig in pigs)
            {
                pigColors.Add(pig.color);
            }
        }

        if (blocks == null || blocks.Count == 0)
        {
            return true;
        }

        foreach (BlockSpawnData block in blocks)
        {
            if (!pigColors.Contains(block.color))
            {
                return false;
            }
        }

        return true;
    }

    public bool IsGuaranteedWinPossible(IReadOnlyList<PixelFlowBlockSpawn> blocks, IReadOnlyList<PixelFlowPigSpawn> pigs)
    {
        HashSet<PixelFlowColor> pigColors = new();
        if (pigs != null)
        {
            foreach (PixelFlowPigSpawn pig in pigs)
            {
                pigColors.Add(pig.Color);
            }
        }

        if (blocks == null || blocks.Count == 0)
        {
            return true;
        }

        foreach (PixelFlowBlockSpawn block in blocks)
        {
            if (!pigColors.Contains(block.Color))
            {
                return false;
            }
        }

        return true;
    }

    private PixelFlowColor? GetSingleRemainingBlockColor()
    {
        PixelFlowColor? color = null;
        foreach (PixelFlowBlock block in controller.GetBlocksSnapshot())
        {
            if (block == null)
            {
                continue;
            }

            if (!color.HasValue)
            {
                color = block.BlockColor;
                continue;
            }

            if (color.Value != block.BlockColor)
            {
                return null;
            }
        }

        return color;
    }

    private bool CanDispatchAnotherPig()
    {
        if (controller == null || !controller.HasAnyBlocks || !controller.CanDispatchMorePigs())
        {
            return false;
        }

        if (Time.time < nextDispatchAllowedTime)
        {
            return false;
        }

        if (pendingTrackEntryPig != null)
        {
            return false;
        }

        return controller.CanEnterConveyor();
    }
}
