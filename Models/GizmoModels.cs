using UnityEngine;

namespace PMERGizmoEditor.Models;

/// <summary>
/// Active transformation mode of the visual gizmo.
/// </summary>
public enum GizmoMode
{
    Move = 0,
    Rotate = 1,
    Scale = 2
}

/// <summary>
/// Coordinate space used for Move and Rotate gizmo axes.
/// </summary>
public enum GizmoSpace
{
    World = 0,
    Local = 1
}

/// <summary>
/// Target handle of the 3D gizmo.
/// </summary>
public enum GizmoAxis
{
    None = 0,
    X = 1,
    Y = 2,
    Z = 3,
    Center = 4
}

/// <summary>
/// Immutable snapshot of a MapEditorObject's transform for Undo/Redo/Reset.
/// </summary>
public readonly struct TransformSnapshot
{
    public TransformSnapshot(string objectId, Vector3 position, Vector3 rotation, Vector3 scale)
    {
        ObjectId = objectId;
        Position = position;
        Rotation = rotation;
        Scale = scale;
    }

    public string ObjectId { get; }
    public Vector3 Position { get; }
    public Vector3 Rotation { get; }
    public Vector3 Scale { get; }
}
