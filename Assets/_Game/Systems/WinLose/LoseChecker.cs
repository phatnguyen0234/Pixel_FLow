using UnityEngine;

namespace PixelFlow.Architecture.Systems.WinLose
{
    public class LoseChecker : MonoBehaviour
    {
        [SerializeField] private PixelFlowGameController gameController;

        private void Reset()
        {
            gameController ??= GetComponentInChildren<PixelFlowGameController>(true);
        }

        public bool IsLose()
        {
            return gameController != null && gameController.IsLose;
        }
    }
}
