# 二次开发指南 · Secondary Development Guide —《向阳 XiangYang / Sunroom》

> **Target Engine**: Unity 6 (`6000.3.25f1`) + URP `17.3.0` + PICO Unity Spatial (`SpatialAdapter` `6.3.0`)  
> **Companion VibeLab Publish Repo**: [Oliver-Luo/xiangyang-sunroom](https://github.com/Oliver-Luo/xiangyang-sunroom)  
> **免责声明**：天文几何日照模拟 · 仅供参考，不构成购房或建筑日照合规依据

本指南面向希望复用《向阳》纯离线 NOAA/Spencer 太阳天文算法、解析式室内光斑与 18 层对面楼遮挡裁切引擎、`0–4m+` 黄铜地板进深尺与分段日照时间轴、0 自定义 HLSL 的 `SpatialAdapter` Shared/Full 双空间建筑沙盘烘焙器，或自动化零 GC 与 `SharedVolume` 包围盒门禁套件的开发者。

---

## 1. 环境准备与打开工程 / Opening in Unity 6

1. 安装 **Unity 6000.3.25f1**（勾选 Android Build Support + OpenJDK + Android SDK & NDK）。
2. 克隆本仓库并在 Unity Hub 中以项目目录打开（需已安装 Git，Unity Package Manager 会自动拉取 `Packages/manifest.json` 中的 `PICO-Unity-SDK` `SpatialAdapter`/`XR` 与 `gltf-exporter`）。
3. 打开主场景 `Assets/Scenes/XiangYangMain.unity`，或在 Unity 顶部菜单直接执行：
   - `XiangYang -> 1. Build Scene Only`（`XiangYangSceneBuilder.BuildSceneOnly`：重烘焙 32 份共享材质、双 `SpatialCamera` 场景与程序化网格）
   - `XiangYang -> 2. Verify All Gates`（`XiangYangSceneBuilder.VerifyOnly`：执行全套天文精度、100 次双空间切换、0 B GC 与 `SharedVolume` 包围盒校验）
   - `XiangYang -> 3. Build, Verify & Export APK`（`XiangYangSceneBuilder.BuildAndVerify`：一键建场景 → 过门禁 → 导出纯离线 Android APK）

---

## 2. 复用五大核心开源模块 / Reusing Top 5 Open-Source Modules

### 模块 1：纯离线 NOAA / Spencer 太阳天文与真太阳时求解器

- **源码路径**：
  - `Assets/XiangYang/Scripts/Sim/SolarAstronomy.cs`
  - `Assets/XiangYang/Scripts/Sim/XiangYangTypes.cs`
- **无引擎依赖设计**：除 `ComputeRoomToSunDirection()` 返回 `UnityEngine.Vector3` 外，全部天文核心均使用纯 `System.Math` 双精度计算（**0 B GC、零网络、零地图 API**）：
  - `SolarAstronomy.ComputeSolarPosition(latDeg, lonDeg, dayOfYear, beijingHour)`：按 NOAA / Spencer (1971) 傅里叶级数输出赤纬 $\delta$、均时差（EoT）、真太阳时（TST）、时角（HA）、高度角 $\alpha$ 与无奇异点方位角（`Atan2(east, north)`，规避天顶附近反余弦奇点，广州夏至天顶偏北 `0.32°` 仍精确无抖动）。
  - `SolarAstronomy.ComputeSolarNoon(latDeg, lonDeg, dayOfYear, out noonBeijingHour, out noonAltitudeDeg)`：3 次均时差不动点迭代，精度 `< 0.001 min`。
  - `SolarAstronomy.ComputeBeijingHourForTrueSolarTime(latDeg, lonDeg, targetDayOfYear, targetTrueSolarTimeMin)`：反向补偿不同节气间的均时差漂移（如冬夏至 `3.50 min` EoT 差），用于「冬夏瞬切」与科学四季延时锁定真太阳时刻。
- **快速扩展城市 / 朝向 / 楼层预设**：直接在 `XiangYangCatalog`（`Assets/XiangYang/Scripts/Sim/XiangYangTypes.cs`）追加 `CitySpec`、`OrientationSpec` 或 `OcclusionPreset`，并同步更新 `XiangYangController.cs` 中的零 GC 按钮标签缓存数组（`CachedCityBtnLabels` 等）即可生效。

### 模块 2：纯解析地板 / 墙面 / 家具光斑投影与 0–4m+ 黄铜进深尺

- **源码路径**：
  - `Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs`
  - `Assets/XiangYang/Scripts/Visual/XiangYangController.cs`（`UpdateFloorDepthRulerZeroGC`、`ToggleSolsticeCompare`）
- **核心原理**：
  - 不使用实时 Shadow Map、不使用 PhysX Raycast、不使用自定义 HLSL。`SunPatchProjector.Project()` 在预分配缓冲（`_polyA[16]`、`_polyB[16]`、24 块 `SunTransformPose` 光斑池、12 条体积丁达尔光带、12 颗微尘）中完成解析射线-平面交点与 2D Sutherland-Hodgman 多边形裁剪，同时投影到地板（`y = 0.012 m`，最大裁剪进深 `4.38 m`）、后墙/左右侧墙与沙发/茶几/书桌接收面，并驱动茶几与书桌的解析移动地影。
  - 地板 `0–4.0 m` 黄铜建筑进深尺在 `XiangYangController.UpdateFloorDepthRulerZeroGC()` 中严格 0 B GC 更新；当冬至进深超过 `4.0 m`（如北京冬至正午 `4.38 m`）时，进度条停靠至 `4m+` 双线止档（`4.08 m`），32pt 置顶 HUD 透明显示精确值 `4.38m(4m+)`；按下「冬夏瞬切」后，青色对照标与差值轨实时锁存切换前节气的进深。

### 模块 3：18 层对面楼解析射线遮挡与真实分段日照时间轴

- **源码路径**：
  - `Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs`（`ComputeUnoccludedApertures`、`ComputeDailyMetrics`）
  - `Assets/XiangYang/Scripts/Visual/XiangYangController.cs`（`UpdateDaylightSpanBar`）
- **核心原理**：
  - `ComputeUnoccludedApertures()` 将对面楼屋檐高度角与左右立面边界解析反投回 `2.20 m × 1.60 m` 窗洞平面，拆分为最多 3 个未遮挡子窗洞矩形（左绕射带 / 屋顶上方越檐带 / 右绕射带），精确计算实时未遮挡比例 `unoccludedWindowFraction`。
  - `ComputeDailyMetrics()` 以 10 分钟步长（`05:00..21:00` 共 97 采样点）全零分配扫描全日日照，把连续直射区间写入 `DailyDaylightMetrics` 的固定 4 段槽位（`seg0..seg3`）；低层 3F 在北京冬至被对面 18 层楼正午遮挡时，自动拆分为上午/下午两段独立金色日照条（中间留出真实正午遮挡断层），22F 高层则呈现单段连续金条。

### 模块 4：0 自定义 HLSL 的 SpatialAdapter Shared / Full 双空间建筑沙盘构建器

- **源码路径**：
  - `Assets/Editor/XiangYangSceneBuilder.cs`
  - `Assets/Editor/XiangYangProceduralAssets.cs`
  - `Assets/XiangYang/Scripts/Input/XiangYangInputController.cs` & `XiangYangInteractable.cs`
- **架构约束与复用要点**：
  - 场景内预置 **2 个 `SpatialCamera`**：`SpatialCamera_Full`（`Unconstrained`，`OpenWindowOnLoad = true`，1:1 人尺客厅）与 `SpatialCamera_Shared`（`Constrained`，`XiangYangSharedVolumeConfig.asset`，输入 `1.60m × 1.20m × 1.28m` → 输出 `1.44m × 1.08m × 1.152m`，严格 `0.90×` 三轴等比零拉伸）。
  - 全仓严格 **`0` 个自定义 `.shader`/`.hlsl`/`.shadergraph`**、**`32 / 32`** 共享 URP Lit/Unlit 材质、**`0` 运行时 `Instantiate()`**、**`0` 材质克隆**。
  - 所有 8 个程序化网格与 5 件 PICO AI Generation Service Hero 家具 `.obj` 均满足原点居中 Z 轴对称（`Asymmetric Z AABB = 0`），Shared Space 模式下自动隐藏天花与后墙并启用 `DioramaSectionCaps` 胡桃木/黄铜剖面切边与三道 3D 太阳轨迹弧。

### 模块 5：自动化 `BuildAndVerify` 零 GC 与 `SharedVolume` 包围盒门禁套件

- **源码路径**：
  - `Assets/Editor/XiangYangVerifier.cs`
  - `Assets/Editor/XiangYangSceneBuilder.cs`
  - `Assets/XiangYang/Scripts/XiangYangProbeRunner.cs`
- **覆盖门禁**：
  1. **Gate 1（天文与光学物理门禁）**：北京/上海冬至正午高度角（`26.68°` / `35.35°`）、乌鲁木齐冬至真太阳正午（`14:07 CST`）、夏至 `<` 冬至退潮进深（`0.69 m < 4.38 m`）、3F vs 22F 遮挡面积/时长/分段数（2 段 vs 1 段）、正西 17:30 西晒预警、3 窗格光斑/光束/微尘/动态家具地影、墙顶冷暖分区、冬夏瞬切 3 连击真太阳时误差 `< 0.05 min`（实测 `< 0.001 min`）、HUD 全部 `SpatialAdapterNativeText` 非空检查；
  2. **Gate 2 & 2B（100 次双空间切换 + SharedVolume 零越界门禁）**：验证 `SharedVolume` 三轴等比缩放、连续 100 次 `Full ↔ Shared` 切换 `0` 异常与状态复原，并遍历 `3F / 10F / 22F` 及 `6°` 特写偏航检查 `roomRoot` 与 `hudRoot` 下所有活跃 `MeshRenderer` 包围盒严格位于 `SharedVolume` 内（`0` 越界）；
  3. **Gate 3 & 3B（零 GC 拖拽 + 资产/合规静态门禁）**：365 天 × 12 小时 = `4,380` 次几何求解与完整 `BeginScrubDrag -> SetDayOfYear + SetBeijingHour -> EndScrubDrag` 连续拖拽热路径均为 **`0 B` 托管堆分配、`gen0Delta = 0`、`matDelta = 0`**；同时校验 `<= 32` 材质、`0` 自定义 HLSL、`0` 运行时 `Instantiate`、免责声明文案一致、以及运行时脚本零网络 API。

---

## 3. 命令行无头验证与真机 ADB 探针 / Headless CI & ADB Probes

在终端执行 Unity Batchmode 无头校验或构建（macOS 示例路径，请按本机 Unity 安装目录调整）：

```bash
UNITY_BIN="/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity"

# 1. 仅运行全套自动化门禁（天文 + 100x 双空间 + SharedVolume 零越界 + 4,380 次 0 B GC + 合规检查）
"$UNITY_BIN" -batchmode -quit -nographics \
  -projectPath "$(pwd)" \
  -executeMethod XiangYang.Editor.XiangYangSceneBuilder.VerifyOnly \
  -logFile -

# 2. 仅重新烘焙场景、材质与程序化网格
"$UNITY_BIN" -batchmode -quit \
  -projectPath "$(pwd)" \
  -executeMethod XiangYang.Editor.XiangYangSceneBuilder.BuildSceneOnly \
  -logFile -

# 3. 完整建场景 + 过全套门禁 + 导出纯离线 Android APK（输出至 Builds/p5-xiangyang-debug.apk）
"$UNITY_BIN" -batchmode -quit \
  -projectPath "$(pwd)" \
  -buildTarget Android \
  -executeMethod XiangYang.Editor.XiangYangSceneBuilder.BuildAndVerify \
  -logFile Logs/build_and_verify.log
```

真机 / 模拟器安装 APK 后，可通过 `XiangYangProbeRunner`（`Assets/XiangYang/Scripts/XiangYangProbeRunner.cs`）一键切换验证场景并在 `adb logcat -s SpatialProbe` 读取结构化 JSON 遥测：

```bash
# 北京正南 22F 冬至正午（1:1 全空间，4.38m 满室直射）
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode winter_noon

# 北京正南 22F 夏至正午（光斑退潮至 0.69m）
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode summer_noon

# 北京正西 22F 夏至 17:30（午后西晒金光 + 警示）
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode west_sunset

# 北京正南 低层 3F 冬至正午（对面 18 层楼遮挡 + 分段日照轴）
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode occlusion_3f

# Shared Space 桌案建筑剖面沙盘 + 3D 太阳轨迹弧
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode tabletop_shared

# 一键冬夏瞬切（锁定真太阳时 + 4.38m <-> 0.69m 地板黄铜尺对照）
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode solstice_flip_once

# 设备端连续 100 次 Full <-> Shared 切换稳定性压测
adb shell am start -n com.oliverluo.xiangyang/com.unity3d.player.SpatialAdapterPlayerActivity --es xiangyang_mode switch100
```

---

## Quick English Summary

1. **Open**: Install **Unity `6000.3.25f1`** with Android Build Support, open this repository in Unity Hub, and let Unity Package Manager resolve `Packages/manifest.json` (`PICO-Unity-SDK` SpatialAdapter + URP).
2. **Reuse**:
   - Copy `Assets/XiangYang/Scripts/Sim/SolarAstronomy.cs` + `XiangYangTypes.cs` for a pure-C#, zero-GC, offline NOAA/Spencer solar position & true-solar-time solver (`< 0.001 min` fixed-point noon/EoT convergence).
   - Copy `Assets/XiangYang/Scripts/Sim/SunPatchProjector.cs` for analytic floor/wall/furniture sun-patch projection, 18-story opposite-building aperture occlusion clipping, and 10-minute segmented daily sunlight metrics—with zero shadow maps, zero physics raycasts, and zero custom HLSL.
   - Reference `XiangYangController.cs` and `XiangYangSceneBuilder.cs` for the `0–4m+` brass floor depth ruler, segmented daylight timeline, and 0-HLSL Dual-Space (`Full` 1:1 Unconstrained ↔ `Shared` `0.90×` Constrained tabletop cutaway diorama) `SpatialAdapter` architecture.
3. **Verify**: Run `XiangYang -> 2. Verify All Gates` or `-executeMethod XiangYang.Editor.XiangYangSceneBuilder.VerifyOnly` in batchmode to validate astronomical accuracy, 100× Dual-Space switches, zero `SharedVolume` bounds overflows, and strictly `0 B` GC across 4,380 scrub evaluations.
