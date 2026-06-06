using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LevelDatabase", menuName = "PixelFlow/Level Database")]
public class PixelFlowLevelDatabase : ScriptableObject
{
    [SerializeField] private List<PixelFlowLevelConfig> levels = new();

    public int Count => levels?.Count ?? 0;

    public PixelFlowLevelConfig GetLevel(int index)
    {
        if (levels == null || index < 0 || index >= levels.Count)
        {
            return null;
        }

        return levels[index];
    }
}
