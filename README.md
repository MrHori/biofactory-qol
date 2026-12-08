# Biofactory QoL

Quality of life mods for **Biofactory Playtest** (Unity 6, Mono). Client-side only:
the game assemblies are patched locally, nothing is replaced with custom builds.

Download and install from the [Releases](../../releases) page — `BiofactoryQoL-Script.zip`.

## Features

**Terraforming**

- Extra dig brushes **6×6 / 12×12 / 25×25**, priced by area off the vanilla 3×3.
- Hard rock is diggable and highlighted purple in the brush preview.
- **Ctrl + mouse wheel** changes the area of blocks and cells from **1×1 to 8×8**;
  the camera does not zoom while Ctrl is held.
- Coloured biome floor cells (**Biome Tile 2…8**) are available in the build menu.

**World creation**

- Extra world presets: **Huge**, **Super Huge** and **Hyper** — buttons right under the
  vanilla size selector, plus a memory warning before generation.

**Sandbox mode**

- A checkbox in the new-game screen; the mode belongs to that one save.
- All recipes are free in that world.
- Every terrain block and floor cell is available in the build menu.
- Ore veins and geysers can be placed and erased from the same menu.
- A translucent placement square follows the cursor.

**Camera**

- Zoom 0.5–500 (vanilla 5–15), no clamping to the map edges, normal WASD speed.

**Copy & paste**

- Copy/cut limit raised from 63×63 to 511×511 cells.
- The clipboard is saved to `clipboard.bin` and survives restarts; **Ctrl+V** pastes it.
- **Blueprints** panel: last 5 copies, up to 3 favourites, rename, click to paste.

**Interface**

- **Resources** panel: the contents of the global storage, refreshed once a second.
- Inventory buttons **Sort** (merges stacks) and **Clear**.
- **Cursor**: size 0.25×–4× with numeric input, default cursor toggle, cursor from an image
  in `cursor_images` (the Folder button opens exactly that folder), nebula cursor applied
  already in the main menu.
- **Dark codex** theme (Auto / Dark / Light).
- Control hints and key glyphs hidden, `selection-tools` panel hidden.

## Languages

Every string added by the mod is bilingual: Russian when the game locale starts with `ru`,
English otherwise. Game text itself follows the game's own localization.

## Install

1. Close the game.
2. Unpack the release archive.
3. Run `Install.bat` (it can ask for administrator rights — the Steam folder is protected).
4. If the game folder is not found automatically, paste the path to *Biofactory Playtest*.
5. Launch the game through Steam.

The installer backs up the originals as `*.vanilla.bak`, patches the game assemblies and
copies `TerraformToolTiers.dll` next to them.

After a game update or a Steam "verify files" run, install again — Steam overwrites the
patched assemblies.

## Uninstall

Steam → right click the game → Properties → Installed Files → **Verify integrity of game files**,
or restore the `*.vanilla.bak` copies and delete `TerraformToolTiers.dll`.

## Troubleshooting

- Mod log: `%USERPROFILE%\AppData\LocalLow\Bioreactor Studios\Biofactory\TerraformTiers.log`
- Loader errors: `Player.log` in the same folder, search for `[TerraformTiers]`.

## Build from source

```powershell
dotnet build -c Release -p:GameDir="<path>\Biofactory Playtest\Biofactory_Data\Managed"
```

The script installer is built from `src/ScriptInstaller/PatchCore` (net472 + Mono.Cecil).

## What changes compared to vanilla

| | Vanilla | With the mod |
|---|---|---|
| **Terraforming brushes** | 3×3 only | 3×3, **6×6, 12×12, 25×25** |
| **Hard rock** | cannot be dug | diggable, purple preview highlight |
| **Block / cell area** | fixed | **Ctrl + wheel 1×1…8×8** (camera does not zoom) |
| **Copy / cut limit** | 63×63 cells | **511×511 cells** |
| **Camera** | zoom 5–15, clamped to the map | **0.5–500, no clamping** |
| **Floor cells in the menu** | dirt and flesh | also **biome cells 2…8** |
| **World sizes** | 300, 500, 700 | also **1000, 1600, 2000** presets |
| **Sandbox** | — | **per-save mode**: free recipes, all blocks, ores, geysers |
| **Clipboard** | lost on restart | saved to clipboard.bin, **Ctrl+V** pastes |
| **Blueprints** | — | 5 recent + 3 favourites, rename, click to paste |
| **Resources panel** | — | global storage contents |
| **Inventory** | manual | **Sort** and **Clear** buttons |
| **Cursor** | default | custom, size 0.25×–4×, from an image |
| **Codex** | light | dark / light / auto theme |
| **HUD hints** | shown | hidden (glyphs kept) |
