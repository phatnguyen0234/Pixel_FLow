using System.Collections.Generic;
using UnityEngine;

public class PixelFlowConveyorLoop : MonoBehaviour
{
    [SerializeField] private Transform pathNodesRoot;
    [SerializeField] private Transform visualsRoot;
    [SerializeField] private PixelFlowPathMarker entryPoint;
    [SerializeField] private PixelFlowPathMarker lapMarker;
    [SerializeField] private PixelFlowPathMarker returnGate;
    [SerializeField] private Transform returnDockPoint;
    [SerializeField] private Color entryPointColor = new Color(0.45f, 0.85f, 0.60f, 1f);
    [SerializeField] private Color lapMarkerColor = new Color(0.95f, 0.85f, 0.30f, 0f);
    [SerializeField] private Color returnGateColor = Color.white;
    [Header("Rounded Track Visual")]
    [SerializeField] private bool useRoundedTrackVisual = true;
    [SerializeField] [Min(0.1f)] private float trackWidth = 0.92f;
    [SerializeField] [Min(0.1f)] private float cornerRadius = 1.15f;
    [SerializeField] [Range(2, 12)] private int cornerSegments = 7;
    [SerializeField] private Color trackColor = new Color(0.20f, 0.22f, 0.30f);

    private readonly List<Vector3> waypoints = new();
    private int entryWaypointIndex;
    //private int lapMarkerWaypointIndex = -1;
    private int returnGateWaypointIndex = -1;

    public void BuildLoop()
    {
        CacheSceneReferences();

        for (int index = visualsRoot.childCount - 1; index >= 0; index--)
        {
            GameObject child = visualsRoot.GetChild(index).gameObject;
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }

        waypoints.Clear();

        for (int index = 0; index < pathNodesRoot.childCount; index++)
        {
            waypoints.Add(pathNodesRoot.GetChild(index).position);
        }

        ReorderWaypointsCounterClockwiseFromBottomLeft();
        RebuildMarkerIndices();

        if (waypoints.Count < 2)
        {
            Debug.LogWarning("PixelFlowConveyorLoop requires at least 2 path nodes.");
            return;
        }

        if (useRoundedTrackVisual && waypoints.Count == 4)
        {
            BuildRoundedTrackVisual();
        }
        else
        {
            for (int index = 0; index < waypoints.Count; index++)
            {
                Vector3 start = waypoints[index];
                Vector3 end = waypoints[(index + 1) % waypoints.Count];
                Vector3 center = (start + end) * 0.5f;
                Vector3 delta = end - start;

                GameObject belt = GameObject.CreatePrimitive(PrimitiveType.Cube);
                belt.name = $"Belt_{index}";
                belt.transform.SetParent(visualsRoot);
                belt.transform.position = center;
                belt.transform.localScale = new Vector3(Mathf.Abs(delta.x) + 1f, 0.35f, Mathf.Abs(delta.z) + 1f);
                belt.GetComponent<Renderer>().material.color = trackColor;
                Collider beltCollider = belt.GetComponent<Collider>();
                if (beltCollider != null)
                {
                    DestroyImmediate(beltCollider);
                }
            }
        }

        for (int index = 0; index < waypoints.Count; index++)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = $"Waypoint_{index}";
            marker.transform.SetParent(visualsRoot);
            marker.transform.position = waypoints[index] + Vector3.down * 0.2f;
            marker.transform.localScale = new Vector3(0.12f, 0.05f, 0.12f);
            marker.GetComponent<Renderer>().material.color = new Color(0.35f, 0.38f, 0.45f);
            Collider markerCollider = marker.GetComponent<Collider>();
            if (markerCollider != null)
            {
                DestroyImmediate(markerCollider);
            }
        }

