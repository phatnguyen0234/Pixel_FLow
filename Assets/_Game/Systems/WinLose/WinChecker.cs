using UnityEngine;

namespace PixelFlow.Architecture.Systems.WinLose
{
    public class WinChecker : MonoBehaviour
    {
        [SerializeField] private PixelFlowGameController gameController;

        private void Reset()
        {
            gameController ??= GetComponentInChildren<PixelFlowGameController>(true);
        }

        public bool IsWin()
        {
            return gameController != null && gameController.IsWin;
        }
    }
}
