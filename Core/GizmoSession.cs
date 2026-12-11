using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using PMERGizmoEditor.Models;
using ProjectMER.Features.Objects;
using ProjectMER.Features.ToolGun;
using UnityEngine;

namespace PMERGizmoEditor.Core;

/// <summary>
/// Per-player editing session managing gizmo mode, snap, raycast drag state, and undo/redo history.
/// </summary>
public sealed class GizmoSession
{
    public Player Player { get; }
    public Config Config { get; }
    public GizmoVisuals Visuals { get; }

    public bool IsEnabled { get; set; }
    public GizmoMode Mode { get; set; } = GizmoMode.Move;
    public GizmoSpace Space { get; set; } = GizmoSpace.Local;

    public float MoveSnap { get; set; }
    public float RotateSnap { get; set; }
    public float ScaleSnap { get; set; }

    public string? SelectedObjectId { get; set; }
    public GizmoAxis HoveredAxis { get; private set; } = GizmoAxis.None;
    public GizmoAxis GrabbedAxis { get; private set; } = GizmoAxis.None;
    public bool IsDragging { get; private set; }

    private readonly Stack<TransformSnapshot> _undoStack = new();
    private readonly Stack<TransformSnapshot> _redoStack = new();

    // Drag baseline
    private Vector3 _dragAxisDir;
    private Vector3 _dragOriginWorld;
    private float _dragStartT;
    private float _dragLastT;
    private Vector2 _dragStartLook;
    private Vector3 _dragStartBasePos;
    private Vector3 _dragStartBaseRot;
    private Vector3 _dragStartBaseScale;
    private Quaternion _dragStartWorldRot;
    private TransformSnapshot? _initialSnapshot;

    public GizmoSession(Player player, Config config)
    {
        Player = player;
        Config = config;
        Visuals = new GizmoVisuals(this, config);

        MoveSnap = config.DefaultMoveSnap;
        RotateSnap = config.DefaultRotateSnap;
        ScaleSnap = config.DefaultScaleSnap;
    }

    public float CurrentSnap => Mode switch
    {
        GizmoMode.Move => MoveSnap,
        GizmoMode.Rotate => RotateSnap,
        GizmoMode.Scale => ScaleSnap,
        _ => 0f
    };

    public void SetCurrentSnap(float value)
    {
        value = Mathf.Max(0f, value);
        switch (Mode)
        {
            case GizmoMode.Move:
                MoveSnap = value;
                break;
            case GizmoMode.Rotate:
                RotateSnap = value;
                break;
            case GizmoMode.Scale:
                ScaleSnap = value;
                break;
        }
    }

    public void CycleMode()
    {
        if (IsDragging)
            EndDrag(commit: true);

        Mode = Mode switch
        {
            GizmoMode.Move => GizmoMode.Rotate,
            GizmoMode.Rotate => GizmoMode.Scale,
            _ => GizmoMode.Move
        };
    }

    public void CycleSpace()
    {
        if (IsDragging)
            EndDrag(commit: true);

        Space = Space == GizmoSpace.World ? GizmoSpace.Local : GizmoSpace.World;
    }

    public bool TryResolveSelectedObject(out MapEditorObject? obj)
    {
        obj = null;

        if (ToolGunHandler.TryGetSelectedMapObject(Player, out MapEditorObject selected) && selected != null)
        {
            SelectedObjectId = selected.Id;
            obj = selected;
            return true;
        }

        if (!string.IsNullOrEmpty(SelectedObjectId) &&
            ToolGunHandler.TryGetObjectById(SelectedObjectId!, out MapEditorObject byId) &&
            byId != null)
        {
            obj = byId;
            return true;
        }

        return false;
    }

    public void RecordInitialSnapshotIfNeeded(MapEditorObject obj)
    {
        if (_initialSnapshot == null || _initialSnapshot.Value.ObjectId != obj.Id)
        {
            _initialSnapshot = new TransformSnapshot(obj.Id, obj.Base.Position, obj.Base.Rotation, obj.Base.Scale);
        }
    }

