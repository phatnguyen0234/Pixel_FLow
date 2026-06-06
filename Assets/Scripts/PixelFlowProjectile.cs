using UnityEngine;

public class PixelFlowProjectile : MonoBehaviour
{
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private float speed = 18f;

    private PixelFlowBlock target;
    private PixelFlowPigAgent ownerPig;
    private PixelFlowGameController gameController;
    private bool isResolved;

    public static PixelFlowProjectile Create(
        PixelFlowProjectile prefab,
        PixelFlowPigAgent shooter,
        PixelFlowGameController ownerController,
        Vector3 startPosition,
        PixelFlowBlock targetBlock,
        Color tint,
        Transform parent)
    {
        PixelFlowProjectile projectile = Instantiate(prefab, startPosition, Quaternion.identity, parent);
        projectile.name = "Projectile";
        projectile.Initialize(shooter, ownerController, targetBlock, tint);
        return projectile;
    }

    public void Initialize(PixelFlowPigAgent shooter, PixelFlowGameController ownerController, PixelFlowBlock targetBlock, Color tint)
    {
        ownerPig = shooter;
        gameController = ownerController;
        target = targetBlock;
        isResolved = false;

        if (targetRenderer == null)
        {
            targetRenderer = GetComponentInChildren<Renderer>();
        }

        if (targetRenderer != null)
        {
            targetRenderer.material.color = tint;
        }
    }

    private void Update()
    {
        if (gameController != null && gameController.IsLose)
        {
            return;
        }

        if (target == null)
        {
            ReleaseTargetReservation();
            ResolveOwner();
            Destroy(gameObject);
            return;
        }

        Vector3 destination = target.transform.position;
        transform.position = Vector3.MoveTowards(transform.position, destination, speed * Time.deltaTime);

        if (Vector3.Distance(transform.position, destination) < 0.05f)
        {
            target.ApplyHit();
            ResolveOwner();
            Destroy(gameObject);
        }
    }

    private void ReleaseTargetReservation()
    {
        if (target != null)
        {
            target.ClearReservation();
        }
    }

    private void ResolveOwner()
    {
        if (isResolved)
        {
            return;
        }

        isResolved = true;
        if (ownerPig != null)
        {
            ownerPig.NotifyProjectileResolved();
        }
    }
}
