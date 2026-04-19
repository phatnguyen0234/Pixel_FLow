using System.Collections;
using UnityEngine;

public class PixelFlowPigAgent : MonoBehaviour
{
    private const float MoveSpeed = 3.2f;
    private const float ReturnSpeed = 5.2f;
    private const float LapCountDelay = 0.25f;

    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private TextMesh ammoLabel;
    [SerializeField][Min(1)] private int maxProjectilesInFlight = 1;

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
    private int lastShotLaneIndex = -1;
    private int startWaypointIndex;
    private int passedWaypointCount;
    private bool completedOneLap;
    private bool canCountLap;
    private bool isOnTrack;
    private bool isReturning;
    private PixelFlowWaitingSlot reservedWaitingSlot;
    private Vector3 returnDockPosition;

    public PixelFlowColor PigColor { get; private set; }
    public int CurrentAmmo { get; private set; }
    public PixelFlowPigState State { get; private set; }
    public bool IsWaiting => State == PixelFlowPigState.InWaitingSlot;
    public PixelFlowWaitingSlot CurrentSlot { get; private set; }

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
        pig.lastShotLaneIndex = -1;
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

        if (pig.bodyRenderer != null)
        {
            pig.bodyRenderer.material.color = spawn.Color.ToUnityColor();
        }

        pig.UpdateAmmoLabel();
        return pig;
    }

    public void Dispatch(PixelFlowGameController gameController)
    {
        controller = gameController;
        State = PixelFlowPigState.JumpingToTrack;
        targetWaitingSlot = null;
        lockedLayerIndex = -1;
        hasLaneShot = false;
        lastShotLaneIndex = -1;
        traversedSegments = 0;
        passedWaypointCount = 0;
        completedOneLap = false;
        canCountLap = false;
        isOnTrack = true;
        isReturning = false;
        reservedWaitingSlot = null;
        returnDockPosition = Vector3.zero;
        if (conveyor != null && conveyor.WaypointCount > 0)
        {
            startWaypointIndex = conveyor.GetEntryWaypointIndex();
            waypointIndex = (startWaypointIndex - 1 + conveyor.WaypointCount) % conveyor.WaypointCount;
            transform.position = conveyor.GetEntryPosition();
            State = PixelFlowPigState.Running;
            Debug.Log($"{name} dispatched to track at {transform.position}, startWaypointIndex={startWaypointIndex}");
            StopAllCoroutines();
            StartCoroutine(EnableLapCountAfterDelay());
        }
        else
        {
            Debug.LogWarning("Pig dispatched but conveyor has no waypoints.");
        }
    }

    private void Update()
    {
        UpdateAmmoFacing();

        if (State == PixelFlowPigState.InWaitingSlot || State == PixelFlowPigState.Despawned)
        {
            return;
        }

    

        if (State == PixelFlowPigState.Returning)
        {
            MoveToWaitingSlot();
            return;
        }

        MoveAlongLoop();

        if (State != PixelFlowPigState.Running)
        {
            return;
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

        if (!controller.TryGetCurrentLaneIndexAt(transform.position, out int currentLaneIndex))
        {
            return;
        }

        if (currentLaneIndex != lastShotLaneIndex)
        {
            hasLaneShot = false;
            nextShotTime = 0f;
        }
    }

    private void MoveAlongLoop()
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

        Vector3 step = delta.normalized * (MoveSpeed * Time.deltaTime);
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
            transform.forward = Vector3.Lerp(transform.forward, step.normalized, 12f * Time.deltaTime);
        }
    }

    private void TryShoot()
    {
        if (State != PixelFlowPigState.Running || activeProjectilesInFlight >= Mathf.Max(1, maxProjectilesInFlight))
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

        if (controller != null && controller.TryGetCurrentLaneIndexAt(transform.position, out int currentLaneIndex))
        {
            if (hasLaneShot && currentLaneIndex == lastShotLaneIndex)
            {
                return;
            }

            hasLaneShot = true;
            lastShotLaneIndex = currentLaneIndex;
        }

        activeProjectilesInFlight++;
        controller.SpawnProjectile(this, transform.position + Vector3.up * 0.6f, targetBlock, PigColor.ToUnityColor());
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
            return;
        }

        Debug.Log($"TryReturn allowed for {name}");
        reservedWaitingSlot = slot;
        targetWaitingSlot = reservedWaitingSlot;
        CurrentSlot = reservedWaitingSlot;
        controller?.UnregisterPig(this);
        isOnTrack = false;
        isReturning = true;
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
        TryReturnToWaitingSlot();
    }

    public void BeginReturnToWaitingSlot(PixelFlowWaitingSlot slot)
    {
        targetWaitingSlot = slot;
        CurrentSlot = slot;
        isReturning = true;
        isOnTrack = false;
        State = PixelFlowPigState.Returning;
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

    private void OnCompleteLap()
    {
        Debug.Log($"OnCompleteLap for {name}: ammo={CurrentAmmo}, targetWaitingSlot={(targetWaitingSlot != null ? targetWaitingSlot.name : "null")}");
        traversedSegments = 0;
        passedWaypointCount = 0;
        lockedLayerIndex = -1;
        hasLaneShot = false;
        lastShotLaneIndex = -1;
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

        Vector3 targetPosition = targetWaitingSlot.GetStandPosition();
        transform.position = Vector3.MoveTowards(transform.position, targetPosition, ReturnSpeed * Time.deltaTime);

        Vector3 delta = targetPosition - transform.position;
        if (delta.sqrMagnitude > 0.001f)
        {
            transform.forward = Vector3.Lerp(transform.forward, delta.normalized, 12f * Time.deltaTime);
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

        transform.position = targetWaitingSlot.GetStandPosition();

        Debug.Log($"{name} reached waiting slot {targetWaitingSlot.name}");

        generator.CompleteReservedReturn(this, targetWaitingSlot);
        State = PixelFlowPigState.InWaitingSlot;
        isReturning = false;
        isOnTrack = false;
        completedOneLap = false;
        canCountLap = false;
        lockedLayerIndex = -1;
        hasLaneShot = false;
        lastShotLaneIndex = -1;
        reservedWaitingSlot = null;
        returnDockPosition = Vector3.zero;
    }
}