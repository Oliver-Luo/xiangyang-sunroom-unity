# 向阳 · XiangYang (Sunroom) — Unity 6 完整开源源码仓

> **v3.0.0 · PICO Space Program 2026（Unity 空间应用创作赛道）** · Unity 6 (`6000.3.25f1`) + PICO Unity Spatial (`SpatialAdapter` `6.3.0`)  
> **VibeLab Android 发布与评审仓**：[Oliver-Luo/xiangyang-sunroom](https://github.com/Oliver-Luo/xiangyang-sunroom) · **二次开发指南**：[SECONDARY_DEVELOPMENT_GUIDE.md](SECONDARY_DEVELOPMENT_GUIDE.md) · **资产来源与许可**：[THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)  
> **免责声明**：天文几何日照模拟 · 仅供参考，不构成购房或建筑日照合规依据

本仓库为《向阳 XiangYang》的 **MIT 开源 Unity 6 完整工程源码**（包含 `Assets/`、`Packages/`、`ProjectSettings/` 与预烘焙 `SpatialAdapterExport/` `.glb`，不含 `Library/`、APK 或任何签名密钥）。如需直接查看真机预览截图、3 分钟评审指令或一键构建 VibeLab 发布包，请访问发布主仓 [Oliver-Luo/xiangyang-sunroom](https://github.com/Oliver-Luo/xiangyang-sunroom)。

---

## 核心可复用开源模块 / Top 5 Reusable Open-Source Modules

| 模块 / Module | 源码路径 / Relative Path | 核心技术亮点 / Highlights |
| --- | --- | --- |
| **1. 离线 NOAA/Spencer 天文日照与真太阳时求解器** | [`Assets/XiangYang/Scripts/Sim/SolarAstronomy.cs`](Assets/XiangYang/Scripts/Sim/SolarAstronomy.cs)<br>[`Assets/XiangYang/Scripts/Sim/XiangYangTypes.cs`](Assets/XiangYang/Scripts/Sim/XiangYangTypes.cs) | 纯离线双精度 C# 求解赤纬 $\delta$、均时差（EoT）、北京时间（UTC+8，$120^\circ\text{E}$）经度校正与无奇异点方位角；3 次不动点迭代锁定真太阳正午与「冬夏瞬切」真太阳时（误差 `< 0.001 min`），内置 8 座中国城市经纬度表，**0 网络、0 地图、0 B GC** |
| **2. 纯解析地板/墙面光斑投影器与 0–4m+ 黄铜进深尺** | [`Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs`](Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs)<br>[`Assets/XiangYang/Scripts/Visual/XiangYangController.cs`](Assets/XiangYang/Scripts/Visual/XiangYangController.cs) | 零实时阴影贴图、零物理射线、零自定义 HLSL：通过射线-平面解析交点与 2D Sutherland-Hodgman 裁剪实时投影至地板（最大裁剪进深 `4.38 m`）、三面内墙及沙发/茶几/书桌，驱动 3 窗格体积丁达尔光束、家具动态地影与客厅 `0–4.0 m` 黄铜地板进深尺（`4m+` 双线止档 + 青色对照标 + 32pt 精确读数 `4.38m(4m+)`） |
| **3. 对面 18 层楼射线遮挡、分段日照与右墙买房采光评级** | [`Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs`](Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs)<br>[`Assets/XiangYang/Scripts/Visual/XiangYangController.cs`](Assets/XiangYang/Scripts/Visual/XiangYangController.cs) | 将对面 18 层楼屋檐高程与左右立面边界解析反投至 `2.20 m × 1.60 m` 窗洞拆分为未遮挡子窗洞，支持 `3F (距25m)` / `10F (距35m)` / `22F (无遮挡)`；10 分钟步长零分配扫描全日日照，自动输出多段独立直射区间、`S/A/B/C` 买房采光评级与得分、最长连续「最佳晒被时段」及夏至西晒热负荷预警 |
| **4. 0-HLSL SpatialAdapter Shared / Full 双空间建筑沙盘构建器** | [`Assets/Editor/XiangYangSceneBuilder.cs`](Assets/Editor/XiangYangSceneBuilder.cs)<br>[`Assets/Editor/XiangYangProceduralAssets.cs`](Assets/Editor/XiangYangProceduralAssets.cs) | 严格 **`0` 自定义 HLSL**、**`34/34` 共享 URP 材质**、**`0` 运行时 `Instantiate()`**；场景预置双 `SpatialCamera`、右墙胡桃木黄铜采光诊断牌与 7 件实雕 PBR 模型（含窗台晒太阳橘猫与黄铜赤道浑天仪日晷），一键在 **Full Space（1:1 人尺客厅）** 与 **Shared Space（`1.44m × 1.08m × 1.152m`、`0.90×` 严格等比零拉伸建筑剖面沙盘 + 3D 太阳轨迹弧）** 间无缝切换 |
| **5. 自动化 `BuildAndVerify` 零 GC、采光评级与 `SharedVolume` 门禁套件** | [`Assets/Editor/XiangYangVerifier.cs`](Assets/Editor/XiangYangVerifier.cs)<br>[`Assets/Editor/XiangYangSceneBuilder.cs`](Assets/Editor/XiangYangSceneBuilder.cs)<br>[`Assets/XiangYang/Scripts/XiangYangProbeRunner.cs`](Assets/XiangYang/Scripts/XiangYangProbeRunner.cs) | Unity Batchmode 无头验证：覆盖北/上/乌鲁木齐天文精度、Gate 1j 买房采光评级（22F S 级 100 分 vs 3F B 级 56 分）、冬夏瞬切、3F vs 22F 遮挡与分段日照、100 次双空间切换、全 3D 包围盒 `SharedVolume` 零越界、`19/19` NativeText 非空零裁切、全年 365 天 × 12 小时（`4,380` 次）及完整拖拽热路径 **`0 B` GC** |

---

## 天文精度交叉核验（3 城 × 4 节气） / Astronomical Accuracy Verification

基于本仓 v3.0.0 运行时 C# 源码（`SolarAstronomy.cs`、`SunPatchProjector.cs`、`XiangYangTypes.cs`），将正午太阳高度角与室内直射进深与标准教科书赤纬公式（$\delta \in \{0^\circ, \pm 23.44^\circ\}$，$\alpha_{\text{std}} = 90^\circ - |\varphi - \delta|$）逐项交叉核验：

- **测试条件**：正南朝向（$180^\circ$）、高层开阔 `22F`（无遮挡）、各城市当地真太阳正午（时角 $HA = 0.00^\circ$）；纯晴空直射平行光束几何投影（不含大气折射、云层散射与外挑阳台遮檐）。
- **标准客厅几何**：净宽 `3.80 m` × 进深 `4.40 m` × 层高 `2.80 m`；全景窗宽 `2.20 m`、窗台高 `0.75 m`、窗顶过梁高 `2.35 m`；地板接收面 `y = 0.012 m`，室内地板裁剪进深上限为 **`4.38 m`**（超限时多余光斑投射至后墙，地板 `0–4.0 m` 黄铜标尺停靠于 `4m+` 止档且 32pt HUD 精确标示 `4.38m(4m+)`）。
- **理论无裁剪进深公式**：$D_{\text{theo}} = (H_{\text{lintel}} - Y_{\text{floor}}) / \tan\alpha = 2.338 / \tan\alpha$（仅当太阳位于天顶以南、光束由正南窗射入时）。

| 城市（纬度 / 经度） | 节气（P5 `dayOfYear`） | 真太阳正午（北京时间） | P5 赤纬 $\delta$ | 标准赤纬 $\delta_{\text{std}}$ | P5 正午仰角 $\alpha$ | 标准仰角 $\alpha_{\text{std}}$ | 仰角偏差 $\Delta\alpha$ | P5 室内地板进深（未裁剪理论值） | 标准公式进深（4.38m 室深裁剪 / 未裁剪） | 备注 / 物理现象 |
| --- | --- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | --- |
| **北京**（39.9042°N, 116.4074°E） | 春分（79 / 3月20日） | 12:23 | -0.45° | 0.00° | 49.64° | 50.10° | -0.45° | **1.99 m**（1.99 m） | 1.96 m / 1.96 m | 光斑覆盖茶几与地毯中段 |
| **北京**（39.9042°N, 116.4074°E） | **夏至**（172 / 6月21日） | 12:16 | +23.45° | +23.44° | **73.55°** | 73.54° | **+0.01°** | **0.69 m**（0.69 m） | 0.69 m / 0.69 m | 退潮停在窗边；与冬至成 **6.35×** 进深差 |
| **北京**（39.9042°N, 116.4074°E） | 秋分（265 / 9月22日） | 12:07 | +0.64° | 0.00° | 50.73° | 50.10° | +0.64° | **1.91 m**（1.91 m） | 1.96 m / 1.96 m | 均时差提前，正午早于春分 16 min |
| **北京**（39.9042°N, 116.4074°E） | **冬至**（355 / 12月21日） | 12:12 | -23.42° | -23.44° | **26.68°** | 26.66° | **+0.02°** | **4.38 m**（4.65 m） | 4.38 m / 4.66 m | 满室直射抵后墙（标尺 `4m+`，读数 `4.38m(4m+)`），沙发有阳光 |
| **上海**（31.2304°N, 121.4737°E） | 春分（79 / 3月20日） | 12:02 | -0.46° | 0.00° | 58.31° | 58.77° | -0.46° | **1.44 m**（1.44 m） | 1.42 m / 1.42 m | 经度近 120°E，真太阳正午接近 12:00 |
| **上海**（31.2304°N, 121.4737°E） | **夏至**（172 / 6月21日） | 11:55 | +23.45° | +23.44° | **82.22°** | 82.21° | **+0.01°** | **0.32 m**（0.32 m） | 0.32 m / 0.32 m | 极高仰角，光带紧贴窗台内沿 |
| **上海**（31.2304°N, 121.4737°E） | 秋分（265 / 9月22日） | 11:47 | +0.64° | 0.00° | 59.41° | 58.77° | +0.64° | **1.38 m**（1.38 m） | 1.42 m / 1.42 m | 光斑前缘略触茶几区 |
| **上海**（31.2304°N, 121.4737°E） | **冬至**（355 / 12月21日） | 11:52 | -23.42° | -23.44° | **35.35°** | 35.33° | **+0.02°** | **3.30 m**（3.30 m） | 3.30 m / 3.30 m | 未触及 4.38 m 后墙上限，深照沙发与客厅中后部 |
| **广州**（23.1291°N, 113.2644°E） | 春分（79 / 3月20日） | 12:35 | -0.45° | 0.00° | 66.42° | 66.87° | -0.45° | **1.02 m**（1.02 m） | 1.00 m / 1.00 m | 位于 120°E 以西 6.74°，正午偏晚约 27 min |
| **广州**（23.1291°N, 113.2644°E） | **夏至**（172 / 6月21日） | 12:28 | +23.45° | +23.44° | **89.68°** | 89.69° | **-0.01°** | **0.00 m**（0.00 m） | 0.00 m / 0.00 m | **北回归线以南**：正午太阳位于天顶偏北 0.32°（方位角 0°），正南窗无直射入室 |
| **广州**（23.1291°N, 113.2644°E） | 秋分（265 / 9月22日） | 12:20 | +0.63° | 0.00° | 67.50° | 66.87° | +0.63° | **0.97 m**（0.97 m） | 1.00 m / 1.00 m | 近窗浅光带 |
| **广州**（23.1291°N, 113.2644°E） | **冬至**（355 / 12月21日） | 12:25 | -23.42° | -23.44° | **43.45°** | 43.43° | **+0.02°** | **2.47 m**（2.47 m） | 2.47 m / 2.47 m | 冬至仍达 43.45° 仰角，直射进深 2.47 m |

**误差溯源与核验结论**：
1. **二至日极高精度（`±0.02°` / `0.00 m` 差异）**：三城夏至/冬至正午仰角与标准公式偏差均在 `±0.02°` 以内、地板直射进深完全一致；广州夏至因纬度 `23.13°N < 23.44°N` 处于北回归线以南，求解器正确判定正午太阳位于天顶偏北 `0.32°`（方位角 `0.0°`），正南窗直射进深 `0.00 m`，无奇点误差。
2. **二分日平年日序偏移说明（仅 `2–5 cm`）**：P5 采用固定 365 天平年日序（春分 `day=79` / 秋分 `day=265`），而 Spencer 平年公式零赤纬点位于 ~3 月 21 日与 ~9 月 23 日，二分日前后赤纬变化约 `0.40°/天`，产生 `-0.45°` / `+0.64°` 已知日序偏移，对应室内地板进深差异仅 `0.02–0.05 m`。
3. **「冬夏瞬切」真太阳时锁定（`< 0.001 min`）**：`ToggleSolsticeCompare()` 通过 `ComputeBeijingHourForTrueSolarTime()` 反向补偿冬夏至间 `3.50 min` 的均时差漂移（北京冬至正午 `12:12` 瞬切夏至正午 `12:16`，同为真太阳正午 $HA = 0.00^\circ$，进深由 `4.38 m` 瞬切至 `0.69 m`）。

---

## 工程规模一览 / Repository Snapshot

- **Unity 版本**：Unity 6 (`6000.3.25f1`) + URP `17.3.0` + PICO Unity Spatial (`SpatialAdapter` `6.3.0`)
- **核心脚本**：`10` 个 100% 原创 C# 源码文件（`7` 个运行时脚本 + `3` 个编辑器建场/验证脚本，`0` 个模板脚本）
- **自定义着色器**：**`0` 个 `.shader`/`.hlsl`/`.shadergraph`**（34/34 共享 URP Lit/Unlit 材质，100% 兼容 PICO SpatialAdapter 零自定义着色器管线）
- **资产洁净度**：7 件原创 Hero PBR 模型（含窗台晒太阳橘猫与黄铜赤道浑天仪日晷，总计 `93,114` 面 / 28 张贴图）+ 8 个程序化倒角网格 + 36 个 SpatialAdapter `.glb`；0 外部字体、0 外部音频、0 付费资源包、0 密钥与本机路径（无需 Git LFS）

---

## 快速开始 / Quick Start

1. 使用 **Unity 6000.3.25f1**（含 Android Build Support）打开本仓库目录，等待 Unity Package Manager 自动解析 `Packages/manifest.json`。
2. 打开 `Assets/Scenes/XiangYangMain.unity`，或在 Unity 顶部菜单依次执行：
   - `XiangYang -> 1. Build Scene Only`
   - `XiangYang -> 2. Verify All Gates`
   - `XiangYang -> 3. Build, Verify & Export APK`
3. 命令行无头验证（`VerifyOnly` / `BuildAndVerify`）、ADB 探针指令与五大模块复用示例请查看 [SECONDARY_DEVELOPMENT_GUIDE.md](SECONDARY_DEVELOPMENT_GUIDE.md)。

---

## PICO Space Program 2026 五部曲 · Project Portfolio

| 作品 / App | 赛道 / Track | 发布与源码仓库 / Repositories |
| --- | --- | --- |
| 《穿窗》ChuanChuang | PICO Spatial | [Oliver-Luo/chuanchuang](https://github.com/Oliver-Luo/chuanchuang)（含完整 Kotlin 源码与 `EXTENDING.md`） |
| 《阈界 LIMEN》 | 沉浸内容 / OpenXR | 发布仓 [Oliver-Luo/limen-vr](https://github.com/Oliver-Luo/limen-vr) · Unity 源码仓 [Oliver-Luo/limen-vr-unity](https://github.com/Oliver-Luo/limen-vr-unity) |
| 《时空果冻》TimeJelly | Unity Spatial | 发布仓 [Oliver-Luo/timejelly](https://github.com/Oliver-Luo/timejelly) · Unity 源码仓 [Oliver-Luo/timejelly-unity](https://github.com/Oliver-Luo/timejelly-unity) |
| 《榫卯》SunMao | PICO Spatial | [Oliver-Luo/sunmao](https://github.com/Oliver-Luo/sunmao)（含完整 Kotlin 源码与 `EXTENDING.md`） |
| **《向阳》XiangYang** | Unity Spatial | 发布仓 [Oliver-Luo/xiangyang-sunroom](https://github.com/Oliver-Luo/xiangyang-sunroom) · **Unity 源码仓 *(本仓)*** |

## License

Released under the [MIT License](LICENSE). See [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md) for full asset & SDK provenance.
