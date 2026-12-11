# 华为 AR Engine 教学应用通用开发工作流程（标准规范）

> 本文档适用于本 GitHub 仓库下所有基于 **Unity 2018.4.x + Huawei AR Engine + 极简纯白 UI 插件 +（可选）AI 插件** 的 AR 教学实验项目，可直接作为开发者与 AI 编程助手的执行总纲。

---

## 0. 开工前必问确认清单（严禁跳过）

在新建或迁移任何 AR 项目前，必须先向用户确认以下信息：

1. **目标 Unity 版本与渲染管线**：
   - 明确询问用户选择 **Unity 2018.4（Built-in 管线）** 还是 **Unity 2022（URP 管线）**：
     - **Unity 2018.4（Built-in）**：直接使用仓库 `Assets/HuaweiARUnitySDK/`。
     - **Unity 2022（URP）**：导入 `SDK/Unity2022_URP/Huawei_AR_Engine_unitySDK_v2.0.0_Unity2022.unitypackage`（`HuaweiARURPDefineHelper` 自动识别 URP 并添加 `HUAWEI_AR_URP` 宏），在 `UniversalRendererData` 中添加 **`HuaweiARBackgroundRendererFeature`**，在 `Player Settings → Android` 设为 **OpenGLES3 Only**（关闭 Auto Graphics API / Vulkan）、**IL2CPP + ARM64**，并在相机挂载 `BackGroundRenderer` 赋 `ARBackground.mat`。
2. **实验场景规划**：本应用包含几个实验场景？各自的名称、核心交互按钮与物理/化学逻辑是什么？
3. **是否接入 AI 插件（可选项）**：
   - ⚠️ **AI 插件不是默认必装项，开工前必须明确询问用户是否需要接入**（包含虚拟角色如师小E、大模型问答、语音识别/合成与口型同步）。
   - 若用户确认启用，再进一步确认：角色默认摆放位置、默认语音音色（如中学「阳光青年」或小学「天才童声」）。
4. **是否接入防盗版/激活插件**：是否需要 `Anti-piracy` 场景与 `DrawAboutLogo` 激活入口。
5. **打包方式**：是否由 AI 自动构建 Android APK，还是仅完成脚本/场景配置与编译校验、由用户手动打包。

---

## 1. 仓库标准目录与核心模块

```text
ProjectRoot/
├── Docs/
│   └── AREngine_Project_Workflow.md      # 本通用工作流规范
├── Assets/
│   ├── HuaweiARUnitySDK/                 # 华为 AR Engine SDK（严禁混入 Vuforia 残留）
│   ├── Examples/Common/                  # TrackedPlaneVisualizer / WorldARConfig 等
│   ├── LabPlugins/
│   │   ├── UI/                           # 纯白极简 UI 插件（上方导航栏模板与原生图标）
│   │   ├── Shared/                       # 多语言 LanguageManager / Localized / SceneSwitcherUI
│   │   └── AI/                           # 【可选】AI 问答、语音与角色插件
│   ├── Resources/
│   │   ├── ARShadowCatcher.mat           # 实时方向光透明接影材质（Resources 确保打进包体）
│   │   ├── ARBaseContactShadow.mat       # 圆角矩形 SDF 底座周边接触阴影材质
│   │   └── SceneIcons/                   # 无框纯白极简场景切换图标（Sprite）
│   ├── StreamingAssets/
│   │   └── Languages.json                # 项目三语多语言词库（zh / zt / en）
│   ├── Scenes/                           # 各实验主场景（按顺序注册进 EditorBuildSettings）
│   └── Experiments/
│       ├── Common/
│       │   ├── Scripts/                  # ARExperimentPlacementController / ModelManipulator / ExperimentSceneSwitcher
│       │   └── Shaders/                  # ARShadowCatcher.shader / ARBaseContactShadow.shader
│       └── <ExperimentName>/             # 各实验独立的 Models / Materials / Prefabs / Scripts / Shaders
└── <应用名>-<版本号>版本更新信息.txt
```

> **迁移红线**：从旧 Vuforia 工程迁移时，严禁导入任何 `Vuforia`、`RealSeerSDK`、`StreamingAssets/QCAR`、`StreamingAssets/Vuforia` 及旧版原生库。

