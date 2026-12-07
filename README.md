# Biofactory QoL — Quality of Life mods

Client-side modifications for **Biofactory Playtest** (Unity 6, Mono).
Nothing here rebuilds the game: the mod runs in memory, and the game's own assemblies
are patched locally by the included tools (see [Install](#install)).

## Features

| Mod | What it does |
|---|---|
| **Terraforming 6×6 / 12×12 / 25×25** | three new dig brushes, priced by area off the vanilla 3×3 (8+4, 32+16, 139+69) |
| **Hard rock terraform** | hard rock becomes diggable and is highlighted purple in the brush preview |
| **Bigger selection** | copy/cut limit raised from 63×63 to 511×511 cells |
| **Free camera** | zoom 0.5–500 (vanilla 5–15), no clamping to the map edges, normal WASD speed |
| **Inventory buttons** | “Sort” (merges stacks, closes gaps) and “Clear” |
| **Cursor settings** | size slider **0.25×–4×** with numeric input, “Default cursor” toggle and **“Cursor from image”** (native Windows file dialog, auto-scaled, hotspot = top-left) |
| **Custom cursor** | nebula-textured cursor, applied already in the main menu (patched `SoftwareCursorSpike.Create`) |
| **Blueprint history** | “Blueprints” panel: last **5** copies + up to **3** favourites, rename with ✎, click to paste |
| **Clipboard persistence** | copied structure is saved to `clipboard.bin` and survives restarts; **Ctrl+V** pastes it |
| **Dark codex** | dark theme for the codex with Auto / Dark / Light switch |
| **Hidden codex recipes** | toggle that makes locked recipes visible in the codex only (patched `CodexUnlockRules`) |
| **Cleaner HUD** | control hints and key glyphs hidden, icons kept |

All user-visible text follows the game language (English / Russian).

## Install

### One-click (recommended)

1. Close the game.
2. Download `BiofactoryQoL.exe` from the [Releases](../../releases) tab.
3. Run it, allow the UAC prompt if Windows asks (it writes into the Steam folder).
4. If the game folder is not found automatically, paste the path to *Biofactory Playtest*.
5. Launch the game through Steam.

The installer:

- finds the game via the Steam registry / `libraryfolders.vdf` / common paths;
- backs up the originals as `*.vanilla.bak`;
- patches `Biofactory.Data.dll` (mod loader), `Biofactory.Tools.dll` (selection limit + clipboard),
  `Biofactory.World.dll` (hard rock), `Biofactory.UI.dll` (codex unlock rules) and
  `Biofactory.Core.dll` (early mod load so the cursor is themed in the menu);
- drops `TerraformToolTiers.dll` into `Biofactory_Data\Managed`;
- drops `cursor.png` into `%USERPROFILE%\AppData\LocalLow\Bioreactor Studios\Biofactory`.

### Windows SmartScreen

The installer is **not code-signed**, so Windows may show *"Windows protected your PC"*
("Unknown publisher"). This is expected for a free fan-made tool — it does not mean the
file is harmful. To run it:

1. Click **More info** → **Run anyway**; or
2. Remove the download mark first: right-click the `.exe` → **Properties** →
   tick **Unblock** → **OK**. After that SmartScreen does not appear at all.

Verify the download if you want (PowerShell):

```powershell
Get-FileHash .\BiofactoryQoL.exe -Algorithm SHA256
# FF78CE687B1BD341B588F6AB6473A3D8DCC38B2AAB61089DBB93727CF80CA85D
```

### From source

Requires .NET SDK 8+ and a legitimate copy of the game.

```powershell
.\build.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Biofactory Playtest\Biofactory_Data\Managed"
.\apply.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Biofactory Playtest"
```

### Manual

```text
Biofactory_Data\Managed\Biofactory.Data.dll    <- patched by Patcher.exe (mod loader)
Biofactory_Data\Managed\Biofactory.Tools.dll   <- patched by PatchTools.exe (selection limit)
Biofactory_Data\Managed\Biofactory.World.dll   <- patched by PatchWorld.exe (hard rock)
Biofactory_Data\Managed\TerraformToolTiers.dll <- the mod itself (dist\)
%USERPROFILE%\AppData\LocalLow\Bioreactor Studios\Biofactory\cursor.png
```

## Settings

*Settings → General* gets two extra rows:

- **Cursor size** — 0.5× … 2.0×, step 0.05;
- **Default cursor** — switches back to the stock cursor.

Values are stored in the game's own `settings.json`
(`qol.cursorSize`, `qol.cursorDefault`) and applied immediately.

## Uninstall

Steam → right-click the game → *Properties* → *Installed Files* → **Verify integrity
of game files**, then delete `TerraformToolTiers.dll`. Saves and settings are untouched.

## Build

`build.ps1` builds three projects from `src/`:

- `TerraformToolTiers` — the mod itself (netstandard2.1, references the game assemblies);
- `Patcher` — injects the mod loader call into `DataRegistryManager.Awake` (Mono.Cecil);
- `PatchTools` — rewrites the selection limit constant in `CopyToolSystem.UpdateSelecting`.

`src/PatchWorld` patches `Biofactory.World.dll` for hard rock and is embedded into the
installer build (`src/Installer`).

## Repository layout

```
src/TerraformToolTiers   mod sources (Host.cs, UiExtra.cs, Icons.cs)
src/Patcher              IL patcher for Biofactory.Data.dll
src/PatchTools           selection limit patcher
src/PatchWorld           hard rock patcher for Biofactory.World.dll
src/Installer            one-click installer (self-contained win-x64 exe)
tools/                   alternative one-byte patch scripts (no build required)
dist/                    prebuilt TerraformToolTiers.dll and cursor.png
docs/                    technical notes, hard rock analysis, GitHub notes
```

## Important

- No game files are redistributed: every patch is applied to *your own* installation,
  which keeps the release free of Bioreactor Studios' binaries.
- Single-player only.
- After a game update the patched DLLs are overwritten — run the installer again.
- “Clear” in the inventory **deletes** items, it does not move them to storage.
- The mod is version-sensitive: `Patcher` targets a specific `DataRegistryManager.Awake`
  and will refuse to patch an unknown build.

## License

MIT for this repository's code — see [LICENSE](LICENSE).
Biofactory and its assets belong to Bioreactor Studios.
