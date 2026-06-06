using System.Collections;
using UnityEngine;

public class PixelFlowPigAgent : MonoBehaviour
{
    private const float MoveSpeed = 3.2f;
    private const float ReturnSpeed = 5.2f;
    private const float LapCountDelay = 0.25f;
    private const float TrackEntrySnapDistance = 0.02f;
    private const float WaitingSlotSnapDistance = 0.02f;
    private static readonly Quaternion InwardVisualRotationOffset = Quaternion.identity;
    private static readonly Vector3 WaitingSlotVisualDirection = Vector3.forward;

    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Transform noseTransform;
    [SerializeField] private TextMesh ammoLabel;
    [SerializeField][Min(1)] private int maxProjectilesInFlight = 1;
    [SerializeField] [Min(0.05f)] private float jumpToTrackDuration = 0.52f;
    [SerializeField] [Min(0f)] private float jumpToTrackArcHeight = 4.2f;
    [SerializeField] [Range(0f, 1f)] private float landingDirectionBlendStart = 0.6f;
    [SerializeField] [Min(0.05f)] private float returnJumpDuration = 0.48f;
    [SerializeField] [Min(0f)] private float returnJumpArcHeight = 2.8f;

    private PixelFlowConveyorLoop conveyor;
    private PixelFlowGameController controller;
    private PixelFlowPigGenerator generator;
    private int waypointIndex;
    private int traversedSegments;
    private float nextShotTime;
    private int activeProjectilesInFlight;
    private PixelFlowWaitingSlot targetWaitingSlot;
    private int lockedLayerIndex = -1;
    private bool hasLaneShot;
    private int lastShotLaneKey = -1;
    private int startWaypointIndex;
    private int passedWaypointCount;
    private bool completedOneLap;
    private bool canCountLap;
    private bool isOnTrack;
    private bool isReturning;
    private bool isInsideLapMarker;
    private PixelFlowWaitingSlot reservedWaitingSlot;
    private Vector3 returnDockPosition;
    private Vector3 jumpStartPosition;
    private Vector3 jumpTargetPosition;
    private Vector3 jumpExitDirection;
    private float jumpToTrackProgress;
    private Vector3 returnJumpStartPosition;
    private Vector3 returnJumpTargetPosition;
    private float returnJumpProgress;

    public PixelFlowColor PigColor { get; private set; }
    public int CurrentAmmo { get; private set; }
    public PixelFlowPigState State { get; private set; }
    public bool IsWaiting => State == PixelFlowPigState.InWaitingSlot;
    public bool IsInQueue => State == PixelFlowPigState.InQueue;
    public PixelFlowWaitingSlot CurrentSlot { get; private set; }
    public int QueueColumnIndex { get; private set; } = -1;

    public static PixelFlowPigAgent CreateWaiting(
        PixelFlowPigAgent prefab,
        PixelFlowPigSpawn spawn,
        PixelFlowConveyorLoop targetConveyor,
        Vector3 startPosition,
        Transform parent,
        PixelFlowWaitingSlot slot,
        PixelFlowPigGenerator owner)
    {
        PixelFlowPigAgent pig = Instantiate(prefab, startPosition, Quaternion.identity, parent);
        pig.name = $"Pig_{spawn.Color}_{spawn.Ammo}";
        pig.PigColor = spawn.Color;
        pig.CurrentAmmo = spawn.Ammo;
        pig.conveyor = targetConveyor;
        pig.generator = owner;
        pig.CurrentSlot = slot;
        pig.State = PixelFlowPigState.InWaitingSlot;
        pig.waypointIndex = 0;
        pig.traversedSegments = 0;
        pig.nextShotTime = 0f;
        pig.activeProjectilesInFlight = 0;
        pig.targetWaitingSlot = null;
        pig.lockedLayerIndex = -1;
        pig.hasLaneShot = false;
        pig.lastShotLaneKey = -1;
        pig.startWaypointIndex = 0;
        pig.passedWaypointCount = 0;
        pig.completedOneLap = false;
        pig.canCountLap = false;
        pig.isOnTrack = false;
        pig.isReturning = false;
        pig.reservedWaitingSlot = null;
        pig.returnDockPosition = Vector3.zero;

        Rigidbody pigBody = pig.GetComponent<Rigidbody>();
        if (pigBody == null)
        {
            pigBody = pig.gameObject.AddComponent<Rigidbody>();
        }

        pigBody.useGravity = false;
        pigBody.isKinematic = true;
        pigBody.constraints = RigidbodyConstraints.FreezeRotation;

        if (pig.bodyRenderer == null)
        {
            pig.bodyRenderer = pig.GetComponentInChildren<Renderer>();
        }

        if (pig.visualRoot == null)
        {
            Transform visual = pig.transform.Find("VisualRoot");
            if (visual != null)
            {
                pig.visualRoot = visual;
            }
        }

        if (pig.noseTransform == null)
        {
            Transform nose = pig.transform.Find("Nose");
            if (nose == null && pig.visualRoot != null)
            {
                nose = pig.visualRoot.Find("Nose");
            }
            if (nose != null)
            {
                pig.noseTransform = nose;
            }
        }

        if (pig.bodyRenderer != null)
        {
            pig.bodyRenderer.material.color = spawn.Color.ToUnityColor();
        }

        pig.UpdateAmmoLabel();
        pig.UpdateVisualFacing();
        return pig;
    }

