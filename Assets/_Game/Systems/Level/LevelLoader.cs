using System.Collections;
using PixelFlow.Architecture.Gameplay.Board;
using PixelFlow.Architecture.Systems.WaitingSlots;
using PixelFlow.Architecture.Systems.WinLose;
using UnityEngine;

namespace PixelFlow.Architecture.Systems.Level
{
    public class LevelLoader : MonoBehaviour
    {
        [SerializeField] private bool loadOnAwake = true;
        [SerializeField] private BoardManager boardManager;
        [SerializeField] private WaitingSlotManager waitingSlotManager;
        [SerializeField] private PixelFlowLevelDatabase levelDatabase;
        [SerializeField] private PixelFlowBootstrap bootstrap;
        [SerializeField] private int currentLevelIndex = 0;
        private Coroutine reloadCurrentLevelCoroutine;

        private void Reset()
        {
            boardManager ??= GetComponentInChildren<BoardManager>(true);
            waitingSlotManager ??= GetComponentInChildren<WaitingSlotManager>(true);
            bootstrap ??= GetComponentInChildren<PixelFlowBootstrap>(true);
        }

        private void Awake()
        {
            if (bootstrap == null)
            {
                bootstrap = GetComponentInChildren<PixelFlowBootstrap>(true);
            }

            EnsureLosePanelController();

            if (loadOnAwake)
            {
                LoadCurrentLevel();
            }
        }

        public void LoadLevel()
        {
            LoadCurrentLevel();
        }

        public void LoadCurrentLevel()
        {
            if (levelDatabase == null)
            {
                Debug.LogError("LevelLoader is missing LevelDatabase.");
                return;
            }

            if (bootstrap == null)
            {
                Debug.LogError("LevelLoader is missing PixelFlowBootstrap.");
                return;
            }
            Debug.Log($"Loading level at index {currentLevelIndex}. Total levels in DB: {levelDatabase.Count}");
            PixelFlowLevelConfig config = levelDatabase.GetLevel(currentLevelIndex);
            if (config == null)
            {
                Debug.LogError($"Cannot load level at index {currentLevelIndex}. Please check if LevelConfig is added to LevelDatabase!");
                return;
            }

            bootstrap.SetLevelConfig(config);
            bootstrap.BuildRuntimeScene();
            EnsureLosePanelController();
        }

        public void LoadNextLevel()
        {
            Debug.Log(currentLevelIndex);

            if (levelDatabase != null && currentLevelIndex + 1 >= levelDatabase.Count)
            {
                Debug.LogWarning("Đã chơi hết các level trong Database, hệ thống tự động quay vòng lại level đầu tiên!");
                currentLevelIndex = 0;
            }
            else
            {
                currentLevelIndex++;
            }

            LoadCurrentLevel();
        }

        public void LoadPreviousLevel()
        {
            currentLevelIndex--;
            LoadCurrentLevel();
        }

        public void ReloadCurrentLevel()
        {
            RestartCurrentLevel();
        }

        public void RestartCurrentLevel()
        {
            if (reloadCurrentLevelCoroutine != null)
            {
                StopCoroutine(reloadCurrentLevelCoroutine);
            }

            reloadCurrentLevelCoroutine = StartCoroutine(RestartCurrentLevelRoutine());
        }

        private void EnsureLosePanelController()
        {
            PixelFlowGameController gameController = FindFirstObjectByType<PixelFlowGameController>();
            LoseChecker loseChecker = FindFirstObjectByType<LoseChecker>();
            if (loseChecker == null)
            {
                GameObject checkerHost = gameController != null ? gameController.gameObject : gameObject;
                loseChecker = checkerHost.AddComponent<LoseChecker>();
            }

            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                return;
            }

            LosePanelController losePanelController = canvas.GetComponent<LosePanelController>();
            if (losePanelController == null)
            {
                losePanelController = canvas.gameObject.AddComponent<LosePanelController>();
            }

            if (losePanelController != null)
            {
                losePanelController.enabled = true;
            }
        }

        private IEnumerator RestartCurrentLevelRoutine()
        {
            if (bootstrap == null)
            {
                bootstrap = GetComponentInChildren<PixelFlowBootstrap>(true);
            }

            if (bootstrap == null)
            {
                Debug.LogError("LevelLoader is missing PixelFlowBootstrap.");
                reloadCurrentLevelCoroutine = null;
                yield break;
            }

            bootstrap.ClearRuntimeScene();
            yield return null;

            reloadCurrentLevelCoroutine = null;
            LoadCurrentLevel();
        }
    }
}
