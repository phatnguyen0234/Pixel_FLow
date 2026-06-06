using PixelFlow.Architecture.Systems.Level;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFlow.Architecture.Systems.WinLose
{
    public class LosePanelController : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Button restartButton;
        [SerializeField] private LevelLoader levelLoader;
        [SerializeField] private PixelFlowBootstrap bootstrap;
        [SerializeField] private LoseChecker loseChecker;
        private bool isSubscribedToLoseChecker;

        private void Reset()
        {
            panelRoot ??= transform.Find("Losepanel")?.gameObject;
            restartButton ??= panelRoot != null ? panelRoot.GetComponentInChildren<Button>(true) : GetComponentInChildren<Button>(true);
            levelLoader ??= FindFirstObjectByType<LevelLoader>();
            bootstrap ??= FindFirstObjectByType<PixelFlowBootstrap>();
            loseChecker ??= FindFirstObjectByType<LoseChecker>();
        }

        private void Awake()
        {
            ResolveReferences();
            BindRestartButton();
        }

        private void Start()
        {
            ResolveReferences();
            EnsureLoseCheckerSubscription();
            RefreshPanelVisibility();
        }

        private void OnEnable()
        {
            ResolveReferences();
            EnsureLoseCheckerSubscription();
        }

        private void OnDisable()
        {
            if (loseChecker != null && isSubscribedToLoseChecker)
            {
                loseChecker.Lost -= Show;
                isSubscribedToLoseChecker = false;
            }
        }

        public void Show()
        {
            SetPanelVisible(true);
        }

        public void Hide()
        {
            SetPanelVisible(false);
        }

        public void HandleRestartClicked()
        {
            Hide();
            ResolveReferences();

            if (levelLoader != null)
            {
                bootstrap ??= levelLoader.GetComponentInChildren<PixelFlowBootstrap>(true);
            }

            if (bootstrap != null)
            {
                bootstrap.RestartCurrentLevelRuntime();
            }
        }

        private void RefreshPanelVisibility()
        {
            bool shouldShow = loseChecker != null && loseChecker.IsLose();
            SetPanelVisible(shouldShow);
        }

        private void SetPanelVisible(bool isVisible)
        {
            if (panelRoot == null)
            {
                Debug.LogError("LosePanelController is missing panelRoot reference.", this);
                return;
            }

            panelRoot.SetActive(isVisible);
        }

        private void ResolveReferences()
        {
            panelRoot ??= transform.Find("Losepanel")?.gameObject;
            restartButton ??= panelRoot != null ? panelRoot.GetComponentInChildren<Button>(true) : GetComponentInChildren<Button>(true);
            levelLoader ??= FindFirstObjectByType<LevelLoader>();
            bootstrap ??= FindFirstObjectByType<PixelFlowBootstrap>();
            loseChecker ??= FindFirstObjectByType<LoseChecker>();
        }

        private void BindRestartButton()
        {
            if (restartButton == null)
            {
                return;
            }

            restartButton.onClick.RemoveAllListeners();
            restartButton.onClick.AddListener(HandleRestartClicked);
        }

        private void EnsureLoseCheckerSubscription()
        {
            if (loseChecker == null || isSubscribedToLoseChecker)
            {
                return;
            }

            loseChecker.Lost += Show;
            isSubscribedToLoseChecker = true;
        }
    }
}
