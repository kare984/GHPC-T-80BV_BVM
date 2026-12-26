# T-80BV

[English](README.md) · [简体中文](README.zh-CN.md) · [Releases](https://github.com/kare984/GHPC-T-80BV_BVM/releases)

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