    public static PixelFlowPigAgent CreateQueued(
        PixelFlowPigAgent prefab,
        PixelFlowPigSpawn spawn,
        PixelFlowConveyorLoop targetConveyor,
        Vector3 startPosition,
        Transform parent,
        PixelFlowPigGenerator owner,
        int queueColumnIndex)
    {
        PixelFlowPigAgent pig = CreateWaiting(prefab, spawn, targetConveyor, startPosition, parent, null, owner);
        pig.SetQueueState(startPosition, queueColumnIndex);
        return pig;
    }

    public void Dispatch(PixelFlowGameController gameController)
    {
        SetQueuePreviewVisible(true);
        controller = gameController;
        State = PixelFlowPigState.JumpingToTrack;
        CurrentSlot = null;
        targetWaitingSlot = null;
        lockedLayerIndex = -1;
        hasLaneShot = false;
        lastShotLaneKey = -1;
        traversedSegments = 0;
        passedWaypointCount = 0;
        completedOneLap = false;
        canCountLap = false;
        isOnTrack = false;
        isReturning = false;
        reservedWaitingSlot = null;
        returnDockPosition = Vector3.zero;
        QueueColumnIndex = -1;
        if (conveyor != null && conveyor.WaypointCount > 0)
        {
            startWaypointIndex = conveyor.GetEntryWaypointIndex();
            jumpStartPosition = transform.position;
            jumpTargetPosition = conveyor.GetEntryPosition();
            Vector3 nextWaypointPosition = conveyor.GetPosition((startWaypointIndex + 1) % conveyor.WaypointCount);
            Vector3 landingDirection = nextWaypointPosition - jumpTargetPosition;
            jumpExitDirection = landingDirection.sqrMagnitude > 0.0001f
                ? landingDirection.normalized
                : transform.forward;
            jumpToTrackProgress = 0f;
            isOnTrack = false;
            Debug.Log($"{name} jumping to track entry at {jumpTargetPosition}, startWaypointIndex={startWaypointIndex}");
        }
        else
        {
            generator?.NotifyPigDispatchCancelled(this);
            Debug.LogWarning("Pig dispatched but conveyor has no waypoints.");
        }
    }

    private void Update()
    {
        UpdateAmmoFacing();
        UpdateVisualFacing();

        if (controller != null && controller.IsLose)
        {
            return;
        }

        if (State == PixelFlowPigState.InQueue || State == PixelFlowPigState.InWaitingSlot || State == PixelFlowPigState.Despawned)
        {
            return;
        }

    

        if (State == PixelFlowPigState.Returning)
        {
            MoveToWaitingSlot();
            return;
        }

        if (State == PixelFlowPigState.JumpingToTrack)
        {
            MoveToTrackEntry();
            return;
        }

        MoveAlongLoop(Time.deltaTime);

        if (State != PixelFlowPigState.Running)
        {
            return;
        }

        if (completedOneLap && isInsideLapMarker && !isReturning)
        {
            TryReturnToWaitingSlot();
            if (State != PixelFlowPigState.Running)
            {
                return;
            }
        }

        if (CurrentAmmo <= 0)
        {
            State = PixelFlowPigState.Exhausted;
            generator.NotifyPigDepleted(this, CurrentSlot);
            State = PixelFlowPigState.Despawned;
            Destroy(gameObject);
            return;
        }

        if (Time.time >= nextShotTime)
        {
            UpdateLaneShotState();
            TryShoot();
        }
    }

