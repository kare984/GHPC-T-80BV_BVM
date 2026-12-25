# T-80BV · Gunner, HEAT, PC!

[English](README.md) · [下载完整包 v0.1.1](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.1.1/T-80BV-0.1.1-full.zip) · [更新记录](CHANGELOG.md) · [问题反馈](https://github.com/kare984/GHPC-T-80BV_BVM/issues)

**当前安装包只包含 T-80BV。** 后续计划将 T-80BVM 加入同一个安装包。

可在展示场和任务自定义中单独选择 T-80BV。炮手使用 1G42 日镜和可变倍热像，车长保留夜视与红外大灯，车顶 12.7 毫米 NSVT 配有 K-10T 瞄具。展示场保留原版 T-80B。

[![靶场上的 T-80BV，点击查看 4K 原图](docs/images/t80bv.jpg)](docs/images/t80bv-4k.jpg)

*点击上图查看 3840 × 2160 实机原图。测试环境为 Windows x64、GHPC `0.1.0-alpha+20261222` 和 MelonLoader `0.7.1`。*

## 开始使用

安装 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 后，使用上方链接下载带有 `-full.zip` 后缀的完整包。

将发行包中的 `Mods` 合并到 GHPC 的 `Bin`。保留以下两项的相对位置。

- `Mods/T80BV.dll`
- `Mods/T80BV/mesh_manifest.json` 以及同目录下的 `Meshes` 和 `Textures`

需要本机的 GHPC 和 MelonLoader。车体、瞄具和弹药设置均可独立加载，无需安装其他载具模组。不要把源码包、测试插件或模型工程放进 Mods。

首次进入展示靶场时，原版 T-80B 仍然在场，另有一辆 T-80BV。任务编辑或独立生成使用 `T80BV`。退出游戏后编辑 `UserData/MelonPreferences.cfg` 中的 `[T80BV]` 段，然后启动游戏并生成新车。首次运行会补齐缺失的配置。模组没有单独的设置菜单。

| 配置项 | 默认值 | 调整方法 |
| --- | --- | --- |
| `"T80B to T80BV"` | 100 | 非展示任务中，按车替换原版 T-80B 的百分比。0 保留全部原车，独立生成仍有效 |
| `ThermalHeight` | 180 | 炮手热像的垂直像素数。允许 90–4320，最高取屏幕高度。0 跟随屏幕原分辨率，其他无效数值回退到 180 |
| `"Ammo Mode"` | "preset" | preset 从每类选一种，custom 逐弹种指定数量 |

## 观察与夜间照明

- **车长**　切换到车长头部视角，在夜间使用游戏的夜视切换键。通过原有的照明键或载具的灯光菜单开关炮管旁的红外大灯。它随炮塔和炮管运动，照亮主炮指向的区域。车长单独转头时光斑不会跟着视线转。
- **炮手**　昼间用 1G42，使用夜视切换键进入热成像。白热、黑热可切换。红外灯保持通电时，切到肉眼或热像仍看不到这束红外光。回到车长夜视时会重新看到补光。把车辆交还给 AI 后，AI 可以重新控制灯光。
- **车队灯**　前后标志灯、尾部灯和炮塔后方编号灯跟随游戏的车队灯控制。编号取自该车的实际分配。红外大灯和普通车灯可以独立开关。
- **清晰度**　在 16∶9 画面，180 对应 320×180，360 对应 640×360，720 对应 1280×720。低清晰度只影响本车炮手热像的景物。分划和读数单独绘制。瞄镜下方的绿灯亮起代表已装填，距离数字右侧显示当前弹种类别。

提供的 1A33 目录有 3 个车型子目录，各含 4 个 BLK，未发现明确标为热像专用的文件。本车从 `ussr_t_80b` 下直接读取原始分划制作资源，日镜采用 `1g42_realistic_1A33.blk`，热像采用 `1g42_realistic_withAC_NOFOV.blk` 的线划。热像画面由游戏渲染。图像清晰度和红外补光不依赖 BLK。

| 热像广角 | 热像最大倍率 |
| :---: | :---: |
| [![热像广角](docs/images/thermal-wide.jpg)](docs/images/thermal-wide.jpg) | [![热像最大倍率](docs/images/thermal-zoom.jpg)](docs/images/thermal-zoom.jpg) |

默认热像为 180 行，变倍时画面清晰度设置保持不变。

## 弹药与武器

| 配置项 | 默认 | 预设数量 | 可选型号 |
| --- | --- | ---: | --- |
| `"Preset APFSDS"` | 3BM42 | 18 | 3BM42、3BM32、3BM26、3BM22 |
| `"Preset HEAT"` | 3BK18M | 8 | 3BK18M、3BK21B、3BK25、3BK29 |
| `"Preset HE"` | 3OF26 | 8 | 3OF26 |
| `"Preset ATGM"` | 9M112M | 4 | 9M112M、9M112 |

若要混装同一类的多个弹种，将 `"Ammo Mode" = "custom"`，再编辑全部 11 个 `"Custom 型号"` 数值。0 表示不携带。每项均为非负整数，合计 1–38 发，含初始膛内的一发。超量、全零或负数会回到预设。玩家的原配置会保留。最多 28 发进入待发分配，另有 10 个储备位。主炮选中时，在游戏操作菜单的 `T-80BV · Ammo` 下预选下发弹药。切换武器或开始补弹后该项隐藏。补弹列表只包含本车配置的弹种。

3BM42、3BK21B、3BK25、3BK29 由相近的游戏弹种适配，复用对应的外观和效果。其余 7 种使用游戏已有定义。所有数值用于本模组的游戏平衡。

通过原有武器切换进入 12.7 毫米 NSVT，使用 K-10T 瞄具。并列机枪保留 PKT。烟幕发射器左右各 4 管，使用游戏烟幕指令分两次发射，每次 4 发。炮塔上的弹体会随实际库存减少，不占用主炮弹位。

## 模型与防护

- 炮手方窗使用独立蓝色玻璃，保留窗框及雨刷。帆布罩的外圈固定在炮塔，内圈随炮管俯仰，中间区域按网格权重变形。炮管后坐时单独运动。
- 车体复合装甲 7 片，指定整组数值为 500 KE / 700 CE。炮塔复合装甲 10 片，整组 600 KE / 700 CE。按命中的有效层分配，连续穿越同一叠层不会逐片重复加满。未覆盖区域按外壳、炮盾等局部判定。
- 接触一分为车体 55 块、炮塔 65 块，逐块消耗。油箱保留原版 T-80B 的 13 个可燃部件，透视轮廓按实际碰撞体生成。其余内构和备弹按提供的模型对齐。

## 停用

退出游戏，将 `Mods/T80BV.dll` 和 `Mods/T80BV` 移到 Mods 目录以外。可以保留配置以便下次使用。无需改写原版文件或其他模组的配置。

| 炮手镜玻璃与帆布罩 | NSVT 与 K-10T |
| :---: | :---: |
| [![炮手镜玻璃与帆布罩](docs/images/glass.jpg)](docs/images/glass.jpg) | [![NSVT 与 K-10T](docs/images/roof.jpg)](docs/images/roof.jpg) |

![接触一、复合装甲与车内组件](docs/images/xray.jpg)

## 从源码编译

安装 .NET 8 SDK 后，从仓库根目录打开 PowerShell，将示例路径替换为本机游戏目录。

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

构建脚本引用本机 GHPC 和 MelonLoader，输出 `Staging/Mods/T80BV.dll`。先用[同版本完整包](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.1.1/T-80BV-0.1.1-full.zip)安装网格与贴图，再替换 `Bin/Mods` 下的同名 DLL。GitHub 自动生成的源码包只包含编译所需的项目文件。

KARE 制作的 GHPC 非官方模组。游戏及第三方素材的权利归各自权利人所有。