---

## 2. 纯白极简纯图标 UI 规范

所有实验场景均基于 `Assets/LabPlugins/UI/Scenes/UI.unity` 模板构建，统一遵循纯白极简纯图标视觉体系：

### 2.1 上方导航栏与截图规范（严禁破坏原位与原功能）
以下 4 个原生按钮必须**完整保留原大小、原位置（RectTransform）、原图标与原功能绑定**：
- **隐藏按钮** → `HideMenu.toggleMode()`（右侧操作区与上方场景切换按钮需加入 `controlButtons` 同步收起/展开）
- **重载按钮** → `QuitGame.ReloadCurrentScene()`（触发完整重置 AR 会话与重新扫描）
- **退出按钮** → `QuitGame.ExitGame()`
- **截图按钮** → 统一走 `CaptureScreenshotMgr.CaptureScreenshot()`（配合 `NativeGallerySaveCompat` 的 `ScreenshotCaptureScope` 自动隐藏 UI Canvas、防重入，并兼容 Android 10+ MediaStore 相册写入与 `persistentDataPath/Screenshots` 备份），禁止改回旧版 `SavePNG`
- **隐藏 AR 调试信息**：正式场景默认隐藏左上角 AR Engine 自带跟踪/调试状态文字，保持画面极简干净。

### 2.2 上方操作栏的场景切换按钮（位于隐藏按钮右侧、纯图标、无边框、无文字）
- **布局位置**：场景切换按钮统一放置在**上方操作栏、隐藏按钮的右侧**，并与隐藏按钮的 `HideMenu.controlButtons` 联动。
- **视觉与图标制作规范**：**禁止使用文字**，**禁止保留 Unity 默认按钮方框/胶囊底图**；图标**不可过于简陋**，必须使用**图像生成功能**生成精致的**极简纯白透明背景图标**（256×256 PNG，抠图透明底、边缘抗锯齿、线宽与顶部刷新/退出/截图图标协调统一）。
- **直接绑定到场景按钮自身的 `Image`**：
  - `Image.sprite` 直接指向对应无框纯白图标 Sprite；
  - `Image.type = Image.Type.Simple`，`Image.preserveAspect = true`；
  - 隐藏按钮下的 `Text (TMP)` / `Text` 子物体；
  - **编辑模式与运行模式均直接显示图标**（不要仅在 Play Mode 下才替换），同时让 `SceneSwitcherUI` 的高亮色直接作用于图标本身。
- 通过 `ExperimentSceneSwitcher` 绑定点击事件，实现多场景无缝切换。

### 2.3 可选 AI 按钮规范（仅启用 AI 插件时加入，位于刷新按钮左侧）
若用户确认启用 AI 插件，必须在上方操作栏接入 **AI 按钮**，并严格遵守以下位置与交互逻辑：
1. **布局位置与图标**：放置在上方操作栏、**刷新（重载）按钮的左侧**；图标直接使用仓库内置的 `Assets/LabPlugins/AI/Art/AI UI/AIButton1.png`。
2. **未放置前不可点击（利用 `Hide.requiredVisibleObject` 零代码实现）**：
   - 在 `AI标识` 挂载的 `Hide` 组件中，将本场景的实验主装置 `<ExperimentRoot>`（或 `Experiment Anchor`）拖入 **`Required Visible Object`**（注意选择由实验流程独立控制激活状态的对象，勿留空，留空时按钮会始终禁用）。
   - 未扫描平面放置实验物体前，`<ExperimentRoot>` 处于隐藏态，AI 按钮自动置灰不可点击；放置激活后自动恢复可点击；游客模式下同样自动禁用。
3. **点击高亮与师小E显隐联动**：
   - 未点击 AI 按钮时，**师小E默认隐藏不显示**；
   - 点击 AI 按钮后，按钮进入**高亮状态**并显示师小E；再次点击取消高亮并隐藏师小E。
4. **长按返回 Login**：必须保留**长按 AI 按钮返回 `Login` 场景**的功能（当前 `LogOut` 代码长按阈值为 `1.5` 秒，需求口述常称 2 秒），严禁遗漏或被点击事件覆盖。