    public void PushUndo(MapEditorObject obj)
    {
        _undoStack.Push(new TransformSnapshot(obj.Id, obj.Base.Position, obj.Base.Rotation, obj.Base.Scale));
        _redoStack.Clear();

        if (_undoStack.Count > Config.MaxUndoHistory)
        {
            // Trim oldest by rebuilding stack
            var arr = _undoStack.ToArray();
            _undoStack.Clear();
            for (int i = Math.Min(arr.Length - 1, Config.MaxUndoHistory - 1); i >= 0; i--)
                _undoStack.Push(arr[i]);
        }
    }

    public bool TryUndo(out string message)
    {
        if (IsDragging)
            EndDrag(commit: false);

        if (_undoStack.Count == 0)
        {
            message = "Nothing to undo.";
            return false;
        }

        TransformSnapshot snap = _undoStack.Pop();
        if (!ToolGunHandler.TryGetObjectById(snap.ObjectId, out MapEditorObject obj) || obj == null)
        {
            message = $"Object not found (ID: {snap.ObjectId}).";
            return false;
        }

        _redoStack.Push(new TransformSnapshot(obj.Id, obj.Base.Position, obj.Base.Rotation, obj.Base.Scale));
        ApplySnapshot(obj, snap);
        message = $"Undid ({obj.Id}).";
        return true;
    }

    public bool TryRedo(out string message)
    {
        if (IsDragging)
            EndDrag(commit: false);

        if (_redoStack.Count == 0)
        {
            message = "Nothing to redo.";
            return false;
        }

        TransformSnapshot snap = _redoStack.Pop();
        if (!ToolGunHandler.TryGetObjectById(snap.ObjectId, out MapEditorObject obj) || obj == null)
        {
            message = $"Object not found (ID: {snap.ObjectId}).";
            return false;
        }

        _undoStack.Push(new TransformSnapshot(obj.Id, obj.Base.Position, obj.Base.Rotation, obj.Base.Scale));
        ApplySnapshot(obj, snap);
        message = $"Redid ({obj.Id}).";
        return true;
    }

    public bool TryReset(out string message)
    {
        if (IsDragging)
            EndDrag(commit: false);

        if (_initialSnapshot == null)
        {
            message = "No initial snapshot recorded.";
            return false;
        }

        TransformSnapshot snap = _initialSnapshot.Value;
        if (!ToolGunHandler.TryGetObjectById(snap.ObjectId, out MapEditorObject obj) || obj == null)
        {
            message = $"Object not found (ID: {snap.ObjectId}).";
            return false;
        }

        PushUndo(obj);
        ApplySnapshot(obj, snap);
        message = $"Object reset to initial transform ({obj.Id}).";
        return true;
    }

    public bool StartDrag(GizmoAxis axis)
    {
        if (axis == GizmoAxis.None || axis == GizmoAxis.Center)
            return false;

        if (!TryResolveSelectedObject(out MapEditorObject? obj) || obj == null)
            return false;

        if (Player.Camera == null)
            return false;

        RecordInitialSnapshotIfNeeded(obj);

        Vector3 worldPos = GizmoMath.GetWorldPosition(obj);
        Vector3 axisDir = GizmoMath.GetAxisDirection(obj, axis, Space);
        if (axisDir.sqrMagnitude < 1e-5f)
            return false;

        Vector3 rayOrigin = Player.Camera.position;
        Vector3 rayDir = Player.Camera.forward;

        if (!GizmoMath.TryClosestPointOnAxis(rayOrigin, rayDir, worldPos, axisDir, out float startT, out _, out _))
            return false;

        GrabbedAxis = axis;
        IsDragging = true;
        _dragAxisDir = axisDir.normalized;
        _dragOriginWorld = worldPos;
        _dragStartT = startT;
        _dragLastT = startT;
        _dragStartLook = Player.LookRotation;
        _dragStartBasePos = obj.Base.Position;
        _dragStartBaseRot = obj.Base.Rotation;
        _dragStartBaseScale = obj.Base.Scale;
        _dragStartWorldRot = GizmoMath.GetWorldRotation(obj);

        return true;
    }