    private void UpdateLaneShotState()
    {
        if (!hasLaneShot || controller == null)
        {
            return;
        }

        if (!controller.TryGetCurrentLaneKeyAt(transform.position, out int currentLaneKey))
        {
            return;
        }

        if (currentLaneKey != lastShotLaneKey)
        {
            hasLaneShot = false;
            nextShotTime = 0f;
        }
    }

    private void MoveAlongLoop(float deltaTime)
    {
        if (State != PixelFlowPigState.Running || conveyor == null || conveyor.WaypointCount == 0)
        {
            return;
        }

        Vector3 target = conveyor.GetPosition((waypointIndex + 1) % conveyor.WaypointCount);
        Vector3 delta = target - transform.position;

        if (delta.sqrMagnitude < 0.01f)
        {
            waypointIndex = (waypointIndex + 1) % conveyor.WaypointCount;
            return;
        }

        Vector3 step = delta.normalized * (MoveSpeed * deltaTime);
        Vector3 nextPosition = step.sqrMagnitude >= delta.sqrMagnitude
            ? target
            : transform.position + step;

        if (controller != null && !controller.IsMovePositionFree(this, nextPosition))
        {
            return;
        }

        transform.position = nextPosition;
        if (step.sqrMagnitude >= delta.sqrMagnitude)
        {
            waypointIndex = (waypointIndex + 1) % conveyor.WaypointCount;
            traversedSegments++;
            passedWaypointCount++;
            OnReachedWaypoint(waypointIndex);
            if (State != PixelFlowPigState.Running)
            {
                return;
            }
        }

        if (step.sqrMagnitude > 0f)
        {
            transform.forward = Vector3.Lerp(transform.forward, step.normalized, 12f * deltaTime);
        }
    }

    private void TryShoot()
    {
        if (State != PixelFlowPigState.Running || activeProjectilesInFlight >= Mathf.Max(1, maxProjectilesInFlight))
        {
            return;
        }

        if (controller == null || !controller.IsReadyToShootFrom(transform.position))
        {
            return;
        }

        PixelFlowBlock targetBlock;
        if (lockedLayerIndex >= 0)
        {
            targetBlock = controller.FindTargetRestrictedLayer(PigColor, transform.position, controller.AutoFireRange, lockedLayerIndex);
            if (targetBlock == null)
            {
                return;
            }
        }
        else
        {
            targetBlock = controller.FindTarget(PigColor, transform.position, controller.AutoFireRange);
        }

        if (targetBlock == null)
        {
            return;
        }

        if (controller != null && controller.TryGetCurrentLaneKeyAt(transform.position, out int currentLaneKey))
        {
            if (hasLaneShot && currentLaneKey == lastShotLaneKey)
            {
                return;
            }

            hasLaneShot = true;
            lastShotLaneKey = currentLaneKey;
        }

        activeProjectilesInFlight++;
        Vector3 shotOrigin = controller.GetShotOrigin(transform.position) + Vector3.up * 0.6f;
        controller.SpawnProjectile(this, shotOrigin, targetBlock, PigColor.ToUnityColor());
        CurrentAmmo--;
        nextShotTime = Time.time + controller.AutoFireInterval;
        controller.NotifyPigShot();
        UpdateAmmoLabel();

        if (lockedLayerIndex < 0)
        {
            lockedLayerIndex = targetBlock.LayerIndex;
        }
    }

    public void NotifyProjectileResolved()
    {
        activeProjectilesInFlight = Mathf.Max(0, activeProjectilesInFlight - 1);
    }

    public void TryReturnToWaitingSlot()
    {
        if (!isOnTrack)
        {
            Debug.Log($"TryReturn blocked for {name}: isOnTrack=false");
            return;
        }

        if (State != PixelFlowPigState.Running)
        {
            Debug.Log($"TryReturn blocked for {name}: state={State}");
            return;
        }

        if (isReturning)
        {
            Debug.Log($"TryReturn blocked for {name}: isReturning=true");
            return;
        }

        if (!completedOneLap)
        {
            Debug.Log($"TryReturn blocked for {name}: completedOneLap=false canCountLap={canCountLap}");
            return;
        }

        if (CurrentAmmo <= 0)
        {
            Debug.Log($"TryReturn blocked for {name}: ammo={CurrentAmmo}");
            return;
        }

        if (!generator.TryReserveWaitingSlot(this, out PixelFlowWaitingSlot slot))
        {
            Debug.Log($"TryReturn blocked for {name}: no empty slot");
            controller?.TriggerLose("return_blocked");
            return;
        }

        Debug.Log($"TryReturn allowed for {name}");
        reservedWaitingSlot = slot;
        targetWaitingSlot = reservedWaitingSlot;
        CurrentSlot = reservedWaitingSlot;
        controller?.UnregisterPig(this);
        isOnTrack = false;
        isReturning = true;
        isInsideLapMarker = false;
        returnJumpStartPosition = transform.position;
        returnJumpTargetPosition = reservedWaitingSlot.GetStandPosition();
        returnJumpProgress = 0f;
        State = PixelFlowPigState.Returning;
    }

