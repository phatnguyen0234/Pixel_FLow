using System.Collections.Generic;
using UnityEngine;

public class PixelFlowPigGenerator : MonoBehaviour
{
    [SerializeField] private PixelFlowPigAgent pigPrefab;
    [SerializeField] [Min(0f)] private float dispatchInterval = 0.35f;
    [SerializeField] private bool autoRefillFromRemainingBlocks = true;
    [SerializeField] [Min(1)] private int minAutoAmmoPerPig = 1;
    [SerializeField] [Min(0.1f)] private float queueRowSpacing = 0.85f;
    [SerializeField] [Min(0.1f)] private float queueDepthOffset = 1.15f;

    private readonly List<PixelFlowWaitingSlot> waitingSlots = new();
    private readonly Queue<PixelFlowPigSpawn> initialQueue = new();
    private readonly Queue<PixelFlowPigSpawn> futureQueue = new();
    private readonly List<PixelFlowPigAgent> queuedPigs = new();
    private readonly Dictionary<PixelFlowWaitingSlot, PixelFlowPigAgent> reservedReturnSlots = new();

    private Transform runtimeRoot;
    private PixelFlowGameController controller;
    private PixelFlowConveyorLoop conveyor;
    private PixelFlowQueuePreviewManager previewManager;
    private float nextDispatchAllowedTime;

    public int RemainingQueueCount => initialQueue.Count + futureQueue.Count + queuedPigs.Count + (previewManager != null ? previewManager.RemainingCount : 0);

    public void Configure(
        Transform waitingSlotsRoot,
        Transform targetRuntimeRoot,
        PixelFlowGameController targetController,
        PixelFlowConveyorLoop targetConveyor,
        List<PixelFlowPigSpawn> initialPigSpawns,
        List<PixelFlowPigSpawn> futurePigSpawns)
    {
        runtimeRoot = targetRuntimeRoot;
        controller = targetController;
        conveyor = targetConveyor;

        if (pigPrefab == null && controller != null)
        {
            pigPrefab = controller.PigPrefab;
        }

        waitingSlots.Clear();
        initialQueue.Clear();
        futureQueue.Clear();
        queuedPigs.Clear();
        reservedReturnSlots.Clear();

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

        if (initialPigSpawns != null)
        {
            foreach (PixelFlowPigSpawn spawn in initialPigSpawns)
            {
                initialQueue.Enqueue(spawn);
            }
        }

        if (futurePigSpawns != null)
        {
            foreach (PixelFlowPigSpawn spawn in futurePigSpawns)
            {
                futureQueue.Enqueue(spawn);
            }
        }

        SpawnQueuePigs();
    }

    public void SetPreviewManager(PixelFlowQueuePreviewManager manager)
    {
        previewManager = manager;
    }

    public bool TryDispatchPig(PixelFlowPigAgent pig)
    {
        if (pig == null || !pig.IsWaiting || !CanDispatchAnotherPig())
        {
            return false;
        }

        PixelFlowWaitingSlot slot = pig.CurrentSlot;
        if (slot != null)
        {
            if (slot.CurrentPig != pig)
            {
                return false;
            }

            slot.ClearSlot();
        }
        else
        {
            queuedPigs.Remove(pig);
        }

        pig.Dispatch(controller);
        controller.RegisterActivePig(pig);
        nextDispatchAllowedTime = Time.time + dispatchInterval;
        return true;
    }

    public bool TryDispatchPreviewPig(PigSpawnData spawnData)
    {
        if (!CanDispatchAnotherPig() || pigPrefab == null || runtimeRoot == null || conveyor == null)
        {
            return false;
        }

        PixelFlowPigAgent pig = PixelFlowPigAgent.CreateWaiting(
            pigPrefab,
            new PixelFlowPigSpawn(spawnData.color, Mathf.Max(1, spawnData.ammo)),
            conveyor,
            conveyor.GetEntryPosition(),
            runtimeRoot,
            null,
            this);

        pig.Dispatch(controller);
        controller.RegisterActivePig(pig);
        nextDispatchAllowedTime = Time.time + dispatchInterval;
        return true;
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

        Debug.Log($"TryReturnPigToWaitingSlot for {pig.name}: waitingSlots={waitingSlots.Count}");

        foreach (PixelFlowWaitingSlot slot in waitingSlots)
        {
            if (slot.IsOccupied)
            {
                Debug.Log($"Slot {slot.name} occupied by {slot.CurrentPig?.name}");
                continue;
            }

            controller.UnregisterPig(pig);
            slot.AssignPig(pig);
            Debug.Log($"Returning {pig.name} to slot {slot.name}");
            pig.BeginReturnToWaitingSlot(slot);
            return true;
        }

        Debug.LogWarning($"No empty waiting slot for {pig.name}");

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
            Debug.Log($"Reserved slot {slot.name} for {pig.name}");
            return true;
        }

