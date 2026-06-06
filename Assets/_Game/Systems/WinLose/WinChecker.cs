using System;
using UnityEngine;

namespace PixelFlow.Architecture.Systems.WinLose
{
    public class WinChecker : MonoBehaviour
    {
        [SerializeField] private PixelFlowGameController gameController;

        public event Action Won;

        private bool hasReportedWin;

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
            bool isWinning = IsWin();
            if (!isWinning)
            {
                hasReportedWin = false;
                return;
            }

            if (hasReportedWin)
            {
                return;
            }

            //if (isWinning)
            //{
            //    Debug.Log("Winner");
            //}
            hasReportedWin = true;
            Won?.Invoke();
        }

        public bool IsWin()
        {
            return gameController != null && gameController.IsWin;
        }
    }
}
