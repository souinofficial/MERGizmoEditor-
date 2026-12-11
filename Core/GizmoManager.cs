using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Permissions;
using LabApi.Features.Wrappers;
using MEC;
using PMERGizmoEditor.Models;
using ProjectMER.Features.Objects;
using ProjectMER.Features.ToolGun;
using UnityEngine;
using UserSettings.ServerSpecific;

namespace PMERGizmoEditor.Core;

/// <summary>
/// Central coordinator for all active gizmo editing sessions, keybinds, and coroutine ticks.
/// </summary>
public sealed class GizmoManager
{
    private readonly Config _config;
    private readonly Dictionary<Player, GizmoSession> _sessions = new();
    private CoroutineHandle _tickHandle;

    private int IdGroupHeader => _config.ServerSettingBaseId;
    private int IdKeyToggle => _config.ServerSettingBaseId + 1;
    private int IdKeyGrab => _config.ServerSettingBaseId + 2;
    private int IdKeyCycleMode => _config.ServerSettingBaseId + 3;
    private int IdKeyCycleSpace => _config.ServerSettingBaseId + 4;
    private int IdKeyUndo => _config.ServerSettingBaseId + 5;
    private int IdDropSnap => _config.ServerSettingBaseId + 6;

    private static readonly string[] SnapOptions = { "0 (Free)", "0.05", "0.1", "0.25", "0.5", "1.0" };
    private static readonly float[] SnapValues = { 0f, 0.05f, 0.1f, 0.25f, 0.5f, 1.0f };

    public GizmoManager(Config config)
    {
        _config = config;
    }

    public void Start()
    {
        if (!_tickHandle.IsRunning)
            _tickHandle = Timing.RunCoroutine(TickLoop());

        ServerSpecificSettingsSync.ServerOnSettingValueReceived += OnServerSpecificSettingReceived;
        EnsureServerSpecificSettingsRegistered();
    }

    public void Stop()
    {
        if (_tickHandle.IsRunning)
            Timing.KillCoroutines(_tickHandle);

        ServerSpecificSettingsSync.ServerOnSettingValueReceived -= OnServerSpecificSettingReceived;
        ClearAllSessions();
    }

    public void ClearAllSessions()
    {
        foreach (GizmoSession session in _sessions.Values)
            session.Cleanup();
        _sessions.Clear();
        GizmoVisuals.InteractableLookup.Clear();
    }

    public void RemovePlayer(Player player)
    {
        if (_sessions.TryGetValue(player, out GizmoSession session))
        {
            session.Cleanup();
            _sessions.Remove(player);
        }
    }

    public bool HasPermission(Player player)
    {
        if (_config.AllowRemoteAdminBypass && player.RemoteAdminAccess)
            return true;

        return !string.IsNullOrWhiteSpace(_config.RequiredPermission) &&
               player.HasAnyPermission(_config.RequiredPermission);
    }

    public GizmoSession GetOrCreateSession(Player player)
    {
        if (!_sessions.TryGetValue(player, out GizmoSession session))
        {
            session = new GizmoSession(player, _config);
            _sessions[player] = session;
        }
        return session;
    }

    public bool TryGetSession(Player player, out GizmoSession? session)
    {
        return _sessions.TryGetValue(player, out session);
    }

    public bool ToggleGizmo(Player player, out string message)
    {
        GizmoSession session = GetOrCreateSession(player);
        if (session.IsEnabled)
        {
            session.Cleanup();
            message = "PMER Gizmo disabled.";
            return true;
        }

        if (!session.TryResolveSelectedObject(out _))
        {
            if (ToolGunHandler.TryGetMapObject(player, out MapEditorObject lookedAt) && lookedAt != null)
            {
                ToolGunHandler.SelectObject(player, lookedAt);
                session.SelectedObjectId = lookedAt.Id;
            }
        }

        EnsureServerSpecificSettingsRegistered();
        if (player.ReferenceHub != null)
            ServerSpecificSettingsSync.SendToPlayer(player.ReferenceHub);

        session.IsEnabled = true;
        message = session.TryResolveSelectedObject(out MapEditorObject? obj) && obj != null
            ? $"PMER Gizmo enabled. Selected: {obj.Id} ({obj.Base.GetType().Name})"
            : "PMER Gizmo enabled. Select an object with ToolGun or run '.gizmo select'.";
        return true;
    }

    public bool SelectLookedAtObject(Player player, out string message)
    {
        if (!ToolGunHandler.TryGetMapObject(player, out MapEditorObject lookedAt) || lookedAt == null)
        {
            message = "No ProjectMER object found in your line of sight.";
            return false;
        }

        ToolGunHandler.SelectObject(player, lookedAt);
        GizmoSession session = GetOrCreateSession(player);
        session.SelectedObjectId = lookedAt.Id;
        session.IsEnabled = true;
        message = $"Object selected and Gizmo enabled: {lookedAt.Id} ({lookedAt.Base.GetType().Name})";
        return true;
    }

