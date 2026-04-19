using System.Collections.Generic;
using PixelFlow.Architecture.Gameplay.Board;
using PixelFlow.Architecture.Gameplay.Pig;

namespace PixelFlow.Architecture.Data.Runtime
{
    [System.Serializable]
    public class LevelRuntimeData
    {
        public List<CellData> cells = new();
        public List<PigRuntime> activePigs = new();
        public int waitingSlotCount = 5;
    }
}
