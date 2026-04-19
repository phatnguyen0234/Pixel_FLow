using UnityEngine;

namespace PixelFlow.Architecture.Core
{
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private LevelFlowController levelFlowController;

        public GameState CurrentState => levelFlowController != null ? levelFlowController.CurrentState : GameState.Init;

        private void Reset()
        {
            if (levelFlowController == null)
            {
                levelFlowController = GetComponentInChildren<LevelFlowController>(true);
            }
        }
    }
}
