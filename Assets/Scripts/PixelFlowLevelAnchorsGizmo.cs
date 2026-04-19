using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
public class PixelFlowLevelAnchorsGizmo : MonoBehaviour
{
    [Header("Preview")]
    [SerializeField] private bool showGizmos = true;
    [SerializeField] private bool showLabels = true;
    [SerializeField] [Min(0.1f)] private float gizmoSize = 0.8f;
    [SerializeField] [Min(0f)] private float rowTolerance = 0.2f;
    [SerializeField] private string slotNamePrefix = "L1";

    private void OnDrawGizmos()
    {
        if (!showGizmos)
        {
            return;
        }

        PixelFlowBlockSlot[] slots = GetComponentsInChildren<PixelFlowBlockSlot>(true);
        foreach (PixelFlowBlockSlot slot in slots)
        {
            if (slot == null)
            {
                continue;
            }

            Vector3 position = slot.transform.position;
            Color color = slot.BlockColor.ToUnityColor();
            color.a = 0.85f;
            Gizmos.color = color;
            Gizmos.DrawCube(position, Vector3.one * gizmoSize);

            Gizmos.color = Color.black;
            Gizmos.DrawWireCube(position, Vector3.one * gizmoSize);

#if UNITY_EDITOR
            if (showLabels)
            {
                Handles.color = Color.white;
                Handles.Label(
                    position + Vector3.up * (gizmoSize * 0.65f),
                    $"{slot.name}\n{slot.BlockColor} | HP {slot.Health}");
            }
#endif
        }
    }

    [ContextMenu("Rename Slots By Layout")]
    private void RenameSlotsByLayout()
    {
#if UNITY_EDITOR
        List<PixelFlowBlockSlot> slots = new(GetComponentsInChildren<PixelFlowBlockSlot>(true));
        slots.Sort(CompareSlotsByLayout);

        float? currentRowHeight = null;
        int rowIndex = -1;
        int columnIndex = 0;

        foreach (PixelFlowBlockSlot slot in slots)
        {
            float y = slot.transform.localPosition.y;
            if (!currentRowHeight.HasValue || Mathf.Abs(y - currentRowHeight.Value) > rowTolerance)
            {
                currentRowHeight = y;
                rowIndex++;
                columnIndex = 0;
            }

            string newName = $"{slotNamePrefix}_Row{rowIndex:00}_Col{columnIndex:00}";
            if (slot.name != newName)
            {
                Undo.RecordObject(slot.gameObject, "Rename PixelFlow slot");
                slot.gameObject.name = newName;
                EditorUtility.SetDirty(slot.gameObject);
            }

            columnIndex++;
        }
#endif
    }

    [ContextMenu("Select All Slots")]
    private void SelectAllSlots()
    {
#if UNITY_EDITOR
        PixelFlowBlockSlot[] slots = GetComponentsInChildren<PixelFlowBlockSlot>(true);
        GameObject[] selectedObjects = Array.ConvertAll(slots, slot => slot.gameObject);
        Selection.objects = selectedObjects;
#endif
    }

    private int CompareSlotsByLayout(PixelFlowBlockSlot left, PixelFlowBlockSlot right)
    {
        Vector3 leftPosition = left.transform.localPosition;
        Vector3 rightPosition = right.transform.localPosition;

        if (Mathf.Abs(leftPosition.y - rightPosition.y) > rowTolerance)
        {
            return leftPosition.y.CompareTo(rightPosition.y);
        }

        if (Mathf.Abs(leftPosition.z - rightPosition.z) > rowTolerance)
        {
            return leftPosition.z.CompareTo(rightPosition.z);
        }

        return leftPosition.x.CompareTo(rightPosition.x);
    }
}
