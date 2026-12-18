# Third-Party Assets & Provenance —《向阳 XiangYang / Sunroom》Unity 源码仓

> **Repository**: `Oliver-Luo/xiangyang-sunroom-unity`（《向阳》v4.0.0 Unity 6 + SpatialAdapter 完整工程源码）  
> **Companion VibeLab Publish Repo**: [Oliver-Luo/xiangyang-sunroom](https://github.com/Oliver-Luo/xiangyang-sunroom)  
> **License**: MIT License — Copyright (c) 2026 Oliver-Luo  
> **Audit Date**: 2026-12-18

本文件透明列出本仓库所有原创代码/程序化几何/贴图、AI 辅助生成资产以及官方 SDK 依赖的来源与许可协议。本仓库**不包含任何付费 Unity Asset Store 资源包、CC-BY-NC 冲突素材、自定义 HLSL 着色器、第三方版权字体/音频、外部地图/网络请求，或签名密钥/凭据**。

---

## 1. 原创代码与程序化资产（MIT）

| 类别 / Category | 仓库路径 / Path | 数量 / Count | 来源说明 / Provenance | 许可证 / License |
| --- | --- | --- | --- | --- |
| 运行时与编辑器 C# 源码 | `Assets/XiangYang/Scripts/**`（7 个 `.cs`）<br>`Assets/Editor/XiangYang{ProceduralAssets,SceneBuilder,Verifier}.cs`（3 个 `.cs`） | 10 个 `.cs`（0 个模板脚本） | 作者 100% 原创（纯离线双精度 NOAA/Spencer 太阳天文求解器、解析地板/墙面/家具光斑与对面 18 层楼射线遮挡裁切器、0–4m+ 黄铜地板进深尺与分段日照时间轴控制器、0-HLSL SpatialAdapter Shared/Full 双空间沙盘构建器、自动化 `BuildAndVerify` 零 GC 与 `SharedVolume` 包围盒验证门禁） | MIT |
| 程序化建筑网格与 SpatialAdapter 导出产物 | `Assets/XiangYang/Generated/Meshes/*.asset`（8 个网格）<br>`Assets/StreamingAssets/SpatialAdapterExport/**`（38 个 `.glb`） | 8 个程序化网格 + 38 个 `.glb` | `ChamferedBox`、`ChamferedCylinder`、`SmoothSphere`、`ArcCapsule`、`LampShadeCone`、`SunQuadXZ`、`SunBeamRibbon`、`SheerCurtainDrape` 均由 `XiangYangProceduralAssets.cs` 确定性生成（原点居中、Z 轴严格对称，`Asymmetric Z AABB = 0`）；`SpatialAdapterExport/` 为 PICO `SpatialAdapter` 从主场景与 36 份共享材质自动导出的 `.glb`（含 `XiangYangMain.unity.glb`、36 份材质 `.glb` 与 1 份 URP `Lit.mat.glb`） | MIT |
| 共享 URP 标准材质（0 自定义 HLSL） | `Assets/XiangYang/Generated/Materials/*.mat` | 36 份材质（`<= 36` 预算；`0` 个 `.shader`/`.hlsl`/`.shadergraph`） | 仅使用 Unity URP 内置 `Universal Render Pipeline/Lit` 与 `Unlit` 着色器及作者参数配置，严格满足 SpatialAdapter 零自定义 HLSL 管线要求 | MIT（配置）/ Unity Companion License（内置着色器） |
| 程序化解析光学与 UI 遮罩贴图 | `Assets/XiangYang/Textures/Arch/{SunPatchSoft,SunBeamFade,ContactShadowSoft}.png`<br>`Assets/XiangYang/Generated/Textures/HudBevelAO.png` | 4 张 PNG | 纯解析数学生成（4% 锐边光斑羽化、体积丁达尔光束衰减、地面接触影与 HUD 倒角 AO 遮罩） | MIT |
| 空间字体与音频 | 无内嵌字体 / 无外部音频文件 | 0 个 `.ttf`/`.otf`，0 个音频文件 | 全部空间文字通过 PICO `SpatialAdapterNativeText` 调用系统原生字体渲染，零第三方字体版权风险 | 系统内置 / OS Built-in |

---

## 2. AI 辅助生成的原创资产声明（MIT）

### 2.1 九件英雄级软装与窗台 3D PBR 网格与贴图（`Assets/XiangYang/Models/` & `Assets/XiangYang/Textures/Hero/`）

作者通过 **PICO AI Generation Service（Tripo v3.1）** 根据原创建筑软装提示词定向生成原始 3D 模型，经本地脚本后处理为单连通水密且原点对称（`min == -max`）的 Unity `.obj` 网格，并统一解包烘焙为 `512×512` URP/glTF 双协议 PBR 贴图组（`BaseMap`、OpenGL 切线空间 `Normal`、双协议 `R/A + G/B` `MetallicSmoothness` 与腔体增强 `AO`），无任何第三方版权模型：

| 资产 / Asset | 网格路径 / Mesh Path | 顶点数 / Verts | 三角面 / Tris | 配套 PBR 贴图（`512×512` PNG） | 许可证 / License |
| --- | --- | ---: | ---: | --- | --- |
| 燕麦麻布三人沙发 | `Assets/XiangYang/Models/Hero_Sofa.obj` | 10,371 | 16,112 | `Hero_Sofa_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 白橡木茶几（含茶壶与书籍） | `Assets/XiangYang/Models/Hero_CoffeeTable.obj` | 8,803 | 12,932 | `Hero_CoffeeTable_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 日式白橡木与圈绒单人扶手椅 | `Assets/XiangYang/Models/Hero_Armchair.obj` | 8,542 | 11,324 | `Hero_Armchair_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 拉丝黄铜百褶落地灯 | `Assets/XiangYang/Models/Hero_FloorLamp.obj` | 6,441 | 9,540 | `Hero_FloorLamp_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 竖纹陶盆琴叶榕绿植 | `Assets/XiangYang/Models/Hero_Plant.obj` | 13,833 | 20,148 | `Hero_Plant_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 窗台蜷睡晒太阳橘猫（v3.0.0 新增） | `Assets/XiangYang/Models/Hero_SunCat.obj` | 7,184 | 11,208 | `Hero_SunCat_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 窗台黄铜赤道浑天仪日晷（v3.0.0 新增） | `Assets/XiangYang/Models/Hero_Sundial.obj` | 8,048 | 11,850 | `Hero_Sundial_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 北欧白橡木与深古铜书桌组（含笔记本、陶瓷杯与黄铜台灯，v4.0.0 新增） | `Assets/XiangYang/Models/Hero_WorkDesk.obj` | 11,311 | 16,360 | `Hero_WorkDesk_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| 侘寂陶瓷与黄铜花器托盘组（v4.0.0 新增） | `Assets/XiangYang/Models/Hero_LedgeVessels.obj` | 11,920 | 19,758 | `Hero_LedgeVessels_{BaseMap,Normal,MetallicSmoothness,AO}.png` | MIT（原创；PICO AI Generation Service 辅助生成声明） |
| **合计 / Total Hero Budget** | **9 件 Hero PBR 模型** | **86,453** | **129,232** | **36 张 PBR 贴图** | **MIT** |

### 2.2 建筑表面 PBR 贴图、四时段天空全景与图标（`Assets/XiangYang/Textures/Arch/` & `Assets/XiangYang/Generated/`）

由作者定向生成的原创建筑材质、天空图像与图标经本地无缝化、Sobel 切线法线与粗糙度通道派生制作，无任何第三方图库版权：

| 贴图系列 / Texture Family | 文件路径 / Files | 分辨率 | 来源与派生说明 / Provenance | 许可证 / License |
| --- | --- | --- | --- | --- |
| 北欧白橡木地板 | `Arch_FloorOak_{BaseMap,Normal,MetallicSmoothness}.png`（3 张） | `512×512` | 原创橡木宽板纹理（2×2 纵向拼铺）+ 派生拼缝倒角法线与缎面油漆光滑度 | MIT（原创；AI 辅助生成声明） |
| 编织羊毛圈绒地毯 | `Arch_RugBoucle_{BaseMap,Normal,MetallicSmoothness}.png`（3 张） | `512×512` | 原创无边圈绒纹理 + 派生羊毛微浮雕法线与哑光粗糙度 | MIT（原创；AI 辅助生成声明） |
| 威尼斯莱姆石艺术灰泥墙 | `Arch_WallPlaster_{BaseMap,Normal}.png`（2 张） | `256×256` | 原创无缝灰泥纹理 + 派生批刀浮雕法线（供 `MatWallSunlit`/`MatWallSunset`/`MatWallShade` 复用） | MIT（原创；AI 辅助生成声明） |
| 侘寂石膏拱门浮雕挂画 | `Arch_WallArt_{BaseMap,Normal}.png`（2 张） | `512×512` | 原创满幅石膏拱门画布 + 派生浮雕法线 | MIT（原创；AI 辅助生成声明） |
| 现代高层住宅外立面 | `Arch_OppFacade_{BaseMap,Normal,MetallicSmoothness}.png`（3 张） | `512×512` | 原创高层住宅立面（2×2 平铺）+ 派生阳台退台法线与玻璃/石材反射遮罩 | MIT（原创；AI 辅助生成声明） |
| 四时段写实天空全景 | `Arch_Sky{Noon,Sunset,Dawn,Dusk}.png`（4 张） | `768×432` | 2 张原创晴空卷云与金色日落全景经窗带构图裁剪与晨昏调色派生 | MIT（原创；AI 辅助生成声明） |
| 应用图标 | `Assets/XiangYang/Generated/AppIcon_1024.png` | `1024×1024` | 原创阳光窗格与建筑温暖光影启动图标，无第三方商标或受保护形象 | MIT（原创；AI 辅助生成声明） |

---

## 3. 官方引擎、SDK 包与标准工程配置资产

### 3.1 Unity Package Manager 依赖（`Packages/manifest.json`）

以下依赖通过 Unity 官方 Registry 或 GitHub `Pico-Developer` 公开仓库自动拉取，**未将任何第三方 SDK 源码拷贝入 `Assets/`**：

| Package | 来源 / Source | 许可证 / License |
| --- | --- | --- |
| Unity 6 (`6000.3.25f1`) + URP `17.3.0` + XR Hands `1.7.3` + XR Interaction Toolkit `3.3.2` + XR Management `4.6.1` + Input System `1.20.1` + Built-in Modules | Unity Registry (`packages.unity.com`) | Unity EULA / Unity Companion License |
| `com.bytedance.pico.spatialadapter`、`com.bytedance.pico.xr` | `https://github.com/Pico-Developer/PICO-Unity-SDK.git` | PICO SDK EULA |
| `com.bytedance.ide.trae`、`com.bytedance.pico.mcp-extensions`（仅编辑器可选） | `https://github.com/Pico-Developer/*` | PICO / ByteDance Editor EULA |
| `com.unity.formats.usd`（PICO fork，仅编辑器） | `https://github.com/Pico-Developer/usd-unity-sdk.git` | Apache-2.0 |
| `com.plattar.unitygltf`（PICO fork，仅编辑器导出 `.glb`） | `https://github.com/Pico-Developer/gltf-exporter.git` | MIT |

### 3.2 工程内标准 SDK / Android 配置文件

| 路径 / Path | 说明 / Description | 许可证 / License |
| --- | --- | --- |
| `Assets/Resources/PXR_*.asset`、`PXR_DebuggerPanel.prefab`、`PXR_PICODebugger.prefab`、`PXR_PICODebuggerActions.inputactions` | PICO Unity XR SDK 默认配置与调试面板（`PXR_PlatformSetting.appID` 为空，无凭据） | PICO SDK EULA |
| `Assets/XR/**`、`Assets/XRI/**`、`Assets/Settings/**`、`Assets/Editor/SpatialAdapter{ExporterSettings,ResourceData}.asset`、`Assets/InputSystem_Actions.inputactions` | Unity XR Management / XRI / URP / SpatialAdapter 标准工程配置资产 | Unity Companion License / PICO SDK EULA |
| `Assets/Plugins/Android/{AndroidManifest.xml,LauncherManifest.xml,gradleTemplate.properties}` | PICO `SpatialAdapter` Android 窗口容器清单与 Gradle 属性模板（无签名密钥、无网络权限注入） | MIT / PICO SDK EULA |

---

## 4. 安全、合规与体积自检声明

- **0 密钥 / 0 签名凭据**：仓库不含任何 `.keystore`、`.jks`、`.p12`、密码或 API Token；`ProjectSettings.asset` 中 `androidUseCustomKeystore: 0`，`AndroidKeystoreName` 与 `AndroidKeyaliasName` 均为空，且 `XiangYangSceneBuilder.cs` 显式保持 `useCustomKeystore = false`。
- **0 个人路径 / 0 内网残留**：全仓（含所有文本与二进制文件）字节扫描确认无 `/Users/`、`m_LastProjectPath`、个人/公司邮箱或内网域名；无 `TutorialInfo/Layout.wlt` 模板残留。
- **0 网络 API / 0 外部地图**：`XiangYangVerifier.cs` 在每次校验时自动静态扫描全部运行时脚本，禁止出现 `UnityWebRequest`、`HttpClient`、`WebClient`、`System.Net.Sockets`，并强制校验免责声明文案存在。
- **单文件体积安全**：最大单文件 `Assets/StreamingAssets/SpatialAdapterExport/Assets/Scenes/XiangYangMain.unity.glb` 为 `19.99 MB`（`20,960,972` 字节，远低于 GitHub 50 MB 阈值），无需 Git LFS。