    public void EndDrag(bool commit)
    {
        if (!IsDragging)
            return;

        if (TryResolveSelectedObject(out MapEditorObject? obj) && obj != null)
        {
            if (commit)
            {
                // Push pre-drag state to undo stack
                _undoStack.Push(new TransformSnapshot(obj.Id, _dragStartBasePos, _dragStartBaseRot, _dragStartBaseScale));
                _redoStack.Clear();
            }
            else
            {
                obj.Base.Position = _dragStartBasePos;
                obj.Base.Rotation = _dragStartBaseRot;
                obj.Base.Scale = _dragStartBaseScale;
                obj.UpdateObjectAndCopies();
            }
        }

        IsDragging = false;
        GrabbedAxis = GizmoAxis.None;
    }

    public void UpdateTick()
    {
        if (!IsEnabled || Player.IsDestroyed || Player.Camera == null)
        {
            Visuals.Destroy();
            return;
        }

        if (!TryResolveSelectedObject(out MapEditorObject? obj) || obj == null)
        {
            Visuals.Destroy();
            Player.SendHint(
                "<size=18><color=#FFD60A><b>[PMER Gizmo]</b></color> No object selected.\n" +
                "<color=#CCCCCC>Select an object with ToolGun or run <b>.gizmo select</b>.</color></size>",
                Config.TickInterval + 0.15f);
            return;
        }

        RecordInitialSnapshotIfNeeded(obj);

        Vector3 camPos = Player.Camera.position;
        Vector3 camDir = Player.Camera.forward;

        if (IsDragging && GrabbedAxis != GizmoAxis.None)
        {
            ApplyDragTransform(obj, camPos, camDir);
        }
        else
        {
            Vector3 objWorldPos = GizmoMath.GetWorldPosition(obj);
            Quaternion gizmoRot = Space == GizmoSpace.World ? Quaternion.identity : GizmoMath.GetWorldRotation(obj);
            HoveredAxis = GizmoMath.PickHoveredAxis(camPos, camDir, objWorldPos, gizmoRot, Visuals.CurrentAxisLength);
        }

        Vector3 updatedWorldPos = GizmoMath.GetWorldPosition(obj);
        Quaternion updatedGizmoRot = Space == GizmoSpace.World ? Quaternion.identity : GizmoMath.GetWorldRotation(obj);

        Visuals.UpdateTransformAndStyle(
            updatedWorldPos,
            updatedGizmoRot,
            obj.Base.Scale,
            camPos,
            camDir,
            Mode,
            HoveredAxis,
            GrabbedAxis,
            IsDragging);

        SendHudHint(obj);
    }