### 2.4 右侧操作区与图标生成/UI 保护
- 所有自定义操作图标均应优先使用**图像生成功能**生成精致的**极简纯白透明背景图标**（256×256 PNG，导入为 `Sprite (2D and UI)`），避免简陋粗糙的几何拼凑。
- 达到参数上下限时自动将对应按钮置灰不可点（`interactable = false`，半透明反馈），离开极限值后自动恢复。
- **严禁覆盖用户已手动调整的场景 UI 布局**：后续迭代如仅改逻辑、材质、模型或 Prefab，不得重新执行场景生成器覆写 `.unity` 文件。

---

## 3. 国际版（多语言）规范

仿照共享插件的多语言架构实现 **简体中文（`zh`）、繁体中文（`zt`）、英文（`en`）** 三语自动适配：

1. **自动引导**：依赖 `Assets/LabPlugins/Shared/Runtime/LanguageManager.cs` 的 `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`，自动检测系统语言（含 Android 原生 Locale 检测）并在应用切回前台时动态响应语言切换。
2. **初始扫描提示文案标准**：
   - 简体中文（`zh`）：`请扫描平面`
   - 繁体中文（`zt`）：`請掃描平面`
   - 英文（`en`）：`Scan a flat surface`
3. **词库维护（双份同步）**：将本项目所有静态文案（世界标签、提示语等）与动态模板（参数面板、状态栏、错误提示）按统一前缀（如 `exp_*`）写入 `Assets/StreamingAssets/Languages.json` 的 `zh`、`zt`、`en` 三个词表，保证三语 Key 100% 对齐；若改动公共插件词条，须同时保持内置 `Assets/LabPlugins/Shared/Resources/Localization/Languages.json` 与 `Assets/StreamingAssets/Languages.json` 一致，且严禁将用户真实输入文本框误绑自动词条替换。
4. **动态脚本接入**：
   - 所有运行时字符串禁止硬编码，统一通过 `Loc.Get(key, fallback)` 与 `Loc.Format(key, fallback, args...)` 读取；
   - 控制脚本在 `Start()` / `OnEnable()` 中订阅 `LanguageManager.Instance.OnLanguageChanged`，在 `OnDestroy()` / `OnDisable()` 中取消订阅，确保语言异步加载完成或切换语言后，提示栏、状态栏与 3D 世界标签立即刷新。

---

## 4. 场景模型层级、预置架构与总父物体缩放旋转

### 4.1 场景预置红线（所有核心 GameObject 必须直接放置在场景中，严禁 Play 状态下代码生成）
- **硬性红线**：所有实验装置、器材模型、支架/底座、3D 世界标签、可选 AI 角色以及 UI 控件等核心 `GameObject`，**必须全部预先放置在 `.unity` 场景层级中**，通过 Inspector 引用直接绑定。
- **严禁**在 Play Mode 运行时通过 `Instantiate(prefab)` 或 `new GameObject()` 动态生成并摆放场景主物体/UI 节点（仅粒子、动态分子实例等纯运行态临时特效除外），确保在 Unity 编辑器默认静态视图中即可**所见即所得**地预览、选中与微调位置、旋转和缩放。

```text
AR Experiment Placement          ← 【总父物体】挂载 ARExperimentPlacementController + ModelManipulator
├── Experiment Anchor            ← 实验装置局部原点 (0, 0, 0)
│   └── <ExperimentRoot>         ← 直接预置在场景中的实验装置本体（含全部器材与子物体）
├── 模型                         ← 【可选】直接预置在场景中的 AI 角色（如师小E）
├── ARShadowCatcher              ← 唯一一块方向光接影平面
└── (实验装置内部) ARBaseContactShadow ← 底座周边 SDF 接触阴影
```

### 4.2 统一缩放与旋转（解决真机不同步/错位）
- **`ModelManipulator` 必须挂载在总父物体 `AR Experiment Placement` 上**，并记录单指累计偏航角 `UserYaw`，双指缩放修改总父物体 `localScale`（同时过滤 UI 触摸 `IsOverUi`）。
- **AR 锚点跟踪必须作用在总父物体上**：
  - 在 `AttachExperiment()` 与 `LateUpdate()` 中，将锚点位姿应用到总父物体自身并叠加用户旋转：
    ```csharp
    transform.SetPositionAndRotation(
        pose.position,
        pose.rotation * Quaternion.Euler(0f, manipulator.UserYaw, 0f)
    );
    ```
  - **严禁**只移动/旋转子物体 `Experiment Anchor`，否则会导致角色停在原点且实验装置无法随单指旋转。
