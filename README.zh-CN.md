# T-80BV / T-80BVM / T-80BVRM · Gunner, HEAT, PC!

[English](README.md) · [下载完整包 v0.3.3](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.3.3/T-80BV-BVM-0.3.3-full.zip) · [更新记录](CHANGELOG.md) · [问题反馈](https://github.com/kare984/GHPC-T-80BV_BVM/issues)

**v0.3.3**

- 三款车各有专属伪装网、炮管网套与磨损冬漆。T-80BVM 两种装甲套件分别裁网。
- 爆反动作时，覆盖对应区域的网片会撕裂、焦黑。切换视角或季节后仍保留这辆车的破口。
- 挂点改为带底座的绳扣。加强型 BVM 的侧网沿储物箱上沿折下，BVRM 尾网系在原有挂环上。车动、转向、刹车时网边和碎布会摆动，受损后剩下的网片也会动。

在展示场并排查看三款车，也可以在任务中按小队替换原版 T-80B。首次安装默认只启用 BV 替换。要试 BVRM，可直接生成 `T80BVRM`，或在下方配置中将 BVRM 设为 100、BV 和 BVM 设为 0。

BV 保留早期炮手热像。BVM 配备松树 U 和两套可选化石爆反。BVRM 使用独立的 1G46 分划，炮手和车长都能切换热像。三车外表增加磨损细节。游戏判定炮塔脱离时，炮塔外观和火炮随之移动，战后回放也会跟随。

[![试车场的 T-80BVRM，点击查看 4K 原图](docs/images/bvrm.jpg)](docs/images/bvrm-4k.jpg)

*点击上图查看 3840 × 2160 实机原图。测试环境为 Windows x64、GHPC `0.1.0-alpha+20261222` 和 MelonLoader `0.7.1`。*

## 开始使用

安装 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 后，使用上方链接下载带有 `-full.zip` 后缀的完整包。

将发行包中的 `Mods` 合并到 GHPC 的 `Bin`。退出游戏后更新同名文件，并保留以下四项的相对位置。

- `Mods/T80BV.dll`
- `Mods/T80BV/`
- `Mods/T80BVM/`
- `Mods/T80BVRM/`

需要本机的 GHPC 和 MelonLoader。车体、瞄具和弹药设置均可独立加载，无需安装其他载具模组。不要把源码包、测试插件或模型工程放进 Mods。

独立生成名称为 `T80BV`、`T80BVM`、`T80BVRM`。请保留三个资源目录。

## 任务替换

首次运行后，退出游戏编辑 `UserData/MelonPreferences.cfg`。修改在新生成的车辆上生效。下面仅列出三个配置段中的替换率。

~~~toml
[T80BV]
"T80B to T80BV" = 100

[T80BVM]
"T80B to T80BVM" = 0

[T80BVRM]
"T80B to T80BVRM" = 0
~~~

**每个小队只抽一次。** 三项分别取 0–100。合计不足 100 时，余下概率保留 T-80B。合计超过 100 时按比例抽取。三项都设成 100 时，整队换成同一种车，每种机会为三分之一。小队中原有的其他车型不变，展示场和独立生成不受影响。

## 涂装与季节伪装网

![T-80BV、T-80BVM 和 T-80BVRM 的春夏、秋季和冬季外观](docs/images/seasonal-bv.jpg)

首次运行后退出游戏，修改 `UserData/MelonPreferences.cfg`。在 `[T80BV]`、`[T80BVM]` 或 `[T80BVRM]` 下分别设置。

| 设置 | 默认值 | 用途 |
| --- | --- | --- |
| `Appearance Season` | `"Auto"` | 跟随场景。也可指定 `"Summer"` 春夏绿叶、`"Autumn"` 秋季枯叶或 `"Winter"` 冬季雪地。 |
| `Summer Camouflage Net`、`Autumn Camouflage Net`、`Winter Camouflage Net` | 各为 `true` | 将某一季的选项改为 `false` 可在该季节卸网。 |
| `Barrel Net` | `true` | 挂网时同时装上主炮炮管网套。 |
| `Winter Paint` | `true` | 冬季换用带磨损的白色涂装。伪装网可单独开关。 |

网片只改变外观，不增加装甲和命中区域。请安装完整包，确保新涂装文件一并装入。

## T-80BVRM

按主键盘逗号进车长窗。先观察，再选择接管主炮或操作机枪。车长和炮手都有日光和热像。炮手使用独立的 1G46 日光与热像分划，支持稳相和变倍，需手动跟踪目标。

| 按键 | 车长操作 |
| --- | --- |
| `,` | 进出观察窗。车长塔跟随视线，进入时主炮保持原来的控制方式。 |
| `T` | 在日光与热像间切换，保留当前操作模式。 |
| `.` | 接管或交还主炮。主炮选中且接管指示亮时可操炮。 |
| `/` | 在观察窗内切换稳定式 12.7 毫米 NSVT。使用车长窗瞄准，主炮接管和机枪操作互斥。 |

在 `[T80BVRM]` 中，`"Commander Sight Key"`、`"Commander Takeover Key"` 和 `"Commander NSVT Key"` 对应 `"Comma"`、`"Period"` 和 `"Slash"`。改键时选三个不同的 Unity KeyCode。`"Commander NSVT AI"` 默认为 `true`，允许车长离窗时使用 NSVT 对付乘员已发现且无遮挡的敌方步兵、卡车和装甲输送车。进入车长窗后，观察、操作机枪和接管主炮都会暂停自动射击。设为 `false` 只保留手动控制。

### 竞技场 M 与激光告警

| 炮手日光，右侧发射后剩 28 发 | 车长观察窗，左侧再发射后剩 27 发 |
| :---: | :---: |
| [![右侧扇区剩 4 发](docs/images/bvrm-right.jpg)](docs/images/bvrm-right.jpg) | [![左右扇区各剩 4 发](docs/images/bvrm-left.jpg)](docs/images/bvrm-left.jpg) |

- **左表看余弹。** 箭头指向炮塔正前方。29 枚拦截弹按发射孔朝向分区，亮绿灯的弹位可用，刚发射的弹位亮琥珀色 1.5 秒后熄灭。发射即消耗，受损弹位也会从余量中扣除。扇区数字是该方向余量，机械计数窗是总余量。没有发射孔的方向留空。盘面表示弹位分布，实际能否拦截还取决于来弹及设置。
- **右表看照射。** 以车体正前方为基准，红灯指示激光来源，多个来源时亮起多源灯。告警保留约 4 秒。使用游戏烟幕键发射两组烟雾弹，每组四发。
- **设置。** `"Arena Panel Enabled"` 控制余弹盘显示，`"Arena Enabled"` 控制系统开关。`"Arena Speed Mode"` 填 `"Range"` 使用速度区间，填 `"Bands"` 使用三档概率。参数单独保存在 `[T80BVRM]`。`"Laser Warning Enabled"` 与 `"Laser Warning Sound"` 分别控制告警与声音。仪表支持中文 `ZH`、英文 `EN`、俄文 `RU`，车长、竞技场和告警面板可用 `FCS` 跟随仪表语言。

### 配弹与防护

BVRM 与下文 BVM 的 12 种弹药和预设数量相同。初始装载为 3BM60 × 18、3BK29M × 8、3OF26 × 8、9M119M1 × 4，共 38 发，含膛内一发。独立调整时，在 `[T80BVRM]` 下使用 `"BVRM Ammo Mode"`、`"BVRM Preset APFSDS"` 或 `"BVRM Custom 3BM60"` 等 `BVRM` 前缀选项。`"BVRM Ammo Mode" = "custom"` 时各弹种总数须为 1–38 发。

采用 BVRM 专用的车内布局、受击面和固定的化石爆反。车体和炮塔复合区的游戏数值与 BV、BVM 相同。BVM 的改装选项仅作用于 BVM。

| 竞技场 M 弹位 | 消耗后的空槽 |
| :---: | :---: |
| [![竞技场 M 弹位](docs/images/bvrm-rack.jpg)](docs/images/bvrm-rack.jpg) | [![消耗后的空槽](docs/images/bvrm-used.jpg)](docs/images/bvrm-used.jpg) |

| 爆反触发后的独立挡板 | 车体两侧尾灯 |
| :---: | :---: |
| [![爆反触发后的独立挡板](docs/images/bvrm-curtain.jpg)](docs/images/bvrm-curtain.jpg) | [![车体两侧尾灯](docs/images/bvrm-rear.jpg)](docs/images/bvrm-rear.jpg) |

## T-80BVM

以下选项在 `[T80BVM]` 下。

| 化石原件 | 化石升级件 |
| :---: | :---: |
| [![化石原件](docs/images/bvm-standard.jpg)](docs/images/bvm-standard.jpg) | [![化石升级件](docs/images/bvm-kit.jpg)](docs/images/bvm-kit.jpg) |

### 乘员操作

- **车长观察**　按主键盘逗号 `,` 进出车长窗。初始窗口朝前，转动视角时车长塔随动，主炮保持原方向。按 `T` 切换日光和夜视。热像仅供炮手使用。
- **主炮接管**　主炮已选中时，按主键盘句号 `.` 接管，绿灯亮起后可以测距、操炮和射击。再按一次交还，橙灯表示仅观察。红灯表示接管受限。切换日夜通道保留接管状态，退出窗口即交还。改键时将 `"Commander Sight Key"` 和 `"Commander Takeover Key"` 设为两个不同的 Unity KeyCode，默认 `"Comma"` 和 `"Period"`，请保留 `T`。
- **炮手**　松树 U 日镜使用圆形目镜，`I` 控制分划照明。`T` 切入热像，`X` 锁定或解除。车顶 12.7 毫米 NSVT 配 K-10T。
- **仪表**　窄屏下，车长窗下方的琥珀色小窗显示弹种或装填状态。红标下的滚动刻度是炮塔相对车体的方向，0 朝前，每格 5°。宽屏下，方位盘和车速表在镜框两侧。
- **语言**　`"FCS Panel Language"` 可选 `"ZH"`、`"EN"`、`"RU"`。`"Commander Sight Language"` 默认 `"FCS"`，也可单独选择上述语言。`"FCS Panel Enabled"` 和 `"Turret Azimuth Enabled"` 可分别开关。

| 车长日光 · 窄屏 | 车长夜视 |
| :---: | :---: |
| [![车长日光 · 窄屏](docs/images/bvm-command.jpg)](docs/images/bvm-command.jpg) | [![车长夜视](docs/images/bvm-night.jpg)](docs/images/bvm-night.jpg) |

| 炮手日镜 | 炮手热像 |
| :---: | :---: |
| [![炮手日镜](docs/images/bvm-day.jpg)](docs/images/bvm-day.jpg) | [![炮手热像](docs/images/bvm-thermal.jpg)](docs/images/bvm-thermal.jpg) |

### 配弹与防护

预设共 38 发，含膛内一发。选择 `"BVM Ammo Mode" = "custom"` 后，用 `"BVM Custom 3BM60"` 等 12 项分别填写数量。各项为非负整数，合计 1–38 发。BV 配弹独立保存。

| 预设项 | 默认值 | 数量 | 可选型号 |
| --- | --- | ---: | --- |
| `"BVM Preset APFSDS"` | 3BM60 | 18 | 3BM60, 3BM59, 3BM46, 3BM42-2, 3BM42 |
| `"BVM Preset HEAT"` | 3BK29M | 8 | 3BK18M, 3BK29M |
| `"BVM Preset HE"` | 3OF26 | 8 | 3OF26, 3OF26EDKV, 3OF82 |
| `"BVM Preset ATGM"` | 9M119M1 | 4 | 9M119M, 9M119M1 |

`"Upgraded Relikt" = false` 使用原件。设为 `true` 后，外观、爆反内构和格栅随新车同步切换。烟幕发射器左右各四具。湿式弹架和 13 个油箱部件随 BVM 模型对位。车体复合区为 500 KE / 700 CE，炮塔复合区为 600 KE / 700 CE。这是模组的游戏数值。

松树 U 分划基于 MAR1989 的 BLK 文件，由 KARE 适配。

## T-80BV

[![T-80BV](docs/images/t80bv.jpg)](docs/images/t80bv-4k.jpg)

以下选项保留在 `[T80BV]` 下。

| 配置项 | 默认值 | 调整方法 |
| --- | --- | --- |
| `"T80B to T80BV"` | 100 | 任务中整队换为 BV 的权重。三车都设为 0 时保留原车 |
| `ThermalHeight` | 180 | 炮手热像的垂直像素数。允许 90–4320，最高取屏幕高度。0 跟随屏幕原分辨率，其他无效数值回退到 180 |
| `"Ammo Mode"` | "preset" | preset 从每类选一种，custom 逐弹种指定数量 |

### 热像稳定与炮塔对位

- 红外大灯的命中面随灯体转动。移除旧灯罩的重叠判定，单发穿过灯壳时只算一次命中。
- 炮手热像跟随日镜稳定视线，去掉行驶中叠加的抖动和模糊。日镜和热像现在按最终镜头位置绘制景物，修复转动瞄具时的闪烁。
- 热像保留 9 档变倍、白热和黑热。`[T80BV]` 下的 `ThermalHeight` 默认 180，可改为 360、720 或 0（跟随屏幕）。车长夜视和红外大灯仍单独控制。
- 修正炮塔旋转时座圈露缝的问题。车体、炮塔、炮盾、炮管和履带的命中面跟随模型运动。车体复合区保持 500 KE / 700 CE，炮塔复合区保持 600 KE / 700 CE。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

### 观察与夜间照明

- **车长**　切换到车长头部视角，在夜间使用游戏的夜视切换键。通过原有的照明键或载具的灯光菜单开关炮管旁的红外大灯。它随炮塔和炮管运动，照亮主炮指向的区域。车长单独转头时光斑不会跟着视线转。
- **炮手**　昼间用 1G42，使用夜视切换键进入热成像。白热、黑热可切换。红外灯保持通电时，切到肉眼或热像仍看不到这束红外光。回到车长夜视时会重新看到补光。把车辆交还给 AI 后，AI 可以重新控制灯光。
- **车队灯**　前后标志灯、尾部灯和炮塔后方编号灯跟随游戏的车队灯控制。编号取自该车的实际分配。红外大灯和普通车灯可以独立开关。
- **清晰度**　在 16∶9 画面，180 对应 320×180，360 对应 640×360，720 对应 1280×720。低清晰度只影响本车炮手热像的景物。分划和读数单独绘制。瞄镜下方的绿灯亮起代表已装填，距离数字右侧显示当前弹种类别。

提供的 1A33 目录有 3 个车型子目录，各含 4 个 BLK，未发现明确标为热像专用的文件。本车从 `ussr_t_80b` 下直接读取原始分划制作资源，日镜采用 `1g42_realistic_1A33.blk`，热像采用 `1g42_realistic_withAC_NOFOV.blk` 的线划。热像画面由游戏渲染。图像清晰度和红外补光不依赖 BLK。

| 热像广角 | 热像最大倍率 |
| :---: | :---: |
| [![热像广角](docs/images/thermal-wide.jpg)](docs/images/thermal-wide.jpg) | [![热像最大倍率](docs/images/thermal-zoom.jpg)](docs/images/thermal-zoom.jpg) |

默认热像为 180 行，变倍时画面清晰度设置保持不变。

### 弹药与武器

| 配置项 | 默认 | 预设数量 | 可选型号 |
| --- | --- | ---: | --- |
| `"Preset APFSDS"` | 3BM42 | 18 | 3BM42、3BM32、3BM26、3BM22 |
| `"Preset HEAT"` | 3BK18M | 8 | 3BK18M、3BK21B、3BK25、3BK29 |
| `"Preset HE"` | 3OF26 | 8 | 3OF26 |
| `"Preset ATGM"` | 9M112M | 4 | 9M112M、9M112 |

若要混装同一类的多个弹种，将 `"Ammo Mode" = "custom"`，再编辑全部 11 个 `"Custom 型号"` 数值。0 表示不携带。每项均为非负整数，合计 1–38 发，含初始膛内的一发。超量、全零或负数会回到预设。玩家的原配置会保留。最多 28 发进入待发分配，另有 10 个储备位。主炮选中时，在游戏操作菜单的 `T-80BV · Ammo` 下预选下发弹药。切换武器或开始补弹后该项隐藏。补弹列表只包含本车配置的弹种。

3BM42、3BK21B、3BK25、3BK29 由相近的游戏弹种适配，复用对应的外观和效果。其余 7 种使用游戏已有定义。所有数值用于本模组的游戏平衡。

通过原有武器切换进入 12.7 毫米 NSVT，使用 K-10T 瞄具。并列机枪保留 PKT。烟幕发射器左右各 4 管，使用游戏烟幕指令分两次发射，每次 4 发。炮塔上的弹体会随实际库存减少，不占用主炮弹位。

### 模型与防护

- 炮手方窗使用独立蓝色玻璃，保留窗框及雨刷。帆布罩的外圈固定在炮塔，内圈随炮管俯仰，中间区域按网格权重变形。炮管后坐时单独运动。
- 车体复合装甲 7 片，指定整组数值为 500 KE / 700 CE。炮塔复合装甲 10 片，整组 600 KE / 700 CE。按命中的有效层分配，连续穿越同一叠层不会逐片重复加满。未覆盖区域按外壳、炮盾等局部判定。
- 接触一分为车体 55 块、炮塔 65 块，逐块消耗。油箱保留原版 T-80B 的 13 个可燃部件，透视轮廓按实际碰撞体生成。其余内构和备弹按提供的模型对齐。

## 停用

退出游戏，将 `Mods/T80BV.dll`、`Mods/T80BV`、`Mods/T80BVM` 和 `Mods/T80BVRM` 移到 Mods 目录以外。可以保留配置以便下次使用。无需改写原版文件或其他模组的配置。

| 炮手镜玻璃与帆布罩 | NSVT 与 K-10T |
| :---: | :---: |
| [![炮手镜玻璃与帆布罩](docs/images/glass.jpg)](docs/images/glass.jpg) | [![NSVT 与 K-10T](docs/images/roof.jpg)](docs/images/roof.jpg) |

![接触一、复合装甲与车内组件](docs/images/xray.jpg)

## 从源码编译

安装 .NET 8 SDK 后，从仓库根目录打开 PowerShell，将示例路径替换为本机游戏目录。

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

构建脚本引用本机 GHPC 和 MelonLoader，输出 `Staging/Mods/T80BV.dll`。先用[同版本完整包](https://github.com/kare984/GHPC-T-80BV_BVM/releases/download/v0.3.3/T-80BV-BVM-0.3.3-full.zip)安装网格与贴图，再替换 `Bin/Mods` 下的同名 DLL。GitHub 自动生成的源码包只包含编译所需的项目文件。

KARE 制作的 GHPC 非官方模组。游戏及第三方素材的权利归各自权利人所有。
