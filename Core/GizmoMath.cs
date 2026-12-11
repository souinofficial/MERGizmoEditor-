using LabApi.Features.Wrappers;
using MapGeneration;
using PMERGizmoEditor.Models;
using ProjectMER.Features.Extensions;
using ProjectMER.Features.Objects;
using UnityEngine;

namespace PMERGizmoEditor.Core;

/// <summary>
/// Pure 3D math utilities for ray-to-axis distance, line projection, snapping, and room-space conversion.
/// </summary>
public static class GizmoMath
{
    public static bool HasValidRoomTransform(Room? room)
    {
        return room != null && room.Name != RoomName.Unnamed && room.Transform != null;
    }

    public static Vector3 GetWorldPosition(MapEditorObject obj)
    {
        return RoomExtensions.GetAbsolutePosition(obj.Room, obj.Base.Position);
    }

    public static Quaternion GetWorldRotation(MapEditorObject obj)
    {
        return RoomExtensions.GetAbsoluteRotation(obj.Room, obj.Base.Rotation);
    }

    public static Vector3 WorldToBasePosition(Room? room, Vector3 worldPosition)
    {
        if (HasValidRoomTransform(room))
            return room!.Transform.InverseTransformPoint(worldPosition);
        return worldPosition;
    }

    public static Vector3 WorldToBaseEuler(Room? room, Quaternion worldRotation)
    {
        if (HasValidRoomTransform(room))
            return (Quaternion.Inverse(room!.Transform.rotation) * worldRotation).eulerAngles;
        return worldRotation.eulerAngles;
    }

    /// <summary>
    /// Returns the world-space unit axis direction for the given axis and coordinate space.
    /// </summary>
    public static Vector3 GetAxisDirection(MapEditorObject obj, GizmoAxis axis, GizmoSpace space)
    {
        Vector3 localUnit = axis switch
        {
            GizmoAxis.X => Vector3.right,
            GizmoAxis.Y => Vector3.up,
            GizmoAxis.Z => Vector3.forward,
            _ => Vector3.zero
        };

        if (space == GizmoSpace.World)
            return localUnit;

        return GetWorldRotation(obj) * localUnit;
    }

    /// <summary>
    /// Computes the closest point parameters between a view ray (rayOrigin + s * rayDir)
    /// and an axis line (axisOrigin + t * axisDir). Returns true if non-parallel.
    /// </summary>
    public static bool TryClosestPointOnAxis(
        Vector3 rayOrigin,
        Vector3 rayDir,
        Vector3 axisOrigin,
        Vector3 axisDir,
        out float axisT,
        out float rayS,
        out float distance)
    {
        rayDir = rayDir.normalized;
        axisDir = axisDir.normalized;

        Vector3 w0 = rayOrigin - axisOrigin;
        float a = Vector3.Dot(rayDir, rayDir); // 1
        float b = Vector3.Dot(rayDir, axisDir);
        float c = Vector3.Dot(axisDir, axisDir); // 1
        float d = Vector3.Dot(rayDir, w0);
        float e = Vector3.Dot(axisDir, w0);

        float denom = a * c - b * b;
        if (denom < 1e-5f)
        {
            axisT = 0f;
            rayS = 0f;
            distance = Vector3.Cross(rayDir, w0).magnitude;
            return false;
        }

        rayS = (b * e - c * d) / denom;
        axisT = (a * e - b * d) / denom;

        if (rayS < 0f)
        {
            rayS = 0f;
            axisT = Vector3.Dot(rayOrigin - axisOrigin, axisDir);
        }

        Vector3 pRay = rayOrigin + rayS * rayDir;
        Vector3 pAxis = axisOrigin + axisT * axisDir;
        distance = Vector3.Distance(pRay, pAxis);
        return true;
    }