- **未放置前统一隐藏**：真机 `Awake()` 时隐藏总父物体下所有子物体（实验装置 + 角色），待用户点击平面落位后一并显示并启用 `ModelManipulator`。
- **平面可视化器必须生成在世界空间**：`Instantiate(planePrefab)` 不设父节点，避免扫描网格随模型旋转缩放。

---

## 5. 跨场景保留 AR 平面扫描结果与放置锚点

切换实验场景时不能打断用户的空间扫描体验：

1. **区分「场景切换」与「重载/退出」**：
   - 在 `ExperimentSceneSwitcher.Load(sceneName)` 加载新场景前，先调用 `ARExperimentPlacementController.PrepareForSceneSwitch()` 标记持久化状态。
   - `OnDestroy()` 检测到场景切换标记时：仅销毁当前场景的 `TrackedPlaneVisualizer`，**不调用 `ARSession.Stop()`、不 `Detach` 共享 `ARAnchor`**。
   - 点击顶部**重载按钮**或 `OnApplicationQuit()` 时：完整 `Detach` 锚点并调用 `ARSession.Stop()`，清空共享状态以便重新扫描。
2. **新场景无缝恢复**：
   - 若 `sharedSessionCreated` 已为真，跳过 `ARSession.CreateSession()` 与 `Config()`，仅按需 `Resume()` 并刷新 `UpdateDisplayGeometry()`。
   - **已放置状态（`sharedAnchor != null` 且未 `STOPPED`）**：新场景直接复用 `sharedAnchor` 位姿激活实验，无需重扫或再次点击。
   - **已扫描未放置状态（`sharedAnchor == null`）**：首帧通过 `ARFrame.GetTrackables(planes, ARTrackableQueryFilter.ALL)` 同步所有未合并（`GetSubsumedBy() == null`）的水平向上平面并去重，后续帧继续监听 `NEW`，让上一场景扫出的平面立即可见并可点击放置。

---

## 6. 小尺寸 AR 模型高质量阴影与双层接地阴影体系

桌面 AR 模型通常仅 `0.3m ~ 0.5m` 宽，必须针对小尺度做专项阴影优化：

### 6.1 画质与动态阴影距离优化（消除小模型锯齿）
1. **`ProjectSettings/QualitySettings.asset`**（覆盖 Android 默认档及以上）：
   - `shadows: 2`（Soft Shadows 软阴影）
   - `shadowResolution: 3`（VeryHigh 高分辨率贴图）
   - `shadowProjection: 0`（Close Fit 紧密视锥贴合）
   - `shadowCascades: 2`，`shadowCascade2Split: 0.25`
   - `shadowDistance: 3.5`，`shadowNearPlaneOffset: 0.5`，`antiAliasing: 2`
2. **运行时主方向光与动态阴影距离调优**：
   - 将场景主平行光调优为小尺度 AR 参数：`Soft`、`VeryHigh`、`shadowBias = 0.008f`、`shadowNormalBias = 0.12f`、`shadowNearPlane = 0.1f`、`shadowStrength = 0.72f`。
   - 运行时每帧根据相机到模型包围盒的距离平滑收敛 `QualitySettings.shadowDistance`（`Mathf.Clamp(dist + radius * 2.2f, 1.8f, 6.0f)`），确保缩小放大均清晰光滑。

### 6.2 双层 AR 接地阴影 Shader（消除漂浮感）
1. **第一层：实时方向光透明接影（`Custom/ARShadowCatcher`）**
   - 仅在总父物体 `AR Experiment Placement` 下生成**唯一一块**覆盖实验装置与可选角色联合包围盒的透明接影平面（**严禁生成两块重叠平面导致双重叠影**）。
   - 通过 `LightEvent.AfterShadowMap` `CommandBuffer` 捕获方向光阴影贴图 `_ARShadowMap`，在透明 `ForwardBase` Pass 中采样实时方向光投影；**严禁**给接影平面开启 `ShadowCastingMode.On` 或添加 `SHADOWCASTER` Pass（否则会自投影出大片黑块）。
   - 未放置前不创建、不显示任何阴影。
