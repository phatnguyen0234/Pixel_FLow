using System.Collections.Generic;
using UnityEngine;

public class PixelFlowQueuePreviewManager : MonoBehaviour
{
    [SerializeField] private PixelFlowQueueLaneController leftLane;
    [SerializeField] private PixelFlowQueueLaneController rightLane;
    [SerializeField] private PixelFlowPigGenerator pigGenerator;

    public int RemainingCount => (leftLane != null ? leftLane.RemainingCount : 0) + (rightLane != null ? rightLane.RemainingCount : 0);

    public void Configure(
        PixelFlowPigGenerator generator,
        Transform[] leftAnchors,
        Transform[] rightAnchors)
    {
        pigGenerator = generator;

        if (leftLane == null)
        {
            leftLane = EnsureLaneController("LeftLane", PixelFlowQueueLaneSide.Left, leftAnchors);
        }
        else
        {
            leftLane.Configure(PixelFlowQueueLaneSide.Left, leftAnchors);
        }

        if (rightLane == null)
        {
            rightLane = EnsureLaneController("RightLane", PixelFlowQueueLaneSide.Right, rightAnchors);
        }
        else
        {
            rightLane.Configure(PixelFlowQueueLaneSide.Right, rightAnchors);
        }
    }

    public void Setup(QueuePreviewConfig config)
    {
        List<PigSpawnData> leftData = config?.leftLane?.pigs ?? new List<PigSpawnData>();
        List<PigSpawnData> rightData = config?.rightLane?.pigs ?? new List<PigSpawnData>();

        leftLane?.Setup(leftData);
        rightLane?.Setup(rightData);
    }

    public bool TryDispatchFront(PixelFlowQueueLaneSide side)
    {
        PixelFlowQueueLaneController lane = side == PixelFlowQueueLaneSide.Left ? leftLane : rightLane;
        if (lane == null || !lane.CanTakeFront() || pigGenerator == null)
        {
            return false;
        }

        PigSpawnData frontPig = lane.PeekFront();
        if (!pigGenerator.TryDispatchPreviewPig(frontPig))
        {
            return false;
        }

        lane.ConsumeFront();
        return true;
    }

    private PixelFlowQueueLaneController EnsureLaneController(string laneName, PixelFlowQueueLaneSide side, Transform[] anchors)
    {
        Transform existing = transform.Find(laneName);
        GameObject laneObject = existing != null ? existing.gameObject : new GameObject(laneName);
        laneObject.transform.SetParent(transform, false);

        PixelFlowQueueLaneController laneController = laneObject.GetComponent<PixelFlowQueueLaneController>();
        if (laneController == null)
        {
            laneController = laneObject.AddComponent<PixelFlowQueueLaneController>();
        }

        laneController.Configure(side, anchors);
        return laneController;
    }
}
