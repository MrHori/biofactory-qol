## Biofactory QoL 1.2

- **Cursor settings** — size slider **0.25×–4×** with a numeric input, “Default cursor” toggle and **“Cursor from image”** (native Windows file dialog, auto-scaled, hotspot = top-left corner).
- **Nebula cursor** — the purple space cursor is applied already in the main menu (patched `SoftwareCursorSpike.Create`).
- **Blueprint history** — “Blueprints” panel with the last **5** copies and up to **3** favourites, rename with ✎, click an entry to paste.
- **Clipboard persistence** — the copied structure is stored in `clipboard.bin`, survives a restart, and **Ctrl+V** pastes it (the game has no paste hotkey, so the mod provides one).
- **Dark codex** — dark theme for the codex with an *Auto / Dark / Light* switch.
- **Hidden codex recipes** — a toggle that reveals locked recipes **in the codex only** (patched `CodexUnlockRules`); the build menu is untouched.
- Plus everything from 1.1: terraforming brushes 6×6 / 12×12 / 25×25, hard rock digging, 511×511 selection, free camera, inventory Sort/Clear.

### Install (script, no SmartScreen warning)

1. Close the game.
2. Unpack the archive anywhere.
3. Run `Install.bat` and allow the UAC prompt.
4. Launch the game through Steam.

Nothing extra has to be installed — the installer uses the built-in Windows PowerShell 5.1
and .NET Framework, so there is no `.exe` for SmartScreen to complain about.

It patches `Biofactory.Data.dll`, `Biofactory.Tools.dll`, `Biofactory.World.dll`,
`Biofactory.UI.dll` and `Biofactory.Core.dll`, keeps `*.vanilla.bak` backups, then installs
`TerraformToolTiers.dll` and `cursor.png`. Running it twice is safe.

### Uninstall

Steam → Properties → Installed Files → **Verify integrity of game files**, then delete
`TerraformToolTiers.dll`.
