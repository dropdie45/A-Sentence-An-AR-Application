# A Sentence, An AR Application

> **一句话生成一个华为 AR Engine 教学应用** —— 面向 **Unity 2018.4.x（Built-in）** 与 **Unity 2022（URP）** + **Huawei AR Engine** 的标准化 AR 教学应用模板仓库，内置纯白极简 UI 插件、国际版三语多语言框架、跨场景平面/锚点持久化、小尺寸 AR 双层接地阴影体系、可选 AI 语音角色插件，以及可直接喂给 AI 编程助手的通用开发工作流文档。

---

## 核心特性

1. **纯白极简纯图标 UI 插件（`Assets/LabPlugins/UI`）**
   - 保留上方导航栏「隐藏、重载、退出、截图」4 个原生按钮的大小、位置与功能。
   - 场景切换按钮位于**上方操作栏隐藏按钮右侧**，采用**图像生成的精致无框纯白透明底极简图标**（不带 Unity 默认方框/文字），编辑态与运行态一致。
   - 启用 AI 插件时，**AI 按钮位于刷新按钮左侧**：未放置物体前不可点击，放置后点击高亮并显示师小E（未点击时默认隐藏），保留**长按 2 秒返回 `Login` 场景**功能。
2. **开箱即用的国际版三语架构（`Assets/LabPlugins/Shared` + `Assets/StreamingAssets/Languages.json`）**
   - 内置 `LanguageManager`（`BeforeSceneLoad` 自动引导），自动跟随系统语言在 **简体中文（`zh`）/ 繁体中文（`zt`）/ 英文（`en`）** 间切换。
   - 统一初始扫描提示文案：**「请扫描平面」**（`請掃描平面` / `Scan a flat surface`）。
3. **场景预置红线、总父物体统一缩放旋转 & 跨场景保留 AR 平面**（`Assets/Experiments/Common`）
   - 所有实验模型、角色与 UI `GameObject` 必须直接预置在场景层级中（严禁在 Play 状态下由代码动态生成并摆放），保证编辑态所见即所得。
   - `ModelManipulator` 挂载在总父物体 `AR Experiment Placement` 上，实验模型与可选 AI 角色作为子节点随 AR 锚点同步落位、同步旋转与双指缩放。
   - 场景切换时自动保留 `ARSession`、已扫描平面与已放置锚点，切换场景无需重新扫描；点击顶部重载按钮可完整重置会话。
4. **小尺寸 AR 模型高质量阴影 + 双层接地阴影 Shader**
   - `ARShadowCatcher.shader`：公共根节点单一透明接影平面，捕获主方向光实时软阴影（零自投影、零双重叠影、未放置前无阴影）。
   - `ARBaseContactShadow.shader`：圆角矩形 SDF 底座周边柔和接触阴影，贴合实验台/容器底座四周，消除 AR 漂浮感。
5. **可选 AI 插件（`Assets/LabPlugins/AI`）**
   - 含虚拟角色（师小E）、大模型问答、语音识别/合成与 OVRLipSync 口型同步（已修复 Unity 2018.4 豆包 TTS 流式回调重复播前 3 字的问题）。
   - **默认作为可选项**：每次新建 AR 项目前，AI 助手应先向用户确认是否需要启用 AI 插件。
6. **防盗版与 Login 场景保护**
   - 保持现有反作弊/防盗版场景与 `Login` 场景原样，**不改为实时渲染**；完整保留挂载 `DrawAboutLogo` 脚本后点击右下角 Logo 显示激活相关信息的功能。

---

## 仓库目录结构

