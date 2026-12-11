using System;
using System.Collections.Generic;
using AdminToys;
using LabApi.Features.Wrappers;
using PMERGizmoEditor.Models;
using UnityEngine;
using PrimitiveObjectToy = LabApi.Features.Wrappers.PrimitiveObjectToy;
using TextToy = LabApi.Features.Wrappers.TextToy;

namespace PMERGizmoEditor.Core;

/// <summary>
/// Manages the in-game 3D visual gizmo (X/Y/Z axis shafts, tips, center cube, 3D labels, and E-key interactables)
/// using non-colliding LabAPI AdminToys.
/// </summary>
public sealed class GizmoVisuals
{
    private static readonly Color ColorX = new(1f, 0.22f, 0.22f, 0.92f);
    private static readonly Color ColorY = new(0.22f, 0.95f, 0.38f, 0.92f);
    private static readonly Color ColorZ = new(0.22f, 0.56f, 1f, 0.92f);
    private static readonly Color ColorCenter = new(0.95f, 0.95f, 0.95f, 0.92f);
    private static readonly Color ColorHighlight = new(1f, 0.90f, 0.10f, 1f);
    private static readonly Color ColorGrabbed = new(1f, 0.55f, 0.05f, 1f);

    /// <summary>
    /// Fast lookup from spawned InteractableToy handles back to the owning session and axis.
    /// </summary>
    public static readonly Dictionary<InteractableToy, (GizmoSession Session, GizmoAxis Axis)> InteractableLookup = new();

    private readonly GizmoSession _session;
    private readonly Config _config;

    private PrimitiveObjectToy? _centerCube;
    private PrimitiveObjectToy? _shaftX;
    private PrimitiveObjectToy? _shaftY;
    private PrimitiveObjectToy? _shaftZ;
    private PrimitiveObjectToy? _tipX;
    private PrimitiveObjectToy? _tipY;
    private PrimitiveObjectToy? _tipZ;

    private InteractableToy? _interactCenter;
    private InteractableToy? _interactX;
    private InteractableToy? _interactY;
    private InteractableToy? _interactZ;

    private TextToy? _labelX;
    private TextToy? _labelY;
    private TextToy? _labelZ;

    private GizmoMode _lastMode = (GizmoMode)(-1);
    public bool IsSpawned { get; private set; }
    public float CurrentAxisLength { get; private set; }

    public GizmoVisuals(GizmoSession session, Config config)
    {
        _session = session;
        _config = config;
        CurrentAxisLength = config.GizmoBaseSize;
    }

    public void EnsureSpawned(Vector3 origin)
    {
        if (IsSpawned)
            return;

        _centerCube = CreateVisualPrimitive(PrimitiveType.Cube, origin, ColorCenter);
        _shaftX = CreateVisualPrimitive(PrimitiveType.Cylinder, origin, ColorX);
        _shaftY = CreateVisualPrimitive(PrimitiveType.Cylinder, origin, ColorY);
        _shaftZ = CreateVisualPrimitive(PrimitiveType.Cylinder, origin, ColorZ);

        _tipX = CreateVisualPrimitive(PrimitiveType.Cube, origin, ColorX);
        _tipY = CreateVisualPrimitive(PrimitiveType.Cube, origin, ColorY);
        _tipZ = CreateVisualPrimitive(PrimitiveType.Cube, origin, ColorZ);

        _interactCenter = CreateHandleInteractable(origin, GizmoAxis.Center);
        _interactX = CreateHandleInteractable(origin, GizmoAxis.X);
        _interactY = CreateHandleInteractable(origin, GizmoAxis.Y);
        _interactZ = CreateHandleInteractable(origin, GizmoAxis.Z);

        if (_config.ShowAxisLabels)
        {
            _labelX = CreateAxisLabel(origin, "<color=#FF4D4D><b>X</b></color>");
            _labelY = CreateAxisLabel(origin, "<color=#4DFF88><b>Y</b></color>");
            _labelZ = CreateAxisLabel(origin, "<color=#4DA6FF><b>Z</b></color>");
        }

        _lastMode = (GizmoMode)(-1);
        IsSpawned = true;
    }

