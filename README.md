# PMERGizmoEditor

An in-game **3D Visual Gizmo & Raycast Editor** for **ProjectMER** (LabAPI).  
Allows map creators and admins to visually **Move**, **Rotate**, and **Scale** ProjectMER objects in-game with 3D axis handles, raycast highlighting, grid snapping, and undo/redo history.

**Author:** Fade  
**Framework:** LabAPI + ProjectMER

---

## Features

- **3D Visual Gizmo:** Spawns non-colliding `X` (Red), `Y` (Green), `Z` (Blue) axis handles, `TextToy` axis labels, and a Center cube around the selected `MapEditorObject`.
- **Auto-Scaling & Orientation:** Automatically scales gizmo size based on object scale and camera distance, and aligns with `Local` or `World` space.
- **Raycast Axis Highlighting:** Highlights the axis you are looking at in bright yellow and displays live coordinates, mode, and snap info in the HUD.
- **Zero-Conflict Controls:**
  - **`E` Key (`InteractableToy`):** Look at any axis tip and press `E` to grab/drag; press `E` again anywhere to release and commit. Look at the white center cube and press `E` to cycle `MOVE → ROTATE → SCALE`.
  - **Server-Specific Keybinds (`ESC → Server Settings → PMER Gizmo Editor`):** Bind custom keys for Toggle Gizmo, Grab/Release, Cycle Mode, Cycle Space, Undo, and Snap Step.
- **Undo / Redo / Reset:** Full transform history stack per editing session.
- **Room-Aware Math:** Automatically converts world-space deltas into room-local coordinates for `MapEditorObject`s inside facility rooms.

---

## Installation

1. Make sure **LabAPI** and **ProjectMER** are installed on your server.
2. Download `PMERGizmoEditor.dll` from Releases (or build from source).
3. Place `PMERGizmoEditor.dll` into:
   ```text
   LabAPI/plugins/global/PMERGizmoEditor.dll
   ```
4. Restart the server.

---

## Commands

Works in both **RemoteAdmin** (`gizmo ...`) and **Client Console** (`.gizmo ...`):

| Command | Description |
| :--- | :--- |
| `gizmo` | Lists all available subcommands |
| `gizmo toggle` | Toggles gizmo mode on/off |
| `gizmo select` | Selects the ProjectMER object you are looking at & enables gizmo |
| `gizmo mode <move\|rotate\|scale>` | Changes transformation mode |
| `gizmo space <world\|local>` | Switches between World and Local axes |
| `gizmo snap <number>` | Sets snap step (`0` = free/smooth) |
| `gizmo grab [x\|y\|z]` | Grabs the highlighted or specified axis |
| `gizmo release` | Releases the grabbed axis and commits |
| `gizmo nudge <x\|y\|z> <value>` | Precisely moves/rotates/scales along an axis |
| `gizmo undo` / `redo` / `reset` | Undo, Redo, or Reset to initial transform |

---

## Building from Source

```bash
dotnet build PMERGizmoEditor.csproj -c Release
```
The compiled DLL will be output to `bin/Release/PMERGizmoEditor.dll`.
