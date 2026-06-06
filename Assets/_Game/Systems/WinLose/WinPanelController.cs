using PixelFlow.Architecture.Systems.Level;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFlow.Architecture.Systems.WinLose
{
    public class WinPanelController : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private LevelLoader levelLoader;
        [SerializeField] private WinChecker winChecker;

        private void Reset()
        {
            panelRoot ??= transform.Find("Winpanel")?.gameObject;
            nextLevelButton ??= GetComponentInChildren<Button>(true);
            levelLoader ??= GetComponentInParent<LevelLoader>();
            winChecker ??= FindFirstObjectByType<WinChecker>();
        }

        private void Awake()
        {
            panelRoot ??= transform.Find("Winpanel")?.gameObject;
            winChecker ??= FindFirstObjectByType<WinChecker>();

            if (nextLevelButton != null)
            {
                // Xóa sạch mọi listener cũ (kể cả kéo thả trong Inspector) để chống click đúp
                nextLevelButton.onClick.RemoveAllListeners();
                nextLevelButton.onClick.AddListener(HandleNextLevelClicked);
            }
        }

        private void Start()
        {
            RefreshPanelVisibility();

            if (winChecker == null)
            {
                winChecker = FindFirstObjectByType<WinChecker>();
            }

            RefreshPanelVisibility();
        }

        private void OnEnable()
        {
            if (winChecker != null)
            {
                winChecker.Won += Show;
            }
        }

        private void OnDisable()
        {
            if (winChecker != null)
            {
                winChecker.Won -= Show;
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

        public void HandleNextLevelClicked()
        {
            Hide();

            if (levelLoader != null)
            {
                levelLoader.LoadNextLevel();
            }
        }

        private void RefreshPanelVisibility()
        {
            bool shouldShow = winChecker != null && winChecker.IsWin();
            SetPanelVisible(shouldShow);
        }

        private void SetPanelVisible(bool isVisible)
        {
            if (panelRoot == null)
            {
                Debug.LogError("WinPanelController is missing panelRoot reference.", this);
                return;
            }

            panelRoot.SetActive(isVisible);
        }
    }
}
