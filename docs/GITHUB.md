# What to upload to GitHub

## Repo contents (commit these)

Upload everything that is **our own work**:

```
README.md                  project description (English)
LICENSE                    MIT
.gitignore
build.ps1 / apply.ps1      build & install scripts
src/TerraformToolTiers/    mod sources
src/Patcher/               IL patcher for Biofactory.Data.dll
src/PatchTools/            selection limit patcher
src/PatchWorld/            hard rock patcher for Biofactory.World.dll
src/Installer/             one-click installer project
lib/Mono.Cecil.dll         MIT-licensed dependency needed to build
tools/                     alternative byte-patch scripts
dist/TerraformToolTiers.dll  our compiled mod
dist/cursor.png            our cursor art
docs/                      technical notes (TECHNICAL, HARDROCK, GITHUB, README_RU)
```

## Release assets (attach to a GitHub Release, not to the repo)

- `BiofactoryQoL.exe` — self-contained installer (≈38 MB);
- `BiofactoryQoL-Setup.zip` — the same exe plus `README.txt`;
- optional: `biofactory-qol.zip` — full snapshot of sources + dist.

## Never upload

- `Biofactory.Data.dll`, `Biofactory.Tools.dll`, `Biofactory.World.dll` — these are
  game binaries modified by the patchers. Redistributing them is copyright
  infringement; ship the patchers instead and let users patch their own copy.
- Save files, `settings.json`, `Player.log`, `TerraformTiers.log`.
- Anything from `Biofactory_Data/Managed` other than our own `TerraformToolTiers.dll`.

## Repository settings

- **Name:** `biofactory-qol`
- **About (EN):** Quality-of-life mods for Biofactory: terraforming brushes 6×6/12×12/25×25,
  hard rock digging, bigger selection, free camera, inventory buttons, cursor settings.
- **About (RU):** Улучшение качества жизни в Biofactory: кисти 6×6/12×12/25×25, копание
  твёрдого камня, большое выделение, свободная камера, кнопки инвентаря, настройка курсора.
- **Topics:** `biofactory`, `unity`, `mod`, `modding`, `mono`, `qol`,
  `quality-of-life`, `il-patcher`

## Release notes template

**Biofactory QoL 1.1**

- Terraforming: 6×6, 12×12, 25×25 brushes priced by area.
- Hard rock is diggable again and highlighted purple.
- Copy/cut limit: 511×511 cells.
- Camera: zoom 0.5–500, no map-edge clamping.
- Inventory: Sort / Clear buttons.
- Cursor: size slider and “Default cursor” toggle in Settings → General.
- One-click installer (self-contained, no .NET runtime required).
