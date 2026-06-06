using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class PixelFlowGameController : MonoBehaviour
{
    private enum PixelFlowEdgeSide
    {
        Left,
        Right,
        Bottom,
        Top
    }

    [SerializeField] private PixelFlowPigAgent pigPrefab;
    [SerializeField] private PixelFlowBlock blockPrefab;
    [SerializeField] private PixelFlowProjectile projectilePrefab;
    [Header("Targeting")]
    [SerializeField] private bool useEdgeFacingTargeting = true;
    [SerializeField] private bool straightOnlyTargeting = false;
    [SerializeField] private bool ignoreReservedTargets = true;
    [SerializeField] private bool useLaneOcclusion = false;
    [SerializeField] private bool usePhysicsLineOfSight = false;
    [SerializeField] private bool allowGlobalTargetFallback = true;
    [SerializeField] [Min(0.05f)] private float edgeLaneTolerance = 0.42f;
    //[SerializeField] [Min(0.05f)] private float edgeBlockerTolerance = 0.48f;
    [SerializeField] [Min(0.01f)] private float gridAxisMergeTolerance = 0.08f;
    [SerializeField] [Min(0.01f)] private float laneAlignmentTolerance = 0.9f;
    [SerializeField] [Min(0.01f)] private float laneOcclusionWidth = 0.55f;
    [Header("Pig Spacing")]
    [SerializeField] [Min(0.1f)] private float conveyorEntryClearance = 1.1f;
    [SerializeField] [Min(0.1f)] private float pigMinSpacing = 0.85f;

    private readonly List<PixelFlowBlock> blocks = new();
    private readonly List<PixelFlowPigAgent> activePigs = new();
    private PixelFlowConveyorLoop conveyor;
    private Transform runtimeRoot;
    private PixelFlowPigGenerator pigGenerator;
    private float autoFireRange = 2f;
    private float autoFireInterval = 0.06f;
    private bool isWin;
    private bool isLose;
    private int totalShotsFired;
    private int conveyorCapacity = 2;
    private bool autoFinishMode;
    private string loseReason = string.Empty;
    private PixelFlowLevelState levelState = PixelFlowLevelState.Init;
    private readonly List<float> gridColumns = new();
    private readonly List<float> gridRows = new();
    private readonly Dictionary<PixelFlowColor, PixelFlowBlock[,]> colorTargetGrids = new();
    private readonly Dictionary<PixelFlowColor, PixelFlowBlock[][]> rowTargetsByColor = new();
    private readonly Dictionary<PixelFlowColor, PixelFlowBlock[][]> columnTargetsByColor = new();
    private readonly Dictionary<PixelFlowBlock, Vector2Int> blockGridIndices = new();
    private PixelFlowBlock[,] occupiedGrid;

    public PixelFlowPigAgent PigPrefab => pigPrefab;
    public bool HasAnyBlocks => blocks.Count > 0;
    public bool AutoFinishMode => autoFinishMode;
    public bool IsWin => isWin;
    public bool IsLose => isLose;
    public string LoseReason => loseReason;
    public int ActivePigCount => activePigs.Count;
    public int ConveyorCapacity => conveyorCapacity;
    public float AutoFireRange => autoFireRange;
    public float AutoFireInterval => autoFireInterval;
    public PixelFlowLevelState LevelState => levelState;

    // Thêm vào trong class PixelFlowGameController
    public bool IsPlaying { get; private set; }

// Tìm chỗ nào game bắt đầu (StartGame hoặc tương tự) thì set:
// IsPlaying = true;
    public void Configure(
        PixelFlowConveyorLoop targetConveyor,
        Transform targetRuntimeRoot,
        PixelFlowPigGenerator targetPigGenerator,
        List<PixelFlowBlockSpawn> blockSpawns,
        int targetConveyorCapacity,
        bool targetAutoFinishMode,
        float targetAutoFireRange,
        float targetAutoFireInterval)
    {
        if (pigPrefab == null || blockPrefab == null || projectilePrefab == null)
        {
            Debug.LogError("PixelFlowGameController is missing prefab references.");
            enabled = false;
            return;
        }

        enabled = true;
        ResetState();

        conveyor = targetConveyor;
        runtimeRoot = targetRuntimeRoot;
        pigGenerator = targetPigGenerator;
        conveyorCapacity = Mathf.Max(1, targetConveyorCapacity);
        autoFinishMode = targetAutoFinishMode;
        autoFireRange = Mathf.Max(0.1f, targetAutoFireRange);
        autoFireInterval = Mathf.Max(0.01f, targetAutoFireInterval);
        loseReason = string.Empty;
        levelState = PixelFlowLevelState.Init;
        conveyor.BuildLoop();

        foreach (PixelFlowBlockSpawn blockSpawn in blockSpawns)
        {
            PixelFlowBlock block = PixelFlowBlock.Create(blockPrefab, blockSpawn, runtimeRoot, this);
            blocks.Add(block);
        }

        RebuildTargetGrids();
        levelState = PixelFlowLevelState.Ready;
    }

    private void ResetState()
    {
        blocks.Clear();
        activePigs.Clear();
        gridColumns.Clear();
        gridRows.Clear();
        colorTargetGrids.Clear();
        rowTargetsByColor.Clear();
        columnTargetsByColor.Clear();
        blockGridIndices.Clear();
        occupiedGrid = null;
        isWin = false;
        isLose = false;
        totalShotsFired = 0;
    }

    private void Update()
    {
        activePigs.RemoveAll(pig => pig == null);
        blocks.RemoveAll(block => block == null);

        if (!isWin && blocks.Count == 0)
        {
            isWin = true;
            levelState = PixelFlowLevelState.Win;
            return;
        }

        if (!isWin && !isLose && IsFlowStuck())
        {
            TriggerLose("flow_stuck");
        }
    }

    public void TriggerLose(string reason)
    {
        if (isWin || isLose)
        {
            return;
        }

        isLose = true;
        loseReason = reason;
        levelState = PixelFlowLevelState.Lose;
    }

    public void SpawnProjectile(PixelFlowPigAgent ownerPig, Vector3 startPosition, PixelFlowBlock targetBlock, Color tint)
    {
        if (targetBlock == null)
        {
            return;
        }

        targetBlock.Reserve();
        PixelFlowProjectile.Create(projectilePrefab, ownerPig, this, startPosition, targetBlock, tint, runtimeRoot);
    }

    public PixelFlowBlock FindTarget(PixelFlowColor color, Vector3 fromPosition, float range)
    {
        int activeLayer = GetHighestRemainingLayer();
        PixelFlowBlock laneTarget = FindGridRayTarget(color, fromPosition, range, activeLayer, true);
        if (laneTarget != null)
        {
            return laneTarget;
        }

        laneTarget = FindGridRayTarget(color, fromPosition, range, activeLayer, false);
        if (laneTarget != null)
        {
            return laneTarget;
        }

        if (!allowGlobalTargetFallback)
        {
            return null;
        }

        laneTarget = FindGridRayTarget(color, fromPosition, float.MaxValue, activeLayer, true);
        if (laneTarget != null)
        {
            return laneTarget;
        }

        return FindGridRayTarget(color, fromPosition, float.MaxValue, activeLayer, false);
    }

    // Find a target constrained to a specific layer. This attempts the same targeting
    // strategy as FindTarget but only considers blocks on the provided layer.
    public PixelFlowBlock FindTargetRestrictedLayer(PixelFlowColor color, Vector3 fromPosition, float range, int layer)
    {
        return FindGridRayTarget(color, fromPosition, range, layer, true);
    }

    private PixelFlowBlock FindGridRayTarget(
        PixelFlowColor color,
        Vector3 fromPosition,
        float range,
        int layerFilter,
        bool onlyLayerFilter)
    {
        PixelFlowBlock target = FindEdgeFacingTarget(color, fromPosition, range, layerFilter, onlyLayerFilter);
        if (target == null)
        {
            return null;
        }

        return target;
    }

    private PixelFlowBlock FindEdgeFacingTarget(
        PixelFlowColor color,
        Vector3 fromPosition,
        float range,
        int layerFilter,
        bool onlyLayerFilter)
    {
        if (!TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return null;
        }

        if (occupiedGrid == null || gridColumns.Count == 0 || gridRows.Count == 0)
        {
            RebuildTargetGrids();
        }

        if (occupiedGrid == null)
        {
            return null;
        }

        return side switch
        {
            PixelFlowEdgeSide.Left => ScanRowFromLeft(color, fromPosition.z, layerFilter, onlyLayerFilter),
            PixelFlowEdgeSide.Right => ScanRowFromRight(color, fromPosition.z, layerFilter, onlyLayerFilter),
            PixelFlowEdgeSide.Bottom => ScanColumnFromBottom(color, fromPosition.x, layerFilter, onlyLayerFilter),
            PixelFlowEdgeSide.Top => ScanColumnFromTop(color, fromPosition.x, layerFilter, onlyLayerFilter),
            _ => null
        };
    }

    private PixelFlowBlock FindOrthogonalLaneTarget(PixelFlowColor color, Vector3 fromPosition, int layerFilter, bool onlyLayerFilter)
    {
        if (occupiedGrid == null || gridColumns.Count == 0 || gridRows.Count == 0)
        {
            RebuildTargetGrids();
        }

        if (occupiedGrid == null || !TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return null;
        }

        return side switch
        {
            PixelFlowEdgeSide.Left => GetLeadingRowCandidate(color, FindNearestAxisIndex(gridRows, fromPosition.z), true, layerFilter, onlyLayerFilter),
            PixelFlowEdgeSide.Right => GetLeadingRowCandidate(color, FindNearestAxisIndex(gridRows, fromPosition.z), false, layerFilter, onlyLayerFilter),
            PixelFlowEdgeSide.Bottom => GetLeadingColumnCandidate(color, FindNearestAxisIndex(gridColumns, fromPosition.x), true, layerFilter, onlyLayerFilter),
            PixelFlowEdgeSide.Top => GetLeadingColumnCandidate(color, FindNearestAxisIndex(gridColumns, fromPosition.x), false, layerFilter, onlyLayerFilter),
            _ => null
        };
    }

    private PixelFlowBlock FindBestTarget(
        PixelFlowColor color,
        Vector3 fromPosition,
        float range,
        int layerFilter,
        bool onlyLayerFilter)
    {
        PixelFlowBlock bestTarget = null;
        float bestDistance = float.MaxValue;
        Vector3 origin = fromPosition + Vector3.up * 0.55f;

        foreach (PixelFlowBlock block in blocks)
        {
            if (block == null || block.BlockColor != color)
            {
                continue;
            }

            if (ignoreReservedTargets && block.IsReserved)
            {
                continue;
            }

            if (onlyLayerFilter && block.LayerIndex != layerFilter)
            {
                continue;
            }

            if (straightOnlyTargeting && !IsStraightLaneCandidate(fromPosition, block.transform.position))
            {
                continue;
            }

            if (useLaneOcclusion && IsBlockedByAnotherBlockOnLane(fromPosition, block))
            {
                continue;
            }

            Vector3 destination = block.transform.position + Vector3.up * 0.45f;
            float distance = GetPlanarDistance(fromPosition, block.transform.position);
            if (distance > range || distance >= bestDistance)
            {
                continue;
            }

            Vector3 toTarget = destination - origin;
            float distanceToTarget = toTarget.magnitude;
            if (usePhysicsLineOfSight && distanceToTarget > 0.001f)
            {
                if (Physics.Raycast(origin, toTarget.normalized, out RaycastHit hit, distanceToTarget, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    PixelFlowBlock hitBlock = hit.collider.GetComponentInParent<PixelFlowBlock>();
                    // Any collider in front (pig/obstacle/other block) blocks the shot,
                    // except when the first hit is exactly the intended target block.
                    if (hitBlock != block)
                    {
                        continue;
                    }
                }
            }

            bestDistance = distance;
            bestTarget = block;
        }

        return bestTarget;
    }

    private static float GetPlanarDistance(Vector3 fromPosition, Vector3 targetPosition)
    {
        Vector2 from = new Vector2(fromPosition.x, fromPosition.z);
        Vector2 to = new Vector2(targetPosition.x, targetPosition.z);
        return Vector2.Distance(from, to);
    }

    private bool TryGetFacingSide(Vector3 fromPosition, out PixelFlowEdgeSide side)
    {
        side = PixelFlowEdgeSide.Left;
        if (conveyor == null || conveyor.WaypointCount == 0)
        {
            return false;
        }

        Bounds loopBounds = conveyor.GetLoopBounds();
        float minX = loopBounds.min.x;
        float maxX = loopBounds.max.x;
        float minZ = loopBounds.min.z;
        float maxZ = loopBounds.max.z;

        float distanceToLeft = Mathf.Abs(fromPosition.x - minX);
        float distanceToRight = Mathf.Abs(fromPosition.x - maxX);
        float distanceToBottom = Mathf.Abs(fromPosition.z - minZ);
        float distanceToTop = Mathf.Abs(fromPosition.z - maxZ);
        float horizontalBand = Mathf.Max(0.2f, GetLaneResolutionTolerance(gridRows) * 2f);
        float verticalBand = Mathf.Max(0.2f, GetLaneResolutionTolerance(gridColumns) * 2f);

        bool inTopBand = distanceToTop <= horizontalBand;
        bool inBottomBand = distanceToBottom <= horizontalBand;
        bool inLeftBand = distanceToLeft <= verticalBand;
        bool inRightBand = distanceToRight <= verticalBand;

        if (inTopBand && !inLeftBand && !inRightBand)
        {
            side = PixelFlowEdgeSide.Top;
            return true;
        }

        if (inBottomBand && !inLeftBand && !inRightBand)
        {
            side = PixelFlowEdgeSide.Bottom;
            return true;
        }

        if (inLeftBand && !inTopBand && !inBottomBand)
        {
            side = PixelFlowEdgeSide.Left;
            return true;
        }

        if (inRightBand && !inTopBand && !inBottomBand)
        {
            side = PixelFlowEdgeSide.Right;
            return true;
        }

        float nearestEdge = distanceToLeft;
        side = PixelFlowEdgeSide.Left;

        if (distanceToRight < nearestEdge)
        {
            nearestEdge = distanceToRight;
            side = PixelFlowEdgeSide.Right;
        }

        if (distanceToBottom < nearestEdge)
        {
            nearestEdge = distanceToBottom;
            side = PixelFlowEdgeSide.Bottom;
        }

        if (distanceToTop < nearestEdge)
        {
            side = PixelFlowEdgeSide.Top;
        }

        return true;
    }

    private PixelFlowBlock ScanRowFromLeft(PixelFlowColor color, float zPosition, int layerFilter, bool onlyLayerFilter)
    {
        int rowIndex = FindAxisCellIndex(gridRows, zPosition);
        if (rowIndex < 0)
        {
            return null;
        }

        PixelFlowBlock candidate = GetLeadingRowCandidate(color, rowIndex, fromLeft: true, layerFilter, onlyLayerFilter);
        if (candidate == null)
        {
            return null;
        }

        PixelFlowBlock firstOccupied = FindFirstOccupiedInRow(rowIndex, fromLeft: true, layerFilter, onlyLayerFilter);
        return firstOccupied == candidate ? candidate : null;
    }

    private PixelFlowBlock ScanRowFromRight(PixelFlowColor color, float zPosition, int layerFilter, bool onlyLayerFilter)
    {
        int rowIndex = FindAxisCellIndex(gridRows, zPosition);
        if (rowIndex < 0)
        {
            return null;
        }

        PixelFlowBlock candidate = GetLeadingRowCandidate(color, rowIndex, fromLeft: false, layerFilter, onlyLayerFilter);
        if (candidate == null)
        {
            return null;
        }

        PixelFlowBlock firstOccupied = FindFirstOccupiedInRow(rowIndex, fromLeft: false, layerFilter, onlyLayerFilter);
        return firstOccupied == candidate ? candidate : null;
    }

    private PixelFlowBlock ScanColumnFromBottom(PixelFlowColor color, float xPosition, int layerFilter, bool onlyLayerFilter)
    {
        int columnIndex = FindAxisCellIndex(gridColumns, xPosition);
        if (columnIndex < 0)
        {
            return null;
        }

        PixelFlowBlock candidate = GetLeadingColumnCandidate(color, columnIndex, fromBottom: true, layerFilter, onlyLayerFilter);
        if (candidate == null)
        {
            return null;
        }

        PixelFlowBlock firstOccupied = FindFirstOccupiedInColumn(columnIndex, fromBottom: true, layerFilter, onlyLayerFilter);
        return firstOccupied == candidate ? candidate : null;
    }

    private PixelFlowBlock ScanColumnFromTop(PixelFlowColor color, float xPosition, int layerFilter, bool onlyLayerFilter)
    {
        int columnIndex = FindAxisCellIndex(gridColumns, xPosition);
        if (columnIndex < 0)
        {
            return null;
        }

        PixelFlowBlock candidate = GetLeadingColumnCandidate(color, columnIndex, fromBottom: false, layerFilter, onlyLayerFilter);
        if (candidate == null)
        {
            return null;
        }

        PixelFlowBlock firstOccupied = FindFirstOccupiedInColumn(columnIndex, fromBottom: false, layerFilter, onlyLayerFilter);
        return firstOccupied == candidate ? candidate : null;
    }

    private void RebuildTargetGrids()
    {
        gridColumns.Clear();
        gridRows.Clear();
        colorTargetGrids.Clear();
        blockGridIndices.Clear();
        occupiedGrid = null;

        foreach (PixelFlowBlock block in blocks)
        {
            if (block == null)
            {
                continue;
            }

            AddAxisValue(gridColumns, block.transform.position.x);
            AddAxisValue(gridRows, block.transform.position.z);
        }

        gridColumns.Sort();
        gridRows.Sort();

        if (gridColumns.Count == 0 || gridRows.Count == 0)
        {
            return;
        }

        occupiedGrid = new PixelFlowBlock[gridColumns.Count, gridRows.Count];
        foreach (PixelFlowColor color in System.Enum.GetValues(typeof(PixelFlowColor)))
        {
            colorTargetGrids[color] = new PixelFlowBlock[gridColumns.Count, gridRows.Count];
            rowTargetsByColor[color] = CreateJaggedArray(gridRows.Count);
            columnTargetsByColor[color] = CreateJaggedArray(gridColumns.Count);
        }

        Dictionary<PixelFlowColor, List<List<PixelFlowBlock>>> rowBucketsByColor = new();
        Dictionary<PixelFlowColor, List<List<PixelFlowBlock>>> columnBucketsByColor = new();
        foreach (PixelFlowColor color in System.Enum.GetValues(typeof(PixelFlowColor)))
        {
            rowBucketsByColor[color] = CreateBuckets(gridRows.Count);
            columnBucketsByColor[color] = CreateBuckets(gridColumns.Count);
        }

        foreach (PixelFlowBlock block in blocks)
        {
            if (block == null)
            {
                continue;
            }

            int columnIndex = FindNearestAxisIndex(gridColumns, block.transform.position.x);
            int rowIndex = FindNearestAxisIndex(gridRows, block.transform.position.z);
            if (columnIndex < 0 || rowIndex < 0)
            {
                continue;
            }

            occupiedGrid[columnIndex, rowIndex] = block;
            colorTargetGrids[block.BlockColor][columnIndex, rowIndex] = block;
            blockGridIndices[block] = new Vector2Int(columnIndex, rowIndex);
            rowBucketsByColor[block.BlockColor][rowIndex].Add(block);
            columnBucketsByColor[block.BlockColor][columnIndex].Add(block);
        }

        foreach (PixelFlowColor color in System.Enum.GetValues(typeof(PixelFlowColor)))
        {
            for (int rowIndex = 0; rowIndex < gridRows.Count; rowIndex++)
            {
                List<PixelFlowBlock> rowBucket = rowBucketsByColor[color][rowIndex];
                rowBucket.Sort((left, right) => left.transform.position.x.CompareTo(right.transform.position.x));
                rowTargetsByColor[color][rowIndex] = rowBucket.ToArray();
            }

            for (int columnIndex = 0; columnIndex < gridColumns.Count; columnIndex++)
            {
                List<PixelFlowBlock> columnBucket = columnBucketsByColor[color][columnIndex];
                columnBucket.Sort((bottom, top) => bottom.transform.position.z.CompareTo(top.transform.position.z));
                columnTargetsByColor[color][columnIndex] = columnBucket.ToArray();
            }
        }
    }

    private static PixelFlowBlock[][] CreateJaggedArray(int length)
    {
        return new PixelFlowBlock[length][];
    }

    private static List<List<PixelFlowBlock>> CreateBuckets(int count)
    {
        List<List<PixelFlowBlock>> buckets = new(count);
        for (int index = 0; index < count; index++)
        {
            buckets.Add(new List<PixelFlowBlock>());
        }

        return buckets;
    }

    private PixelFlowBlock GetLeadingRowCandidate(PixelFlowColor color, int rowIndex, bool fromLeft, int layerFilter, bool onlyLayerFilter)
    {
        if (!rowTargetsByColor.TryGetValue(color, out PixelFlowBlock[][] rows)
            || rowIndex < 0 || rowIndex >= rows.Length
            || rows[rowIndex] == null)
        {
            return null;
        }

        PixelFlowBlock[] candidates = rows[rowIndex];
        if (fromLeft)
        {
            for (int index = 0; index < candidates.Length; index++)
            {
                if (IsCandidateAvailable(candidates[index], layerFilter, onlyLayerFilter))
                {
                    return candidates[index];
                }
            }
        }
        else
        {
            for (int index = candidates.Length - 1; index >= 0; index--)
            {
                if (IsCandidateAvailable(candidates[index], layerFilter, onlyLayerFilter))
                {
                    return candidates[index];
                }
            }
        }

        return null;
    }

    private PixelFlowBlock GetLeadingColumnCandidate(PixelFlowColor color, int columnIndex, bool fromBottom, int layerFilter, bool onlyLayerFilter)
    {
        if (!columnTargetsByColor.TryGetValue(color, out PixelFlowBlock[][] columns)
            || columnIndex < 0 || columnIndex >= columns.Length
            || columns[columnIndex] == null)
        {
            return null;
        }

        PixelFlowBlock[] candidates = columns[columnIndex];
        if (fromBottom)
        {
            for (int index = 0; index < candidates.Length; index++)
            {
                if (IsCandidateAvailable(candidates[index], layerFilter, onlyLayerFilter))
                {
                    return candidates[index];
                }
            }
        }
        else
        {
            for (int index = candidates.Length - 1; index >= 0; index--)
            {
                if (IsCandidateAvailable(candidates[index], layerFilter, onlyLayerFilter))
                {
                    return candidates[index];
                }
            }
        }

        return null;
    }

    private bool IsCandidateAvailable(PixelFlowBlock candidate, int layerFilter, bool onlyLayerFilter)
    {
        if (candidate == null)
        {
            return false;
        }

        if (!blockGridIndices.TryGetValue(candidate, out Vector2Int cell) || occupiedGrid == null)
        {
            return false;
        }

        if (ignoreReservedTargets && candidate.IsReserved)
        {
            return false;
        }

        if (onlyLayerFilter && candidate.LayerIndex != layerFilter)
        {
            return false;
        }

        return occupiedGrid[cell.x, cell.y] == candidate;
    }

    private PixelFlowBlock FindFirstOccupiedInRow(int rowIndex, bool fromLeft, int layerFilter, bool onlyLayerFilter)
    {
        if (occupiedGrid == null)
        {
            return null;
        }

        if (fromLeft)
        {
            for (int columnIndex = 0; columnIndex < gridColumns.Count; columnIndex++)
            {
                PixelFlowBlock block = occupiedGrid[columnIndex, rowIndex];
                if (IsLeadingOccupiedBlock(block, layerFilter, onlyLayerFilter))
                {
                    return block;
                }
            }
        }
        else
        {
            for (int columnIndex = gridColumns.Count - 1; columnIndex >= 0; columnIndex--)
            {
                PixelFlowBlock block = occupiedGrid[columnIndex, rowIndex];
                if (IsLeadingOccupiedBlock(block, layerFilter, onlyLayerFilter))
                {
                    return block;
                }
            }
        }

        return null;
    }

    private PixelFlowBlock FindFirstOccupiedInColumn(int columnIndex, bool fromBottom, int layerFilter, bool onlyLayerFilter)
    {
        if (occupiedGrid == null)
        {
            return null;
        }

        if (fromBottom)
        {
            for (int rowIndex = 0; rowIndex < gridRows.Count; rowIndex++)
            {
                PixelFlowBlock block = occupiedGrid[columnIndex, rowIndex];
                if (IsLeadingOccupiedBlock(block, layerFilter, onlyLayerFilter))
                {
                    return block;
                }
            }
        }
        else
        {
            for (int rowIndex = gridRows.Count - 1; rowIndex >= 0; rowIndex--)
            {
                PixelFlowBlock block = occupiedGrid[columnIndex, rowIndex];
                if (IsLeadingOccupiedBlock(block, layerFilter, onlyLayerFilter))
                {
                    return block;
                }
            }
        }

        return null;
    }

    private bool IsLeadingOccupiedBlock(PixelFlowBlock block, int layerFilter, bool onlyLayerFilter)
    {
        if (block == null)
        {
            return false;
        }

        if (onlyLayerFilter && block.LayerIndex != layerFilter)
        {
            return false;
        }

        if (ignoreReservedTargets && block.IsReserved)
        {
            return false;
        }

        return true;
    }

    private void AddAxisValue(List<float> axisValues, float value)
    {
        foreach (float existing in axisValues)
        {
            if (Mathf.Abs(existing - value) <= gridAxisMergeTolerance)
            {
                return;
            }
        }

        axisValues.Add(value);
    }

    private int FindNearestAxisIndex(List<float> axisValues, float value)
    {
        if (axisValues == null || axisValues.Count == 0)
        {
            return -1;
        }

        int bestIndex = 0;
        float bestDistance = float.MaxValue;
        for (int index = 0; index < axisValues.Count; index++)
        {
            float distance = Mathf.Abs(axisValues[index] - value);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = index;
            }
        }

        return bestDistance <= GetLaneResolutionTolerance(axisValues) ? bestIndex : -1;
    }

    private float GetLaneResolutionTolerance()
    {
        float rowTolerance = GetLaneResolutionTolerance(gridRows);
        float columnTolerance = GetLaneResolutionTolerance(gridColumns);
        return Mathf.Min(rowTolerance, columnTolerance);
    }

    private float GetLaneResolutionTolerance(List<float> axisValues)
    {
        if (axisValues == null || axisValues.Count < 2)
        {
            return edgeLaneTolerance;
        }

        float minSpacing = float.MaxValue;
        for (int index = 1; index < axisValues.Count; index++)
        {
            float spacing = Mathf.Abs(axisValues[index] - axisValues[index - 1]);
            if (spacing > 0.0001f && spacing < minSpacing)
            {
                minSpacing = spacing;
            }
        }

        if (minSpacing == float.MaxValue)
        {
            return edgeLaneTolerance;
        }

        // Small cell sizes plus slightly shrunken block meshes create visible gaps,
        // so the lane snap needs to be looser than the pure geometric cell center.
        return Mathf.Min(edgeLaneTolerance, Mathf.Max(minSpacing * 0.6f, 0.12f));
    }

    private float GetShotReleaseTolerance(List<float> axisValues, PixelFlowEdgeSide side)
    {
        float laneTolerance = GetLaneResolutionTolerance(axisValues);
        float multiplier = side == PixelFlowEdgeSide.Top || side == PixelFlowEdgeSide.Bottom
            ? 1f
            : 0.45f;
        return Mathf.Max(0.05f, laneTolerance * multiplier);
    }

    public Vector3 GetShotOrigin(Vector3 fromPosition)
    {
        if (!TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return fromPosition;
        }

        Vector3 snappedPosition = fromPosition;
        switch (side)
        {
            case PixelFlowEdgeSide.Left:
            case PixelFlowEdgeSide.Right:
                {
                    int rowIndex = FindAxisCellIndex(gridRows, fromPosition.z);
                    if (rowIndex >= 0 && rowIndex < gridRows.Count)
                    {
                        snappedPosition.z = gridRows[rowIndex];
                    }
                    break;
                }
            case PixelFlowEdgeSide.Bottom:
            case PixelFlowEdgeSide.Top:
                {
                    int columnIndex = FindAxisCellIndex(gridColumns, fromPosition.x);
                    if (columnIndex >= 0 && columnIndex < gridColumns.Count)
                    {
                        snappedPosition.x = gridColumns[columnIndex];
                    }
                    break;
                }
        }

        return snappedPosition;
    }

    public bool IsReadyToShootFrom(Vector3 fromPosition)
    {
        if (!TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return false;
        }

        switch (side)
        {
            case PixelFlowEdgeSide.Left:
            case PixelFlowEdgeSide.Right:
                {
                    int rowIndex = FindAxisCellIndex(gridRows, fromPosition.z);
                    if (rowIndex < 0 || rowIndex >= gridRows.Count)
                    {
                        return false;
                    }

                    return Mathf.Abs(fromPosition.z - gridRows[rowIndex]) <= GetShotReleaseTolerance(gridRows, side);
                }
            case PixelFlowEdgeSide.Bottom:
            case PixelFlowEdgeSide.Top:
                {
                    int columnIndex = FindAxisCellIndex(gridColumns, fromPosition.x);
                    if (columnIndex < 0 || columnIndex >= gridColumns.Count)
                    {
                        return false;
                    }

                    return Mathf.Abs(fromPosition.x - gridColumns[columnIndex]) <= GetShotReleaseTolerance(gridColumns, side);
                }
            default:
                return false;
        }
    }

    public Vector3 GetShotDestination(Vector3 shotOrigin, Vector3 targetPosition)
    {
        if (!TryGetFacingSide(shotOrigin, out PixelFlowEdgeSide side))
        {
            return targetPosition;
        }

        Vector3 snappedDestination = targetPosition;
        switch (side)
        {
            case PixelFlowEdgeSide.Left:
            case PixelFlowEdgeSide.Right:
                snappedDestination.z = shotOrigin.z;
                break;
            case PixelFlowEdgeSide.Bottom:
            case PixelFlowEdgeSide.Top:
                snappedDestination.x = shotOrigin.x;
                break;
        }

        return snappedDestination;
    }

    private bool IsStraightLaneCandidate(Vector3 fromPosition, Vector3 targetPosition)
    {
        Vector3 delta = targetPosition - fromPosition;
        float absX = Mathf.Abs(delta.x);
        float absZ = Mathf.Abs(delta.z);

        // Only allow orthogonal lanes (X or Z). Diagonal shots are rejected.
        return absX <= laneAlignmentTolerance || absZ <= laneAlignmentTolerance;
    }

    private bool IsBlockedByAnotherBlockOnLane(Vector3 fromPosition, PixelFlowBlock target)
    {
        Vector3 origin2D = new Vector3(fromPosition.x, 0f, fromPosition.z);
        Vector3 target2D = new Vector3(target.transform.position.x, 0f, target.transform.position.z);
        Vector3 toTarget = target2D - origin2D;
        float targetDistance = toTarget.magnitude;
        if (targetDistance <= 0.001f)
        {
            return false;
        }

        Vector3 direction = toTarget / targetDistance;

        foreach (PixelFlowBlock other in blocks)
        {
            if (other == null || other == target)
            {
                continue;
            }

            Vector3 other2D = new Vector3(other.transform.position.x, 0f, other.transform.position.z);
            Vector3 toOther = other2D - origin2D;
            float along = Vector3.Dot(toOther, direction);
            if (along <= 0f || along >= targetDistance)
            {
                continue;
            }

            Vector3 lateral = toOther - direction * along;
            if (lateral.magnitude <= laneOcclusionWidth)
            {
                return true;
            }
        }

        return false;
    }

    private int GetHighestRemainingLayer()
    {
        int highest = 0;
        foreach (PixelFlowBlock block in blocks)
        {
            if (block != null && block.LayerIndex > highest)
            {
                highest = block.LayerIndex;
            }
        }

        return highest;
    }

    public void NotifyBlockCleared(PixelFlowBlock block)
    {
        blocks.Remove(block);
        if (block != null && blockGridIndices.TryGetValue(block, out Vector2Int cell))
        {
            if (occupiedGrid != null
                && cell.x >= 0 && cell.x < occupiedGrid.GetLength(0)
                && cell.y >= 0 && cell.y < occupiedGrid.GetLength(1))
            {
                occupiedGrid[cell.x, cell.y] = null;
            }

            if (colorTargetGrids.TryGetValue(block.BlockColor, out PixelFlowBlock[,] colorGrid)
                && cell.x >= 0 && cell.x < colorGrid.GetLength(0)
                && cell.y >= 0 && cell.y < colorGrid.GetLength(1))
            {
                colorGrid[cell.x, cell.y] = null;
            }

            blockGridIndices.Remove(block);
        }
    }

    public void NotifyPigShot()
    {
        totalShotsFired++;
    }

    public void RegisterActivePig(PixelFlowPigAgent pig)
    {
        if (pig != null && !activePigs.Contains(pig) && activePigs.Count < conveyorCapacity)
        {
            activePigs.Add(pig);
            if (!isWin && !isLose)
            {
                levelState = PixelFlowLevelState.Playing;
            }
        }
    }

    public bool CanDispatchMorePigs()
    {
        return !isWin && !isLose && activePigs.Count < conveyorCapacity;
    }

    public bool CanEnterConveyor()
    {
        if (conveyor == null || conveyor.WaypointCount == 0)
        {
            return false;
        }

        Vector3 entry = conveyor.GetEntryPosition();
        foreach (PixelFlowPigAgent pig in activePigs)
        {
            if (pig == null)
            {
                continue;
            }

            if (Vector3.Distance(pig.transform.position, entry) < conveyorEntryClearance)
            {
                return false;
            }
        }

        return true;
    }

    public bool IsMovePositionFree(PixelFlowPigAgent requester, Vector3 candidatePosition)
    {
        foreach (PixelFlowPigAgent pig in activePigs)
        {
            if (pig == null || pig == requester)
            {
                continue;
            }

            if (Vector3.Distance(pig.transform.position, candidatePosition) < pigMinSpacing)
            {
                return false;
            }
        }

        return true;
    }

    public void UnregisterPig(PixelFlowPigAgent pig)
    {
        if (pig != null)
        {
            activePigs.Remove(pig);
            if (!isWin && !isLose && activePigs.Count == 0)
            {
                levelState = PixelFlowLevelState.Ready;
            }
        }
    }

    private bool IsFlowStuck()
    {
        if (blocks.Count == 0 || pigGenerator == null)
        {
            return false;
        }

        if (!pigGenerator.AreWaitingSlotsFull())
        {
            return false;
        }

        foreach (PixelFlowPigAgent pig in activePigs)
        {
            if (pig != null && CanPigHandleFrontBlocks(pig.PigColor, pig.transform.position))
            {
                return false;
            }
        }

        IReadOnlyList<PixelFlowPigAgent> waitingPigs = pigGenerator.GetWaitingPigs();
        foreach (PixelFlowPigAgent pig in waitingPigs)
        {
            if (pig != null && CanAnyFrontBlockBeHandledByColor(pig.PigColor))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanPigHandleFrontBlocks(PixelFlowColor pigColor, Vector3 position)
    {
        return FindTarget(pigColor, position, autoFireRange) != null;
    }

    private bool CanAnyFrontBlockBeHandledByColor(PixelFlowColor pigColor)
    {
        foreach (float row in gridRows)
        {
            Vector3 leftEdgeProbe = new(conveyor.GetLoopBounds().min.x, 0f, row);
            if (FindTarget(pigColor, leftEdgeProbe, float.MaxValue) != null)
            {
                return true;
            }

            Vector3 rightEdgeProbe = new(conveyor.GetLoopBounds().max.x, 0f, row);
            if (FindTarget(pigColor, rightEdgeProbe, float.MaxValue) != null)
            {
                return true;
            }
        }

        foreach (float column in gridColumns)
        {
            Vector3 bottomEdgeProbe = new(column, 0f, conveyor.GetLoopBounds().min.z);
            if (FindTarget(pigColor, bottomEdgeProbe, float.MaxValue) != null)
            {
                return true;
            }

            Vector3 topEdgeProbe = new(column, 0f, conveyor.GetLoopBounds().max.z);
            if (FindTarget(pigColor, topEdgeProbe, float.MaxValue) != null)
            {
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<PixelFlowBlock> GetBlocksSnapshot()
    {
        return blocks;
    }

    public bool TryGetBoardFacingDirectionAt(Vector3 fromPosition, out Vector2 direction)
    {
        direction = Vector2.zero;
        if (!TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return false;
        }

        direction = side switch
        {
            PixelFlowEdgeSide.Left => Vector2.right,
            PixelFlowEdgeSide.Right => Vector2.left,
            PixelFlowEdgeSide.Bottom => Vector2.up,
            PixelFlowEdgeSide.Top => Vector2.down,
            _ => Vector2.zero
        };

        return direction != Vector2.zero;
    }

    public bool TryGetCurrentLaneIndexAt(Vector3 fromPosition, out int laneIndex)
    {
        laneIndex = -1;
        if (!TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return false;
        }

        laneIndex = side switch
        {
            PixelFlowEdgeSide.Left => FindAxisCellIndex(gridRows, fromPosition.z),
            PixelFlowEdgeSide.Right => FindAxisCellIndex(gridRows, fromPosition.z),
            PixelFlowEdgeSide.Bottom => FindAxisCellIndex(gridColumns, fromPosition.x),
            PixelFlowEdgeSide.Top => FindAxisCellIndex(gridColumns, fromPosition.x),
            _ => -1
        };

        return laneIndex >= 0;
    }

    public bool TryGetCurrentLaneKeyAt(Vector3 fromPosition, out int laneKey)
    {
        laneKey = -1;
        if (!TryGetFacingSide(fromPosition, out PixelFlowEdgeSide side))
        {
            return false;
        }

        int laneIndex = side switch
        {
            PixelFlowEdgeSide.Left => FindAxisCellIndex(gridRows, fromPosition.z),
            PixelFlowEdgeSide.Right => FindAxisCellIndex(gridRows, fromPosition.z),
            PixelFlowEdgeSide.Bottom => FindAxisCellIndex(gridColumns, fromPosition.x),
            PixelFlowEdgeSide.Top => FindAxisCellIndex(gridColumns, fromPosition.x),
            _ => -1
        };

        if (laneIndex < 0)
        {
            return false;
        }

        laneKey = (((int)side) * 1000) + laneIndex;
        return true;
    }

    public float EdgeLaneTolerance => edgeLaneTolerance;

    private int FindAxisCellIndex(List<float> axisValues, float value)
    {
        if (axisValues == null || axisValues.Count == 0)
        {
            return -1;
        }

        if (axisValues.Count == 1)
        {
            return 0;
        }

        for (int index = 0; index < axisValues.Count; index++)
        {
            float minBoundary = index == 0
                ? float.NegativeInfinity
                : (axisValues[index - 1] + axisValues[index]) * 0.5f;
            float maxBoundary = index == axisValues.Count - 1
                ? float.PositiveInfinity
                : (axisValues[index] + axisValues[index + 1]) * 0.5f;

            if (value >= minBoundary && value < maxBoundary)
            {
                return index;
            }
        }

        return FindNearestAxisIndex(axisValues, value);
    }

    private void OnGUI()
    {
        GUI.color = Color.white;
        int queueCount = pigGenerator != null ? pigGenerator.RemainingQueueCount : 0;
        GUI.Label(new Rect(16f, 14f, 640f, 24f), $"Blocks left: {blocks.Count} | Queue: {queueCount} | Flow: {activePigs.Count}/{conveyorCapacity} | Layer: {GetHighestRemainingLayer()} | Shots: {totalShotsFired}");

        IEnumerable<string> pigStates = activePigs
            .Where(pig => pig != null)
            .Take(4)
            .Select(pig => $"{pig.PigColor} pig ammo {pig.CurrentAmmo}");

        GUI.Label(new Rect(16f, 38f, 460f, 90f), string.Join("\n", pigStates));

        if (isWin)
        {
            GUIStyle winStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                normal = { textColor = new Color(0.95f, 0.95f, 0.98f) }
            };

       //     GUI.Label(new Rect(16f, 96f, 460f, 42f), "WIN: pigs run, shoot right color, blocks cleared", winStyle);
        }
    }
}