    public void UpdateTransformAndStyle(
        Vector3 origin,
        Quaternion gizmoRotation,
        Vector3 objectScale,
        Vector3 cameraPos,
        Vector3 cameraDir,
        GizmoMode mode,
        GizmoAxis hoveredAxis,
        GizmoAxis grabbedAxis,
        bool isDragging)
    {
        EnsureSpawned(origin);

        float camDist = Vector3.Distance(cameraPos, origin);
        float maxObjExtent = Mathf.Max(objectScale.x, Mathf.Max(objectScale.y, objectScale.z));
        float axisLen = Mathf.Clamp(maxObjExtent * 0.75f + camDist * 0.08f, 0.75f, 4.5f) * (_config.GizmoBaseSize / 1.1f);
        CurrentAxisLength = axisLen;

        float shaftThickness = Mathf.Clamp(axisLen * 0.045f, 0.03f, 0.16f);
        float tipSize = shaftThickness * 2.7f;
        float centerSize = shaftThickness * 3.1f;

        if (_lastMode != mode)
        {
            PrimitiveType tipShape = mode switch
            {
                GizmoMode.Rotate => PrimitiveType.Sphere,
                GizmoMode.Scale => PrimitiveType.Cube,
                _ => PrimitiveType.Cube
            };

            SetTipType(_tipX, tipShape);
            SetTipType(_tipY, tipShape);
            SetTipType(_tipZ, tipShape);
            _lastMode = mode;
        }

        Vector3 dirX = gizmoRotation * Vector3.right;
        Vector3 dirY = gizmoRotation * Vector3.up;
        Vector3 dirZ = gizmoRotation * Vector3.forward;

        UpdateCenter(origin, gizmoRotation, cameraPos, cameraDir, centerSize, hoveredAxis, grabbedAxis, isDragging);
        UpdateAxis(_shaftX, _tipX, _interactX, _labelX, origin, dirX, cameraPos, axisLen, shaftThickness, tipSize, GizmoAxis.X, ColorX, hoveredAxis, grabbedAxis, isDragging);
        UpdateAxis(_shaftY, _tipY, _interactY, _labelY, origin, dirY, cameraPos, axisLen, shaftThickness, tipSize, GizmoAxis.Y, ColorY, hoveredAxis, grabbedAxis, isDragging);
        UpdateAxis(_shaftZ, _tipZ, _interactZ, _labelZ, origin, dirZ, cameraPos, axisLen, shaftThickness, tipSize, GizmoAxis.Z, ColorZ, hoveredAxis, grabbedAxis, isDragging);
    }

    public void Destroy()
    {
        DestroyToy(ref _centerCube);
        DestroyToy(ref _shaftX);
        DestroyToy(ref _shaftY);
        DestroyToy(ref _shaftZ);
        DestroyToy(ref _tipX);
        DestroyToy(ref _tipY);
        DestroyToy(ref _tipZ);

        DestroyInteractable(ref _interactCenter);
        DestroyInteractable(ref _interactX);
        DestroyInteractable(ref _interactY);
        DestroyInteractable(ref _interactZ);

        DestroyText(ref _labelX);
        DestroyText(ref _labelY);
        DestroyText(ref _labelZ);

        IsSpawned = false;
    }

    private void UpdateCenter(
        Vector3 origin,
        Quaternion rotation,
        Vector3 cameraPos,
        Vector3 cameraDir,
        float centerSize,
        GizmoAxis hovered,
        GizmoAxis grabbed,
        bool isDragging)
    {
        bool active = hovered == GizmoAxis.Center || (isDragging && grabbed == GizmoAxis.Center);
        float mult = active ? 1.3f : 1f;

        if (_centerCube != null && !_centerCube.IsDestroyed)
        {
            _centerCube.Position = origin;
            _centerCube.Rotation = rotation;
            _centerCube.Scale = Vector3.one * (centerSize * mult);
            _centerCube.Color = active ? ColorHighlight : ColorCenter;
        }

        if (_interactCenter != null && !_interactCenter.IsDestroyed)
        {
            if (isDragging)
            {
                // Place center interactable right in front of the player so pressing E anywhere releases the drag
                _interactCenter.Position = cameraPos + cameraDir.normalized * 1.5f;
                _interactCenter.Scale = Vector3.one * 1.6f;
            }
            else
            {
                _interactCenter.Position = origin;
                _interactCenter.Scale = Vector3.one * (centerSize * 2.2f);
            }
        }
    }