```text
A-Sentence-An-AR-Application/
├── README.md
├── .gitignore
├── Docs/
│   ├── AREngine_Project_Workflow.md       # 【核心】AR 项目通用开发工作流规范（供人/AI 直接执行）
│   └── LabPlugins/
│       ├── 项目使用说明.md                 # AI 与 UI 插件配置、操作与验收手册
│       └── 项目技术文档.md                 # AI 与 UI 插件源码链路、接口契约与排障指南
├── Tools/
│   └── LabPlugins/
│       └── export.py                      # 插件 GUID 依赖完整性与发布包扫描脚本
├── SDK/
│   └── Unity2022_URP/
│       └── Huawei_AR_Engine_unitySDK_v2.0.0_Unity2022.unitypackage  # Unity 2022 URP 适配补丁包
└── Assets/
    ├── Anti-piracy.unity                  # 防盗版/激活入口场景（保持静态 2D UI，不改为实时渲染）
    ├── Script/AntipiracyScripts/          # 防盗版核心脚本
    ├── HuaweiARUnitySDK/                  # 华为 AR Engine Unity SDK（Unity 2018.4 Built-in 直接可用）
    ├── Examples/Common/                   # 平面可视化器与 WorldAR 基础配置
    ├── LabPlugins/
    │   ├── UI/                            # 纯白极简 UI 模板与原生导航栏图标
    │   ├── Shared/                        # 多语言 LanguageManager / Localized / SceneSwitcherUI
    │   ├── AI/                            # 【可选】AI 问答、语音、角色插件及 AI 按钮图标（Art/AI UI/AIButton1.png）
    │   └── Editor/LabPluginExporter.cs    # Unity 批量导出 LabAI / LabUI unitypackage 入口
    ├── Experiments/Common/
    │   ├── Scripts/                       # ARExperimentPlacementController / ModelManipulator / ExperimentSceneSwitcher / BillboardLabel
    │   └── Shaders/                       # ARShadowCatcher.shader / ARBaseContactShadow.shader
    ├── Resources/
    │   ├── Textures/                      # DrawAboutLogo.cs 与防盗版 Logo / 关于界面图集
    │   ├── ARShadowCatcher.mat            # 实时方向光透明接影材质
    │   └── ARBaseContactShadow.mat        # 圆角矩形 SDF 底座接触阴影材质
    └── StreamingAssets/
        └── Languages.json                 # 三语多语言词库模板（zh / zt / en）
```

---

## 快速开始

### 1. 克隆本模板仓库
```bash
git clone https://github.com/dropdie45/A-Sentence-An-AR-Application.git
```

### 2. 按 Unity 版本选择接入方式

#### 方案 A：Unity `2018.4.28f1`（Built-in 管线）
- 直接将仓库中的 `Assets/` 下对应目录复制到你的 Unity 项目 `Assets/` 中（若不需要 AI 助手，可跳过 `Assets/LabPlugins/AI/`）。
- 参考 `Docs/AREngine_Project_Workflow.md` 配置 `ProjectSettings/QualitySettings.asset` 的小尺寸 AR 软阴影参数。

#### 方案 B：Unity `2022`（URP 管线）
1. 导入仓库内的 [SDK/Unity2022_URP/Huawei_AR_Engine_unitySDK_v2.0.0_Unity2022.unitypackage](SDK/Unity2022_URP/Huawei_AR_Engine_unitySDK_v2.0.0_Unity2022.unitypackage)（`HuaweiARURPDefineHelper` 会自动识别 URP 并添加 `HUAWEI_AR_URP` 宏）。
2. 在项目的 `UniversalRendererData`（Renderer Asset）中点击 **Add Renderer Feature** → 添加 **`HuaweiARBackgroundRendererFeature`**。
3. 在 `Player Settings → Android` 中设置 **OpenGLES3 Only**（关闭 Auto Graphics API / Vulkan）、**IL2CPP + ARM64**，相机挂载 `BackGroundRenderer` 并赋 `ARBackground.mat` 即可。
4. 如需使用本仓库的 UI/Shared/AI 插件与多语言框架，同样按需复制 `Assets/LabPlugins/` 与 `Assets/StreamingAssets/Languages.json`。

### 3. 一句话驱动 AI 开发新 AR 应用
在你的 AI 编程工具中打开目标工程后，直接让 AI 阅读 [Docs/AREngine_Project_Workflow.md](Docs/AREngine_Project_Workflow.md) 并说出你的需求，例如：

> 请阅读 `Docs/AREngine_Project_Workflow.md`，帮我做一个包含「场景1：XXX」「场景2：XXX」的华为 AR Engine 教学应用，不启用 / 启用 AI 插件。

---

## 详细规范文档
完整的设计规范、层级约束、Shader 避坑与插件参考手册请查阅：
- [Docs/AREngine_Project_Workflow.md](Docs/AREngine_Project_Workflow.md)（AR 通用开发工作流总纲）
- [Docs/LabPlugins/项目使用说明.md](Docs/LabPlugins/项目使用说明.md)（AI & UI 插件使用与集成手册）
- [Docs/LabPlugins/项目技术文档.md](Docs/LabPlugins/项目技术文档.md)（AI & UI 插件底层技术与接口文档）