2. **第二层：圆角矩形 SDF 底座周边接触阴影（`Custom/ARBaseContactShadow`）**
   - 在保留实时方向光投影的基础上，为实验台、反应容器等贴地主体底座生成独立接触阴影平面（`Queue = Transparent-12`，`ZWrite Off`，`ShadowCastingMode.Off`，`receiveShadows = false`）。
   - 通过 2D 圆角矩形有向距离场（`sdRoundBox`）在底座四周形成一圈柔和向外衰减的贴地暗影，通过 `MaterialPropertyBlock` 自动适配不同底座的宽高比例，呈现真实的物理放置感。

---

## 7. 可选 AI 插件接入规范（仅用户确认启用时执行）

> 插件完整配置手册、内部链路、序列化绑定与排障指南请配套查阅：[项目使用说明](LabPlugins/项目使用说明.md) 与 [项目技术文档](LabPlugins/项目技术文档.md)。

1. **角色挂载与默认隐藏**：将 AI 角色（如师小E）作为总父物体 `AR Experiment Placement` 的子节点预置在场景中，自动共享 AR 放置、同步旋转缩放与统一方向光阴影；**默认保持隐藏，仅在用户点击 AI 按钮高亮后显示**。
2. **AI 按钮联动与长按回 Login**：AI 按钮放置于上方操作栏**刷新按钮左侧**；将 `<ExperimentRoot>` 绑定到 `Hide.requiredVisibleObject` 实现未放置前自动置灰不可点击、放置后自动解锁；保留**长按 AI 按钮（约 1.5–2 秒）返回 `Login` 场景**功能。
3. **业务角色名与音色必改项**：
   - **`SimplePromptManager.targetRoleName` 必须修改为当前实验名称**（严禁残留模板默认的 `"水压探秘"`，否则师小E人设会串台）。
   - **音色按学段预设**：中学实验默认使用「阳光青年」，小学实验默认使用「天才童声」（`BV061_streaming`）；`VoiceType`（V3 SeedTTS 2.0）与 `LegacyVoiceType`（V1 AppID/Token）不可混用。
4. **口型同步、音源与输入框绑定避坑**：
   - `OVRLipSyncContext.audioLoopback` **必须为 `true`**（为 `false` 会在音频回调中清零输出导致无声）。
   - `Voice` 运行时会经由 `LipSyncAudioBridge` 切换至角色上的实际 `AudioSource`，需核对 `VoiceAnimationSync` 等动画脚本引用的音源一致。
   - `LLM.ShowMessageBack` 为 `TextMeshPro` / `TMP_Text`；`LLM.SendMessage1`、`UIManager.userInput`、`Recognize.resultText` **必须绑定到同一个 Unity UI `InputField`**，以确保语音识别回填与 `recording` 轮询同步正常（游客模式不启动 `recording` 轮询）。
5. **Unity 2018.4 语音播放避坑**：豆包 TTS 合成音频在 Unity 2018.4 中严禁使用无 `pcmSetPositionCallback` 的 `AudioClip.Create(..., stream: true)` + `PlayScheduled`（易触发 FMOD 缓冲回绕，反复只播前几个字）；应完整收集 PCM16 采样后使用非流式 `AudioClip.Create(..., false)` + `SetData` + `AS.Play()` 播放，完整兼容 `OVRLipSyncContext` 口型同步。
6. **多语言联动**：AI 对话提示词通过 `LanguageManager.Instance.ReplyLanguageInstruction` 随系统语言自动切换回复语种。

---

## 8. 防盗版（反作弊）与 Login 场景保护规范

1. **保持现有防盗版与 Login 场景原样，严禁改为实时渲染**：
   - 保留项目原有的反作弊 / 防盗版场景（如 `Anti-piracy.unity`）与 `Login` 登录场景的原有静态 2D UI 架构，**严禁**将这两个场景改造为 3D 实时渲染或接入 AR 实时相机背景。
