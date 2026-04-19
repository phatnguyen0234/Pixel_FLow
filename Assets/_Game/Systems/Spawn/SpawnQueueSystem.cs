using System.Collections.Generic;
using UnityEngine;

namespace PixelFlow.Architecture.Systems.Spawn
{
    public class SpawnQueueSystem : MonoBehaviour
    {
        [SerializeField] private PixelFlowLevelConfig levelConfig;

        public List<PigSpawnData> GetInitialQueue()
        {
            if (levelConfig == null)
            {
                return new List<PigSpawnData>();
            }

            return levelConfig.initialQueue != null && levelConfig.initialQueue.Count > 0
                ? new List<PigSpawnData>(levelConfig.initialQueue)
                : new List<PigSpawnData>(levelConfig.pigQueue);
        }

        public List<PigSpawnData> GetFutureQueue()
        {
            if (levelConfig == null || levelConfig.futureQueue == null)
            {
                return new List<PigSpawnData>();
            }

            return new List<PigSpawnData>(levelConfig.futureQueue);
        }
    }
}
