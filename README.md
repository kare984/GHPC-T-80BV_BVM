# T-80BV / T-80BVM / T-80BVRM · Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download the full package v0.3.3](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.3.3/T-80BV-BVM-0.3.3-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T-80BV_BVM/issues)

**v0.3.3**

- Each vehicle gets fitted netting, a wrapped barrel and a weathered winter finish. The BVM has separate cuts for its two armor kits.
- When a reactive block goes off, netting over that block tears and darkens. The damage stays on that vehicle through changes of view and season.
- The reinforced BVM net folds over the side bins and the BVRM rear panel uses the existing loop. Loose edges and tabs sway as the vehicle moves, turns and brakes. Torn panels keep moving around their remaining ties.

Compare the three tanks in the showcase or replace stock T-80Bs by platoon. Only BV replacement is enabled by default. To try the BVRM, spawn `T80BVRM` or set its weight to 100 and both other weights to 0.

The BV retains early gunner thermals. The BVM offers Sosna-U and two Relikt options. The BVRM has its own 1G46 reticles and a thermal view at both crew stations. All three have weathered finishes. If GHPC detaches the turret, its exterior and gun now follow it in missions and in the after-action review.

[![Open the 4K range image of the T-80BVRM](docs/images/bvrm.jpg)](docs/images/bvrm-4k.jpg)

