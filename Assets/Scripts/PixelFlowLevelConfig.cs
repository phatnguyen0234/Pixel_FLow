using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LevelConfig", menuName = "PixelFlow/Level Config")]
public class PixelFlowLevelConfig : ScriptableObject
{
    [Header("Flow")]
    [Min(1)] public int waitingSlotCount = 5;
    [Min(1)] public int conveyorCapacity = 5;
    public bool autoFinishMode;
    [Min(0.1f)] public float autoFireRange = 2f;
    [Min(0.01f)] public float autoFireInterval = 0.06f;

    [Header("Board")]
    public PixelFlowBoardSourceMode boardSourceMode = PixelFlowBoardSourceMode.BoardData;
    public PixelFlowBoardData board = new();

    [Header("Pigs")]
    public PixelFlowPigQueueMode pigQueueMode = PixelFlowPigQueueMode.Manual;
    [Min(1)] public int autoPigAmmoPerSpawn = 1;
    [Min(0)] public int queueColumnCount = 0;
    public List<PigSpawnData> initialQueue = new();
    public List<PigSpawnData> futureQueue = new();
    public List<PigSpawnData> pigQueue = new();
    public QueuePreviewConfig previewQueue = new();

    [Header("Blocks")]
    public List<BlockSpawnData> blocks = new();

    [Header("Obstacles")]
    public List<ObstacleSpawnData> obstacles = new();
}

public enum PixelFlowBoardSourceMode
{
    SceneAnchors = 0,
    BoardData = 1,
    FallbackAny = 2
}

public enum PixelFlowPigQueueMode
{
    Manual = 0,
    MatchBlockColorRatio = 1
}

[Serializable]
public struct PigSpawnData
{
    public PixelFlowColor color;
    [Min(1)] public int ammo;
}

[Serializable]
public class QueueColumnData
{
    public List<PigSpawnData> pigs = new();
}

[Serializable]
public class QueuePreviewConfig
{
    public List<QueueColumnData> columns = new();

    public bool HasAnyPigs
    {
        get
        {
            if (columns == null)
            {
                return false;
            }

            foreach (QueueColumnData column in columns)
            {
                if (column != null && column.pigs != null && column.pigs.Count > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

[Serializable]
public struct BlockSpawnData
{
    public Vector3 position;
    public PixelFlowColor color;
    [Min(1)] public int health;
    [Min(0)] public int layer;
}

[Serializable]
public struct ObstacleSpawnData
{
    public Vector3 position;
    public Vector3 scale;
}
