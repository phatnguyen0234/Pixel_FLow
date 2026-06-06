using UnityEngine;

public class PixelFlowBlock : MonoBehaviour
{
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] [Range(0.2f, 1f)] private float spawnScaleMultiplier = 0.92f;
    [SerializeField] private bool clearOnFirstHit = true;

    private PixelFlowGameController controller;
    private int currentHealth;
    private int reservationCount;

    public PixelFlowColor BlockColor { get; private set; }
    public int LayerIndex { get; private set; }
    public bool IsReserved => reservationCount > 0;

    public static PixelFlowBlock Create(PixelFlowBlock prefab, PixelFlowBlockSpawn spawn, Transform parent, PixelFlowGameController owner)
    {
        // ÉP BUỘC lấy đúng vị trí từ Loader, không cộng thêm bất cứ thứ gì vào trục Y
        Vector3 layeredPosition = spawn.Position;
        PixelFlowBlock block = Instantiate(prefab, layeredPosition, Quaternion.identity, parent);
        // Áp dụng scale mới (khít hơn)
        float worldScale = Mathf.Max(0.05f, spawn.Scale * block.spawnScaleMultiplier);
        block.transform.localScale = Vector3.one * worldScale;
        block.name = $"Block_{spawn.Color}_{spawn.Position.x}_{spawn.Position.y}";
        block.Initialize(spawn, owner);
        return block;
    }

    public void Initialize(PixelFlowBlockSpawn spawn, PixelFlowGameController owner)
    {
        BlockColor = spawn.Color;
        LayerIndex = spawn.Layer;
        currentHealth = Mathf.Max(1, spawn.Health);
        controller = owner;

        if (targetRenderer == null)
        {
            targetRenderer = GetComponentInChildren<Renderer>();
        }

        if (targetRenderer != null)
        {
            targetRenderer.material.color = BlockColor.ToUnityColor();
        }
    }

    public void ApplyHit()
    {
        ClearReservation();
        currentHealth = clearOnFirstHit ? 0 : currentHealth - 1;

        if (currentHealth <= 0)
        {
            controller.NotifyBlockCleared(this);
            Destroy(gameObject);
            return;
        }

        if (targetRenderer != null)
        {
            float pulse = Mathf.Lerp(0.45f, 1f, currentHealth / 3f);
            targetRenderer.material.color = Color.Lerp(Color.black, BlockColor.ToUnityColor(), pulse);
        }
    }

    public void Reserve()
    {
        reservationCount++;
    }

    public void ClearReservation()
    {
        reservationCount = Mathf.Max(0, reservationCount - 1);
    }
}
