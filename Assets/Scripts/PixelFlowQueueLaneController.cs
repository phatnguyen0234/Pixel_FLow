using System.Collections.Generic;
using UnityEngine;

public class PixelFlowQueueLaneController : MonoBehaviour
{
    [SerializeField] private PixelFlowQueueLaneSide laneSide;
    [SerializeField] private Transform[] anchors = new Transform[3];

    private readonly List<PigSpawnData> laneData = new();
    private readonly List<PixelFlowPigPreviewItem> activeViews = new();

    public int RemainingCount => laneData.Count;

    public void Configure(PixelFlowQueueLaneSide side, Transform[] laneAnchors)
    {
        laneSide = side;
        anchors = laneAnchors;
    }

    public void Setup(List<PigSpawnData> data)
    {
        laneData.Clear();
        if (data != null)
        {
            laneData.AddRange(data);
        }

        RefreshView();
    }

    public bool CanTakeFront()
    {
        return laneData.Count > 0;
    }

    public PigSpawnData PeekFront()
    {
        return laneData.Count > 0 ? laneData[0] : default;
    }

    public void ConsumeFront()
    {
        if (laneData.Count == 0)
        {
            return;
        }

        laneData.RemoveAt(0);
        RefreshView();
    }

    public void RefreshView()
    {
        ClearViews();

        if (anchors == null)
        {
            return;
        }

        int count = Mathf.Min(anchors.Length, laneData.Count);
        for (int index = 0; index < count; index++)
        {
            if (anchors[index] == null)
            {
                continue;
            }

            GameObject viewObject = new($"Preview_{laneSide}_{index}");
            viewObject.transform.SetParent(transform, false);
            viewObject.transform.position = anchors[index].position;
            PixelFlowPigPreviewItem view = viewObject.AddComponent<PixelFlowPigPreviewItem>();
            view.Setup(laneData[index], laneSide, index);
            activeViews.Add(view);
        }
    }

    private void ClearViews()
    {
        for (int index = activeViews.Count - 1; index >= 0; index--)
        {
            if (activeViews[index] == null)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(activeViews[index].gameObject);
            }
            else
            {
                DestroyImmediate(activeViews[index].gameObject);
            }
        }

        activeViews.Clear();
    }
}
