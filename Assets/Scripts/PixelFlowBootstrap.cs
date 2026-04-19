using System.Collections.Generic;
using UnityEngine;

public enum PixelFlowColor
{
    Red,
    Blue,
    Green,
    Yellow
}

public static class PixelFlowPalette
{
    public static Color ToUnityColor(this PixelFlowColor color)
    {
        return color switch
        {
            PixelFlowColor.Red => new Color(0.96f, 0.41f, 0.75f),
            PixelFlowColor.Blue => new Color(0.33f, 0.89f, 0.96f),
            PixelFlowColor.Green => new Color(0.24f, 0.78f, 0.36f),
            PixelFlowColor.Yellow => new Color(0.95f, 0.78f, 0.22f),
            _ => Color.white
        };
    }
}

public class PixelFlowBootstrap : MonoBehaviour
{
    [SerializeField] private bool buildOnAwake = true;
    [SerializeField] private bool recreateIfExists;
    [SerializeField] private bool useSceneLayout = true;
    [SerializeField] private bool autoCreatePreviewAnchors = false;
    [SerializeField] private PixelFlowLevelConfig levelConfig;
    [SerializeField] private PixelFlowGameController gameController;
    [SerializeField] private PixelFlowConveyorLoop conveyorLoop;
    [SerializeField] private PixelFlowPigGenerator pigGenerator;
    [SerializeField] private PixelFlowInputManager inputManager;
    [SerializeField] private PixelFlowQueuePreviewManager queuePreviewManager;
    [SerializeField] private PixelFlowObstacle obstaclePrefab;
    [SerializeField] private Transform runtimeRoot;
    [SerializeField] private Transform waitingSlotsRoot;
    [SerializeField] private Transform levelAnchorsRoot;
    [SerializeField] private Transform previewRoot;

    private void Reset()
    {
        CacheSceneReferences();
    }

    private void Awake()
    {
        CacheSceneReferences();

        if (buildOnAwake)
        {
            BuildRuntimeScene();
        }
    }

    [ContextMenu("Build Runtime Scene")]
    public void BuildRuntimeScene()
    {
        if (!HasRequiredReferences())
        {
            Debug.LogError("PixelFlowBootstrap is missing required scene references.");
            return;
        }

        if (levelConfig == null)
        {
            Debug.LogError("PixelFlowBootstrap requires a LevelConfig asset for Day 3 scene-driven setup.");
            return;
        }

        if (!useSceneLayout || autoCreatePreviewAnchors)
        {
            EnsurePreviewRoot();
        }

        if (runtimeRoot.childCount > 0)
        {
            if (!recreateIfExists)
            {
                Debug.Log("RuntimeRoot already has children and Recreate If Exists is off. Skipping runtime rebuild to preserve scene layout.");
                return;
            }

            ClearRuntimeScene();
        }

        List<PixelFlowBlockSpawn> blockSpawns = BuildLevelBlocks();
        BuildPigQueuesFromConfig(levelConfig, blockSpawns, out List<PixelFlowPigSpawn> initialQueue, out List<PixelFlowPigSpawn> futureQueue);
        List<PixelFlowPigSpawn> previewQueue = BuildPreviewPigQueue(levelConfig.previewQueue);

        if (initialQueue.Count == 0 && futureQueue.Count == 0 && previewQueue.Count == 0)
        {
            Debug.LogError("LevelConfig has no pig queue data. Add initialQueue/futureQueue, or enable ratio-based pig generation.");
            return;
        }

        if (blockSpawns.Count == 0)
        {
            Debug.LogError("No block source found. Add PixelFlowBlockSlot anchors in scene, board rows in LevelConfig, or block entries in LevelConfig.");
            return;
        }

        if (waitingSlotsRoot.childCount != levelConfig.waitingSlotCount)
        {
            Debug.LogError($"WaitingSlots count mismatch. Level expects {levelConfig.waitingSlotCount} but scene has {waitingSlotsRoot.childCount}.");
            return;
        }

        List<PixelFlowPigSpawn> allPigSources = MergeQueues(initialQueue, futureQueue);
        allPigSources.AddRange(previewQueue);
        if (!pigGenerator.IsGuaranteedWinPossible(blockSpawns, allPigSources))
        {
            Debug.LogError("Invalid level config: at least one block color has no matching pig color in queue.");
            return;
        }

        gameController.Configure(
            conveyorLoop,
            runtimeRoot,
            pigGenerator,
            blockSpawns,
            levelConfig.conveyorCapacity,
            levelConfig.autoFinishMode,
            levelConfig.autoFireRange,
            levelConfig.autoFireInterval);
        pigGenerator.Configure(waitingSlotsRoot, runtimeRoot, gameController, conveyorLoop, initialQueue, futureQueue);
        pigGenerator.SetPreviewManager(queuePreviewManager);
        if (queuePreviewManager != null)
        {
            queuePreviewManager.Configure(pigGenerator, GetLaneAnchors(PixelFlowQueueLaneSide.Left), GetLaneAnchors(PixelFlowQueueLaneSide.Right));
            queuePreviewManager.Setup(levelConfig.previewQueue);
        }
        inputManager.Configure(pigGenerator, queuePreviewManager);
        SpawnObstaclesFromConfig(levelConfig);

        Debug.Log($"Runtime scene built: blocks={blockSpawns.Count}, initialQueue={initialQueue.Count}, futureQueue={futureQueue.Count}, obstacles={levelConfig.obstacles.Count}.");
    }

