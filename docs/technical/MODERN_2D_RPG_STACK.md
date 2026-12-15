# 现代 2D RPG 工作室技术基线（零付费新增依赖）

M1–M11 的工程贡献均已进入 dev，Issue 状态（2026-12-07 核对：M1/M10/M11 closed，M2–M9 open）与逐阶段证据见[事实核查](MODERNIZATION_VERIFIED_STATUS.md)和 [BACKLOG](../../BACKLOG.md#m1m11-现代化工程已落地部分阶段仍有验收缺口)。

> **用户明确决定，2026-11-09。** 这是今后技术选型和升级的约束与实施路线，不是“已安装清单”或本次迁移完成声明。以 `codex/dev` 的实时 HEAD、Unity 实际导入结果和证据为准；首次仓库审查基线为 `790d9486dd8e163c278adefb9c25ae1be5821aa9`。

## 1. 不可突破的约束

1. **充分验证后允许修改框架及配置（2026-11-11）。** 当前 ORK 3.22.0 / Makinom 2.21.0 是可复现基线，代码、DLL、设置、数据和必要版本调整均可因明确需求在隔离候选处理，不再只读或禁止配置修改。记录需求、原包/补丁来源、影响、回退与同最终 SHA 回归，充分验证后合入，无需逐次确认；保持单一权威、许可和零新增成本。
2. **新增购买成本为零。** 优先 Unity 当前编辑器许可内已包含功能、Unity Registry 官方已发布包、经核实可商用的免费/开源工具。禁止未经用户新授权的插件、素材、升级费、付费订阅、席位、云服务、付费构建或新收费依赖；检查许可、平台限制和 CI 配额。既有 ORK 许可仍适用，不以免费方案绕过许可。
3. **现有 Unity/UGUI 为基础，不迁移 UI Toolkit。** 当前 Unity `6000.6.8f1`、UGUI、SpriteRenderer/2D、Makinom Schematics + ORK 为权威。不要为了新技术无目的升级 Unity、拆毁现有玩法和剧情，或同时让两套系统长期竞争同一状态。
4. **现代化须为可玩性、可维护性、性能或交付服务。** 不按包的数量和“最新”排序。明确玩家收益、影响范围、替代/保留的旧路径、回滚办法、真实验收和资源开销。没有理由时不安装。
5. **一个改动域一个候选；保持 dev 可验证。** 先修当前阻塞、再逐项迁移；不把 URP、输入、镜头、动画和框架重构捆绑。项目设置、场景、资产、GUID、`.meta`、`packages-lock.json` 成对提交；同一最终 SHA 必须通过相关检查才整合。切换渲染/输入需复验 ORK 原有功能，需要修改 ORK 兼容行为时必须先完成框架修改验证。
6. 不创建或修改自动化调度、存储计费选项、云收费资源。保持现有仓库可见性及许可/凭据规则。除非用户另有明确授权，**以上约束优先于旧文档里泛称“ORM/ORK 更新”“使用最新框架”的提议**。


## 2. 工程状态来源

M1–M11 已有工程贡献，部分阶段仍有范围/验收缺口。逐阶段证据见[实施事实核查](MODERNIZATION_VERIFIED_STATUS.md)，当前交付及新增改动见[AI2-STATUS](../../AI2-STATUS.md)。实际版本、组件和场景读取本轮完整 SHA 的 manifest、锁文件、ProjectSettings 与资产，不能依据初始“未安装”清单重新迁移。

在用的包与版本只看 `Packages/manifest.json` / `packages-lock.json` 和代码，本文不再复制清单。机械规则由 `python3 tools/repo_rules/check.py` 执行：暂缓包（Addressables、ECS、HDRP）`packages`、不用 TextMeshPro `tmp`、UGUI 不用 UI Toolkit `ugui`、旧 `Input.*` `input`、只有 `RpgCameraRig` 创建镜头 `camera`、不加调度 `schedules`。

### 2.1 怎么做一个可玩区域（以 S00 白水渡为样板）

1. **布局是数据。** 地图在 `tools/art/*_map.py` 里生成：地面编码、静态变体、桥/建筑图块、遮罩、道具、标记点，导出 JSON 放进 `Resources/World/<区域>/`。同一份数据出预览 PNG，先在不开 Unity 的情况下看构图。
2. **图集是数据，精灵是导入资产（M7）。** 图块和道具由脚本按同一调色板画出，打成一张 2 的幂纹理加一份矩形表；再用 `tools/art/unity_sprite_meta.py` 按矩形表写出多精灵导入设置（保留原 GUID，内部 ID 由精灵名决定，重生成不变），每张图配一个 Sprite Atlas V2（`*_sprites.spriteatlasv2`）。运行时 `RpgStageAtlas` 先取导入的精灵，缺失时才退回 `Sprite.Create`。改图后先跑生成脚本，再跑 `unity_sprite_meta.py`。
3. **逻辑与表现分开。** 剧情脚本（如 `WhitewaterPrelude`、`M00MemorialSquare`）保留自己的坐标和判定；世界组件继承 `RpgStageWorld`（S00 是 `WhitewaterCrossingWorld`，M00 是 `LinchaoSquareWorld`），每帧把场景的角色映射到世界精灵、隐藏平面副本，子类只声明替换哪些布景、镜像哪些角色、加哪些场景专属结构。映射只有一个函数（`RpgStageMap.StageToWorld`），测试把每个可到达点钉在可走的地面上。地图带 `blocked` 行时（如临潮），场景可以自由行走：移动先在舞台坐标里算，再按行走遮罩沿墙滑动。
4. **排序和光。** 地面、遮罩、薄雾、桥面用固定排序层级；角色和道具按脚底 y 排序；所有世界精灵用 URP 2D 默认的 Sprite-Lit 材质，光由 `Light2D` 给。
5. **镜头。** 世界用自己的相机，深度高于 Bootstrap 主相机；`RpgCameraRig.InitializeForWorldMap` 跟随一个“焦点”物体，焦点在主角下方一点，让主角落在对话框上方。虚拟相机优先级设为 0 并隔离输出通道，不抢其他大脑。
6. **验收截图。** `RpgFrameCapture.CaptureWhitewater` 用世界相机一次渲染世界和对话画布，存到 `artifacts/p0/story/`。每次改画面都要看这些截图：标题不重叠、按钮不压住主角和桥面、字不糊。

### 2.2 精灵图集（M7）

所有图集同一套设置：Point 过滤、无 mipmap、不压缩、padding 2、不旋转、不紧密打包、`bindAsDefault: 1`（随构建打包）。一张精灵只能被一个图集收录，否则运行时随机绑定；`RpgWorldSpriteAssetsTests` 检查这一点。需要 CPU 读像素的图集必须 `readable: 1`：精灵一旦打包，`sprite.texture` 在 Play/Player 中指向图集纹理。

仍在运行时 `Sprite.Create` 的精灵中，值得改的只有：`RpgMapProceduralPropAtlas` 的道具纹理改为 `tools/art` 画出、`unity_sprite_meta.py` 导入并打进区域图集；`LinchaoSquareWorld` 的两种对话气泡在下次重生成 `linchao_day` 时并入（低优先级）。其余（分块合成、光晕、小地图、回退切图）有意保留。

M7 已有受控对照（#2646，[Run 49115415324](https://github.com/jinze909/rpg/actions/runs/49115415324)）：同一排 32 个精灵从图集页或两张源图交替绘制，都是 33 次 Draw Call、2 次 SetPass。本项目 URP 2D 开 SRP Batcher、关动态合批，每个精灵本来就单独绘制，所以图集不省 Draw Call，不可宣称这项收益；图集的实际收益是贴图内存（图集页 1,515,520 字节，源图 2,461,184，#2540）。

## 3. 新增或升级依赖

只用 Unity Registry 中与 **6000.6.8f1** 兼容且已发布的版本；先由该 Unity Editor/Package Manager 确认依赖，再锁 `manifest.json` 与 `packages-lock.json`。**不能编造“最新兼容版本号”或因免费包而无条件升级现有依赖。** 引入前写明玩家收益、要替代的旧路径、回滚办法和实际验收。

## 4. 每一项现代化改造的完成定义

1. **前置检查：** 实时 `codex/dev` 干净可构建；确认当前候选状态，记录源 SHA、当前已有的资产与性能。正在失败的 003、丢失脚本、Console 编译错误先单独处理。
2. **范围与成本：** 给出该项对玩家的可见收益、要删除/代替的旧逻辑、零新增付费依赖的依据、许可和可能增量 CI 消耗；若不确定，保持未执行。
3. **隔离实现：** 每个领域独立 `codex/pending/*`；优先最小自有层改动；需要修改 `Assets/Gaming Is Love`、ORK/Makinom 设置或版本时按框架验证规则处理，不以目录禁止正常开发。改场景/材质/包需带 `.meta` 和 lockfile，保留已验证的回滚提交。
4. **QA 门槛：** Unity 6000.6.8f1 实际导入/编译；Bootstrap 启动与两次 Play、声井玩家路径、ORK 三人战斗及保存/重载（受影响时）不能回退；键鼠/手柄与 UGUI 焦点、不同分辨率、2D 渲染截图、音频听感按领域执行。自动截图、PlayMode 与智能体实际审查分别记证据；不派给用户，无法观测项写入问题记录。
5. **同 SHA 发布：** 具体测试命令、结果、Actions run 和 artifact 对应**同一个最终候选 SHA**。不得把测试跳过、零测试、未安装或候选之前的绿色 CI 记为完成。通过之后才安全快进/合并；有失败就继续修复候选。
6. **禁止重叠：** 新 Input 适配器与旧输入不得对同一操作重复响应；Cinemachine 与旧脚本不得同时控制镜头；UGUI/框架 UI 不双轨，文本/物品/任务/战斗/存档不产生平行权威。暂时兼容必须写明确移除条件。
7. **无费用变更：** 如需新付费插件、Unity Pro、平台许可、AI API、托管下载或额外 Actions 支出，记录具体外部阻塞，不实施收费方案，继续零新增费用替代方案。官方包的“可安装”不等于所有商业平台使用条件都免费。
8. **智能体玩家路径检查：** 现代化不等于玩法完成。智能体按故事卡检查两条救援策略、视觉反馈与实际响应；缺失的工具/主观体验证据记入问题记录，不要求用户参与，不将自动化等同乐趣实证。

## 5. 优先级

**2026-11-10 用户已撤销 M1–M11 必须优先于故事/剧情/玩法的旧顺序。** 现代化阶段仍是可选工程任务，但不作为所有故事开发的前置或全局主线。根据玩家收益、实际缺陷、实时 CI 和技术依赖选题；正在运行的检查不得修改被测 SHA，失败需修复，同期允许推进独立候选。历史上曾为各阶段预留 `codex/pending/*`，历史分支索引已删除（见 git 历史），但不再永久保留/续写已合入旧头。一个可验收增量一个候选，合入后局部清理。框架修改须在隔离候选中充分验证；UGUI、零新增付费与同 SHA 验收保持。

- **后续真实缺口（按需）：** M2 UI Toggle 已整合，继续按改动验证焦点与真实输入；M3 镜头截图，M4 真实角色动作，M5 救援/撤退完整证据归档，M6 听感，M7 性能，M8 多分辨率视觉，M9 文案覆盖。不能再把已落地的框架当作初次安装工作。

### M10 Profiler 标记

逐帧热点与重建路径都带有 `static readonly ProfilerMarker`，名称统一为 `Rpg.<类>.<方法>`，用 `using (Marker.Auto())` 包裹，不改变行为。标记与字段名由 `Assets/Game/Tests/Editor/ProfilerMarkerHotPathTests.cs` 检查。

读取方式：Window ▸ Analysis ▸ Profiler，CPU Usage 模块选 Hierarchy 或 Timeline，在搜索框输入 `Rpg.` 即可只看本项目标记（无需 Deep Profiling）。Hierarchy 中看 Total/Self ms、Calls 与 GC Alloc；Timeline 中看它们在 `PlayerLoop` / `PreLateUpdate` 中的位置。玩家构建需用 Development 构建（如下方 Debug Profile）并在 Profiler 目标列表中连接该 Player。这些标记只用于定位，**Editor 数字不是玩家设备基准**。

### M11 Build Profiles

由 `Assets/Game/Editor/RpgBuildProfilesSetup.cs` 创建、`Validate()` 在 P0 Editor 测试中校验（Debug / Test / Release Linux）。**尚未在 CI 构建或验证 Release Player。**