        BuildMarkerVisual(entryPoint, "EntryPoint", entryPointColor, new Vector3(0f, 0.18f, 0f), false);
        BuildMarkerVisual(returnGate, "ReturnGate", returnGateColor, new Vector3(0f, 0.18f, 0f), false);
    }

    private void Reset()
    {
        CacheSceneReferences();
    }

    private void OnValidate()
    {
        CacheSceneReferences();
    }

    private void CacheSceneReferences()
    {
        if (pathNodesRoot == null)
        {
            Transform foundPathNodes = transform.Find("PathNodes");
            if (foundPathNodes != null)
            {
                pathNodesRoot = foundPathNodes;
            }
        }

        if (visualsRoot == null)
        {
            Transform foundVisuals = transform.Find("Visuals");
            if (foundVisuals == null)
            {
                GameObject visualsObject = new GameObject("Visuals");
                visualsObject.transform.SetParent(transform);
                visualsRoot = visualsObject.transform;
            }
            else
            {
                visualsRoot = foundVisuals;
            }
        }

        if (entryPoint == null)
        {
            entryPoint = FindMarkerInHierarchy("PigSpawnPoint");
        }

        if (returnGate == null)
        {
            returnGate = FindMarkerInHierarchy("ReturnGate");
        }

        if (lapMarker == null)
        {
            lapMarker = FindMarkerInHierarchy("LapMarker");
        }

        if (returnDockPoint == null)
        {
            Transform root = transform.parent;
            if (root != null)
            {
                returnDockPoint = FindChildRecursive(root, "ReturnDockPoint");
            }

            if (returnDockPoint == null && returnGate != null && transform.parent != null)
            {
                GameObject dockObject = new("ReturnDockPoint");
                dockObject.transform.SetParent(transform.parent, false);
                dockObject.transform.position = returnGate.transform.position + new Vector3(1.2f, 0f, -1.15f);
                returnDockPoint = dockObject.transform;
            }
        }

        if (returnGate != null && returnGate.GetComponent<PixelFlowReturnGate>() == null)
        {
            returnGate.gameObject.AddComponent<PixelFlowReturnGate>();
        }

        if (lapMarker != null && lapMarker.GetComponent<PixelFlowLapMarker>() == null)
        {
            lapMarker.gameObject.AddComponent<PixelFlowLapMarker>();
        }
    }

    public void ConfigurePortraitPath(float halfWidth, float halfDepth, float centerZ)
    {
        CacheSceneReferences();
        if (pathNodesRoot == null || pathNodesRoot.childCount < 4)
        {
            return;
        }

        Bounds localBounds = new(pathNodesRoot.GetChild(0).localPosition, Vector3.zero);
        for (int index = 1; index < pathNodesRoot.childCount; index++)
        {
            localBounds.Encapsulate(pathNodesRoot.GetChild(index).localPosition);
        }

        for (int index = 0; index < pathNodesRoot.childCount; index++)
        {
            Transform node = pathNodesRoot.GetChild(index);
            Vector3 current = node.localPosition;
            current.x = current.x < localBounds.center.x ? -halfWidth : halfWidth;
            current.z = current.z < localBounds.center.z ? centerZ - halfDepth : centerZ + halfDepth;
            node.localPosition = current;
        }
    }

    public void ConfigureRoundedTrackVisual(float width, float radius)
    {
        trackWidth = Mathf.Max(0.1f, width);
        cornerRadius = Mathf.Max(0.1f, radius);
    }

    public void ConfigureFlowMarkers(
        Vector2 startInset,
        Vector2 gateInset,
        Vector2 dockInset,
        float halfWidth,
        float halfDepth,
        float centerZ)
    {
        CacheSceneReferences();

        Vector3 entryPosition = transform.TransformPoint(new Vector3(
            -halfWidth + Mathf.Max(0f, startInset.x),
            0.5f,
            centerZ - halfDepth + startInset.y));

        Vector3 gatePosition = transform.TransformPoint(new Vector3(
            -halfWidth + Mathf.Max(0f, gateInset.x),
            0.5f,
            centerZ - halfDepth + Mathf.Max(0f, gateInset.y)));

        Vector3 dockPosition = transform.TransformPoint(new Vector3(
            -halfWidth + Mathf.Max(0f, dockInset.x),
            0.5f,
            centerZ - halfDepth + Mathf.Max(0f, dockInset.y)));

        if (entryPoint != null)
        {
            entryPoint.transform.position = entryPosition;
        }

        if (returnGate != null)
        {
            returnGate.transform.position = gatePosition;
        }

        if (returnDockPoint != null)
        {
            returnDockPoint.position = dockPosition;
        }
    }

    public void ConfigureReturnPoints(
        Vector2 gateInset,
        Vector2 dockInset,
        float halfWidth,
        float halfDepth,
        float centerZ)
    {
        ConfigureFlowMarkers(new Vector2(1.25f, 0.35f), gateInset, dockInset, halfWidth, halfDepth, centerZ);
    }

    private PixelFlowPathMarker FindMarkerInHierarchy(string objectName)
    {
        Transform root = transform.parent;
        if (root == null)
        {
            return null;
        }

        Transform found = FindChildRecursive(root, objectName);
        return found != null ? found.GetComponent<PixelFlowPathMarker>() : null;
    }

    private Transform FindChildRecursive(Transform parent, string objectName)
    {
        if (parent.name == objectName)
        {
            return parent;
        }

        for (int index = 0; index < parent.childCount; index++)
        {
            Transform child = parent.GetChild(index);
            Transform found = FindChildRecursive(child, objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    public Vector3 GetPosition(int waypointIndex)
    {
        return waypoints[waypointIndex];
    }

    public int WaypointCount => waypoints.Count;

    public Bounds GetLoopBounds()
    {
        if (waypoints.Count == 0)
        {
            return new Bounds(transform.position, Vector3.zero);
        }

        Bounds bounds = new Bounds(waypoints[0], Vector3.zero);
        for (int index = 1; index < waypoints.Count; index++)
        {
            bounds.Encapsulate(waypoints[index]);
        }

        return bounds;
    }

    public Vector3 GetEntryPosition()
    {
        return waypoints.Count > 0 ? waypoints[0] : transform.position;
    }

    public int GetEntryWaypointIndex()
    {
        return Mathf.Clamp(entryWaypointIndex, 0, Mathf.Max(0, waypoints.Count - 1));
    }

    public Vector3 GetReturnDockPosition()
    {
        if (returnDockPoint != null)
        {
            return returnDockPoint.position;
        }

        if (returnGate != null)
        {
            return returnGate.transform.position + new Vector3(1.2f, 0f, -1.15f);
        }

        return GetEntryPosition();
    }

    public bool IsReturnGateWaypoint(int waypointIndex)
    {
        return returnGateWaypointIndex >= 0 && waypointIndex == returnGateWaypointIndex;
    }

    public bool IsInsideReturnGate(Vector3 position)
    {
        if (returnGate == null)
        {
            return false;
        }

        Vector2 current = new Vector2(position.x, position.z);
        Vector2 gate = new Vector2(returnGate.transform.position.x, returnGate.transform.position.z);
        return Vector2.Distance(current, gate) <= returnGate.TriggerRadius;
    }

    private void RebuildMarkerIndices()
    {
        entryWaypointIndex = waypoints.Count > 0 ? 0 : -1;
        //lapMarkerWaypointIndex = -1;
        returnGateWaypointIndex = GetNearestWaypointIndex(returnGate);
    }

    private int GetNearestWaypointIndex(PixelFlowPathMarker marker)
    {
        if (marker == null || waypoints.Count == 0)
        {
            return -1;
        }

        int nearestIndex = 0;
        float bestDistance = Vector3.SqrMagnitude(waypoints[0] - marker.transform.position);
        for (int index = 1; index < waypoints.Count; index++)
        {
            float distance = Vector3.SqrMagnitude(waypoints[index] - marker.transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearestIndex = index;
            }
        }

        return nearestIndex;
    }

    private void BuildMarkerVisual(PixelFlowPathMarker marker, string visualName, Color tint, Vector3 offset, bool cylinder)
    {
        if (marker == null || tint.a <= 0f)
        {
            return;
        }

        float markerRadius = Mathf.Max(0.18f, marker.TriggerRadius * 0.45f);
        GameObject markerVisual = GameObject.CreatePrimitive(cylinder ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        markerVisual.name = visualName;
        markerVisual.transform.SetParent(visualsRoot);
        markerVisual.transform.position = marker.transform.position + offset;
        markerVisual.transform.localScale = cylinder
            ? new Vector3(markerRadius * 0.85f, 0.05f, markerRadius * 0.85f)
            : new Vector3(markerRadius * 1.1f, 0.07f, markerRadius * 0.92f);
        markerVisual.GetComponent<Renderer>().material.color = tint;
        Collider markerCollider = markerVisual.GetComponent<Collider>();
        if (markerCollider != null)
        {
            DestroyImmediate(markerCollider);
        }

        if (marker.MarkerType == PixelFlowPathMarkerType.EntryPoint)
        {
            GameObject rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rib.name = $"{visualName}Rib";
            rib.transform.SetParent(visualsRoot);
            rib.transform.position = marker.transform.position + new Vector3(0f, 0.205f, 0f);
            rib.transform.localScale = new Vector3(0.035f, 0.14f, markerRadius * 0.65f);
            rib.GetComponent<Renderer>().material.color = new Color(0.58f, 0.64f, 0.78f);
            Collider ribCollider = rib.GetComponent<Collider>();
            if (ribCollider != null)
            {
                DestroyImmediate(ribCollider);
            }
        }

        if (marker.MarkerType == PixelFlowPathMarkerType.ReturnGate)
        {
            GameObject rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rib.name = $"{visualName}Rib";
            rib.transform.SetParent(visualsRoot);
            rib.transform.position = marker.transform.position + new Vector3(-0.045f, 0.205f, 0f);
            rib.transform.localScale = new Vector3(0.03f, 0.14f, markerRadius * 0.58f);
            rib.GetComponent<Renderer>().material.color = new Color(0.40f, 0.86f, 0.70f);
            Collider ribCollider = rib.GetComponent<Collider>();
            if (ribCollider != null)
            {
                DestroyImmediate(ribCollider);
            }

            GameObject ribSecondary = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ribSecondary.name = $"{visualName}RibSecondary";
            ribSecondary.transform.SetParent(visualsRoot);
            ribSecondary.transform.position = marker.transform.position + new Vector3(0.045f, 0.205f, 0f);
            ribSecondary.transform.localScale = new Vector3(0.03f, 0.14f, markerRadius * 0.58f);
            ribSecondary.GetComponent<Renderer>().material.color = new Color(0.40f, 0.86f, 0.70f);
            Collider ribSecondaryCollider = ribSecondary.GetComponent<Collider>();
            if (ribSecondaryCollider != null)
            {
                DestroyImmediate(ribSecondaryCollider);
            }
        }
    }

    private void BuildRoundedTrackVisual()
    {
        Bounds bounds = GetLoopBounds();
        float y = bounds.center.y;
        float radius = Mathf.Min(
            cornerRadius,
            Mathf.Max(0.1f, bounds.extents.x - trackWidth * 0.5f),
            Mathf.Max(0.1f, bounds.extents.z - trackWidth * 0.5f));

        List<Vector3> samples = BuildRoundedRectSamples(bounds, y, radius);
        for (int index = 0; index < samples.Count; index++)
        {
            Vector3 start = samples[index];
            Vector3 end = samples[(index + 1) % samples.Count];
            BuildTrackSegment(index, start, end);
        }
    }

    private List<Vector3> BuildRoundedRectSamples(Bounds bounds, float y, float radius)
    {
        List<Vector3> samples = new();
        float minX = bounds.min.x;
        float maxX = bounds.max.x;
        float minZ = bounds.min.z;
        float maxZ = bounds.max.z;

        samples.Add(new Vector3(minX + radius, y, minZ));
        samples.Add(new Vector3(maxX - radius, y, minZ));
        AddArcSamples(samples, new Vector3(maxX - radius, y, minZ + radius), -90f, 0f, radius);
        samples.Add(new Vector3(maxX, y, maxZ - radius));
        AddArcSamples(samples, new Vector3(maxX - radius, y, maxZ - radius), 0f, 90f, radius);
        samples.Add(new Vector3(minX + radius, y, maxZ));
        AddArcSamples(samples, new Vector3(minX + radius, y, maxZ - radius), 90f, 180f, radius);
        samples.Add(new Vector3(minX, y, minZ + radius));
        AddArcSamples(samples, new Vector3(minX + radius, y, minZ + radius), 180f, 270f, radius);

        return samples;
    }

    private void AddArcSamples(List<Vector3> samples, Vector3 center, float startDegrees, float endDegrees, float radius)
    {
        int steps = Mathf.Max(2, cornerSegments);
        for (int step = 1; step <= steps; step++)
        {
            float t = step / (float)steps;
            float radians = Mathf.Lerp(startDegrees, endDegrees, t) * Mathf.Deg2Rad;
            samples.Add(center + new Vector3(Mathf.Cos(radians) * radius, 0f, Mathf.Sin(radians) * radius));
        }
    }

    private void BuildTrackSegment(int index, Vector3 start, Vector3 end)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length <= 0.001f)
        {
            return;
        }

        GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
        segment.name = $"RoundedBelt_{index}";
        segment.transform.SetParent(visualsRoot);
        segment.transform.position = (start + end) * 0.5f;
        segment.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg - 90f, 0f);
        segment.transform.localScale = new Vector3(length + trackWidth * 0.35f, 0.35f, trackWidth);
        segment.GetComponent<Renderer>().material.color = trackColor;

        Collider segmentCollider = segment.GetComponent<Collider>();
        if (segmentCollider != null)
        {
            DestroyImmediate(segmentCollider);
        }
    }

    private void ReorderWaypointsCounterClockwiseFromBottomLeft()
    {
        if (waypoints.Count != 4)
        {
            return;
        }

        Bounds bounds = new Bounds(waypoints[0], Vector3.zero);
        for (int index = 1; index < waypoints.Count; index++)
        {
            bounds.Encapsulate(waypoints[index]);
        }

        List<Vector3> reordered = new()
        {
            FindNearestWaypoint(new Vector3(bounds.min.x, waypoints[0].y, bounds.min.z)),
            FindNearestWaypoint(new Vector3(bounds.max.x, waypoints[0].y, bounds.min.z)),
            FindNearestWaypoint(new Vector3(bounds.max.x, waypoints[0].y, bounds.max.z)),
            FindNearestWaypoint(new Vector3(bounds.min.x, waypoints[0].y, bounds.max.z))
        };

        waypoints.Clear();
        waypoints.AddRange(reordered);
    }

    private Vector3 FindNearestWaypoint(Vector3 target)
    {
        Vector3 nearest = waypoints[0];
        float bestDistance = Vector3.SqrMagnitude(nearest - target);

        for (int index = 1; index < waypoints.Count; index++)
        {
            float distance = Vector3.SqrMagnitude(waypoints[index] - target);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearest = waypoints[index];
            }
        }

        return nearest;
    }
}