    [ContextMenu("Clear Runtime Scene")]
    public void ClearRuntimeScene()
    {
        if (runtimeRoot == null)
        {
            return;
        }

        for (int index = runtimeRoot.childCount - 1; index >= 0; index--)
        {
            GameObject child = runtimeRoot.GetChild(index).gameObject;
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }

    private void OnValidate()
    {
        CacheSceneReferences();

        if (!HasRequiredReferences())
        {
            return;
        }

        if (levelConfig != null && waitingSlotsRoot != null && waitingSlotsRoot.childCount != levelConfig.waitingSlotCount)
        {
            Debug.LogWarning($"WaitingSlots count mismatch. Level expects {levelConfig.waitingSlotCount} but scene has {waitingSlotsRoot.childCount}.");
        }
    }

    private void CacheSceneReferences()
    {
        if (gameController == null)
        {
            gameController = GetComponentInChildren<PixelFlowGameController>(true);
        }

        if (conveyorLoop == null)
        {
            conveyorLoop = GetComponentInChildren<PixelFlowConveyorLoop>(true);
        }

        if (pigGenerator == null)
        {
            pigGenerator = GetComponentInChildren<PixelFlowPigGenerator>(true);
        }

        if (inputManager == null)
        {
            inputManager = GetComponentInChildren<PixelFlowInputManager>(true);
        }

        if (queuePreviewManager == null)
        {
            queuePreviewManager = GetComponentInChildren<PixelFlowQueuePreviewManager>(true);
        }

        if (runtimeRoot == null)
        {
            runtimeRoot = FindChildTransform("RuntimeRoot");
        }

        if (waitingSlotsRoot == null)
        {
            waitingSlotsRoot = FindChildTransform("WaitingSlots");
        }

        if (levelAnchorsRoot == null)
        {
            levelAnchorsRoot = FindChildTransform("BlockSlots");
        }

        if (previewRoot == null)
        {
            previewRoot = FindChildTransform("PreviewRoot");
        }
    }

    private Transform FindChildTransform(string childName)
    {
        Transform[] descendants = GetComponentsInChildren<Transform>(true);
        foreach (Transform descendant in descendants)
        {
            if (descendant != null && descendant.name.Trim() == childName)
            {
                return descendant;
            }
        }

        return null;
    }

    private static void BuildPigQueuesFromConfig(
        PixelFlowLevelConfig config,
        IReadOnlyList<PixelFlowBlockSpawn> blockSpawns,
        out List<PixelFlowPigSpawn> initialQueue,
        out List<PixelFlowPigSpawn> futureQueue)
    {
        if (config != null && config.previewQueue != null && config.previewQueue.HasAnyPigs)
        {
            initialQueue = new List<PixelFlowPigSpawn>();
            futureQueue = new List<PixelFlowPigSpawn>();
            return;
        }

        if (config != null && config.pigQueueMode == PixelFlowPigQueueMode.MatchBlockColorRatio)
        {
            List<PixelFlowPigSpawn> derivedQueue = BuildPigQueueFromBlocks(config, blockSpawns);
            int initialCount = Mathf.Min(config.waitingSlotCount, derivedQueue.Count);
            initialQueue = derivedQueue.GetRange(0, initialCount);
            futureQueue = derivedQueue.GetRange(initialCount, derivedQueue.Count - initialCount);
            return;
        }

        initialQueue = BuildPigQueue(config.initialQueue);
        futureQueue = BuildPigQueue(config.futureQueue);

        if (initialQueue.Count == 0 && futureQueue.Count == 0)
        {
            initialQueue = BuildPigQueue(config.pigQueue);
        }
    }

    private static List<PixelFlowPigSpawn> BuildPigQueue(IReadOnlyList<PigSpawnData> source)
    {
        List<PixelFlowPigSpawn> queue = new();
        if (source == null)
        {
            return queue;
        }

        foreach (PigSpawnData pig in source)
        {
            queue.Add(new PixelFlowPigSpawn(pig.color, Mathf.Max(1, pig.ammo)));
        }

        return queue;
    }

    private static List<PixelFlowPigSpawn> BuildPigQueueFromBlocks(PixelFlowLevelConfig config, IReadOnlyList<PixelFlowBlockSpawn> blockSpawns)
    {
        List<PixelFlowPigSpawn> queue = new();
        if (blockSpawns == null || blockSpawns.Count == 0)
        {
            return queue;
        }

        int ammoPerSpawn = Mathf.Max(1, config.autoPigAmmoPerSpawn);
        Dictionary<PixelFlowColor, int> remainingByColor = new();
        List<PixelFlowColor> colorOrder = new();

        foreach (PixelFlowBlockSpawn block in blockSpawns)
        {
            if (!remainingByColor.ContainsKey(block.Color))
            {
                remainingByColor[block.Color] = 0;
                colorOrder.Add(block.Color);
            }

            remainingByColor[block.Color]++;
        }

        bool hasRemaining = true;
        while (hasRemaining)
        {
            hasRemaining = false;

            foreach (PixelFlowColor color in colorOrder)
            {
                if (!remainingByColor.TryGetValue(color, out int remaining) || remaining <= 0)
                {
                    continue;
                }

                int ammo = Mathf.Min(ammoPerSpawn, remaining);
                queue.Add(new PixelFlowPigSpawn(color, ammo));
                remainingByColor[color] -= ammo;
                hasRemaining = true;
            }
        }

        return queue;
    }

    private static List<PixelFlowPigSpawn> MergeQueues(IReadOnlyList<PixelFlowPigSpawn> initialQueue, IReadOnlyList<PixelFlowPigSpawn> futureQueue)
    {
        List<PixelFlowPigSpawn> merged = new();
        if (initialQueue != null)
        {
            merged.AddRange(initialQueue);
        }

        if (futureQueue != null)
        {
            merged.AddRange(futureQueue);
        }

        return merged;
    }

    private static List<PixelFlowPigSpawn> BuildPreviewPigQueue(QueuePreviewConfig previewQueue)
    {
        List<PixelFlowPigSpawn> merged = new();
        if (previewQueue == null)
        {
            return merged;
        }

        if (previewQueue.leftLane?.pigs != null)
        {
            foreach (PigSpawnData pig in previewQueue.leftLane.pigs)
            {
                merged.Add(new PixelFlowPigSpawn(pig.color, pig.ammo));
            }
        }

        if (previewQueue.rightLane?.pigs != null)
        {
            foreach (PigSpawnData pig in previewQueue.rightLane.pigs)
            {
                merged.Add(new PixelFlowPigSpawn(pig.color, pig.ammo));
            }
        }

        return merged;
    }

    private List<PixelFlowBlockSpawn> BuildLevelBlocks()
    {
        if (levelConfig != null && levelConfig.boardSourceMode == PixelFlowBoardSourceMode.BoardData)
        {
            List<PixelFlowBlockSpawn> boardBlocks = PixelFlowBoardLoader.BuildBlocks(levelConfig.board);
            if (boardBlocks.Count > 0)
            {
                return boardBlocks;
            }
        }

        List<PixelFlowBlockSpawn> anchorBlocks = BuildLevelBlocksFromSceneAnchors();
        if (anchorBlocks.Count > 0 && levelConfig != null && levelConfig.boardSourceMode != PixelFlowBoardSourceMode.BoardData)
        {
            return anchorBlocks;
        }

        if (levelConfig != null && levelConfig.board != null && levelConfig.board.HasValidRows)
        {
            List<PixelFlowBlockSpawn> boardBlocks = PixelFlowBoardLoader.BuildBlocks(levelConfig.board);
            if (boardBlocks.Count > 0)
            {
                return boardBlocks;
            }
        }

        if (anchorBlocks.Count > 0)
        {
            return anchorBlocks;
        }

        List<PixelFlowBlockSpawn> blockSpawns = new();

        foreach (BlockSpawnData block in levelConfig.blocks)
        {
            blockSpawns.Add(new PixelFlowBlockSpawn(block.position, block.color, Mathf.Max(1, block.health), Mathf.Max(0, block.layer)));
        }

        return blockSpawns;
    }

    private List<PixelFlowBlockSpawn> BuildLevelBlocksFromSceneAnchors()
    {
        List<PixelFlowBlockSpawn> blockSpawns = new();
        if (levelAnchorsRoot == null)
        {
            return blockSpawns;
        }

        PixelFlowBlockSlot[] slots = levelAnchorsRoot.GetComponentsInChildren<PixelFlowBlockSlot>(true);
        foreach (PixelFlowBlockSlot slot in slots)
        {
            if (slot == null)
            {
                continue;
            }

            blockSpawns.Add(new PixelFlowBlockSpawn(slot.transform.position, slot.BlockColor, Mathf.Max(1, slot.Health), 0));
        }

        return blockSpawns;
    }

    private void SpawnObstaclesFromConfig(PixelFlowLevelConfig config)
    {
        if (config.obstacles == null || config.obstacles.Count == 0)
        {
            return;
        }

        if (obstaclePrefab == null)
        {
            Debug.LogWarning("Level has obstacles but obstaclePrefab is not assigned. Skipping obstacle spawns.");
            return;
        }

        foreach (ObstacleSpawnData obstacle in config.obstacles)
        {
            PixelFlowObstacle spawnedObstacle = Instantiate(obstaclePrefab, obstacle.position, Quaternion.identity, runtimeRoot);
            spawnedObstacle.transform.localScale = obstacle.scale == Vector3.zero ? Vector3.one : obstacle.scale;
        }
    }

    private bool HasRequiredReferences()
    {
        return gameController != null
            && conveyorLoop != null
            && pigGenerator != null
            && inputManager != null
            && runtimeRoot != null
            && waitingSlotsRoot != null;
    }

    private void EnsurePreviewRoot()
    {
        if (!autoCreatePreviewAnchors && useSceneLayout)
        {
            return;
        }

        if (waitingSlotsRoot == null)
        {
            return;
        }

        if (previewRoot == null)
        {
            previewRoot = FindChildTransform("PreviewRoot");
        }

        if (previewRoot == null)
        {
            GameObject previewRootObject = new("PreviewRoot");
            previewRootObject.transform.SetParent(transform, false);
            previewRoot = previewRootObject.transform;
      //      PositionPreviewRoot();
        }

        if (queuePreviewManager == null)
        {
            queuePreviewManager = previewRoot.GetComponent<PixelFlowQueuePreviewManager>();
            if (queuePreviewManager == null)
            {
                queuePreviewManager = previewRoot.gameObject.AddComponent<PixelFlowQueuePreviewManager>();
            }
        }

        CreateAnchorIfMissing("Left_Row1", GetPreviewAnchorPosition(PixelFlowQueueLaneSide.Left, 0));
        CreateAnchorIfMissing("Right_Row1", GetPreviewAnchorPosition(PixelFlowQueueLaneSide.Right, 0));
        CreateAnchorIfMissing("Left_Row2", GetPreviewAnchorPosition(PixelFlowQueueLaneSide.Left, 1));
        CreateAnchorIfMissing("Right_Row2", GetPreviewAnchorPosition(PixelFlowQueueLaneSide.Right, 1));
        CreateAnchorIfMissing("Left_Row3", GetPreviewAnchorPosition(PixelFlowQueueLaneSide.Left, 2));
        CreateAnchorIfMissing("Right_Row3", GetPreviewAnchorPosition(PixelFlowQueueLaneSide.Right, 2));
    }

    
    private void CreateAnchorIfMissing(string anchorName, Vector3 position)
    {
        Transform existing = previewRoot.Find(anchorName);
        if (existing != null)
        {
            return;
        }

        GameObject anchor = new(anchorName);
        anchor.transform.SetParent(previewRoot, false);
        anchor.transform.position = position;
    }

    private Transform[] GetLaneAnchors(PixelFlowQueueLaneSide side)
    {
        string[] names = side == PixelFlowQueueLaneSide.Left
            ? new[] { "Left_Row1", "Left_Row2", "Left_Row3" }
            : new[] { "Right_Row1", "Right_Row2", "Right_Row3" };

        Transform[] anchors = new Transform[names.Length];
        for (int index = 0; index < names.Length; index++)
        {
            anchors[index] = previewRoot != null ? previewRoot.Find(names[index]) : null;
        }

        return anchors;
    }

    private Vector3 GetPreviewAnchorPosition(PixelFlowQueueLaneSide side, int rowIndex)
    {
        if (waitingSlotsRoot == null || waitingSlotsRoot.childCount < 4)
        {
            return new Vector3(
                side == PixelFlowQueueLaneSide.Left ? -0.8f : 0.8f,
                0.2f,
                -2.6f - (rowIndex * 0.9f)); // 👈 lùi mạnh hơn
        }

        int childIndex = side == PixelFlowQueueLaneSide.Left ? 1 : 3;
        Vector3 slotPosition = waitingSlotsRoot.GetChild(childIndex).position;

        float xOffset = side == PixelFlowQueueLaneSide.Left ? -0.5f : 0.5f;
        float yOffset = -0.18f;

        // 👇 CHỈ SỬA CHỖ NÀY
        float zOffset = -1.2f - (rowIndex * 0.85f);

        return slotPosition + new Vector3(xOffset, yOffset, zOffset);
    }
}

public readonly struct PixelFlowPigSpawn
{
    public PixelFlowPigSpawn(PixelFlowColor color, int ammo)
    {
        Color = color;
        Ammo = ammo;
    }

    public PixelFlowColor Color { get; }
    public int Ammo { get; }
}

public readonly struct PixelFlowBlockSpawn
{
    public PixelFlowBlockSpawn(Vector3 position, PixelFlowColor color, int health, int layer)
    {
        Position = position;
        Color = color;
        Health = health;
        Layer = layer;
    }

    public Vector3 Position { get; }
    public PixelFlowColor Color { get; }
    public int Health { get; }
    public int Layer { get; }
}
