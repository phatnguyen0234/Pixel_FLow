using System;
using UnityEngine;

namespace PixelFlow.Architecture.Systems.WinLose
{
    public class LoseChecker : MonoBehaviour
    {
        [SerializeField] private PixelFlowGameController gameController;

        public event Action Lost;

        private bool hasReportedLose;

        private void Reset()
        {
            gameController ??= GetComponentInChildren<PixelFlowGameController>(true);
        }

        private void Awake()
        {
            if (gameController == null)
            {
                gameController = GetComponentInChildren<PixelFlowGameController>(true);
            }
        }

        private void Update()
        {
            bool isLosing = IsLose();
            if (!isLosing)
            {
                hasReportedLose = false;
                return;
            }

            if (hasReportedLose)
            {
                return;
            }

            hasReportedLose = true;
            Lost?.Invoke();
        }

        public bool IsLose()
        {
            return gameController != null && gameController.IsLose;
        }
    }
}
