using PixelFlow.Architecture.Systems.Level;
using PixelFlow.Architecture.Systems.WinLose;
using UnityEngine;

namespace PixelFlow.Architecture.Core
{
    public class LevelFlowController : MonoBehaviour
    {
        [SerializeField] private PixelFlowBootstrap bootstrap;
        [SerializeField] private PixelFlowGameController gameController;
        [SerializeField] private LevelLoader levelLoader;
        [SerializeField] private WinChecker winChecker;
        [SerializeField] private LoseChecker loseChecker;

        public GameState CurrentState { get; private set; } = GameState.Init;

        private void Reset()
        {
            bootstrap ??= GetComponent<PixelFlowBootstrap>();
            gameController ??= GetComponentInChildren<PixelFlowGameController>(true);
            levelLoader ??= GetComponentInChildren<LevelLoader>(true);
            winChecker ??= GetComponentInChildren<WinChecker>(true);
            loseChecker ??= GetComponentInChildren<LoseChecker>(true);
        }

        private void Awake()
        {
            CurrentState = GameState.Init;
        }

        private void Start()
        {
            if (bootstrap != null)
            {
                CurrentState = GameState.Ready;
            }
        }

        private void Update()
        {
            if (gameController == null)
            {
                return;
            }

            if (gameController.LevelState == PixelFlowLevelState.Playing)
            {
                CurrentState = GameState.Playing;
            }

            if (winChecker != null && winChecker.IsWin())
            {
                CurrentState = GameState.Win;
            }
            else if (loseChecker != null && loseChecker.IsLose())
            {
                CurrentState = GameState.Lose;
            }
        }
    }
}
