using UnityEngine;

public class PixelFlowInputManager : MonoBehaviour
{
    [SerializeField] private Camera inputCamera;
    [SerializeField] private PixelFlowPigGenerator pigGenerator;
    [SerializeField] private PixelFlowQueuePreviewManager queuePreviewManager;

    private void Reset()
    {
        CacheSceneReferences();
    }

    private void Awake()
    {
        CacheSceneReferences();
    }

    private void OnValidate()
    {
        CacheSceneReferences();
    }

    public void Configure(PixelFlowPigGenerator generator, PixelFlowQueuePreviewManager previewManager = null)
    {
        pigGenerator = generator;
        queuePreviewManager = previewManager;

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
        }
    }

    private void Update()
    {
        if (pigGenerator == null)
        {
            return;
        }

        pigGenerator.TryAutoDispatch();

        if (!Input.GetMouseButtonDown(0))
        {
            return;
        }

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
            if (inputCamera == null)
            {
                return;
            }
        }

        Ray ray = inputCamera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit))
        {
            return;
        }

        PixelFlowPigAgent pig = hit.collider.GetComponentInParent<PixelFlowPigAgent>();
        if (pig != null)
        {
            pigGenerator.TryDispatchPig(pig);
            return;
        }

        PixelFlowPigPreviewItem previewItem = hit.collider.GetComponentInParent<PixelFlowPigPreviewItem>();
        if (previewItem != null && previewItem.IsFrontRow && queuePreviewManager != null)
        {
            queuePreviewManager.TryDispatchFront(previewItem.LaneSide);
        }
    }

    private void CacheSceneReferences()
    {
        if (pigGenerator == null)
        {
            pigGenerator = GetComponentInParent<PixelFlowPigGenerator>();
            if (pigGenerator == null)
            {
                pigGenerator = FindFirstObjectByType<PixelFlowPigGenerator>();
            }
        }

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
            if (inputCamera == null)
            {
                inputCamera = FindFirstObjectByType<Camera>();
            }
        }

        if (queuePreviewManager == null)
        {
            queuePreviewManager = GetComponentInParent<PixelFlowQueuePreviewManager>();
            if (queuePreviewManager == null)
            {
                queuePreviewManager = FindFirstObjectByType<PixelFlowQueuePreviewManager>();
            }
        }
    }
}
