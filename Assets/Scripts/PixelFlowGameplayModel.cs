using System;
using UnityEngine;

public enum PixelFlowLevelState
{
    Init,
    Ready,
    Playing,
    Win,
    Lose
}

public enum PixelFlowPigState
{
    InQueue,
    InWaitingSlot,
    JumpingToTrack,
    Running,
    LeavingTrack,
    Returning,
    Exhausted,
    Despawned
}

public enum PixelFlowCellOccupancy
{
    Empty,
    Filled,
    Cleared
}

[Serializable]
public class PixelFlowCellData
{
    public bool playable = true;
    public PixelFlowColor targetColor = PixelFlowColor.Red;
    public int hp = 1;
    public PixelFlowCellOccupancy state = PixelFlowCellOccupancy.Filled;
    public Vector3 worldPosition;
    public int priorityIndex;
}
