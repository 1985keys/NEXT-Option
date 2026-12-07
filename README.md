# ArmoredCore4NO (NEXT-Option)

Armored Core 4 / For Answer **NEXT** integration mod for **Nuclear Option** (BepInEx 5).

## Features
- **Full AC4 NEXT Assembly, Main Menu Hangar & Garage (`Shift+7`)**: Swap Head, Core, Arms, Legs, FCS, Generator, Boosters, Arm Weapons, Back Units, Shoulder Units, Stabilizers, FRS tuning, NEXT naming, paint palettes, and difficulty (`Easy` / `Normal` / `Hard` / `Raven`) from both the Main Menu and in-mission.
- **Weight, Center of Gravity & EN Physics**: Part weights, stabilizer balancing, EN load/output, and weight ratios actively govern boost speed, agility, aim stability, and Primal Armor rectification.
- **AC4 Movement & Combat**: Boost Glide (`G`), 4-way Quick Boost (`Shift`) with 2nd-Stage boost, 3D crosshair-steered Overed Boost (`B`, scaled to Mach 2), Assault Armor (`X`), periodic/manual Flares (`V` / `C`), and 3D building/terrain collision.
- **Integrated AC4 HUD Plus & Hitmarkers (`F5`)**: Authentic AC4 telemetry HUD (`Plus`, `Classic`, and `Hidden` modes) with target lead pips, Primal Armor rings, radar scope, incoming missile alerts, and crosshair hitmarkers.
- **FCS Magnetism & Unique Weapon Arsenals**: Quadratic high-speed lead prediction, subtle gunshot & beam magnetism, Kojima/Plasma/Energy/Ballistic VFX, unlocked `onceCnt` salvos, and per-weapon cooldown/fire-rate/damage profiles.
- **AI Combat, Enemy NEXTs & Multiplayer Sync**: Enemy NEXT encounters (capped at 3 active with async spawn streaming and capped missile salvos), full faction targeting by friendly/enemy aircraft, ground/naval units, Aces High compatibility, and pause Free Cam photo mode with automatic particle cleanup and seamless resume.

## Controls
- `Shift+7` — Open / Close AC4 Garage & Hangar
- `Shift+8` — Deploy / Board / Dismount NEXT
- `F5` — Cycle HUD Mode (`AC4 HUD Plus` -> `Classic` -> `Hidden`)
- `W A S D` — Move / Strafe
- `Space` — Ascend / Jump Boosters
- `Shift` — Quick Boost (tap in movement direction)
- `G` — Toggle Boost Glide
- `B` — Toggle Overed Boost (steers along crosshair)
- `X` — Assault Armor Discharge
- `V` — Deploy Flares (`C` to toggle Auto-Flares)
- `K` — Unstuck NEXT
- `LMB` / `RMB` — Fire Right / Left Arm Weapon
- `Q` (`1`) / `E` (`2`) — Fire Right / Left Back Weapon
- `R` (`3`) — Trigger Shoulder Unit

## Installation (Release ZIP)
Extract `NEXT-Option-v0.2.0.zip` directly into your Nuclear Option game folder so that `BepInEx\plugins\ArmoredCore4NO\ArmoredCore4NO.dll` and `BepInEx\plugins\ArmoredCore4NO\Assets\` sit inside your `Nuclear Option` directory.

## Building from Source
Requires **.NET SDK** (`netstandard2.1`) and **Nuclear Option** with **BepInEx 5** installed.

1. Update `<NoGameDir>` in `ArmoredCore4NO.csproj` if Nuclear Option is installed outside the default Steam path (`C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option`).
2. Build in Release mode:
   ```powershell
   dotnet build ArmoredCore4NO.csproj -c Release
   ```
   The `.csproj` `DeployPlugin` target automatically copies `ArmoredCore4NO.dll` to `<NoGameDir>\BepInEx\plugins\ArmoredCore4NO\`.
3. Copy the `Assets\` folder from this repository alongside `ArmoredCore4NO.dll` inside `BepInEx\plugins\ArmoredCore4NO\`.

## Repository Structure
- `src/` — C# BepInEx plugin source (`AC4Plugin`, `AC4Session`, `AC4Motor`, `AC4Animator`, `AC4Assembler`, `AC4FCS`, `AC4Weapons`, `AC4VfxBank`, `AC4HUD`, `AC4GarageUI`, etc.)
- `Assets/` — Converted AC4/ACFA meshes, textures, animations, audio, and catalog data
- `tools/` — Asset extraction and FLVER mesh repair scripts (`export_ac4_pack.py`, `fix_acfa_flver_meshes.py`)
- `ArmoredCore4NO.csproj` — .NET project file

## Credits & Acknowledgments
- **FromSoftware** — Creators of *Armored Core 4* and *Armored Core: For Answer* (NEXT designs, parts, animations, VFX, and audio).
- **Shockfront Studios** — Creators of *Nuclear Option*.
- **BepInEx & Harmony** — Runtime plugin loader and patching framework.

## License & Third-Party Assets
- **Mod Source Code (`src/`, `tools/`, `ArmoredCore4NO.csproj`):** Licensed under the [MIT License](LICENSE) — free to use, modify, and share for non-commercial or open-source modding with attribution.
- **Game Assets (`Assets/`):** *Armored Core 4 / For Answer* meshes, textures, animations, and audio remain the copyrighted property of **FromSoftware**. *Nuclear Option* assemblies and assets remain the property of **Shockfront Studios**. This is an unofficial, non-commercial fan project.


