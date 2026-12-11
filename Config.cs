using System.ComponentModel;

namespace PMERGizmoEditor;

/// <summary>
/// Plugin configuration for PMERGizmoEditor.
/// </summary>
public sealed class Config
{
    [Description("Whether debug logs should be printed to the server console.")]
    public bool Debug { get; set; } = false;

    [Description("Required LabAPI permission string (in addition to RemoteAdmin access) to use gizmo commands/keybinds.")]
    public string RequiredPermission { get; set; } = "pmer.gizmo";

    [Description("Allow any player with RemoteAdminAccess even if they lack the explicit permission node.")]
    public bool AllowRemoteAdminBypass { get; set; } = true;

    [Description("Maximum raycast distance when selecting objects or detecting gizmo axis hover.")]
    public float MaxRaycastDistance { get; set; } = 45f;

    [Description("Tick interval in seconds for gizmo raycast highlighting, dragging, and HUD updates.")]
    public float TickInterval { get; set; } = 0.05f;

    [Description("Base length of each gizmo axis shaft in meters (automatically scales with camera distance).")]
    public float GizmoBaseSize { get; set; } = 1.1f;

    [Description("Default grid snap increment for Move mode (0 = smooth).")]
    public float DefaultMoveSnap { get; set; } = 1f;

    [Description("Default angle snap increment in degrees for Rotate mode (0 = smooth).")]
    public float DefaultRotateSnap { get; set; } = 15f;

    [Description("Default scale snap increment for Scale mode (0 = smooth).")]
    public float DefaultScaleSnap { get; set; } = 0.1f;

    [Description("Sensitivity multiplier for Rotate mode dragging.")]
    public float RotateSensitivity { get; set; } = 45f;

    [Description("Sensitivity multiplier for Scale mode dragging.")]
    public float ScaleSensitivity { get; set; } = 1.0f;

    [Description("Maximum number of undo/redo states kept per editing session.")]
    public int MaxUndoHistory { get; set; } = 50;

    [Description("Show 3D floating X/Y/Z TextToys at the tips of the gizmo axes.")]
    public bool ShowAxisLabels { get; set; } = true;

    [Description("Starting ID for Server-Specific Settings entries (must not collide with ProjectMER's ID 0).")]
    public int ServerSettingBaseId { get; set; } = 42100;
}
