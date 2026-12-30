# T-80BV / T-80BVM / T-80BVRM

[English](README.md) · [简体中文](README.zh-CN.md) · [Releases](https://github.com/kare984/GHPC-T-80BV_BVM/releases)

## v0.3.3

- 三款车各有专属伪装网、炮管网套与磨损冬漆。T-80BVM 两种装甲套件分别裁网。
- 爆反动作时，覆盖对应区域的网片会撕裂、焦黑。切换视角或季节后仍保留这辆车的破口。
- 挂点改为带底座的绳扣。加强型 BVM 的侧网沿储物箱上沿折下，BVRM 尾网系在原有挂环上。车动、转向、刹车时网边和碎布会摆动，受损后剩下的网片也会动。

- Each vehicle gets fitted netting, a wrapped barrel and a weathered winter finish. The BVM has separate cuts for its two armor kits.
- When a reactive block goes off, netting over that block tears and darkens. The damage stays on that vehicle through changes of view and season.
- The reinforced BVM net folds over the side bins and the BVRM rear panel uses the existing loop. Loose edges and tabs sway as the vehicle moves, turns and brakes. Torn panels keep moving around their remaining ties.

## v0.3.2

- T-80BVRM 的车长热像和舱外夜视各用独立视角。退出车长窗时，舱外夜视恢复原有视野。
- 在 BVRM 车长窗内按 / 操作 NSVT，再按游戏测距键。距离和机枪余弹分开显示，主炮保留原读数。自动操作时，机枪会先确认测距命中了当前目标。
- 修正切换 PKT 并列机枪时仍沿用主炮弹种的问题。切回主炮后，瞄具会重新读取当前炮弹。
- 多辆车同时出场时，各车错开检查模型的时间。观察、射击和查看内构时，游戏只复查本次重新启用的那组碰撞体。
- 弹药模型被游戏回收再用时会解除原车的隐藏状态。装甲、配弹、伤害和原有配置保持不变。

- The T-80BVRM commander now has a separate thermal view. Leaving the commander’s window restores the original field of view for exterior night vision.
- In the BVRM commander’s window, press / for the NSVT and use the game’s rangefinder control. Range and ammunition appear separately. The main gun keeps its previous reading. The AI checks that the range came from its current target.
- The sight now follows the PKT feed when you switch to the coaxial machine gun and resumes using the loaded round when you switch back.
- Vehicles now stagger periodic model checks. When a sight, shot or inspection activates a group of colliders, only that group needs a fresh check.
- Reused ammunition models shed the previous vehicle’s visibility settings. Armor, loadouts, damage and preferences are unchanged.

## v0.3.1

- T-80BVRM 的 29 枚竞技场 M 拦截弹逐孔对位。端盖沿用 B3A 的尺寸，弹体适配两种槽深。发射后对应的孔位露空，仪表按方向扣减余弹。
- 炮塔正面的九片橡胶挡板和压条分别跟随各自的化石爆反。触发哪一块，哪一片就随之脱落，战后回放也会显示。
- BVRM 的车队灯只控制车体前后四盏标志灯。左右尾灯各自对准灯座，清除炮塔上悬空的编号牌和红光，保留原有普通大灯。端盖沿用炮塔漆面，车身和端盖的热像亮度跟随车辆状态。
- 三款 T-80 的烟雾弹从各自管口沿管轴发射。两组各四发，保留游戏原有初速和车辆运动影响。
- 车辆行驶和转塔时，在游戏处理弹丸前同步受击模型，修复命中位置滞后一帧的问题。装甲参数、伤害规则和配弹保持不变。

- All 29 Arena-M rounds now sit in their own launcher openings on the T-80BVRM. The caps use B3A dimensions and the bodies fit two socket depths. A launch leaves the correct socket empty and the panel tracks ammunition by sector.
- Each of the nine rubber curtains and its retaining strip now disappear with the corresponding turret Relikt block, including in the after-action review.
- The BVRM convoy switch now controls four hull markers. Each tail light sits in its own housing. Removed the floating number plate and red glow and kept the original turret headlight. The caps share the turret finish, and the exterior follows the vehicle’s heat in thermal views.
- On all three T-80s, smoke grenades leave each tube along its own axis. The game still supplies the launch speed, vehicle motion and two salvos of four.
- Hitboxes now follow hull and turret movement before the game checks each batch of impacts. This fixes a one-frame delay. Armor values, damage rules and ammunition settings are unchanged.

## v0.3.0

- 新增可独立生成的 T-80BVRM，包含 1G46 日光与热像分划、车长热像、稳定遥控 NSVT、固定化石爆反和两组烟幕。使用手动跟踪。
- `,` 进出车长窗，`T` 切换日光和热像，`.` 接管或交还主炮，`/` 切换机枪。自动机枪仅在退出车长窗后接手，可单独关闭。
- 竞技场 M 的 29 个弹位按炮塔相对方向显示。每个分区单独计数，刚发射的灯亮琥珀色 1.5 秒。激光告警按车体方向显示。
- 三车可分别配弹，任务按整队抽取。新增的 BVRM 默认替换率为 0%。三车都增加表面磨损，殉爆时炮塔外观跟随游戏分离和回放。

- Adds an independently spawnable T-80BVRM with day and thermal 1G46 reticles, a thermal commander view, stabilized remote NSVT, fixed Relikt and two smoke salvos. Target tracking is manual.
- Use `,` for the commander window, `T` for day or thermal, `.` for main gun takeover and `/` for the NSVT. Optional AI control of the NSVT pauses whenever the window is open.
- The Arena-M instrument maps 29 positions by turret-relative launch direction. It shows counts per sector and highlights each fired round in amber for 1.5 seconds. The laser receiver indicates sources relative to the hull.
- Each vehicle has separate ammunition settings. Missions choose one variant per platoon. BVRM replacement defaults to 0%. All three tanks feature weathered finishes and visual turret separation during gameplay and replay.

## v0.2.0

- 同一个完整包提供 T-80BV 和 T-80BVM。任务按小队抽取车型，默认 BV 100%、BVM 0%。两项都设为 100 时，每队等概率换成其中一种。
- BVM 炮手使用松树 U，热像下按 `X` 锁定或解除。按 `,` 进出车长观察窗。按 `.` 接管或交还主炮。窗内按 `T` 切换日光与夜视，车长没有热像。
- 窄屏车长仪表以弹种窗和滚动刻度显示装填状态与炮塔方位。中文、英文、俄文可分别设置。日镜和热像使用不同的镜框和读数。
- 化石爆反默认原件，可在 `[T80BVM]` 把 `"Upgraded Relikt"` 设为 `true`。12 种弹药可自选，默认以 3BM60 为主。

- Select the T-80BV and T-80BVM independently. Each T-80B platoon draws one variant. Default weights are 100 for the BV and 0 for the BVM. Set both to 100 for an even split by platoon.
- In the BVM, press `X` to toggle tracking in the gunner’s thermal sight. Use `,` to enter or leave the commander’s window and `.` to take or release gun control. There, `T` switches between daylight and image intensification. Thermal imaging is exclusive to the gunner.
- Narrow windows use an inset ammunition indicator and a moving azimuth scale. English, Chinese and Russian labels are available. The gunner’s day and thermal channels have distinct optics and readouts.
- Standard Relikt is the default. Set `"Upgraded Relikt"` to `true` under `[T80BVM]` for the alternate kit. Choose from 12 types of ammunition with 3BM60 as the default sabot.

## v0.1.3

- 红外大灯的命中面随灯体转动。移除旧灯罩的重叠判定，单发穿过灯壳时只算一次命中。

- The IR searchlight now has a single hit surface that follows the housing. A round passing through it no longer strikes the old cover and internal reflector as well.

## v0.1.2

- 炮手热像跟随日镜稳定视线，去掉行驶中叠加的抖动和模糊。日镜和热像现在按最终镜头位置绘制景物，修复转动瞄具时的闪烁。
- 热像保留 9 档变倍、白热和黑热。`[T80BV]` 下的 `ThermalHeight` 默认 180，可改为 360、720 或 0（跟随屏幕）。车长夜视和红外大灯仍单独控制。
- 修正炮塔旋转时座圈露缝的问题。车体、炮塔、炮盾、炮管和履带的命中面跟随模型运动。车体复合区保持 500 KE / 700 CE，炮塔复合区保持 600 KE / 700 CE。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

- The thermal sight follows the stabilized day sight without extra driving shake or blur. Both sights now render scenery from the final camera position to prevent flicker while traversing.
- Both channels retain nine zoom steps. The thermal view keeps both polarities and its original soft image. Set `ThermalHeight` under `[T80BV]` to 180 (default), 360, 720 or 0 for screen resolution. Commander night vision and the IR lamp remain independent.
- Corrected the turret pivot to close the gap above the ring during traverse. Hit surfaces now follow the hull, turret, mantlet, barrel and tracks. Composite ratings remain 500 KE / 700 CE for the hull and 600 KE / 700 CE for the turret.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

## v0.1.1

**This release contains the T-80BV only.** The T-80BVM is planned for a future update to this same package.

The T-80BV can spawn independently or replace the stock T-80B in missions. The gunner’s thermal channel now zooms through the same steps as the day sight. Its soft 180-line image is the default. The commander keeps night vision and the gun-linked IR searchlight.

The seven wet-rack pairs move with their fuel cell. Composite layers remain visible in X-ray. The corrected front armour check no longer creates premature spall inside the vehicle when the full stack stops a hit.

### 中文

**当前安装包只包含 T-80BV。** 计划在后续更新中将 T-80BVM 加入同一个安装包。

T-80BV 可独立生成，也能在任务中替换原版 T-80B。炮手热像与日镜使用相同的变倍档位，默认保留早期 180 行的模糊感。车长夜视仍可使用随炮管运动的红外大灯。

湿式弹架的 7 对弹体和装药跟随油箱移动。复合装甲在 X 光中有清晰的半透明轮廓。修正首上复合层拦住弹体时中间夹层过早向舱内产生破片的问题。