*Select the image for the original 3840 × 2160 screenshot. Tested on Windows x64 with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`.*

## Install

Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) and use the `-full.zip` download above for both first installs and upgrades.

Close GHPC and merge `Mods` into the game’s `Bin` directory. Keep `Mods/T80BV.dll`, `Mods/T80BV/`, `Mods/T80BVM/` and `Mods/T80BVRM/` together. Remove these four items to uninstall.

Use `T80BV`, `T80BVM` and `T80BVRM` for direct spawns. Keep all three asset folders installed. The pack works independently of the B3A and other vehicle mods.

## Mission replacement

Run the game once, close it and edit the three sections in `UserData/MelonPreferences.cfg`. Changes apply to newly spawned vehicles. These are the replacement keys.

~~~toml
[T80BV]
"T80B to T80BV" = 100

[T80BVM]
"T80B to T80BVM" = 0

[T80BVRM]
"T80B to T80BVRM" = 0
~~~

**One draw per platoon.** Each weight ranges from 0 to 100. If the total is below 100, the remainder keeps the T-80B. Above 100 the weights are normalized. With all three set to 100, a platoon gets a single variant with an equal chance of each. Other vehicle types, direct spawns and the showcase are unaffected.

## Paint and seasonal netting

![Summer, autumn and winter nets fitted to the T-80BV, T-80BVM and T-80BVRM](docs/images/seasonal-bv.jpg)

After the first launch, close GHPC before editing `UserData/MelonPreferences.cfg`. Set each tank separately under `[T80BV]`, `[T80BVM]` or `[T80BVRM]`.

| Setting | Default | Effect |
| --- | --- | --- |
| `Appearance Season` | `"Auto"` | Follow the scene or use `"Summer"` for spring and summer, `"Autumn"` for dry leaves or `"Winter"` for snow. |
| `Summer Camouflage Net`, `Autumn Camouflage Net`, `Winter Camouflage Net` | `true` each | Set the corresponding season to `false` to stow the net. |
| `Barrel Net` | `true` | Include the main gun wrap when the net is fitted. |
| `Winter Paint` | `true` | Use worn white camouflage in winter. The net has a separate switch. |

The nets are cosmetic. They add no hit surfaces or armor. Install the full package to include the new paint files.

## T-80BVRM

Press comma to enter the commander’s window and observe before taking control of a weapon. Both crew stations offer day and thermal views. The gunner has dedicated 1G46 reticles, a stabilized sight and variable zoom. Track targets manually.

| Key | Commander action |
| --- | --- |
| `,` | Enter or leave the window. The cupola follows the view. Entering leaves the main gun under its previous control. |
| `T` | Switch between daylight and thermal while retaining the current mode. |
| `.` | Take or release main gun control. Select the main gun and check the takeover lamp before firing. |
| `/` | Toggle the stabilized 12.7 mm NSVT in the window. This mode and main gun takeover are mutually exclusive. |

Under `[T80BVRM]`, the defaults for `"Commander Sight Key"`, `"Commander Takeover Key"` and `"Commander NSVT Key"` are `"Comma"`, `"Period"` and `"Slash"`. Choose three distinct Unity KeyCodes when rebinding. With `"Commander NSVT AI" = true`, the commander can use the NSVT outside the window against spotted enemy infantry, trucks and personnel carriers in clear view. Observation, manual NSVT control and main gun takeover all suspend automatic fire. Set this option to `false` for manual control only.

### Arena-M and laser warning

| Gunner view after a right launch, 28 left | Commander view after a left launch, 27 left |
| :---: | :---: |
| [![Four rounds remain on the right](docs/images/bvrm-right.jpg)](docs/images/bvrm-right.jpg) | [![Four rounds remain on each side](docs/images/bvrm-left.jpg)](docs/images/bvrm-left.jpg) |

- **Left instrument.** The arrow points along the turret. Green lights show usable rounds at 29 fixed positions grouped by launch direction. A fired position turns amber for 1.5 seconds and then goes dark. Each launch spends one round even if the intercept fails. Damaged positions also drop out of the count. Read the remaining rounds in each sector and the total in the counter window. Blank sectors have no launchers. Coverage depends on the incoming round and your settings.
- **Right instrument.** Red lamps indicate laser sources relative to the front of the hull. The multi-source lamp lights for concurrent sources. Warnings last about four seconds. The game smoke command fires two successive salvos of four.
- **Settings.** `"Arena Panel Enabled"` controls the gauge. `"Arena Enabled"` turns the system on or off. Under `[T80BVRM]`, set `"Arena Speed Mode"` to `"Range"` for one speed interval or `"Bands"` for three probability bands. `"Laser Warning Enabled"` and `"Laser Warning Sound"` control the receiver and its sound. Use `ZH`, `EN` or `RU` for Chinese, English or Russian. Set the commander, Arena or warning language to `FCS` to follow the instrument language.

### Ammunition and protection

The BVRM offers the same 12 rounds as the BVM below. The default load includes 18 × 3BM60, 8 × 3BK29M, 8 × 3OF26 and 4 × 9M119M1, totaling 38 including the chambered round. Configure the BVRM independently under `[T80BVRM]` with `"BVRM Ammo Mode"`, `"BVRM Preset APFSDS"`, `"BVRM Custom 3BM60"` and the other `BVRM` entries. Set `"BVRM Ammo Mode" = "custom"` for a total of 1–38 rounds.

The BVRM uses its own interior, hit surfaces and fixed Relikt layout. Hull and turret composite ratings match the BV and BVM in game. The BVM upgrade option affects the BVM only.

| Arena-M sockets | Empty socket after use |
| :---: | :---: |
| [![Arena-M sockets](docs/images/bvrm-rack.jpg)](docs/images/bvrm-rack.jpg) | [![Empty socket after use](docs/images/bvrm-used.jpg)](docs/images/bvrm-used.jpg) |

| Relikt and curtain after a hit | Hull tail lights |
| :---: | :---: |
| [![Relikt and curtain after a hit](docs/images/bvrm-curtain.jpg)](docs/images/bvrm-curtain.jpg) | [![Hull tail lights](docs/images/bvrm-rear.jpg)](docs/images/bvrm-rear.jpg) |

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

[![T-80BV](docs/images/t80bv.jpg)](docs/images/t80bv-4k.jpg)

The following settings remain in `[T80BV]`.

| Key | Default | Behavior |
| --- | --- | --- |
| `"T80B to T80BV"` | 100 | BV platoon weight. Set all three weights to zero to keep all stock T-80Bs |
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

The build reads GHPC and MelonLoader references from that folder and writes `Staging/Mods/T80BV.dll`. Install the matching [full ZIP](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.3.3/T-80BV-BVM-0.3.3-full.zip) for meshes and textures, then replace the DLL in `Bin/Mods`. GitHub source archives contain the build inputs only.

An unofficial GHPC mod by KARE. Game and third-party assets belong to their respective owners.
