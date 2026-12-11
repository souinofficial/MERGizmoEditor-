using System;
using System.Globalization;
using CommandSystem;
using LabApi.Features.Wrappers;
using PMERGizmoEditor.Core;
using PMERGizmoEditor.Models;
using ProjectMER.Features.Objects;
using UnityEngine;

namespace PMERGizmoEditor.Commands;

[CommandHandler(typeof(RemoteAdminCommandHandler))]
[CommandHandler(typeof(ClientCommandHandler))]
public sealed class GizmoParentCommand : ParentCommand
{
    public GizmoParentCommand()
    {
        LoadGeneratedCommands();
    }

    public override string Command => "gizmo";
    public override string[] Aliases => new[] { "pmergizmo", "gz" };
    public override string Description => "In-game 3D visual gizmo & raycast editor for ProjectMER objects.";

    public override void LoadGeneratedCommands()
    {
        RegisterCommand(new GizmoToggleSubCommand());
        RegisterCommand(new GizmoSelectSubCommand());
        RegisterCommand(new GizmoModeSubCommand());
        RegisterCommand(new GizmoSpaceSubCommand());
        RegisterCommand(new GizmoSnapSubCommand());
        RegisterCommand(new GizmoGrabSubCommand());
        RegisterCommand(new GizmoReleaseSubCommand());
        RegisterCommand(new GizmoNudgeSubCommand());
        RegisterCommand(new GizmoUndoSubCommand());
        RegisterCommand(new GizmoRedoSubCommand());
        RegisterCommand(new GizmoResetSubCommand());
        RegisterCommand(new GizmoHelpSubCommand());
    }

    protected override bool ExecuteParent(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        if (arguments.Count == 0)
        {
            response = CommandHelpers.HelpText;
            return true;
        }

        response = CommandHelpers.HelpText;
        return false;
    }
}

internal static class CommandHelpers
{
    public const string HelpText =
        "PMER Gizmo Commands:\n" +
        "  gizmo toggle                   - Toggle gizmo mode on/off\n" +
        "  gizmo select                   - Select the object you are looking at & enable gizmo\n" +
        "  gizmo mode <move|rotate|scale> - Change transformation mode\n" +
        "  gizmo space <world|local>      - Change coordinate space\n" +
        "  gizmo snap <number>            - Set snap increment (0 = free)\n" +
        "  gizmo grab [x|y|z]             - Grab highlighted (or specified) axis\n" +
        "  gizmo release                  - Release grabbed axis and commit\n" +
        "  gizmo nudge <x|y|z> <value>    - Precisely move/rotate/scale along an axis\n" +
        "  gizmo undo / redo / reset      - Undo / Redo / Reset to initial transform";

    public static bool TryGetAuthorizedPlayer(ICommandSender sender, out Player? player, out string response)
    {
        player = Player.Get(sender);
        if (player == null)
        {
            response = "This command can only be used by in-game players.";
            return false;
        }

        if (!Plugin.Singleton.Manager.HasPermission(player))
        {
            response = "You do not have permission to use this command.";
            return false;
        }

        response = string.Empty;
        return true;
    }
}

public sealed class GizmoToggleSubCommand : ICommand
{
    public string Command => "toggle";
    public string[] Aliases => new[] { "t" };
    public string Description => "Toggles gizmo mode on/off.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;
        return Plugin.Singleton.Manager.ToggleGizmo(player!, out response);
    }
}

public sealed class GizmoSelectSubCommand : ICommand
{
    public string Command => "select";
    public string[] Aliases => new[] { "sel" };
    public string Description => "Selects the ProjectMER object you are looking at and enables gizmo.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;
        return Plugin.Singleton.Manager.SelectLookedAtObject(player!, out response);
    }
}

public sealed class GizmoModeSubCommand : ICommand
{
    public string Command => "mode";
    public string[] Aliases => new[] { "m" };
    public string Description => "Sets gizmo mode (move, rotate, scale).";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        GizmoSession session = Plugin.Singleton.Manager.GetOrCreateSession(player!);
        if (arguments.Count == 0)
        {
            session.CycleMode();
            response = $"Gizmo mode: {session.Mode}";
            return true;
        }

        string arg = arguments.At(0).ToLowerInvariant();
        if (arg is "move" or "m" or "pos")
            session.Mode = GizmoMode.Move;
        else if (arg is "rotate" or "rot" or "r")
            session.Mode = GizmoMode.Rotate;
        else if (arg is "scale" or "s")
            session.Mode = GizmoMode.Scale;
        else
        {
            response = "Invalid mode. Usage: gizmo mode <move|rotate|scale>";
            return false;
        }

        response = $"Gizmo mode: {session.Mode}";
        return true;
    }
}

public sealed class GizmoSpaceSubCommand : ICommand
{
    public string Command => "space";
    public string[] Aliases => new[] { "sp" };
    public string Description => "Sets coordinate space (world, local).";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        GizmoSession session = Plugin.Singleton.Manager.GetOrCreateSession(player!);
        if (arguments.Count == 0)
        {
            session.CycleSpace();
            response = $"Gizmo space: {session.Space}";
            return true;
        }

        string arg = arguments.At(0).ToLowerInvariant();
        if (arg is "world" or "w")
            session.Space = GizmoSpace.World;
        else if (arg is "local" or "l")
            session.Space = GizmoSpace.Local;
        else
        {
            response = "Invalid space. Usage: gizmo space <world|local>";
            return false;
        }

        response = $"Gizmo space: {session.Space}";
        return true;
    }
}

