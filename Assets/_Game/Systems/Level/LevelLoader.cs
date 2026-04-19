using PixelFlow.Architecture.Gameplay.Board;
using PixelFlow.Architecture.Systems.WaitingSlots;
using UnityEngine;

namespace PixelFlow.Architecture.Systems.Level
{
    public class LevelLoader : MonoBehaviour
    {
        [SerializeField] private BoardManager boardManager;
        [SerializeField] private WaitingSlotManager waitingSlotManager;
        [SerializeField] private PixelFlowBootstrap bootstrap;

        private void Reset()
        {
            boardManager ??= GetComponentInChildren<BoardManager>(true);
            waitingSlotManager ??= GetComponentInChildren<WaitingSlotManager>(true);
            bootstrap ??= GetComponentInChildren<PixelFlowBootstrap>(true);
        }

        public void LoadLevel()
        {
            bootstrap?.BuildRuntimeScene();
        }
    }
}