    private void ApplyDragTransform(MapEditorObject obj, Vector3 camPos, Vector3 camDir)
    {
        switch (Mode)
        {
            case GizmoMode.Move:
            {
                // Prevent extreme jumps when looking nearly parallel to the grabbed axis
                if (Mathf.Abs(Vector3.Dot(camDir.normalized, _dragAxisDir)) > 0.88f)
                    return;

                if (!GizmoMath.TryClosestPointOnAxis(camPos, camDir, _dragOriginWorld, _dragAxisDir, out float currentT, out _, out _))
                    return;

                // Clamp per-tick step so it never teleports far away
                float step = Mathf.Clamp(currentT - _dragLastT, -0.6f, 0.6f);
                _dragLastT += step;

                float totalDelta = Mathf.Clamp(_dragLastT - _dragStartT, -8f, 8f);
                float snappedDelta = GizmoMath.SnapValue(totalDelta, MoveSnap);
                Vector3 worldDelta = _dragAxisDir * snappedDelta;
                Vector3 localDelta = GizmoMath.HasValidRoomTransform(obj.Room)
                    ? obj.Room!.Transform.InverseTransformVector(worldDelta)
                    : worldDelta;
                obj.Base.Position = _dragStartBasePos + localDelta;
                break;
            }
            case GizmoMode.Rotate:
            {
                Vector2 lookDelta = Player.LookRotation - _dragStartLook;
                // Handle 360-degree yaw wrap-around
                if (lookDelta.y > 180f) lookDelta.y -= 360f;
                if (lookDelta.y < -180f) lookDelta.y += 360f;

                float rawAngle = (lookDelta.y - lookDelta.x) * 1.2f;
                float snappedAngle = GizmoMath.SnapValue(rawAngle, RotateSnap);
                Quaternion newWorldRot = Quaternion.AngleAxis(snappedAngle, _dragAxisDir) * _dragStartWorldRot;
                obj.Base.Rotation = GizmoMath.WorldToBaseEuler(obj.Room, newWorldRot);
                break;
            }
            case GizmoMode.Scale:
            {
                Vector2 lookDelta = Player.LookRotation - _dragStartLook;
                if (lookDelta.y > 180f) lookDelta.y -= 360f;
                if (lookDelta.y < -180f) lookDelta.y += 360f;

                float rawScaleDelta = (lookDelta.y - lookDelta.x) * 0.02f * Config.ScaleSensitivity;
                float scaledDelta = GizmoMath.SnapValue(Mathf.Clamp(rawScaleDelta, -5f, 5f), ScaleSnap);
                Vector3 nextScale = _dragStartBaseScale;
                switch (GrabbedAxis)
                {
                    case GizmoAxis.X:
                        nextScale.x = Mathf.Max(0.05f, _dragStartBaseScale.x + scaledDelta);
                        break;
                    case GizmoAxis.Y:
                        nextScale.y = Mathf.Max(0.05f, _dragStartBaseScale.y + scaledDelta);
                        break;
                    case GizmoAxis.Z:
                        nextScale.z = Mathf.Max(0.05f, _dragStartBaseScale.z + scaledDelta);
                        break;
                }
                obj.Base.Scale = nextScale;
                break;
            }
        }

        obj.UpdateObjectAndCopies();
    }

    private static void ApplySnapshot(MapEditorObject obj, TransformSnapshot snap)
    {
        obj.Base.Position = snap.Position;
        obj.Base.Rotation = snap.Rotation;
        obj.Base.Scale = snap.Scale;
        obj.UpdateObjectAndCopies();
    }

    private void SendHudHint(MapEditorObject obj)
    {
        string modeStr = Mode switch
        {
            GizmoMode.Move => "<color=#4DFF88>MOVE</color>",
            GizmoMode.Rotate => "<color=#FFD60A>ROTATE</color>",
            GizmoMode.Scale => "<color=#4DA6FF>SCALE</color>",
            _ => "MOVE"
        };

        string spaceStr = Space == GizmoSpace.World ? "WORLD" : "LOCAL";
        string snapStr = CurrentSnap <= 0.0001f ? "Free" : CurrentSnap.ToString("0.##");
        string axisStr = IsDragging
            ? $"<color=#FF9F0A>GRABBED: {GizmoMath.AxisDisplayName(GrabbedAxis)}</color>"
            : $"Axis: {GizmoMath.AxisDisplayName(HoveredAxis)}";

        Vector3 p = obj.Base.Position;
        Vector3 r = obj.Base.Rotation;
        Vector3 s = obj.Base.Scale;

        string hint =
            $"<size=17><color=#FFD60A><b>[PMER Gizmo]</b></color> {modeStr} | <b>{spaceStr}</b> | Snap: <b>{snapStr}</b> | {axisStr}\n" +
            $"<color=#CCCCCC>Pos: ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) | Rot: ({r.x:0.0}, {r.y:0.0}, {r.z:0.0}) | Scale: ({s.x:0.00}, {s.y:0.00}, {s.z:0.00})</color>\n" +
            $"<color=#999999>[E] Grab/Release Axis or Cycle Mode on Center | .gizmo</color></size>";

        Player.SendHint(hint, Config.TickInterval + 0.12f);
    }

    public void Cleanup()
    {
        IsDragging = false;
        GrabbedAxis = GizmoAxis.None;
        HoveredAxis = GizmoAxis.None;
        IsEnabled = false;
        Visuals.Destroy();
    }
}