2. **完整保留 `DrawAboutLogo`（`DrawLogoAbout`）右下角 Logo 激活信息功能**：
   - 必须保留原有挂载 `DrawAboutLogo` 脚本后，点击屏幕右下角 Logo 弹出「关于与激活信息」面板（显示到期时间、序列号前五位、版本号以及双击「激活界面」入口）的完整功能，不得删除或破坏该交互链路。

---

## 9. Build Settings、Android 打包与发布标准

1. **Build Settings 场景注册标准顺序**：
   - `Index 0`：`Assets/Anti-piracy.unity`（防盗版入口）
   - `Index 1`：`Login.unity`（**仅启用 AI 插件时**；并核对 `LoginManagerNew` 登录后跳转的目标场景名与首个实验主场景一致）
   - `Index 2+`：各实验主场景（按场景切换按钮顺序排列）
2. **Android Player Settings 统一配置**：
   - 屏幕方向统一锁定 **横屏（`LandscapeLeft`）**；
   - 脚本后端：**IL2CPP + ARM64**（按需兼容 ARMv7）；
   - 图形 API：**OpenGLES3 Only**（关闭 Auto Graphics API 与 Vulkan，确保 Huawei AR Engine 渲染正常）；
   - `minSdkVersion ≥ 21`（Unity 2022 / Android 10+ 建议 24+）。
3. **产品命名与版本更新记录格式**：
   - 产品名称后缀规范：纯 AR 版常用 `(P)`，接入国际版 + AI 统一为 `(PIA)`（如 `化学反应速率(PIA)`、`电场线(PIA)`）。
   - 版本更新日志命名统一为 `<应用名>（PIA版）-<版本号>版本更新信息.txt`，首行写应用名、次行写 `包名：<applicationIdentifier>`，各版本以 80 个 `-` 分隔，版本号按倒序采用 `<版本>[YYYYMMDD]` 格式逐条记录。

---

## 10. 常见视觉与交付验收清单

- [ ] **场景预置验收**：所有实验装置、器材、角色与 UI `GameObject` 均已直接预置在场景层级中，编辑态所见即所得，无 Play 状态下代码动态生成并摆放核心物体的行为。
- [ ] **UI 与截图验收**：顶部 4 按钮像素级未改动；场景切换按钮位于上方操作栏隐藏按钮右侧、采用图像生成的精致无框纯白纯图标（编辑态与运行态均显示）；右侧操作区图标精致统一、极限状态自动置灰、隐藏按钮联动正常；截图走 `CaptureScreenshotMgr` 且左上角无 AR 调试文字残留。
- [ ] **可选 AI 插件验收（若启用）**：AI 按钮位于刷新按钮左侧；未放置实验前不可点击，放置后可点；未点击时不显示师小E，点击后按钮高亮并显示师小E；长按 AI 按钮 2 秒可返回 `Login`；`SimplePromptManager.targetRoleName` 已改为当前实验名；`OVRLipSyncContext.audioLoopback = true` 且输入框/音源引用一致。
- [ ] **防盗版与 Login 验收**：原有防盗版与 `Login` 场景保持静态 2D UI 未改为实时渲染；挂载 `DrawAboutLogo` 后点击右下角 Logo 正常显示激活相关信息与入口。
- [ ] **初始提示与多语言验收**：初始提示为「请扫描平面」；切换简/繁/英系统语言后，静态文案、状态栏、3D 标签、扫描提示与错误提示全部同步切换，两份 `Languages.json` 公共词条一致。
- [ ] **AR 交互验收**：跨场景切换保留平面与锚点；顶部重载按钮可重置扫描；单指同步旋转、双指同步缩放总父物体下全部模型与角色。
- [ ] **阴影与材质验收**：小尺寸模型无锯齿阴影；无接影平面自投影黑块；无双重叠影；底座四周有柔和贴地接触阴影；未放置前无残留阴影；分子/玻璃等材质避免过强金属发黑反光。
- [ ] **打包、编译与文档验收**：Build Settings 顺序正确；Android 横屏 + IL2CPP + ARM64 + OpenGLES3 Only 配置无误；Editor 与 Android 双平台 C# 编译 **0 错误**；更新 `bundleVersion` 并按标准格式维护版本更新信息文档。