        Debug.LogWarning($"No reservable waiting slot for {pig.name}");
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

        Debug.Log($"CompleteReservedReturn: assigning {pig.name} to {slot.name}");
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

        foreach (PixelFlowPigAgent queuedPig in queuedPigs)
        {
            if (queuedPig != null)
            {
                availableColors.Add(queuedPig.PigColor);
            }
        }

        foreach (PixelFlowPigSpawn queuedPig in initialQueue)
        {
            availableColors.Add(queuedPig.Color);
        }

        foreach (PixelFlowPigSpawn queuedPig in futureQueue)
        {
            availableColors.Add(queuedPig.Color);
        }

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

    private void SpawnQueuePigs()
    {
        if (pigPrefab == null || runtimeRoot == null || conveyor == null || waitingSlots.Count == 0)
        {
            return;
        }

        List<PixelFlowPigSpawn> allQueuedPigs = new();
        while (initialQueue.Count > 0)
        {
            allQueuedPigs.Add(initialQueue.Dequeue());
        }

        while (futureQueue.Count > 0)
        {
            allQueuedPigs.Add(futureQueue.Dequeue());
        }

        for (int index = 0; index < allQueuedPigs.Count; index++)
        {
            PixelFlowPigSpawn spawn = allQueuedPigs[index];
            PixelFlowPigAgent pig = PixelFlowPigAgent.CreateWaiting(
                pigPrefab,
                spawn,
                conveyor,
                GetQueuePosition(index),
                runtimeRoot,
                null,
                this);
            queuedPigs.Add(pig);
        }
    }

    private bool TryEnqueueFromRemainingBlocks()
    {
        if (controller == null)
        {
            return false;
        }

        IReadOnlyList<PixelFlowBlock> snapshot = controller.GetBlocksSnapshot();
        if (snapshot == null || snapshot.Count == 0)
        {
            return false;
        }

        Dictionary<PixelFlowColor, int> counts = new();
        foreach (PixelFlowBlock block in snapshot)
        {
            if (block == null)
            {
                continue;
            }

            if (!counts.ContainsKey(block.BlockColor))
            {
                counts[block.BlockColor] = 0;
            }

            counts[block.BlockColor]++;
        }

        if (counts.Count == 0)
        {
            return false;
        }

        PixelFlowColor selectedColor = PixelFlowColor.Red;
        int highestCount = -1;
        foreach ((PixelFlowColor color, int count) in counts)
        {
            if (count > highestCount)
            {
                highestCount = count;
                selectedColor = color;
            }
        }

        int ammo = Mathf.Max(minAutoAmmoPerPig, highestCount);
        SpawnQueuedPig(new PixelFlowPigSpawn(selectedColor, ammo), queuedPigs.Count);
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

    private bool HasQueuedPig()
    {
        return initialQueue.Count > 0 || futureQueue.Count > 0 || queuedPigs.Count > 0;
    }

    private PixelFlowPigSpawn DequeueNextPig()
    {
        if (initialQueue.Count > 0)
        {
            return initialQueue.Dequeue();
        }

        return futureQueue.Dequeue();
    }

    private void SpawnQueuedPig(PixelFlowPigSpawn spawn, int queueIndex)
    {
        if (pigPrefab == null || runtimeRoot == null || conveyor == null || waitingSlots.Count == 0)
        {
            return;
        }

        PixelFlowPigAgent pig = PixelFlowPigAgent.CreateWaiting(
            pigPrefab,
            spawn,
            conveyor,
            GetQueuePosition(queueIndex),
            runtimeRoot,
            null,
            this);
        queuedPigs.Add(pig);
    }

    private Vector3 GetQueuePosition(int queueIndex)
    {
        int slotCount = Mathf.Max(1, waitingSlots.Count);
        int column = queueIndex % slotCount;
        int row = queueIndex / slotCount;
        Vector3 slotBase = waitingSlots[column].GetStandPosition();
        return slotBase + Vector3.back * (queueDepthOffset + (row * queueRowSpacing));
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

        return controller.CanEnterConveyor();
    }
}
