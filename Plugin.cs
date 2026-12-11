using System;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Loader.Features.Plugins;
using PMERGizmoEditor.Core;

namespace PMERGizmoEditor;

/// <summary>
/// LabAPI plugin entry point for PMERGizmoEditor.
/// </summary>
public sealed class Plugin : Plugin<Config>
{
    public static Plugin Singleton { get; private set; } = null!;
    public GizmoManager Manager { get; private set; } = null!;

    public override string Name => "PMERGizmoEditor";
    public override string Description => "In-game 3D visual gizmo and raycast editor for ProjectMER objects.";
    public override string Author => "Fade";
    public override Version Version => new(1, 0, 0);
    public override Version RequiredApiVersion => new(1, 1, 0);

    public override void Enable()
    {
        Singleton = this;
        Manager = new GizmoManager(Config ?? new Config());

        PlayerEvents.Left += OnPlayerLeft;
        PlayerEvents.InteractedToy += OnInteractedToy;
        ServerEvents.RoundRestarted += OnRoundRestarted;

        Manager.Start();
        Logger.Info("PMERGizmoEditor enabled.");
    }

    public override void Disable()
    {
        PlayerEvents.Left -= OnPlayerLeft;
        PlayerEvents.InteractedToy -= OnInteractedToy;
        ServerEvents.RoundRestarted -= OnRoundRestarted;

        Manager?.Stop();
        Logger.Info("PMERGizmoEditor disabled.");
    }

    private void OnPlayerLeft(PlayerLeftEventArgs ev)
    {
        Manager.RemovePlayer(ev.Player);
    }

    private void OnInteractedToy(PlayerInteractedToyEventArgs ev)
    {
        Manager.OnInteractedToy(ev);
    }

    private void OnRoundRestarted()
    {
        Manager.ClearAllSessions();
    }
}
