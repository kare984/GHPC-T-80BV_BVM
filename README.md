# T-80BV · Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download the full package v0.1.3](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.1.3/T-80BV-0.1.3-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T-80BV_BVM/issues)

**This release contains only the T-80BV.** We plan to add the T-80BVM to the same package in a future update.

Select the T-80BV in the vehicle showcase or mission customizer. It has a 1G42 day sight, variable-zoom gunner thermal imaging, commander night vision and a roof-mounted 12.7 mm NSVT with a K-10T sight. The stock T-80B stays in the showcase.

[![T-80BV on the range, open the 4K screenshot](docs/images/t80bv.jpg)](docs/images/t80bv-4k.jpg)

*Select the image for the original 3840 × 2160 screenshot. Tested on Windows x64 with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`.*

## Install

Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) and use the `-full.zip` download above for both first installs and upgrades.

With GHPC closed, merge the package's `Mods` folder into the game's `Bin` directory. Keep `Mods/T80BV.dll`, `Mods/T80BV/mesh_manifest.json`, `Mods/T80BV/Meshes` and `Mods/T80BV/Textures` together. You need the base game and MelonLoader. No other vehicle mod is required.

The showcase retains the stock T-80B and adds a T-80BV. The independent vehicle key for missions is `T80BV`. For missions outside the showcase, the mod can replace incoming `T80B` units. Remove the DLL and its asset folder to uninstall.

## Configure

Start the game once, exit, and edit the existing `[T80BV]` section in `UserData/MelonPreferences.cfg`. Load a fresh mission to get the new vehicle settings. There is no separate settings menu.

| Key | Default | Effect |
| --- | --- | --- |
| `"T80B to T80BV"` | 100 | Replacement percentage. Set to 0 to keep all stock units and retain direct T80BV spawns |
| `ThermalHeight` | 180 | Vertical thermal pixels. At 16∶9, 180 gives 320 × 180, 360 gives 640 × 360, and 720 gives 1280 × 720. Enter 0 for screen resolution. Values from 90 to 4320 are capped at screen height. Other integers revert to 180 |
| `"Ammo Mode"` | "preset" | Select one type per category, or set "custom" to specify individual quantities |

## Stabilized thermal view and turret fit

- The IR searchlight now has a single hit surface that follows the housing. A round passing through it no longer strikes the old cover and internal reflector as well.
- The thermal sight follows the stabilized day sight without extra driving shake or blur. Both sights now render scenery from the final camera position to prevent flicker while traversing.
- Both channels retain nine zoom steps. The thermal view keeps both polarities and its original soft image. Set `ThermalHeight` under `[T80BV]` to 180 (default), 360, 720 or 0 for screen resolution. Commander night vision and the IR lamp remain independent.
- Corrected the turret pivot to close the gap above the ring during traverse. Hit surfaces now follow the hull, turret, mantlet, barrel and tracks. Composite ratings remain 500 KE / 700 CE for the hull and 600 KE / 700 CE for the turret.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

## Crew stations

- **Commander**. Enter the commander's head view at night and switch to night vision. Use the game's illumination control or the lights submenu to operate the infrared searchlight next to the gun. Its beam follows the gun in elevation and the turret in traverse. Looking around independently does not steer it. The AI can take over the lamps when you hand the vehicle back.
- **Gunner**. Use the night sight action to switch between the 1G42 day view and a thermal channel with reversible polarity. The lamp switch is retained across sight changes. Its light and luminous filter are visible through image intensifiers. They stay dark in the unaided and thermal views. Convoy lights, headlamps and the searchlight are separate circuits.
- **Roof station**. Cycle weapons to use the 12.7 mm NSVT through its K-10T reflex sight. The coaxial weapon remains a PKT. The two banks of four smoke tubes use the stock smoke action, four grenades per salvo.

The 1A33 collection does not explicitly label any drawing as thermal. The day reticle uses `1g42_realistic_1A33.blk`. The thermal reticle uses linework from `1g42_realistic_withAC_NOFOV.blk`. GHPC renders the thermal scene. Reticle lines and readouts remain independent of scene resolution.

| Thermal, wide field | Thermal, maximum zoom |
| :---: | :---: |
| [![Thermal, wide field](docs/images/thermal-wide.jpg)](docs/images/thermal-wide.jpg) | [![Thermal, maximum zoom](docs/images/thermal-zoom.jpg)](docs/images/thermal-zoom.jpg) |

The thermal view starts at 180 lines. Zoom and image resolution are independent.

## Main gun

| Preset key | Count | Default and alternatives |
| --- | ---: | --- |
| `"Preset APFSDS"` | 18 | **3BM42**, 3BM32, 3BM26, 3BM22 |
| `"Preset HEAT"` | 8 | **3BK18M**, 3BK21B, 3BK25, 3BK29 |
| `"Preset HE"` | 8 | **3OF26** |
| `"Preset ATGM"` | 4 | **9M112M**, 9M112 |

For custom loads, edit the eleven existing `"Custom …"` quantities. Set unwanted rounds to 0. Quantities must be nonnegative integers totaling 1–38, including the chambered round. Invalid totals fall back to the presets. Up to 28 rounds are allocated to the loader and 10 to reserve. Select the main gun and use `T-80BV · Ammo` in the vehicle menu to queue another round. The submenu hides during replenishment and while using another weapon. The green indicator below the sight lights up once loaded.

Seven round types use the game's own definitions. 3BM42, 3BK21B, 3BK25 and 3BK29 use adapted game profiles and related visuals. All armor and ammunition values are for gameplay.

## Vehicle

The gunner's window has a separate glass finish. The canvas cover is skinned between its fixed turret rim and the moving collar. Seven hull pieces share a 500 KE / 700 CE package and ten turret pieces share 600 KE / 700 CE. The rating applies to the package across a hit path. Exposed areas use local armor. There are 55 hull and 65 turret Kontakt-1 modules. Each can be spent separately. The internal view follows the 13 stock T-80B fuel components and current ammunition supply.

| Gunner’s window | NSVT and K-10T |
| :---: | :---: |
| [![Gunner’s window](docs/images/glass.jpg)](docs/images/glass.jpg) | [![NSVT and K-10T](docs/images/roof.jpg)](docs/images/roof.jpg) |

![X-ray view with Kontakt-1, composite armour and internal components](docs/images/xray.jpg)

## Building from source

Install the .NET 8 SDK. In PowerShell, run the following from the repository root with the path to your game installation.

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

The build reads GHPC and MelonLoader references from that folder and writes `Staging/Mods/T80BV.dll`. Install the matching [full ZIP](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.1.3/T-80BV-0.1.3-full.zip) for meshes and textures, then replace the DLL in `Bin/Mods`. GitHub source archives contain the build inputs only.

An unofficial GHPC mod by KARE. Game and third-party assets belong to their respective owners.
