# T-80BV / T-80BVM · Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download the full package v0.2.0](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.2.0/T-80BV-BVM-0.2.0-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T-80BV_BVM/issues)

**Choose the T-80BV and T-80BVM separately.** Compare both vehicles with the original T-80B in the showcase. Missions default to replacing T-80B platoons with the BV. Set the BVM rate to 100 as well to give both variants an equal chance.

The BV pairs a 1G42 day sight with an early, soft thermal image and a commander’s IR searchlight. The BVM adds Sosna-U and Relikt. Press `,` for a view over the turret through the commander’s window. Press `.` to take gun control.

[![T-80BV on the range, open the 4K screenshot](docs/images/t80bv.jpg)](docs/images/t80bv-4k.jpg)

*Select the image for the original 3840 × 2160 screenshot. Tested on Windows x64 with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`.*

## Install

Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) and use the `-full.zip` download above for both first installs and upgrades.

Close GHPC and merge `Mods` into the game’s `Bin` directory. Keep `Mods/T80BV.dll`, `Mods/T80BV/` and `Mods/T80BVM/` together. Remove those three items to uninstall.

The vehicle keys are `T80BV` and `T80BVM`. Both work without any other vehicle mod, including the B3A. Keep both asset folders installed.

## Mission replacement

Run the game once, close it and edit the two sections in `UserData/MelonPreferences.cfg`. Changes apply to newly spawned vehicles. These are the replacement keys.

~~~toml
[T80BV]
"T80B to T80BV" = 100

[T80BVM]
"T80B to T80BVM" = 0
~~~

**One draw per platoon.** Each weight ranges from 0 to 100. If they total less than 100, the remainder keeps the T-80B. Above 100 the two weights are normalized. With both at 100, a group of three T-80Bs becomes either three BVs or three BVMs with equal probability. Other vehicle types, direct spawns and the showcase are unaffected.

## T-80BVM

These settings live under `[T80BVM]`.

| Standard Relikt | Upgraded Relikt |
| :---: | :---: |
| [![Standard Relikt](docs/images/bvm-standard.jpg)](docs/images/bvm-standard.jpg) | [![Upgraded Relikt](docs/images/bvm-kit.jpg)](docs/images/bvm-kit.jpg) |

### Crew stations

- **Observation** · Press the main keyboard comma `,` to enter or leave the forward window. Looking around turns the cupola independently. Use `T` for day or image intensification. Only the gunner has thermal imaging.
- **Gun control** · With the main gun selected, press period `.` to take control. Green confirms you can range, traverse and fire. Press again to hand back control. Amber means observation and red signals an unavailable handover. Changing channel keeps control. Leaving the window releases it. Bind `"Commander Sight Key"` and `"Commander Takeover Key"` to different Unity KeyCodes. The defaults are `"Comma"` and `"Period"`. Reserve `T` for the channel switch.
- **Gunner** · The round Sosna-U day optic supports reticle illumination with `I`. Use `T` for thermal imaging and `X` to toggle tracking. A K-10T serves the roof-mounted 12.7 mm NSVT.
- **Instruments** · On narrow screens the amber window shows the ammunition class or loader state. Read the turret bearing at the fixed red index. Zero points along the hull and each tick marks 5°. Wide screens put the bearing dial and speedometer on either side.
- **Languages** · Choose `"EN"`, `"ZH"` or `"RU"` for `"FCS Panel Language"`. The commander follows this setting by default (`"Commander Sight Language" = "FCS"`) or takes its own language. `"FCS Panel Enabled"` and `"Turret Azimuth Enabled"` are independent switches.

| Commander · daylight | Commander · night vision |
| :---: | :---: |
| [![Commander · daylight](docs/images/bvm-command.jpg)](docs/images/bvm-command.jpg) | [![Commander · night vision](docs/images/bvm-night.jpg)](docs/images/bvm-night.jpg) |

| Gunner · day | Gunner · thermal |
| :---: | :---: |
| [![Gunner · day](docs/images/bvm-day.jpg)](docs/images/bvm-day.jpg) | [![Gunner · thermal](docs/images/bvm-thermal.jpg)](docs/images/bvm-thermal.jpg) |

### Ammunition and protection

The 38-round preset includes one chambered round. Set `"BVM Ammo Mode"` to `"custom"` to assign individual counts in the 12 entries starting with `"BVM Custom "`. Use nonnegative integers totaling 1–38. The BV retains its own loadout.

| Preset | Default | Count | Choices |
| --- | --- | ---: | --- |
| `"BVM Preset APFSDS"` | 3BM60 | 18 | 3BM60, 3BM59, 3BM46, 3BM42-2, 3BM42 |
| `"BVM Preset HEAT"` | 3BK29M | 8 | 3BK18M, 3BK29M |
| `"BVM Preset HE"` | 3OF26 | 8 | 3OF26, 3OF26EDKV, 3OF82 |
| `"BVM Preset ATGM"` | 9M119M1 | 4 | 9M119M, 9M119M1 |

`"Upgraded Relikt" = false` selects the standard kit. Set it to `true` to switch the exterior, reactive elements and screens together. Four smoke launchers sit on each side. The wet rack and 13 fuel components follow the BVM model. In-game composite ratings are 500 KE / 700 CE on the hull and 600 KE / 700 CE on the turret.

KARE adapted the Sosna-U reticles from MAR1989’s BLK files.

## T-80BV

The following settings remain in `[T80BV]`.

| Key | Default | Behavior |
| --- | --- | --- |
| `"T80B to T80BV"` | 100 | BV platoon weight. Zero both weights to keep all stock T-80Bs |
| `ThermalHeight` | 180 | Vertical thermal pixels. At 16∶9, 180 gives 320 × 180, 360 gives 640 × 360, and 720 gives 1280 × 720. Enter 0 for screen resolution. Values from 90 to 4320 are capped at screen height. Other integers revert to 180 |
| `"Ammo Mode"` | "preset" | Select one type per category, or set "custom" to specify individual quantities |

### Stabilized thermal view and turret fit

- The IR searchlight now has a single hit surface that follows the housing. A round passing through it no longer strikes the old cover and internal reflector as well.
- The thermal sight follows the stabilized day sight without extra driving shake or blur. Both sights now render scenery from the final camera position to prevent flicker while traversing.
- Both channels retain nine zoom steps. The thermal view keeps both polarities and its original soft image. Set `ThermalHeight` under `[T80BV]` to 180 (default), 360, 720 or 0 for screen resolution. Commander night vision and the IR lamp remain independent.
- Corrected the turret pivot to close the gap above the ring during traverse. Hit surfaces now follow the hull, turret, mantlet, barrel and tracks. Composite ratings remain 500 KE / 700 CE for the hull and 600 KE / 700 CE for the turret.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

### Crew stations

- **Commander**. Enter the commander's head view at night and switch to night vision. Use the game's illumination control or the lights submenu to operate the infrared searchlight next to the gun. Its beam follows the gun in elevation and the turret in traverse. Looking around independently does not steer it. The AI can take over the lamps when you hand the vehicle back.
- **Gunner**. Use the night sight action to switch between the 1G42 day view and a thermal channel with reversible polarity. The lamp switch is retained across sight changes. Its light and luminous filter are visible through image intensifiers. They stay dark in the unaided and thermal views. Convoy lights, headlamps and the searchlight are separate circuits.
- **Roof station**. Cycle weapons to use the 12.7 mm NSVT through its K-10T reflex sight. The coaxial weapon remains a PKT. The two banks of four smoke tubes use the stock smoke action, four grenades per salvo.

The 1A33 collection does not explicitly label any drawing as thermal. The day reticle uses `1g42_realistic_1A33.blk`. The thermal reticle uses linework from `1g42_realistic_withAC_NOFOV.blk`. GHPC renders the thermal scene. Reticle lines and readouts remain independent of scene resolution.

| Thermal, wide field | Thermal, maximum zoom |
| :---: | :---: |
| [![Thermal, wide field](docs/images/thermal-wide.jpg)](docs/images/thermal-wide.jpg) | [![Thermal, maximum zoom](docs/images/thermal-zoom.jpg)](docs/images/thermal-zoom.jpg) |

The thermal view starts at 180 lines. Zoom and image resolution are independent.

### Main gun

| Preset key | Count | Default and alternatives |
| --- | ---: | --- |
| `"Preset APFSDS"` | 18 | **3BM42**, 3BM32, 3BM26, 3BM22 |
| `"Preset HEAT"` | 8 | **3BK18M**, 3BK21B, 3BK25, 3BK29 |
| `"Preset HE"` | 8 | **3OF26** |
| `"Preset ATGM"` | 4 | **9M112M**, 9M112 |

For custom loads, edit the eleven existing `"Custom …"` quantities. Set unwanted rounds to 0. Quantities must be nonnegative integers totaling 1–38, including the chambered round. Invalid totals fall back to the presets. Up to 28 rounds are allocated to the loader and 10 to reserve. Select the main gun and use `T-80BV · Ammo` in the vehicle menu to queue another round. The submenu hides during replenishment and while using another weapon. The green indicator below the sight lights up once loaded.

Seven round types use the game's own definitions. 3BM42, 3BK21B, 3BK25 and 3BK29 use adapted game profiles and related visuals. All armor and ammunition values are for gameplay.

### Vehicle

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

The build reads GHPC and MelonLoader references from that folder and writes `Staging/Mods/T80BV.dll`. Install the matching [full ZIP](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.2.0/T-80BV-BVM-0.2.0-full.zip) for meshes and textures, then replace the DLL in `Bin/Mods`. GitHub source archives contain the build inputs only.

An unofficial GHPC mod by KARE. Game and third-party assets belong to their respective owners.