    /// <summary>
    /// Computes the shortest perpendicular distance from a view ray to a finite line segment [segStart, segEnd].
    /// Also checks ray distance to the center point for center-cube hover priority.
    /// </summary>
    public static float DistanceRayToSegment(Vector3 rayOrigin, Vector3 rayDir, Vector3 segStart, Vector3 segEnd)
    {
        rayDir = rayDir.normalized;
        Vector3 segVec = segEnd - segStart;
        float segLen = segVec.magnitude;
        if (segLen < 1e-5f)
            return DistanceRayToPoint(rayOrigin, rayDir, segStart);

        Vector3 segDir = segVec / segLen;
        TryClosestPointOnAxis(rayOrigin, rayDir, segStart, segDir, out float t, out float s, out _);
        t = Mathf.Clamp(t, 0f, segLen);

        Vector3 closestOnSeg = segStart + segDir * t;
        // Re-project closest point onto ray to avoid skew edge drift
        float sProj = Mathf.Max(0f, Vector3.Dot(closestOnSeg - rayOrigin, rayDir));
        Vector3 closestOnRay = rayOrigin + rayDir * sProj;
        return Vector3.Distance(closestOnSeg, closestOnRay);
    }

    public static float DistanceRayToPoint(Vector3 rayOrigin, Vector3 rayDir, Vector3 point)
    {
        rayDir = rayDir.normalized;
        float s = Mathf.Max(0f, Vector3.Dot(point - rayOrigin, rayDir));
        Vector3 closest = rayOrigin + rayDir * s;
        return Vector3.Distance(closest, point);
    }

    /// <summary>
    /// Picks which gizmo handle (Center, X, Y, or Z) the player's camera ray is currently hovering over.
    /// </summary>
    public static GizmoAxis PickHoveredAxis(
        Vector3 rayOrigin,
        Vector3 rayDir,
        Vector3 gizmoOrigin,
        Quaternion gizmoRotation,
        float axisLength)
    {
        float camDist = Vector3.Distance(rayOrigin, gizmoOrigin);
        // Angular-friendly hit radius: scales gently with camera distance so far handles stay clickable.
        float hitRadius = Mathf.Clamp(camDist * 0.045f, 0.14f, 0.55f);

        float centerDist = DistanceRayToPoint(rayOrigin, rayDir, gizmoOrigin);
        if (centerDist <= hitRadius * 0.9f)
            return GizmoAxis.Center;

        float bestDist = hitRadius;
        GizmoAxis bestAxis = GizmoAxis.None;

        Vector3[] dirs =
        {
            gizmoRotation * Vector3.right,
            gizmoRotation * Vector3.up,
            gizmoRotation * Vector3.forward
        };
        GizmoAxis[] axes = { GizmoAxis.X, GizmoAxis.Y, GizmoAxis.Z };

        // Start segments slightly outside the center cube so center doesn't fight shafts
        float startOffset = axisLength * 0.16f;
        float tipOffset = axisLength * 1.15f;

        for (int i = 0; i < 3; i++)
        {
            Vector3 segStart = gizmoOrigin + dirs[i] * startOffset;
            Vector3 segEnd = gizmoOrigin + dirs[i] * tipOffset;
            float dist = DistanceRayToSegment(rayOrigin, rayDir, segStart, segEnd);
            if (dist < bestDist)
            {
                bestDist = dist;
                bestAxis = axes[i];
            }
        }

        return bestAxis;
    }

    public static float SnapValue(float value, float step)
    {
        if (step <= 0.0001f)
            return value;
        return Mathf.Round(value / step) * step;
    }

    public static Vector3 SnapVector(Vector3 value, float step)
    {
        if (step <= 0.0001f)
            return value;
        return new Vector3(
            SnapValue(value.x, step),
            SnapValue(value.y, step),
            SnapValue(value.z, step));
    }

    public static string AxisDisplayName(GizmoAxis axis)
    {
        return axis switch
        {
            GizmoAxis.X => "<color=#FF4D4D>X</color>",
            GizmoAxis.Y => "<color=#4DFF88>Y</color>",
            GizmoAxis.Z => "<color=#4DA6FF>Z</color>",
            GizmoAxis.Center => "<color=#FFFFFF>CENTER</color>",
            _ => "<color=#AAAAAA>-</color>"
        };
    }
}