    public void MarkLapComplete()
    {
        if (!isOnTrack || isReturning)
        {
            return;
        }

        if (State != PixelFlowPigState.Running)
        {
            return;
        }

        if (!canCountLap)
        {
            return;
        }

        completedOneLap = true;
        Debug.Log($"{name} completed lap");
    }

    public void SetInsideLapMarker(bool isInside)
    {
        isInsideLapMarker = isInside;
    }

    public void BeginReturnToWaitingSlot(PixelFlowWaitingSlot slot)
    {
        targetWaitingSlot = slot;
        CurrentSlot = slot;
        QueueColumnIndex = -1;
        isReturning = true;
        isOnTrack = false;
        isInsideLapMarker = false;
        returnJumpStartPosition = transform.position;
        returnJumpTargetPosition = slot != null ? slot.GetStandPosition() : transform.position;
        returnJumpProgress = 0f;
        State = PixelFlowPigState.Returning;
    }

    public void SetQueueState(Vector3 position, int queueColumnIndex)
    {
        transform.position = position;
        QueueColumnIndex = queueColumnIndex;
        CurrentSlot = null;
        targetWaitingSlot = null;
        reservedWaitingSlot = null;
        isReturning = false;
        isOnTrack = false;
        State = PixelFlowPigState.InQueue;
    }

    public void SetQueuePreviewVisible(bool visible)
    {
        foreach (Renderer targetRenderer in GetComponentsInChildren<Renderer>(true))
        {
            targetRenderer.enabled = visible;
        }

        foreach (Collider targetCollider in GetComponentsInChildren<Collider>(true))
        {
            targetCollider.enabled = visible;
        }
    }

    private void UpdateAmmoLabel()
    {
        if (ammoLabel != null)
        {
            ammoLabel.text = CurrentAmmo.ToString();
        }
    }

    private void UpdateAmmoFacing()
    {
        if (ammoLabel == null || Camera.main == null)
        {
            return;
        }

        ammoLabel.transform.forward = Camera.main.transform.forward;
    }

    private void UpdateVisualFacing()
    {
        if (State == PixelFlowPigState.InWaitingSlot || State == PixelFlowPigState.InQueue)
        {
            SetVisualFacing(WaitingSlotVisualDirection);
            return;
        }

        UpdateVisualFacingInward();
    }

