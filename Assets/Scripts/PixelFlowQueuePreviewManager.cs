using System.Collections.Generic;
using UnityEngine;

public class PixelFlowQueuePreviewManager : MonoBehaviour
{
    [SerializeField] private PixelFlowPigGenerator pigGenerator;
    [SerializeField] private List<PixelFlowQueueColumnController> columns = new();

    public int RemainingCount
    {
        get
        {
            int total = 0;
            foreach (PixelFlowQueueColumnController column in columns)
            {
                total += column != null ? column.RemainingCount : 0;
            }
            return total;
        }
    }

    public void Configure(PixelFlowPigGenerator generator, List<Transform[]> columnAnchors)
    {
        pigGenerator = generator;
        EnsureColumnControllers(columnAnchors.Count);

        for (int index = 0; index < columns.Count; index++)
        {
            Transform[] anchors = index < columnAnchors.Count ? columnAnchors[index] : null;
            columns[index].Configure(index, anchors);
        }
    }

    public void SetupRuntime(
        IReadOnlyList<List<PixelFlowPigSpawn>> queueColumns,
        PixelFlowPigAgent pigPrefab,
        PixelFlowConveyorLoop conveyor,
        Transform runtimeRoot,
        PixelFlowPigGenerator owner)
    {
        int count = queueColumns?.Count ?? 0;
        EnsureColumnControllers(count);

        for (int index = 0; index < columns.Count; index++)
        {
            IReadOnlyList<PixelFlowPigSpawn> spawns =
                index < count && queueColumns[index] != null
                    ? queueColumns[index]
                    : null;

            columns[index].SetupRuntime(spawns, pigPrefab, conveyor, runtimeRoot, owner);
        }
    }

    public bool IsFrontPig(PixelFlowPigAgent pig)
    {
        if (pig == null)
        {
            return false;
        }

        int columnIndex = pig.QueueColumnIndex;
        if (columnIndex < 0 || columnIndex >= columns.Count)
        {
            return false;
        }

        PixelFlowQueueColumnController column = columns[columnIndex];
        return column != null && column.ContainsFrontPig(pig);
    }

    public bool TryTakePig(PixelFlowPigAgent pig)
    {
        if (pig == null)
        {
            return false;
        }

        int columnIndex = pig.QueueColumnIndex;
        if (columnIndex < 0 || columnIndex >= columns.Count)
        {
            return false;
        }

        PixelFlowQueueColumnController column = columns[columnIndex];
        return column != null && column.TryTakePig(pig);
    }

    public bool TryDispatchFront(int columnIndex)
    {
        if (columnIndex < 0 || columnIndex >= columns.Count || pigGenerator == null)
        {
            return false;
        }

        PixelFlowQueueColumnController column = columns[columnIndex];
        if (column == null)
        {
            return false;
        }

        PixelFlowPigAgent pig = column.GetFrontPig();
        return pig != null && pigGenerator.TryDispatchPig(pig);
    }

    public void CollectAvailableColors(HashSet<PixelFlowColor> availableColors)
    {
        foreach (PixelFlowQueueColumnController column in columns)
        {
            column?.CollectAvailableColors(availableColors);
        }
    }

    private void EnsureColumnControllers(int count)
    {
        while (columns.Count < count)
        {
            int index = columns.Count;
            GameObject columnObject = new($"PreviewColumn_{index}");
            columnObject.transform.SetParent(transform, false);
            columns.Add(columnObject.AddComponent<PixelFlowQueueColumnController>());
        }
    }
}