public sealed class GizmoSnapSubCommand : ICommand
{
    public string Command => "snap";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Sets snap increment for the active mode.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        if (arguments.Count == 0 || !float.TryParse(arguments.At(0), NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
        {
            response = "Usage: gizmo snap <number> (e.g. 0.25 or 0)";
            return false;
        }

        GizmoSession session = Plugin.Singleton.Manager.GetOrCreateSession(player!);
        session.SetCurrentSnap(val);
        response = $"{session.Mode} snap set to {session.CurrentSnap}.";
        return true;
    }
}

public sealed class GizmoGrabSubCommand : ICommand
{
    public string Command => "grab";
    public string[] Aliases => new[] { "g" };
    public string Description => "Grabs the highlighted or specified axis.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        GizmoSession session = Plugin.Singleton.Manager.GetOrCreateSession(player!);
        if (!session.IsEnabled)
        {
            response = "Enable Gizmo mode first using 'gizmo toggle'.";
            return false;
        }

        GizmoAxis axis = session.HoveredAxis;
        if (arguments.Count > 0)
        {
            axis = arguments.At(0).ToLowerInvariant() switch
            {
                "x" => GizmoAxis.X,
                "y" => GizmoAxis.Y,
                "z" => GizmoAxis.Z,
                _ => GizmoAxis.None
            };
        }

        if (axis == GizmoAxis.None || axis == GizmoAxis.Center)
        {
            response = "No axis found to grab. Look at an axis or run 'gizmo grab <x|y|z>'.";
            return false;
        }

        if (session.StartDrag(axis))
        {
            response = $"Grabbed {axis} axis.";
            return true;
        }

        response = "Could not grab axis (no object selected).";
        return false;
    }
}

public sealed class GizmoReleaseSubCommand : ICommand
{
    public string Command => "release";
    public string[] Aliases => new[] { "drop", "r" };
    public string Description => "Releases the currently grabbed axis.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        GizmoSession session = Plugin.Singleton.Manager.GetOrCreateSession(player!);
        if (!session.IsDragging)
        {
            response = "No axis is currently grabbed.";
            return false;
        }

        session.EndDrag(commit: true);
        response = "Axis released and changes committed.";
        return true;
    }
}

public sealed class GizmoNudgeSubCommand : ICommand
{
    public string Command => "nudge";
    public string[] Aliases => new[] { "n" };
    public string Description => "Precisely moves/rotates/scales the selected object along an axis.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;

        if (arguments.Count < 2 || !float.TryParse(arguments.At(1), NumberStyles.Float, CultureInfo.InvariantCulture, out float delta))
        {
            response = "Usage: gizmo nudge <x|y|z> <value>";
            return false;
        }

        GizmoAxis axis = arguments.At(0).ToLowerInvariant() switch
        {
            "x" => GizmoAxis.X,
            "y" => GizmoAxis.Y,
            "z" => GizmoAxis.Z,
            _ => GizmoAxis.None
        };

        if (axis == GizmoAxis.None)
        {
            response = "Invalid axis. Use x, y, or z.";
            return false;
        }

        GizmoSession session = Plugin.Singleton.Manager.GetOrCreateSession(player!);
        if (!session.TryResolveSelectedObject(out MapEditorObject? obj) || obj == null)
        {
            response = "No ProjectMER object selected.";
            return false;
        }

        session.RecordInitialSnapshotIfNeeded(obj);
        session.PushUndo(obj);

        Vector3 axisDir = GizmoMath.GetAxisDirection(obj, axis, session.Space);
        switch (session.Mode)
        {
            case GizmoMode.Move:
            {
                Vector3 nextWorld = GizmoMath.GetWorldPosition(obj) + axisDir * delta;
                obj.Base.Position = GizmoMath.WorldToBasePosition(obj.Room, nextWorld);
                break;
            }
            case GizmoMode.Rotate:
            {
                Quaternion nextWorldRot = Quaternion.AngleAxis(delta, axisDir) * GizmoMath.GetWorldRotation(obj);
                obj.Base.Rotation = GizmoMath.WorldToBaseEuler(obj.Room, nextWorldRot);
                break;
            }
            case GizmoMode.Scale:
            {
                Vector3 s = obj.Base.Scale;
                if (axis == GizmoAxis.X) s.x = Mathf.Max(0.05f, s.x + delta);
                else if (axis == GizmoAxis.Y) s.y = Mathf.Max(0.05f, s.y + delta);
                else if (axis == GizmoAxis.Z) s.z = Mathf.Max(0.05f, s.z + delta);
                obj.Base.Scale = s;
                break;
            }
        }

        obj.UpdateObjectAndCopies();
        response = $"Applied {session.Mode} ({axis}: {delta:+0.###;-0.###;0}).";
        return true;
    }
}

public sealed class GizmoUndoSubCommand : ICommand
{
    public string Command => "undo";
    public string[] Aliases => new[] { "u" };
    public string Description => "Undoes the last gizmo change.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;
        return Plugin.Singleton.Manager.GetOrCreateSession(player!).TryUndo(out response);
    }
}

public sealed class GizmoRedoSubCommand : ICommand
{
    public string Command => "redo";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Redoes the last undone gizmo change.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;
        return Plugin.Singleton.Manager.GetOrCreateSession(player!).TryRedo(out response);
    }
}

public sealed class GizmoResetSubCommand : ICommand
{
    public string Command => "reset";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Resets the selected object to its initial transform.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (!CommandHelpers.TryGetAuthorizedPlayer(sender, out Player? player, out response))
            return false;
        return Plugin.Singleton.Manager.GetOrCreateSession(player!).TryReset(out response);
    }
}

public sealed class GizmoHelpSubCommand : ICommand
{
    public string Command => "help";
    public string[] Aliases => new[] { "?" };
    public string Description => "Shows gizmo command help.";

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        response = CommandHelpers.HelpText;
        return true;
    }
}