    private void UpdateVisualFacingInward()
    {
        if (conveyor == null)
        {
            return;
        }

        Transform visualTransform = GetVisualTransform();
        if (visualTransform == null)
        {
            return;
        }

        Bounds loopBounds = conveyor.GetLoopBounds();
        float distanceToLeft = Mathf.Abs(transform.position.x - loopBounds.min.x);
        float distanceToRight = Mathf.Abs(transform.position.x - loopBounds.max.x);
        float distanceToBottom = Mathf.Abs(transform.position.z - loopBounds.min.z);
        float distanceToTop = Mathf.Abs(transform.position.z - loopBounds.max.z);

        float nearestEdge = distanceToLeft;
        Vector3 inward = Vector3.right;

        if (distanceToRight < nearestEdge)
        {
            nearestEdge = distanceToRight;
            inward = Vector3.left;
        }

        if (distanceToBottom < nearestEdge)
        {
            nearestEdge = distanceToBottom;
            inward = Vector3.forward;
        }

        if (distanceToTop < nearestEdge)
        {
            inward = Vector3.back;
        }

        if (inward.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        SetVisualFacing(inward.normalized);
    }

    private Transform GetVisualTransform()
    {
        Transform visualTransform = visualRoot;
        if (visualTransform == null && bodyRenderer != null)
        {
            visualTransform = bodyRenderer.transform.parent;
        }

        return visualTransform;
    }

    private void SetVisualFacing(Vector3 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Transform visualTransform = GetVisualTransform();
        if (visualTransform == null)
        {
            return;
        }

        Quaternion visualRotation = Quaternion.LookRotation(direction.normalized, Vector3.up) * InwardVisualRotationOffset;
        visualTransform.rotation = visualRotation;
    }

    private void OnCompleteLap()
    {
        Debug.Log($"OnCompleteLap for {name}: ammo={CurrentAmmo}, targetWaitingSlot={(targetWaitingSlot != null ? targetWaitingSlot.name : "null")}");
        traversedSegments = 0;
        passedWaypointCount = 0;
        lockedLayerIndex = -1;
        hasLaneShot = false;
        lastShotLaneKey = -1;
        completedOneLap = false;
        canCountLap = false;

        if (CurrentAmmo <= 0)
        {
            State = PixelFlowPigState.Exhausted;
            isOnTrack = false;
            isReturning = false;
            generator.NotifyPigDepleted(this, CurrentSlot);
            State = PixelFlowPigState.Despawned;
            Destroy(gameObject);
            return;
        }

        waypointIndex = 0;
    }

    private void OnReachedWaypoint(int reachedWaypointIndex)
    {
        // Lap completion is driven by the LapMarker trigger.
    }

    private void MoveToWaitingSlot()
    {
        if (targetWaitingSlot == null)
        {
            State = PixelFlowPigState.InWaitingSlot;
            return;
        }

        float duration = Mathf.Max(0.05f, returnJumpDuration);
        returnJumpProgress = Mathf.Min(1f, returnJumpProgress + (Time.deltaTime / duration));
        Vector3 flatPosition = Vector3.Lerp(returnJumpStartPosition, returnJumpTargetPosition, returnJumpProgress);
        float arcOffset = 4f * returnJumpArcHeight * returnJumpProgress * (1f - returnJumpProgress);
        Vector3 nextPosition = flatPosition + (Vector3.up * arcOffset);
        Vector3 delta = nextPosition - transform.position;
        transform.position = nextPosition;

        if (delta.sqrMagnitude > 0.001f)
        {
            transform.forward = Vector3.Lerp(transform.forward, delta.normalized, 12f * Time.deltaTime);
        }

        if (returnJumpProgress < 1f && Vector3.SqrMagnitude(transform.position - returnJumpTargetPosition) > (WaitingSlotSnapDistance * WaitingSlotSnapDistance))
        {
            return;
        }

        transform.position = returnJumpTargetPosition;
        CompleteReturnToWaitingSlot();
    }

    private void MoveToTrackEntry()
    {
        if (conveyor == null || conveyor.WaypointCount == 0)
        {
            generator?.NotifyPigDispatchCancelled(this);
            State = PixelFlowPigState.Despawned;
            Destroy(gameObject);
            return;
        }

        float duration = Mathf.Max(0.05f, jumpToTrackDuration);
        float previousProgress = jumpToTrackProgress;
        float progressDelta = Time.deltaTime / duration;
        jumpToTrackProgress = Mathf.Min(1f, jumpToTrackProgress + progressDelta);

        Vector3 flatPosition = Vector3.Lerp(jumpStartPosition, jumpTargetPosition, jumpToTrackProgress);
        float horizontalDistance = Vector3.Distance(
            new Vector3(jumpStartPosition.x, 0f, jumpStartPosition.z),
            new Vector3(jumpTargetPosition.x, 0f, jumpTargetPosition.z));
        float effectiveArcHeight = Mathf.Max(jumpToTrackArcHeight, 3f + (horizontalDistance * 0.35f));
        float arcOffset = 4f * effectiveArcHeight * jumpToTrackProgress * (1f - jumpToTrackProgress);
        Vector3 nextPosition = flatPosition + (Vector3.up * arcOffset);
        Vector3 travel = nextPosition - transform.position;
        transform.position = nextPosition;

        Vector3 desiredForward = travel.sqrMagnitude > 0.0001f ? travel.normalized : jumpExitDirection;
        if (jumpExitDirection.sqrMagnitude > 0.0001f)
        {
            float blendStart = Mathf.Clamp01(landingDirectionBlendStart);
            float landingBlend = blendStart >= 1f
                ? 1f
                : Mathf.Clamp01((jumpToTrackProgress - blendStart) / Mathf.Max(0.0001f, 1f - blendStart));
            desiredForward = Vector3.Slerp(desiredForward, jumpExitDirection, landingBlend);
        }

        if (desiredForward.sqrMagnitude > 0.0001f)
        {
            transform.forward = Vector3.Lerp(transform.forward, desiredForward.normalized, 14f * Time.deltaTime);
        }

        if (jumpToTrackProgress < 1f && Vector3.SqrMagnitude(transform.position - jumpTargetPosition) > (TrackEntrySnapDistance * TrackEntrySnapDistance))
        {
            return;
        }

        transform.position = jumpTargetPosition;

        float remainingDeltaTime = 0f;
        if (progressDelta > 0f && jumpToTrackProgress >= 1f)
        {
            float normalizedTimeUsed = (1f - previousProgress) / progressDelta;
            normalizedTimeUsed = Mathf.Clamp01(normalizedTimeUsed);
            remainingDeltaTime = Time.deltaTime * (1f - normalizedTimeUsed);
        }

        EnterTrack(remainingDeltaTime);
    }

    private void EnterTrack(float remainingDeltaTime)
    {
        if (controller == null)
        {
            generator?.NotifyPigDispatchCancelled(this);
            State = PixelFlowPigState.Despawned;
            Destroy(gameObject);
            return;
        }

        State = PixelFlowPigState.Running;
        isOnTrack = true;
        waypointIndex = startWaypointIndex;
        if (jumpExitDirection.sqrMagnitude > 0.0001f)
        {
            transform.forward = jumpExitDirection;
        }
        generator?.NotifyPigEnteredConveyor(this);
        controller.RegisterActivePig(this);
        StopAllCoroutines();
        StartCoroutine(EnableLapCountAfterDelay());

        if (remainingDeltaTime > 0f)
        {
            MoveAlongLoop(remainingDeltaTime);
        }
    }
    private void MoveToReturnDock()
    {
        transform.position = Vector3.MoveTowards(transform.position, returnDockPosition, ReturnSpeed * Time.deltaTime);

        Vector3 delta = returnDockPosition - transform.position;
        if (delta.sqrMagnitude > 0.001f)
        {
            transform.forward = Vector3.Lerp(transform.forward, delta.normalized, 12f * Time.deltaTime);
        }
    }

    private IEnumerator EnableLapCountAfterDelay()
    {
        yield return new WaitForSeconds(LapCountDelay);
        canCountLap = true;
        Debug.Log($"{name} armed lap counting");
    }


    private void OnTriggerEnter(Collider other)
    {
        //if (State == PixelFlowPigState.LeavingTrack)
        //{
        //    PixelFlowReturnDockTrigger dock = other.GetComponent<PixelFlowReturnDockTrigger>();
        //    if (dock != null)
        //    {
        //        HandleReachedReturnDock(dock);
        //        return;
        //    }
        //}

        if (State == PixelFlowPigState.Returning)
        {
            PixelFlowWaitingSlotTrigger slotTrigger = other.GetComponent<PixelFlowWaitingSlotTrigger>();
            if (slotTrigger != null)
            {
                HandleReachedWaitingSlot(slotTrigger);
                return;
            }
        }
    }

    //private void HandleReachedReturnDock(PixelFlowReturnDockTrigger dock)
    //{
    //    targetWaitingSlot = reservedWaitingSlot;
    //    CurrentSlot = reservedWaitingSlot;

    //    Debug.Log($"{name} reached return dock trigger, next slot={(targetWaitingSlot != null ? targetWaitingSlot.name : "null")}");

    //    OnCompleteLap();
    //    State = PixelFlowPigState.Returning;
    //}

    private void HandleReachedWaitingSlot(PixelFlowWaitingSlotTrigger slotTrigger)
    {
        if (targetWaitingSlot == null)
        {
            return;
        }

        if (slotTrigger.Slot != targetWaitingSlot)
        {
            return;
        }

        CompleteReturnToWaitingSlot();
    }

    private void CompleteReturnToWaitingSlot()
    {
        if (targetWaitingSlot == null || State != PixelFlowPigState.Returning)
        {
            return;
        }

        transform.position = targetWaitingSlot.GetStandPosition();

        Debug.Log($"{name} reached waiting slot {targetWaitingSlot.name}");

        generator.CompleteReservedReturn(this, targetWaitingSlot);
        State = PixelFlowPigState.InWaitingSlot;
        UpdateVisualFacing();
        isReturning = false;
        isOnTrack = false;
        isInsideLapMarker = false;
        completedOneLap = false;
        canCountLap = false;
        lockedLayerIndex = -1;
        hasLaneShot = false;
        lastShotLaneKey = -1;
        reservedWaitingSlot = null;
        returnDockPosition = Vector3.zero;
    }
}
