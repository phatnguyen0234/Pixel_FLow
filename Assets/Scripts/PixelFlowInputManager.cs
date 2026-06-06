using UnityEngine;

public class PixelFlowInputManager : MonoBehaviour
{
    [SerializeField] private Camera inputCamera;
    [SerializeField] private PixelFlowPigGenerator pigGenerator;
    [SerializeField] private PixelFlowQueuePreviewManager queuePreviewManager;
    [SerializeField] private PixelFlowGameController gameController;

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
        gameController ??= FindFirstObjectByType<PixelFlowGameController>();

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

        if (gameController != null && (gameController.IsLose || gameController.IsWin))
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

        if (gameController == null)
        {
            gameController = GetComponentInParent<PixelFlowGameController>();
            if (gameController == null)
            {
                gameController = FindFirstObjectByType<PixelFlowGameController>();
            }
        }
    }
}