    private void UpdateAxis(
        PrimitiveObjectToy? shaft,
        PrimitiveObjectToy? tip,
        InteractableToy? interactable,
        TextToy? label,
        Vector3 origin,
        Vector3 dir,
        Vector3 cameraPos,
        float axisLen,
        float shaftThickness,
        float tipSize,
        GizmoAxis axis,
        Color baseColor,
        GizmoAxis hovered,
        GizmoAxis grabbed,
        bool isDragging)
    {
        bool isGrabbed = isDragging && grabbed == axis;
        bool isHovered = !isDragging && hovered == axis;

        Color activeColor = isGrabbed ? ColorGrabbed : (isHovered ? ColorHighlight : baseColor);
        float thickMult = isGrabbed ? 1.45f : (isHovered ? 1.30f : 1.0f);

        Quaternion shaftRot = Quaternion.FromToRotation(Vector3.up, dir);
        Vector3 shaftMid = origin + dir * (axisLen * 0.5f);
        Vector3 tipPos = origin + dir * axisLen;

        if (shaft != null && !shaft.IsDestroyed)
        {
            shaft.Position = shaftMid;
            shaft.Rotation = shaftRot;
            shaft.Scale = new Vector3(shaftThickness * thickMult, axisLen * 0.5f, shaftThickness * thickMult);
            shaft.Color = activeColor;
        }

        if (tip != null && !tip.IsDestroyed)
        {
            tip.Position = tipPos;
            tip.Rotation = shaftRot;
            Vector3 tipScale = _lastMode == GizmoMode.Move
                ? new Vector3(tipSize * thickMult, tipSize * 1.45f * thickMult, tipSize * thickMult)
                : Vector3.one * (tipSize * thickMult);
            tip.Scale = tipScale;
            tip.Color = activeColor;
        }

        if (interactable != null && !interactable.IsDestroyed)
        {
            interactable.Position = tipPos;
            interactable.Scale = Vector3.one * Mathf.Clamp(axisLen * 0.34f, 0.22f, 0.9f);
        }

        if (label != null && !label.IsDestroyed)
        {
            Vector3 labelPos = origin + dir * (axisLen + tipSize * 1.35f);
            Vector3 awayFromCam = labelPos - cameraPos;
            if (awayFromCam.sqrMagnitude > 0.0001f)
                label.Rotation = Quaternion.LookRotation(awayFromCam.normalized, Vector3.up);
            label.Position = labelPos;
            float labelScale = Mathf.Clamp(axisLen * 0.16f, 0.12f, 0.45f);
            label.Scale = Vector3.one * labelScale;
        }
    }

    private static PrimitiveObjectToy CreateVisualPrimitive(PrimitiveType type, Vector3 pos, Color color)
    {
        PrimitiveObjectToy toy = PrimitiveObjectToy.Create(pos, Quaternion.identity, Vector3.one * 0.1f, null, true);
        toy.Type = type;
        toy.Color = color;
        toy.Flags = PrimitiveFlags.Visible;
        toy.IsStatic = false;
        toy.MovementSmoothing = 0;
        toy.SyncInterval = 0f;
        return toy;
    }

    private InteractableToy CreateHandleInteractable(Vector3 pos, GizmoAxis axis)
    {
        InteractableToy toy = InteractableToy.Create(pos, Quaternion.identity, Vector3.one * 0.28f, null, true);
        toy.Shape = InvisibleInteractableToy.ColliderShape.Sphere;
        toy.InteractionDuration = 0f;
        toy.IsLocked = false;
        toy.IsStatic = false;
        toy.MovementSmoothing = 0;
        toy.SyncInterval = 0f;
        InteractableLookup[toy] = (_session, axis);
        return toy;
    }

    private static TextToy CreateAxisLabel(Vector3 pos, string text)
    {
        TextToy toy = TextToy.Create(pos, Quaternion.identity, Vector3.one * 0.2f, null, true);
        toy.TextFormat = text;
        toy.DisplaySize = new Vector2(1.5f, 1.5f);
        toy.IsStatic = false;
        toy.MovementSmoothing = 0;
        toy.SyncInterval = 0f;
        return toy;
    }

    private static void SetTipType(PrimitiveObjectToy? tip, PrimitiveType type)
    {
        if (tip != null && !tip.IsDestroyed)
            tip.Type = type;
    }

    private static void DestroyToy(ref PrimitiveObjectToy? toy)
    {
        if (toy != null)
        {
            if (!toy.IsDestroyed)
                toy.Destroy();
            toy = null;
        }
    }

    private static void DestroyInteractable(ref InteractableToy? toy)
    {
        if (toy != null)
        {
            InteractableLookup.Remove(toy);
            if (!toy.IsDestroyed)
                toy.Destroy();
            toy = null;
        }
    }

    private static void DestroyText(ref TextToy? toy)
    {
        if (toy != null)
        {
            if (!toy.IsDestroyed)
                toy.Destroy();
            toy = null;
        }
    }
}
