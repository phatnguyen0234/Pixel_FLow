using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PixelFlowBoardData
{
    [Min(1)] public int width = 5;
    [Min(1)] public int height = 3;
    [Min(0.1f)] public float cellSize = 1f;
    public Vector3 origin = new Vector3(-2f, 0.6f, 0f);
    [Min(0f)] public float layerHeight = 0.95f;
    public List<PixelFlowBoardRowData> rows = new();

    public bool HasValidRows => rows != null && rows.Count > 0;
}

[Serializable]
public class PixelFlowBoardRowData
{
    public float horizontalOffset;
    public List<PixelFlowCellState> cells = new();
}

public enum PixelFlowCellState
{
    Empty = 0,
    Red = 1,
    Blue = 2,
    Green = 3,
    Yellow = 4
}

public static class PixelFlowCellStateExtensions
{
    public static bool TryGetColor(this PixelFlowCellState state, out PixelFlowColor color)
    {
        switch (state)
        {
            case PixelFlowCellState.Red:
                color = PixelFlowColor.Red;
                return true;
            case PixelFlowCellState.Blue:
                color = PixelFlowColor.Blue;
                return true;
            case PixelFlowCellState.Green:
                color = PixelFlowColor.Green;
                return true;
            case PixelFlowCellState.Yellow:
                color = PixelFlowColor.Yellow;
                return true;
            default:
                color = PixelFlowColor.Red;
                return false;
        }
    }
}

public static class PixelFlowBoardLoader
{
    public static List<PixelFlowBlockSpawn> BuildBlocks(PixelFlowBoardData board)
    {
        List<PixelFlowBlockSpawn> blocks = new();

        if (board == null || !board.HasValidRows)
        {
            return blocks;
        }

        int safeWidth = Mathf.Max(1, board.width);
        float safeCellSize = Mathf.Max(0.1f, board.cellSize);

        for (int rowIndex = 0; rowIndex < board.rows.Count; rowIndex++)
        {
            PixelFlowBoardRowData row = board.rows[rowIndex];
            if (row == null || row.cells == null)
            {
                continue;
            }

            for (int columnIndex = 0; columnIndex < Mathf.Min(row.cells.Count, safeWidth); columnIndex++)
            {
                PixelFlowCellState state = row.cells[columnIndex];
                if (!state.TryGetColor(out PixelFlowColor color))
                {
                    continue;
                }

                Vector3 position = board.origin + new Vector3(row.horizontalOffset + (columnIndex * safeCellSize), 0f, rowIndex * safeCellSize);
                blocks.Add(new PixelFlowBlockSpawn(position, color, 1, 0, safeCellSize));
            }
        }

        return blocks;
    }
}
