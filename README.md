# ArmoredCore4NO

Armored Core 4 / For Answer **NEXT** integration mod for **Nuclear Option** (BepInEx 5).

## Features
- **Full AC4 NEXT Assembly & Garage (`F8` / `Home`)**: Swap Head, Core, Arms, Legs, Boosters, Arm Weapons, Back Units, Shoulder Units, Stabilizers, FRS tuning, and paint schemes.
- **AC4 Movement & Combat**: Boost Glide (`G`), 4-way Quick Boost (`Shift`) with 2nd-Stage boost, Overed Boost (`B`), Assault Armor (`X`), vertical flight (`Space`), and 3D building/terrain collision.
- **FCS Lock-On & Weapons**: Dual-arm (`LMB` / `RMB`), back (`Q`/`1`, `E`/`2`), and shoulder (`R`/`3`) weapons with AC4 SFX/VFX, faction-aware FCS targeting, Nuclear Option `Unit` killfeed integration, and base capture presence.

## Controls
- `F8` / `Home` — Open / Close AC4 Garage
- `F9` / `Insert` — Deploy / Board / Dismount NEXT
- `W A S D` — Move / Strafe
- `Space` — Ascend / Jump Boosters
- `Shift` — Quick Boost (tap in movement direction)
- `G` — Toggle Boost Glide
- `B` — Toggle Overed Boost
- `X` — Assault Armor Discharge
- `LMB` / `RMB` — Fire Right / Left Arm Weapon
- `Q` (`1`) / `E` (`2`) — Fire Right / Left Back Weapon
- `R` (`3`) — Trigger Shoulder Unit

## Building from Source
Requires **.NET SDK** (`netstandard2.1`) and **Nuclear Option** with **BepInEx 5** installed.

1. Update `<NoGameDir>` in `ArmoredCore4NO.csproj` if Nuclear Option is installed outside the default Steam path (`C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option`).
2. Build in Release mode:
   ```powershell
   dotnet build ArmoredCore4NO.csproj -c Release
   ```
   The `.csproj` `DeployPlugin` target automatically copies `ArmoredCore4NO.dll` to `<NoGameDir>\BepInEx\plugins\ArmoredCore4NO\`.
3. Place the exported `Assets\` folder alongside `ArmoredCore4NO.dll` inside `BepInEx\plugins\ArmoredCore4NO\` (generated from your own AC4/ACFA game files using `tools/export_ac4_pack.py`).

## Repository Structure
- `src/` — C# BepInEx plugin source (`AC4Plugin`, `AC4Session`, `AC4Motor`, `AC4Animator`, `AC4Assembler`, `AC4FCS`, `AC4Weapons`, `AC4VfxBank`, `AC4HUD`, `AC4GarageUI`, etc.)
- `tools/` — Asset extraction and FLVER mesh repair scripts (`export_ac4_pack.py`, `fix_acfa_flver_meshes.py`)
- `ArmoredCore4NO.csproj` — .NET project file

## Credits & Acknowledgments
- **FromSoftware** — Creators of *Armored Core 4* and *Armored Core: For Answer* (NEXT designs, parts, animations, VFX, and audio).
- **Shockfront Studios** — Creators of *Nuclear Option*.
- **BepInEx & Harmony** — Runtime plugin loader and patching framework.

## License & Third-Party Assets
- **Mod Source Code (`src/`, `tools/`, `ArmoredCore4NO.csproj`):** Licensed under the [MIT License](LICENSE) — free to use, modify, and share for non-commercial or open-source modding with attribution.
- **Game Assets & Binaries (Excluded from Repo):** *Armored Core 4 / For Answer* meshes, textures, animations, and audio remain the copyrighted property of **FromSoftware**. *Nuclear Option* assemblies and assets remain the property of **Shockfront Studios**.
- This repository intentionally excludes `Assets/` and compiled game/mod DLLs via `.gitignore`. Users should extract assets from their own copy of the game using `tools/export_ac4_pack.py`. This is an unofficial, non-commercial fan project.