    public void OnInteractedToy(PlayerInteractedToyEventArgs ev)
    {
        if (!GizmoVisuals.InteractableLookup.TryGetValue(ev.Interactable, out var entry))
            return;

        if (entry.Session.Player != ev.Player)
            return;

        GizmoSession session = entry.Session;
        if (!session.IsEnabled)
            return;

        if (session.IsDragging)
        {
            session.EndDrag(commit: true);
            return;
        }

        if (entry.Axis == GizmoAxis.Center)
        {
            session.CycleMode();
            return;
        }

        session.StartDrag(entry.Axis);
    }

    public void EnsureServerSpecificSettingsRegistered()
    {
        ServerSpecificSettingBase[] existing = ServerSpecificSettingsSync.DefinedSettings ?? Array.Empty<ServerSpecificSettingBase>();
        if (existing.Any(s => s != null && s.SettingId == IdKeyToggle))
            return;

        var list = existing.Where(s => s != null).ToList();
        list.Add(new SSGroupHeader("PMER Gizmo Editor", false, "In-game 3D visual gizmo keybinds"));
        list.Add(new SSKeybindSetting(IdKeyToggle, "Toggle Gizmo Mode", KeyCode.None, true, false, "Enable or disable the 3D gizmo for the selected ProjectMER object", 255));
        list.Add(new SSKeybindSetting(IdKeyGrab, "Grab / Release Axis", KeyCode.None, true, false, "Grabs or releases the currently highlighted gizmo axis", 255));
        list.Add(new SSKeybindSetting(IdKeyCycleMode, "Cycle Mode (Move/Rotate/Scale)", KeyCode.None, true, false, "Cycles the active gizmo transformation mode", 255));
        list.Add(new SSKeybindSetting(IdKeyCycleSpace, "Cycle Space (World/Local)", KeyCode.None, true, false, "Switches between World and Local coordinate space", 255));
        list.Add(new SSKeybindSetting(IdKeyUndo, "Undo", KeyCode.None, true, false, "Undoes the last gizmo transformation", 255));
        list.Add(new SSDropdownSetting(IdDropSnap, "Gizmo Snap Step", SnapOptions, 2, SSDropdownSetting.DropdownEntryType.Regular, "Move/Scale snap step (Rotate uses 150x)", 255, true));

        ServerSpecificSettingsSync.DefinedSettings = list.ToArray();
    }

    private void OnServerSpecificSettingReceived(ReferenceHub hub, ServerSpecificSettingBase setting)
    {
        Player? player = Player.Get(hub);
        if (player == null || !HasPermission(player))
            return;

        if (setting is SSKeybindSetting keybind && keybind.SyncIsPressed)
        {
            if (setting.SettingId == IdKeyToggle)
            {
                ToggleGizmo(player, out string msg);
                player.SendHint($"<size=18><color=#FFD60A>{msg}</color></size>", 2.5f);
            }
            else if (setting.SettingId == IdKeyGrab)
            {
                if (TryGetSession(player, out GizmoSession? session) && session != null && session.IsEnabled)
                {
                    if (session.IsDragging)
                        session.EndDrag(commit: true);
                    else if (session.HoveredAxis == GizmoAxis.Center)
                        session.CycleMode();
                    else if (session.HoveredAxis != GizmoAxis.None)
                        session.StartDrag(session.HoveredAxis);
                }
            }
            else if (setting.SettingId == IdKeyCycleMode)
            {
                if (TryGetSession(player, out GizmoSession? session) && session != null && session.IsEnabled)
                    session.CycleMode();
            }
            else if (setting.SettingId == IdKeyCycleSpace)
            {
                if (TryGetSession(player, out GizmoSession? session) && session != null && session.IsEnabled)
                    session.CycleSpace();
            }
            else if (setting.SettingId == IdKeyUndo)
            {
                if (TryGetSession(player, out GizmoSession? session) && session != null)
                {
                    session.TryUndo(out string msg);
                    player.SendHint($"<size=18><color=#FFD60A>{msg}</color></size>", 2f);
                }
            }
        }
        else if (setting is SSDropdownSetting dropdown && setting.SettingId == IdDropSnap)
        {
            int idx = Mathf.Clamp(dropdown.SyncSelectionIndexValidated, 0, SnapValues.Length - 1);
            float val = SnapValues[idx];
            GizmoSession session = GetOrCreateSession(player);
            session.MoveSnap = val;
            session.ScaleSnap = val;
            session.RotateSnap = val <= 0.0001f ? 0f : val * 150f; // 0.1 -> 15 deg, 0.25 -> 37.5 deg
        }
    }

    private IEnumerator<float> TickLoop()
    {
        while (true)
        {
            try
            {
                foreach (GizmoSession session in _sessions.Values.ToList())
                {
                    if (session.IsEnabled)
                        session.UpdateTick();
                }
            }
            catch (Exception ex)
            {
                LabApi.Features.Console.Logger.Error($"[PMERGizmoEditor] TickLoop error: {ex}");
            }

            yield return Timing.WaitForSeconds(_config.TickInterval);
        }
    }
}
