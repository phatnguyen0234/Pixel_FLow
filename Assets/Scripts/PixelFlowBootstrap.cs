using System.Collections;
using System.Collections.Generic;
using PixelFlow.Architecture.Systems.WinLose;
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
    private const int MaxVisiblePreviewRows = 3;
    private const float PortraitReferenceAspect = 9f / 16f;

    [SerializeField] private bool buildOnAwake = true;
    [SerializeField] private bool recreateIfExists = true;
    [SerializeField] private bool useSceneLayout = true;
    [SerializeField] private bool autoCreatePreviewAnchors = false;
    [Header("Portrait Layout")]
    [SerializeField] private bool autoApplyPortraitLayout = false;
    [SerializeField] [Min(0.1f)] private float conveyorHalfWidth = 6f;
    [SerializeField] [Min(0.1f)] private float conveyorHalfDepth = 5.45f;
    [SerializeField] private float conveyorCenterZ = 0f;
    [SerializeField] [Min(0.1f)] private float conveyorTrackWidth = 0.95f;
    [SerializeField] [Min(0.1f)] private float conveyorCornerRadius = 1.25f;
    [SerializeField] [Min(0.1f)] private float waitingSlotSpacing = 1.55f;
    [SerializeField] [Min(0f)] private float waitingSlotsBottomOffset = 2.05f;
    [SerializeField] [Min(0.1f)] private float waitingSlotVisualSize = 0.82f;
    [SerializeField] [Min(0.1f)] private float previewColumnSpacing = 1.55f;
    [SerializeField] private Vector2 startInset = new(0.55f, -0.35f);
    [SerializeField] private Vector2 returnGateInset = new(0.18f, 1.05f);
    [SerializeField] private Vector2 returnDockInset = new(0.85f, 1.05f);
    [Header("Queue Layout")]
    [SerializeField] private float previewInnerPadding = 0.18f;
    [SerializeField] private float previewHeightOffset = -0.2f;
    [SerializeField] private float previewFrontRowOffset = 0.9f;
    [SerializeField] private float previewRowSpacing = 1.1f;
    [Header("Camera Framing")]
    [SerializeField] private bool autoFrameCamera = false;
    [SerializeField] private Camera targetCamera;
    [SerializeField] [Range(0.35f, 0.8f)] private float boardViewportHeight = 0.5f;
    [SerializeField] [Range(0.5f, 0.85f)] private float boardViewportCenterY = 0.73f;
    [SerializeField] [Min(0f)] private float boardHorizontalPadding = 0.85f;
    [SerializeField] [Min(0f)] private float boardTopPadding = 0.65f;
    [SerializeField] [Min(0f)] private float boardBottomPadding = 0.45f;
    [SerializeField] [Min(0f)] private float supportBottomPadding = 0.65f;
    [SerializeField] [Min(0f)] private float supportTopPadding = 0.4f;
    [SerializeField] [Min(0f)] private float minimumOrthographicSize = 6.4f;
    [SerializeField] private float cameraXOffset = 0f;
    [SerializeField] private float cameraZOffset = 0f;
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
    private Coroutine restartRuntimeCoroutine;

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

    public void SetLevelConfig(PixelFlowLevelConfig config)
    {
        if (config == null)
        {
            Debug.LogError("PixelFlowBootstrap cannot use a null LevelConfig.");
            return;
        }

        levelConfig = config;
    }

    public void RestartCurrentLevelRuntime()
    {
        if (restartRuntimeCoroutine != null)
        {
            StopCoroutine(restartRuntimeCoroutine);
        }

        restartRuntimeCoroutine = StartCoroutine(RestartCurrentLevelRuntimeRoutine());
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

        ApplyPortraitGameplayLayout();

        List<PixelFlowBlockSpawn> blockSpawns = BuildLevelBlocks();
        List<List<PixelFlowPigSpawn>> queueColumns = BuildQueueColumnsFromConfig(levelConfig, blockSpawns);
        List<PixelFlowPigSpawn> allPigSources = FlattenQueueColumns(queueColumns);

        EnsurePreviewRoot(GetQueueRowCounts(queueColumns));

        if (runtimeRoot.childCount > 0)
        {
            if (!recreateIfExists)
            {
                Debug.Log("RuntimeRoot already has children and Recreate If Exists is off. Skipping runtime rebuild to preserve scene layout.");
                return;
            }

            ClearRuntimeScene();
        }

        if (allPigSources.Count == 0)
        {
            Debug.LogError("LevelConfig has no pig queue data. Add queue pigs or enable ratio-based pig generation.");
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
        pigGenerator.Configure(waitingSlotsRoot, runtimeRoot, gameController, conveyorLoop);
        pigGenerator.SetPreviewManager(queuePreviewManager);

        if (queuePreviewManager != null)
        {
            List<Transform[]> columnAnchors = GetColumnAnchors(GetQueueRowCounts(queueColumns));
            queuePreviewManager.Configure(pigGenerator, columnAnchors);
            queuePreviewManager.SetupRuntime(queueColumns, pigGenerator.PigPrefab, pigGenerator.Conveyor, pigGenerator.RuntimeRoot, pigGenerator);
        }

        inputManager.Configure(pigGenerator, queuePreviewManager);
        SpawnObstaclesFromConfig(levelConfig);
        ApplyCameraFraming(blockSpawns, GetQueueRowCounts(queueColumns));

        Debug.Log($"Runtime scene built: blocks={blockSpawns.Count}, queue={allPigSources.Count}, obstacles={levelConfig.obstacles.Count}.");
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

    private IEnumerator RestartCurrentLevelRuntimeRoutine()
    {
        if (!HasRequiredReferences())
        {
            Debug.LogError("PixelFlowBootstrap is missing required scene references.");
            restartRuntimeCoroutine = null;
            yield break;
        }

        if (levelConfig == null)
        {
            Debug.LogError("PixelFlowBootstrap requires a LevelConfig asset to restart the current level.");
            restartRuntimeCoroutine = null;
            yield break;
        }

        WinPanelController winPanelController = FindFirstObjectByType<WinPanelController>();
        LosePanelController losePanelController = FindFirstObjectByType<LosePanelController>();
        bool restoreWinPanelController = winPanelController != null && winPanelController.enabled;
        bool restoreLosePanelController = losePanelController != null && losePanelController.enabled;

        if (winPanelController != null)
        {
            winPanelController.Hide();
            winPanelController.enabled = false;
        }

        if (losePanelController != null)
        {
            losePanelController.Hide();
            losePanelController.enabled = false;
        }

        ClearRuntimeScene();
        yield return null;
        BuildRuntimeScene();

        if (winPanelController != null)
        {
            winPanelController.enabled = restoreWinPanelController;
            winPanelController.Hide();
        }

        if (losePanelController != null)
        {
            losePanelController.enabled = restoreLosePanelController;
            losePanelController.Hide();
        }

        restartRuntimeCoroutine = null;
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

        if (!Application.isPlaying)
        {
            ApplyPortraitGameplayLayout();
            ApplyCameraFraming(BuildLevelBlocksFromSceneAnchors(), GetEditorPreviewRowCounts());
        }
    }

    private void CacheSceneReferences()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null)
            {
                targetCamera = FindFirstObjectByType<Camera>();
            }
        }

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

    private static List<List<PixelFlowPigSpawn>> BuildQueueColumnsFromConfig(
        PixelFlowLevelConfig config,
        IReadOnlyList<PixelFlowBlockSpawn> blockSpawns)
    {
        List<PixelFlowPigSpawn> sourcePigs;
        if (config != null && config.previewQueue != null && config.previewQueue.HasAnyPigs)
        {
            List<List<PixelFlowPigSpawn>> explicitColumns = BuildQueueColumnsFromPreviewConfig(config.previewQueue);
            if (explicitColumns.Count > 0)
            {
                return explicitColumns;
            }
        }

        if (config != null && config.pigQueueMode == PixelFlowPigQueueMode.MatchBlockColorRatio)
        {
            sourcePigs = BuildPigQueueFromBlocks(config, blockSpawns);
        }
        else
        {
            sourcePigs = BuildPigQueue(config.initialQueue);
            sourcePigs.AddRange(BuildPigQueue(config.futureQueue));
            if (sourcePigs.Count == 0)
            {
                sourcePigs.AddRange(BuildPigQueue(config.pigQueue));
            }
        }

        int columnCount = config != null && config.queueColumnCount > 0
            ? config.queueColumnCount
            : Mathf.Max(1, config.waitingSlotCount);

        return DistributeQueueAcrossColumns(sourcePigs, columnCount);
    }

    private static List<List<PixelFlowPigSpawn>> BuildQueueColumnsFromPreviewConfig(QueuePreviewConfig previewQueue)
    {
        List<List<PixelFlowPigSpawn>> result = new();
        if (previewQueue?.columns == null)
        {
            return result;
        }

        foreach (QueueColumnData column in previewQueue.columns)
        {
            List<PixelFlowPigSpawn> queue = new();
            if (column?.pigs != null)
            {
                foreach (PigSpawnData pig in column.pigs)
                {
                    queue.Add(new PixelFlowPigSpawn(pig.color, Mathf.Max(1, pig.ammo)));
                }
            }

            result.Add(queue);
        }

        return result;
    }

    private static List<List<PixelFlowPigSpawn>> DistributeQueueAcrossColumns(IReadOnlyList<PixelFlowPigSpawn> pigs, int columnCount)
    {
        List<List<PixelFlowPigSpawn>> columns = new();
        for (int index = 0; index < columnCount; index++)
        {
            columns.Add(new List<PixelFlowPigSpawn>());
        }

        if (pigs == null)
        {
            return columns;
        }

        for (int index = 0; index < pigs.Count; index++)
        {
            columns[index % columnCount].Add(pigs[index]);
        }

        return columns;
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

    private static List<PixelFlowPigSpawn> FlattenQueueColumns(IReadOnlyList<List<PixelFlowPigSpawn>> queueColumns)
    {
        List<PixelFlowPigSpawn> allPigSources = new();
        if (queueColumns == null)
        {
            return allPigSources;
        }

        foreach (List<PixelFlowPigSpawn> column in queueColumns)
        {
            if (column != null)
            {
                allPigSources.AddRange(column);
            }
        }

        return allPigSources;
    }

    private static List<int> GetQueueRowCounts(IReadOnlyList<List<PixelFlowPigSpawn>> queueColumns)
    {
        List<int> counts = new();
        if (queueColumns == null)
        {
            return counts;
        }

        foreach (List<PixelFlowPigSpawn> column in queueColumns)
        {
            counts.Add(column?.Count ?? 0);
        }

        return counts;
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

    private void ApplyPortraitGameplayLayout()
    {
        if (!autoApplyPortraitLayout)
        {
            return;
        }

        if (conveyorLoop != null)
        {
            conveyorLoop.ConfigurePortraitPath(conveyorHalfWidth, conveyorHalfDepth, conveyorCenterZ);
            conveyorLoop.ConfigureRoundedTrackVisual(conveyorTrackWidth, conveyorCornerRadius);
            conveyorLoop.ConfigureFlowMarkers(
                startInset,
                returnGateInset,
                returnDockInset,
                conveyorHalfWidth,
                conveyorHalfDepth,
                conveyorCenterZ);
        }

        LayoutWaitingSlots();
    }

    private void LayoutWaitingSlots()
    {
        if (waitingSlotsRoot == null || waitingSlotsRoot.childCount == 0)
        {
            return;
        }

        List<Transform> slots = GetSortedWaitingSlots();

        float centerIndex = (slots.Count - 1) * 0.5f;
        float slotZ = conveyorCenterZ - conveyorHalfDepth - waitingSlotsBottomOffset;
        for (int index = 0; index < slots.Count; index++)
        {
            Transform slot = slots[index];
            Vector3 position = slot.localPosition;
            position.x = (index - centerIndex) * waitingSlotSpacing;
            position.z = slotZ;
            slot.localPosition = position;
            LayoutWaitingSlotVisual(slot);
        }
    }

    private List<Transform> GetSortedWaitingSlots()
    {
        List<Transform> slots = new();
        if (waitingSlotsRoot == null)
        {
            return slots;
        }

        for (int index = 0; index < waitingSlotsRoot.childCount; index++)
        {
            slots.Add(waitingSlotsRoot.GetChild(index));
        }

        slots.Sort((left, right) => left.localPosition.x.CompareTo(right.localPosition.x));
        return slots;
    }

    private void LayoutWaitingSlotVisual(Transform slot)
    {
        if (slot == null || slot.childCount == 0)
        {
            return;
        }

        Transform visual = slot.GetChild(0);
        Vector3 scale = visual.localScale;
        scale.x = waitingSlotVisualSize;
        scale.z = waitingSlotVisualSize;
        visual.localScale = scale;
    }

    private void EnsurePreviewRoot(IReadOnlyList<int> rowCounts)
    {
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
        }

        if (queuePreviewManager == null)
        {
            queuePreviewManager = previewRoot.GetComponent<PixelFlowQueuePreviewManager>();
            if (queuePreviewManager == null)
            {
                queuePreviewManager = previewRoot.gameObject.AddComponent<PixelFlowQueuePreviewManager>();
            }
        }

        if (!autoCreatePreviewAnchors && useSceneLayout)
        {
            return;
        }

        EnsurePreviewAnchors(rowCounts);
    }

    private void EnsurePreviewAnchors(IReadOnlyList<int> rowCounts)
    {
        if (previewRoot == null || rowCounts == null)
        {
            return;
        }

        for (int columnIndex = 0; columnIndex < rowCounts.Count; columnIndex++)
        {
            int visibleRows = Mathf.Min(rowCounts[columnIndex], MaxVisiblePreviewRows);
            for (int rowIndex = 0; rowIndex < visibleRows; rowIndex++)
            {
                string anchorName = GetAnchorName(columnIndex, rowIndex);
                EnsureAnchorPosition(anchorName, GetPreviewAnchorPosition(columnIndex, rowIndex, rowCounts.Count));
            }
        }
    }

    private void EnsureAnchorPosition(string anchorName, Vector3 position)
    {
        Transform existing = previewRoot.Find(anchorName);
        if (existing != null)
        {
            existing.position = position;
            return;
        }

        GameObject anchor = new(anchorName);
        anchor.transform.SetParent(previewRoot, false);
        anchor.transform.position = position;
    }

    private List<Transform[]> GetColumnAnchors(IReadOnlyList<int> rowCounts)
    {
        List<Transform[]> result = new();
        if (rowCounts == null)
        {
            return result;
        }

        for (int columnIndex = 0; columnIndex < rowCounts.Count; columnIndex++)
        {
            int visibleRows = Mathf.Min(rowCounts[columnIndex], MaxVisiblePreviewRows);
            Transform[] anchors = new Transform[visibleRows];
            for (int rowIndex = 0; rowIndex < visibleRows; rowIndex++)
            {
                anchors[rowIndex] = previewRoot != null ? previewRoot.Find(GetAnchorName(columnIndex, rowIndex)) : null;
            }

            result.Add(anchors);
        }

        return result;
    }

    private string GetAnchorName(int columnIndex, int rowIndex)
    {
        return $"Column_{columnIndex}_Row_{rowIndex}";
    }

    private Vector3 GetPreviewAnchorPosition(int columnIndex, int rowIndex, int totalColumns)
    {
        float spacingZ = Mathf.Max(0.35f, previewRowSpacing);

        if (waitingSlotsRoot == null || waitingSlotsRoot.childCount == 0)
        {
            float fallbackSpacingX = 0.95f;
            float fallbackStartX = -fallbackSpacingX * (totalColumns - 1) * 0.5f;

            return new Vector3(
                fallbackStartX + (columnIndex * fallbackSpacingX),
                0.2f + previewHeightOffset,
                -2.6f - previewFrontRowOffset - (rowIndex * spacingZ));
        }

        List<Transform> slots = GetSortedWaitingSlots();
        int slotCount = slots.Count;
        float avgY = 0f;
        float avgZ = 0f;

        for (int index = 0; index < slotCount; index++)
        {
            Vector3 slotPosition = slots[index].position;
            avgY += slotPosition.y;
            avgZ += slotPosition.z;
        }

        avgY /= slotCount;
        avgZ /= slotCount;

        float x;
        if (totalColumns <= slotCount)
        {
            int startSlotIndex = Mathf.Max(0, Mathf.FloorToInt((slotCount - totalColumns) * 0.5f));
            int slotIndex = Mathf.Clamp(startSlotIndex + columnIndex, 0, slotCount - 1);
            x = slots[slotIndex].position.x;
        }
        else
        {
            float columnCenter = (totalColumns - 1) * 0.5f;
            x = waitingSlotsRoot.position.x + ((columnIndex - columnCenter) * previewColumnSpacing);
        }

        float y = avgY + previewHeightOffset;
        float z = avgZ - previewFrontRowOffset - (rowIndex * spacingZ);

        return new Vector3(x, y, z);
    }

    private void ApplyCameraFraming(IReadOnlyList<PixelFlowBlockSpawn> blockSpawns, IReadOnlyList<int> queueRowCounts)
    {
        if (!autoFrameCamera)
        {
            return;
        }

        CacheSceneReferences();
        if (targetCamera == null || !targetCamera.orthographic)
        {
            return;
        }

        if (!TryBuildBoardBounds(blockSpawns, out Bounds boardBounds))
        {
            return;
        }

        Bounds supportBounds = BuildSupportBounds(boardBounds, queueRowCounts);
        float aspect = Mathf.Max(0.01f, targetCamera.aspect);
        float widthAspectScale = Mathf.Max(1f, PortraitReferenceAspect / aspect);
        float boardWidth = boardBounds.size.x + (boardHorizontalPadding * 2f * widthAspectScale);
        float boardHeight = boardBounds.size.z + boardTopPadding + boardBottomPadding;

        float sizeFromBoardHeight = boardHeight / Mathf.Max(0.01f, boardViewportHeight) * 0.5f;
        float sizeFromBoardWidth = boardWidth * 0.5f / aspect;
        float orthographicSize = Mathf.Max(minimumOrthographicSize, sizeFromBoardHeight, sizeFromBoardWidth);

        float boardViewportOffset = (boardViewportCenterY - 0.5f) * orthographicSize * 2f;
        float centerX = boardBounds.center.x + cameraXOffset;
        float centerZ = boardBounds.center.z - boardViewportOffset + cameraZOffset;

        float framedMinX = Mathf.Min(boardBounds.min.x - (boardHorizontalPadding * widthAspectScale), supportBounds.min.x);
        float framedMaxX = Mathf.Max(boardBounds.max.x + (boardHorizontalPadding * widthAspectScale), supportBounds.max.x);
        float framedMinZ = Mathf.Max(
            supportBounds.min.z - supportBottomPadding,
            boardBounds.min.z - boardBottomPadding - supportBottomPadding);
        float framedMaxZ = Mathf.Max(boardBounds.max.z + boardTopPadding, supportBounds.max.z + supportTopPadding);

        orthographicSize = Mathf.Max(orthographicSize, framedMaxZ - centerZ, centerZ - framedMinZ);

        float requiredHalfWidth = Mathf.Max(centerX - framedMinX, framedMaxX - centerX);
        orthographicSize = Mathf.Max(orthographicSize, requiredHalfWidth / aspect);

        targetCamera.orthographicSize = orthographicSize;

        Transform cameraTransform = targetCamera.transform;
        Vector3 position = cameraTransform.position;
        position.x = centerX;
        position.z = centerZ;
        cameraTransform.position = position;
    }

    private bool TryBuildBoardBounds(IReadOnlyList<PixelFlowBlockSpawn> blockSpawns, out Bounds boardBounds)
    {
        bool hasBounds = false;
        boardBounds = default;

        if (blockSpawns != null)
        {
            foreach (PixelFlowBlockSpawn blockSpawn in blockSpawns)
            {
                EncapsulatePoint(ref boardBounds, blockSpawn.Position, ref hasBounds);
            }
        }

        if (conveyorLoop != null)
        {
            Bounds conveyorBounds = conveyorLoop.GetLoopBounds();
            if (conveyorBounds.size.sqrMagnitude > 0f)
            {
                EncapsulateBounds(ref boardBounds, conveyorBounds, ref hasBounds);
            }
        }

        if (!hasBounds && levelAnchorsRoot != null)
        {
            PixelFlowBlockSlot[] slots = levelAnchorsRoot.GetComponentsInChildren<PixelFlowBlockSlot>(true);
            foreach (PixelFlowBlockSlot slot in slots)
            {
                if (slot != null)
                {
                    EncapsulatePoint(ref boardBounds, slot.transform.position, ref hasBounds);
                }
            }
        }

        return hasBounds;
    }

    private Bounds BuildSupportBounds(Bounds fallbackBounds, IReadOnlyList<int> queueRowCounts)
    {
        bool hasBounds = false;
        Bounds supportBounds = fallbackBounds;

        if (waitingSlotsRoot != null)
        {
            for (int index = 0; index < waitingSlotsRoot.childCount; index++)
            {
                EncapsulatePoint(ref supportBounds, waitingSlotsRoot.GetChild(index).position, ref hasBounds);
            }
        }

        if (previewRoot != null && queueRowCounts != null)
        {
            for (int columnIndex = 0; columnIndex < queueRowCounts.Count; columnIndex++)
            {
                int visibleRows = Mathf.Min(queueRowCounts[columnIndex], MaxVisiblePreviewRows);
                for (int rowIndex = 0; rowIndex < visibleRows; rowIndex++)
                {
                    Transform anchor = previewRoot.Find(GetAnchorName(columnIndex, rowIndex));
                    if (anchor != null)
                    {
                        EncapsulatePoint(ref supportBounds, anchor.position, ref hasBounds);
                    }
                }
            }
        }

        return hasBounds ? supportBounds : fallbackBounds;
    }

    private List<int> GetEditorPreviewRowCounts()
    {
        if (levelConfig?.previewQueue != null && levelConfig.previewQueue.columns != null)
        {
            List<int> counts = new();
            foreach (QueueColumnData column in levelConfig.previewQueue.columns)
            {
                counts.Add(column?.pigs?.Count ?? 0);
            }

            if (counts.Count > 0)
            {
                return counts;
            }
        }

        int fallbackColumnCount = levelConfig != null && levelConfig.queueColumnCount > 0
            ? levelConfig.queueColumnCount
            : (levelConfig != null ? Mathf.Max(1, levelConfig.waitingSlotCount) : 0);

        List<int> fallbackCounts = new();
        for (int index = 0; index < fallbackColumnCount; index++)
        {
            fallbackCounts.Add(MaxVisiblePreviewRows);
        }

        return fallbackCounts;
    }

    private static void EncapsulatePoint(ref Bounds bounds, Vector3 point, ref bool hasBounds)
    {
        if (!hasBounds)
        {
            bounds = new Bounds(point, Vector3.zero);
            hasBounds = true;
            return;
        }

        bounds.Encapsulate(point);
    }

    private static void EncapsulateBounds(ref Bounds bounds, Bounds addition, ref bool hasBounds)
    {
        if (!hasBounds)
        {
            bounds = addition;
            hasBounds = true;
            return;
        }

        bounds.Encapsulate(addition.min);
        bounds.Encapsulate(addition.max);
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
    public PixelFlowBlockSpawn(Vector3 position, PixelFlowColor color, int health, int layer, float scale = 1f)
    {
        Position = position;
        Color = color;
        Health = health;
        Layer = layer;
        Scale = scale;
    }

    public Vector3 Position { get; }
    public PixelFlowColor Color { get; }
    public int Health { get; }
    public int Layer { get; }
    public float Scale { get; }
}
