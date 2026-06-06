using System.Collections.Generic;
using UnityEngine;

public class PixelFlowQueueColumnController : MonoBehaviour
{
    private const int MaxVisiblePreviewPigs = 3;

    [SerializeField] private int columnIndex;
    [SerializeField] private Transform[] anchors = new Transform[0];

    private readonly List<PixelFlowPigAgent> pigs = new();

    public int RemainingCount => pigs.Count;

    public void Configure(int index, Transform[] columnAnchors)
    {
        columnIndex = index;
        anchors = columnAnchors ?? new Transform[0];
    }

    public void SetupRuntime(
        IReadOnlyList<PixelFlowPigSpawn> spawns,
        PixelFlowPigAgent pigPrefab,
        PixelFlowConveyorLoop conveyor,
        Transform runtimeRoot,
        PixelFlowPigGenerator owner)
    {
        ClearRuntimePigs();

        if (spawns == null || pigPrefab == null || conveyor == null || runtimeRoot == null)
        {
            return;
        }

        for (int index = 0; index < spawns.Count; index++)
        {
            Vector3 startPosition = GetAnchorPosition(index);
            PixelFlowPigAgent pig = PixelFlowPigAgent.CreateQueued(
                pigPrefab,
                spawns[index],
                conveyor,
                startPosition,
                runtimeRoot,
                owner,
                columnIndex);
            pigs.Add(pig);
        }

        RealignPigs();
    }

    public bool HasFrontPig()
    {
        return GetFrontPig() != null;
    }

    public PixelFlowPigAgent GetFrontPig()
    {
        for (int index = 0; index < pigs.Count; index++)
        {
            if (pigs[index] != null)
            {
                return pigs[index];
            }
        }

        return null;
    }

    public bool ContainsFrontPig(PixelFlowPigAgent pig)
    {
        return pig != null && GetFrontPig() == pig;
    }

    public bool TryTakeFrontPig(out PixelFlowPigAgent pig)
    {
        pig = GetFrontPig();
        if (pig == null)
        {
            return false;
        }

        pigs.Remove(pig);
        RealignPigs();
        return true;
    }

    public bool TryTakePig(PixelFlowPigAgent pig)
    {
        if (!ContainsFrontPig(pig))
        {
            return false;
        }

        pigs.Remove(pig);
        RealignPigs();
        return true;
    }

    public void RealignPigs()
    {
        for (int index = 0; index < pigs.Count; index++)
        {
            PixelFlowPigAgent pig = pigs[index];
            if (pig == null)
            {
                continue;
            }

            pig.SetQueueState(GetAnchorPosition(index), columnIndex);
            pig.SetQueuePreviewVisible(index < MaxVisiblePreviewPigs);
        }
    }

    public void CollectAvailableColors(HashSet<PixelFlowColor> availableColors)
    {
        if (availableColors == null)
        {
            return;
        }

        foreach (PixelFlowPigAgent pig in pigs)
        {
            if (pig != null)
            {
                availableColors.Add(pig.PigColor);
            }
        }
    }

    private Vector3 GetAnchorPosition(int rowIndex)
    {
        int previewRowIndex = Mathf.Clamp(rowIndex, 0, MaxVisiblePreviewPigs - 1);
        if (anchors != null && previewRowIndex < anchors.Length && anchors[previewRowIndex] != null)
        {
            return anchors[previewRowIndex].position;
        }

        return transform.position + new Vector3(0f, 0f, -(previewRowIndex * 0.85f));
    }

    private void ClearRuntimePigs()
    {
        for (int index = pigs.Count - 1; index >= 0; index--)
        {
            PixelFlowPigAgent pig = pigs[index];
            if (pig == null)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(pig.gameObject);
            }
            else
            {
                DestroyImmediate(pig.gameObject);
            }
        }

        pigs.Clear();
    }
}
