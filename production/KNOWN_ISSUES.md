# 当前问题与证据缺口

由智能体维护，不要求用户试玩、评审、开 Issue 或上传反馈。每条保留类型、证据版本、影响、下一行动与状态；修复后补实际 SHA/Run，不抹去失败证据。仅未知的体验不能写成确认缺陷，也不因无人反馈而停止开发。长期技术卡已有记录时只互链，避免复制多个状态源。

## SW-001

- 类型与状态。最小真实普攻入口已修复。
- 证据。[`9f130460` 的 Run 43169901831](https://github.com/jinze909/rpg/actions/runs/43169901831) 覆盖 UGUI 攻击、ORK 合法目标、自然胜利、开闸与护送。当前遭遇的攻击目标为唯一借声兽。
- 后续证据。[Run 43305859565](https://github.com/jinze909/rpg/actions/runs/43305859565) 覆盖三人分别执行 ORK 开闸、保护、攻击后继续护送。战中移动后续已有同 SHA 回归；剩余工作为两种阵位的策略对照，见[故事 003](stories/003-soundwell-turn-rescue.md)。

## UX-001

- 类型与状态。提示会影响自主发现，首个入口提示已按线索分层。
- 证据。[`6e2138e6`](https://github.com/jinze909/rpg/commit/6e2138e6c1c8aef18a86f95079ec2cd568c6888f) 已让闸前提示先指向附近爪痕，观察后才说明侧铃位置。踏板与撤离仍有明确引导。
- 下一步。对照测试记录玩家能看到的提示及触发时机，检查踏板和撤离引导的可读性。脚本通关只证明操作路径可达。

## EXP-001

- 类型/状态：体验证据限制，持续记录，不是要求用户完成的阻塞。
- 证据：现有 Play Mode 采用输入注入、UGUI调用及断言；真实玩家的理解、疲劳、兴趣和乐趣无实测依据。
- 影响：自动通关、AI评审或截图检查不能证明真人体验成立。
- 下一行动：智能体执行可用的真实运行/画面/输入检查，记录可读性、重复操作和反馈问题，采取可逆改进；每项声明注明证据来源。没有真人反馈时继续工程迭代，不标成“等待用户”。

## TECH-001

- 类型/状态：分领域验收缺口，按需跟进。
- 证据：[M1–M11 事实核查](../docs/technical/MODERNIZATION_VERIFIED_STATUS.md)区分已经落地与完整验收，包含镜头/像素显示、音频、图集收益和文本覆盖等未证明项。
- 影响：有包、有资产或CI绿色不等于性能改善、听感或全场景覆盖。
- 下一行动：智能体选与当前增量相关的检查，自行审查可用截图/音频/指标；工具无法观测的项目保留具体限制，不要求用户补验，不重复安装。

## FLOW-001

- 类型/状态：已确认的历史协调浪费；治理已落实，同 SHA 复用已实测生效，持续观察后续交付。
- 证据：同测路人补丁 `48919fb → 09991e8 → 0017621 → 17ae583` 四次成功候选验收；`17ae583` 的候选 Run 42933994512 与 dev Run 42935131913 对同 SHA 重复执行。
- 下一行动：已验且可合入候选优先交付，无关治理随后；精确 SHA 和等价条件证据可复用，否则完整验证。按分支并发保留，不以此降低测试门槛。记录实际复用/回退结果。
- 已验结果：`ebd6f86455b4b15c444246e69ac6c8fd789cef29` 的[候选验证](https://github.com/jinze909/rpg/actions/runs/43113397332)通过后，[dev 验证](https://github.com/jinze909/rpg/actions/runs/43115094442)实际读取相同 SHA 的条件记录、干净报告和15项通过测试，并跳过重复 Unity 执行。复用脚本21项与证据收集器14项 Python 回归通过，包含更新失败否决、证据失效/网络异常回退、重跑完整执行和跨主机下载不转发令牌。未据此宣称未来所有运行均可复用。

## ENG-001 · 场景切换与任务数据

- 类型与状态。已修复场景恢复时的同帧输入穿透、声井卸载期间的迟到回调，以及救援结算后共享奖励配置被改写。接力时按包含这些改动的最终提交核对 Unity 验证。
- 证据。回归检查在广场退出的同一帧重试两个入口，并在无战斗救援结算前后比对同一个 ORK 奖励定义，同时检查经验到账及重复结算。[审计前基线 Unity Run](https://github.com/jinze909/rpg/actions/runs/44339936453)
- 后续修复。白水渡和声井改用单独注册的 ORK 原型战斗单位及普攻。回归检查原型攻击走 ORK 原生结算，且进入声井不改写原默认攻击。[数据生成与原生回归](https://github.com/jinze909/rpg/actions/runs/44371817356)
- 入口输入。白水渡与临潮广场打开时停用入口控件的 GameObject，避免隐藏按钮继续接收输入。广场回归也检查退回入口后控件重新启用。

## ENG-002 · 存档与平台验收

- 存档。Bootstrap 提供保存、覆盖确认与读档。读档先检查 ORK/Makinom 存档结构及场景，再切换当前会话。Linux Test Player 回归由真实入口按钮触发，覆盖不完整存档保留当前进度，以及跨进程恢复任务、三名队员经验、章节事实和重进声井去重。[既有存档重启回归](https://github.com/jinze909/rpg/actions/runs/44404473307)
- 平台。Windows64 x64 Mono 构建可按需运行并校验 PE、运行库和场景数据。Windows 原生启动仍待验证。[Windows 构建](https://github.com/jinze909/rpg/actions/runs/44371259560)
- 窄屏。临潮广场布局已通过 Play Mode 控件边界检查。声井操作区与战斗状态栏按 Overlay Canvas 的可用宽度回流。Linux Player 回归以 320×800 的实际窗口检查按钮命中和状态栏边界，并保留玩家视角的截图。[声井 Player 窗口证据](https://github.com/jinze909/rpg/actions/runs/44413256352)

## ENG-003 · 第三方依赖发布记录

- 类型与状态。许可记录缺口。现有公开仓库含 ORK/Makinom DLL 与完整源码压缩包。导入记录说明原先的私有项目用途，未记录允许在公开 Git 仓库分发原始依赖的条款。发布前核对供应商书面授权范围，并按核对结果决定依赖放置方式。[原包导入记录](../docs/ork-integration.md)

## BASE-001 · 基础体验审查（2026-12-02）

- 类型与状态。基础项审查。①②③④⑤⑧已修；⑥⑦仍待逐项复核。
- 已修。① 英文界面原用系统 Arial（LegacyRuntime），与像素美术和中文的 Fusion Pixel 不一致；现在 `SoundwellUiLocalization.PresentationFont` / `SoundwellView.AddLabel` 对中英文都用同一像素字体（字体已核对含全部拉丁字形）。② Fusion Pixel（OFL 1.1）原无随附许可文本；已加 [许可](../docs/licenses/fusion-pixel-font-OFL.txt) 与 [第三方声明](../docs/licenses/THIRD_PARTY_NOTICES.md)。③ 窗口现可调整大小。保留 Unity 公司名、产品名与 Windows Store 包标识，避免已有存档和玩家偏好被转到新路径；游戏内继续显示《归来 / RETURN》。④ `RpgStoryPauseView` 提供继续 / 语言 / 音效 / 文字速度 / 对话记录 / 返回标题并确认，已接入 S00、开场连续流程、M04 码头核验、M05 与 M06。⑧ #2100（`f435870b`）让 Linux/Windows 独立构建在 `ThirdPartyNotices/` 随附第三方声明与 Fusion Pixel OFL；ORK/Makinom 再分发许可仍见 ENG-003。
- 已修（2026-12-12）。⑤ M03/M04 原“米色整屏纸片卡”与就地深色面板不一致的问题，经同 SHA Unity ORK P0 画面复核已关闭。候选 `10535803d5bbaa741441384966ddfe094835e0fc` 的 [Run #8013](https://github.com/jinze909/rpg/actions/runs/48978545745) 通过；已查看 `m03-confession-card-roomy-en.png`、`m04-dock-preflight-legacy-layout-en.png`、`m04-roster-legacy-layout-en.png` 与 `m04-roster-dark-readiness-en.png`，正文面板均为深色，不再是米色整屏卡。M04 roster 另有测试断言底板使用 `RpgUiTheme.DialogueBoxColor`；本次补充 `M04DockPreflightViewTests.DockPreflightUsesDarkDialogueBackingInsteadOfPaperCard`，防止码头核验退回不透明纸片卡。
- 剩余。⑥ world-map 系列面板仍自建 Text 与字体，呈表格式文字墙。⑦ Soundwell 试炼竖屏下地图缩得过小、右侧按钮列压住地图；虽已有多项控件修复，仍缺当前同 SHA 的逐张截图结论。
- 后续（2026-12-12）。④ 的暂停菜单接入范围与既有回归保持不变。⑦ 需检查竖屏实际 GameView，确认地图、按钮列和文字不互相遮挡；⑥ 需先检查当前玩家流程可达的世界地图界面，再拆成独立修复。
- 下一行动。实现：⑥、⑦ 分别取当前截图并定位具体视图后独立修复。验证：每项使用同 SHA Unity ORK P0 与截图检查；未检查的分辨率或未接入玩家流程的视图不标为通过。
## ENG-004 · Unity 产物恢复回滚

- 已修复。旧恢复工具遇到后面的目标路径冲突时，会留下先前写入的部分文件。现在先确认所有路径并暂存完整产物，再原子替换文件。替换失败后回滚已替换的原件。
- 证据。Python 回归验证目标目录冲突、替换中途失败、旧文件权限与准备模式保留。用真实 Unity 归档恢复出的 8 个文件逐字节匹配生成提交。[原生准备归档](https://github.com/jinze909/rpg/actions/runs/44371817356)

## WORLD-001

- 类型与状态。M02 临潮就地演出的地标取景断言已合入（#2077，dev `798430410bfcb8b8430bf47f3157f76139db4ca3`；最终候选 `d9bc92dc87d65cd538e2c6061ddcd72a7ebc3573` 的 [Run 47740743447](https://github.com/jinze909/rpg/actions/runs/47740743447) 通过）。截图逐张检查已完成，见下方复核记录。
- 证据。#1625 的旧复查只读代码，未运行 Unity。当前代码中 `LinchaoSquareWorld.BuildDecorativeWindowBatch` 每帧最多创建 6 个装饰窗灯；`M02OnLocationTests.TownTimeOfDayDimsTheSkyAndLightsLanternsAndWindows` 检查首帧 6 个、后续队列复用和白天暂停。港务署与祁雀货栈视图已有 `RestoreLostWorldBackdrop`；`M02OnLocationTests.HeldHarborTownWalksOnToQiQueAndRecoversWhenTheTownIsLost` 检查世界丢失后对话页、按钮交互状态与深色背景保留。
- 影响。① ~~夜里仍播白天节日的港口环境声~~（#1637：`RpgAmbience.HarborNight` 程序化夜港声，黄昏交叉混入、入夜完全替换白天港口声）；② ~~韩峤、祁雀没有现今时期的世界精灵，港务署与货栈对话对着空门~~（#1635：`LinchaoDoorCast` 让蒋婶、祁雀、韩峤站在门口，主角就位后转身面对）；③ ~~守桥老人、档案室老书记与营地外的镇民可以被穿过~~（#1636：`RpgStageWorld.IsWalkableStage` 扣除站立角色所占格，临潮五名镇民均在空地上且不截断任何路线；营地人物原本已写入行走遮罩）；④ ~~第一次进入黄昏时一次性创建约 65 个 Light2D，可能有一帧卡顿~~（装饰窗灯每帧最多创建 6 个，故事窗灯和灯笼即时建立，已有回归断言）；⑤ ~~城镇在对话中途丢失时，当前对话保留透明底板到下一场~~（视图恢复深色背景，已有世界丢失回归断言）；⑥ 现有取景断言只检查玩家/同行者和 UI，没有检查会谈门与建筑本身。
- 已合入。#2077 在 M02 全流程测试中加入门格与实际建筑 SpriteRenderer 的视口、屏幕边界及对话框/名牌/选项栏避让检查；覆盖港务署、渡口仓库、档案室、前厅、祁雀货栈，以及已有的 16:9、4:3、9:20、21:9 取景条件。取景断言以 M02 立面 `house_c`（57, 34）为港务署建筑。⑥ 由此关闭。
- 截图复核（2026-12-12，Run 47740743447，artifact 16027555200）。18 张 `m02-*-on-location*.png` 已逐张查看；16:9、4:3、9:20、21:9 下会谈门、建筑与主要人物均在画面内，对话文字没有溢出面板。三张未读页截图仍显示空的右侧选择栏底板，单独记为 WORLD-002。
- 下一行动。WORLD-001 的地标取景复核完成；空选择栏按 WORLD-002 修复与验收。

## WORLD-002 · M02 对话尚未读完时空选择栏遮住临潮背景（2026-12-12）

- 类型与状态。由原生 Unity 截图确认；修复候选 `codex/pending/m02-hide-empty-choice-columns`，同 SHA 验收待完成。
- 证据。Run 47740743447 的 artifact 16027555200 中，`m02-bridge-keeper-on-location.png`、`m02-walk-to-ferry-warehouse-on-location.png`、`m02-walk-to-front-hall-on-location.png` 在仍有未读页时显示空的右侧选择栏底板；按钮本身隐藏，底板仍遮住场景。旧实现只将 `CanvasGroup.alpha` 设为 0，实际 GameView 截图仍显示底板。
- 修复候选。`M02BridgeInquiryView.LayoutClueColumn` 与 `M02MissingReturnView.LayoutRequestColumn` 改为仅在存在可用选择且 pager 没有未读页时激活整个底板；其余时候停用底板 GameObject。`M02OnLocationTests` 改为断言底板在未读页时层级停用、读完后重新激活。
- 验证。候选尚待同 SHA Repo rules 与 Unity ORK P0；旧 Run 47740743447 仅是缺陷截图证据，不是修复验收。
- 下一行动。完成候选同 SHA 的 Repo rules 与 Unity ORK P0；若 dev 前进，按 AGENTS.md 合并 dev 并重新验证。

## DISPLAY-001 · 不同屏幕比例的适配与夜间灯光（2026-12-03）

- 类型与状态。参考区缩放、临潮夜灯和世界探索底部 HUD 已修复。参考区缩放和夜灯由 #1655 合入 `ec4f6c001d120410b6b14d22bad62b2742723726`，候选 `9b9adb5a` 的 [Unity P0](https://github.com/jinze909/rpg/actions/runs/47075557916) 通过。下方“未做”仍开放。
- 问题。① 50 个画布的 CanvasScaler 都用宽高各半匹配（0.5）：21:9（2560×1080、3440×1440）逻辑高度只剩约 467，4:3 逻辑宽度只剩约 832，900 宽的对话框、底部按钮会出屏，各视图只好整体缩小 5%~15% 补救，字也跟着变小。② 临潮入夜截图里灯笼、窗灯没有光晕：代码创建的 Light2D 在原点以默认类型醒来，形状与包围盒要等下一次 LateUpdate 才更新，同帧截图（以及切换时间后的第一帧）不亮。
- 修复。① `SoundwellUiTheme.FitReferenceArea` 统一改为 Expand：960×540 参考区永远完整显示、不缩小，多出的空间只加在一侧（宽屏加在左右，16:10、4:3 加在上下）；`LogicalCanvasSize` 取代各处几何平均公式；`ApplyViewportAspectScale` 在任何比例下都保持原大小。② 点光源先关着建好、就位后再打开，并立即刷新形状与包围盒；切换时间与截图前也刷新。
- 证据计划。`SoundwellUiThemeTests.EveryScreenShapeGetsTheWholeReferenceArea` 覆盖 1920×1080、2560×1440、3840×2160、1366×768、1280×800、1920×1200、2560×1600、1024×768、2560×1080、3440×1440、5120×1440；新增截图 `s00-world-roll-call-{21x9,16x10,4x3}`、`m00-memorial-square-choices-{21x9,16x10,4x3}`；`m02-linchao-night-overview` 应看到灯笼光晕。
- 世界探索底部 HUD。补给栏在 21:9、32:9 与勘测、天气卡对齐底边。16:9、16:10、4:3 和 320×800 下随卡片高度重排。4:3、21:9、320×800 的 HUD 隔离截图在同一修复的两轮验证中逐字节一致。候选 `b7c84d61ea751f4e44f4bdccba176bfb55345f69` 的 3,125 项 Unity 测试全部通过，合入 `064b407dfbe57e31a02dc08677d4f47ea9ad0b07`。该次 dev 运行被后续推送接替，包含修复的 dev 提交 `c12ba9cc6fca2500313e4ae5be564d48c744c6e5` 完成了 3,170 项 Unity 测试。 [PR #2170](https://github.com/jinze909/rpg/pull/2170) · [候选 Unity P0](https://github.com/jinze909/rpg/actions/runs/47989837197) · [dev Unity P0](https://github.com/jinze909/rpg/actions/runs/48146828318)
- 竖屏可读性。后续 `45d5f419` 加大勘测按钮和结果文字，`61cdbce6` 预留天气长文空间。以上 dev 工件的 `map-bottom-hud-portrait.png` 和 `map-bottom-hud-portrait-weather-zh-Hans-GaleStorm.png` 可核对实际排布。
- HUD 贴边（2026-12-12，分支 `codex/pending/hud-edge-anchoring`）。盘点后仍在 960×540 参考区里居中的 HUD 只有三处，都改成跟着真实屏幕边缘走，16:9 位置不变：① S00 白水渡「返回入口」按钮在 21:9、32:9 时贴右上角，4:3 时贴顶边，竖屏也移到右上角（以前悬在地图中间的河面上）；重玩时出现的「跳到临潮纪念日」原来在 16:9 下与它重叠，现在排在它正下方、右边对齐；「返回入口」的文字也跟着切换语言（以前开场时定死）。② S00 章节牌在 4:3、16:10 时贴顶边，不再压在浮桥上。③ M00 纪念广场右上角的目标牌在 21:9 贴右边、4:3 和竖屏贴顶边，目标文字和操作提示随牌移动。世界地图 HUD（状态、小地图、快捷栏、侦察、天气、补给栏）、M04 码头、M05 勘测、M06 矿营、红盐港探索 HUD 和 S00 战斗卡片原本就贴边；各种面板、对话框、选项列和标题卡是居中的弹窗或剧情面板，不算 HUD。临潮步行头栏（`RpgStageWalk`、`LinchaoTownWalk`）由别的会话在改，这次没动。测试：`WhitewaterPreludeTests.S00CornerControlsHugTheScreenCornerOnEveryShape`，`M00MemorialSquareTests` 的贴边断言，截图 `s00-replay-corner-controls-{en,zh}-{16x9,21x9,4x3,portrait}` 与 `m00-objective-screen-corner-{en,zh}-{16x9,21x9,4x3,portrait}`，16 张都打开看过。#2535 合入 `b1a62dcd`，候选 `d208ad7c` 同 SHA 通过 Unity ORK P0（[Run 49014577547](https://github.com/jinze909/rpg/actions/runs/49014577547)）。
- 手机竖屏字号（2026-12-12）。竖屏 320×800 下 S00 与 M00 的逻辑画布是 960×2400，字只有三分之一大小。现在宽高比不超过 0.60 时（与 M12、M01 的手机判断相同），S00 的旁白、提示、三个回答、继续按钮、章节牌、「返回入口」「跳到临潮纪念日」和对话翻页键「▼ 1/5」都用 30 号字（标题 40 号），对话框贴底、回答排在框上方；M00 纪念广场的故事框、名牌、旁白、舞台台词、选项、章节卡和右上角目标牌也用 30 号字（标题 40 号，操作提示 24 号），故事框不压广场人物。横屏与平板竖屏保持原样。同时修了两个顺带发现的问题：S00 章节牌的底色块不跟着边框缩放，横屏和竖屏都多出一道框（现在只有一道）；竖屏 30 号的「▼ 1/5」比按钮内高还高，被 Unity 整行截掉，按钮看起来是空的。测试：`WhitewaterPreludeTests.S00PhoneLayoutGivesEveryControlRoomFor30ptType`、`WhitewaterRescueChoiceInputTests` 的竖屏字号与翻页键文字断言、`M00MemorialSquareTests` 的 `AssertPhoneHud`；截图 `s00-phone-roll-call-answers-{en,zh}`、`s00-replay-corner-controls-{en,zh}-portrait`、`m00-memorial-square-choices-phone`、`m00-objective-screen-corner-{en,zh}-portrait` 都打开看过。M00 #2543 合入 `2b122c98`（候选 `e1385a95`，[Run 49024566894](https://github.com/jinze909/rpg/actions/runs/49024566894)），S00 #2542 合入 `cb98afbd`（候选 `76eaa879`，[Run 49024589648](https://github.com/jinze909/rpg/actions/runs/49024589648)）；两次都是验证期间 dev 又前进，按规则用合并提交落地。
- 未做。界面缩放与字号设置（这次只记录，没有做），以及 1440p（2.67 倍）等非整数倍下的像素字体笔画均匀性。手机竖屏下 S00 与 M00 的暂停面板、世界里的人名与地名标签仍是原大小（三分之一），这次没改。另：S00 进行中切换语言时，只有「返回入口」和「跳到临潮纪念日」两个按钮立即换字，章节牌和当前这句旁白要到重新进入 S00 才换（截图里中文版因此改为切换语言后重新打开 S00 再拍）。S00 对话框的继续按钮在被选中时，界面皮肤的菱形光标压在按钮文字「▼ 1/5」的三角上，看起来像「▶▼」，属于皮肤光标与按钮文字的间距问题，未改。

## STORY-VOICE-001 · 剧情台词假设“标准路径”在场的人物（2026-12-05，2026-12-12 关闭）

- 类型与状态。已关闭。三项事实已补（见下方“已修”）；M14 阿鸢第三个按钮已按剧本删去（见“阿鸢第三个按钮”）。
- 问题。M12/M14 台词改为人物开口后（#1946 之后的 M12–M14 候选），有几句按剧本标准路径写：M12 渔棚里姜婶“坐船来了”、伊蕾以监察身份说话；M14 路线 A 伊蕾摆出两张桌子、陆钧“站在栏杆边”。现有 Session/Facts 没有字段记录姜婶是否到场、伊蕾是否仍有监察权限、陆钧此时是否仍在关内，台词无法按剧本（SCENE_SCRIPT_M12 三·姜婶/伊蕾，M14 A·监察/陆钧，CHARACTERS“伊蕾失去权限时”）给出替代版本。
- 阿鸢第三个按钮（2026-12-12 关闭）。原问题：M14 阿鸢高风险时刻剧本只有两种结果（拉回重伤 / 守住失去），代码多一个“喊他撤回船上”按钮，点了记 `crew_ayuan = 安全`。用户把去留交给我们按上下文定，依据文档删去：SCENE_SCRIPT_M14 正文〔分岔·阿鸢〕与实现注记五只写“选项一 / 选项二”两种结果，且前提是“原定安全撤出窗口已经错过”；NARRATIVE_FACTS 的 `crew_ayuan` 写明知情接受风险的节点只在“派人救回但重伤”与“坚持留守而没回来”之间决定；VALIDATION_PLAN N38 只列这两种。保留按钮会让 M13 的独立风险确认在 M14 不付代价就撤销，即 NARRATIVE_GUIDE 第 7 条批评的“安全变成了没有任何东西可以失去”；“总有足够准备的办法让他活着”由 M13 补齐准备与路线 A 保证，不在 M14。改动：`M14FinalPassageView` 高风险时只显示“拼力拉他回来（重伤）”“守住通路（他回不来）”两个按钮（占第一、二格），正文改为“你只剩最后一次选择”；`M14FinalPassageSession.TrySettleAyuanAndCommit` 在 `CanAyuanSufferHighRiskOutcome` 时拒绝 `Safe`；非高风险路径仍只有“上船，走”并记安全。存档读取与 M15/M16 不变（M14 目前玩家走不到，见 RUNTIME-REACH-001，没有既有存档受影响）。测试：`M14FinalPassageTests.NestedSettlementCannotChangeAyuanOutcomeOrReopenTheVerifiedCensus` 断言高风险下 `Safe` 被拒且不写存档，`M14FinalPassageViewHostTests` 与 `M14FinalPassageViewLifecycleTests` 断言第三格隐藏、两项按钮位置与竖屏可点。
- 已修。M12 姜婶是否到场与伊蕾的监察权限由 #2303 加入事实与视图分支（合入 `1025582c`，候选同 SHA [Run 48529209608](https://github.com/jinze909/rpg/actions/runs/48529209608)）；M14 路线 A 伊蕾的权限与陆钧是否在关内由 #2311 加入（合入 `af5507a2`，候选同 SHA [Run 48554972076](https://github.com/jinze909/rpg/actions/runs/48554972076)），#2314 经 `ReturnFinaleFlowHost` 接通（合入 `0b3e51cf`，候选 `5eff65b0` 同 SHA 通过）。注意 M12/M14 目前玩家还走不到（见 RUNTIME-REACH-001），这些分支只有测试覆盖；本次核对没有逐张查看 `m12-*`/`m14-*` 截图。
- 下一行动。无必需项。

## STORY-VOICE-002 · 终章结算画面玩家看不到

- 类型与状态。表现缺口，已修复并验收（M16 #1994 合入 `0f19314397d84ca23c163c033ebf3ef504363936`；M15 #2053 合入 `f4ecd29e58442b639c4f941809230ad02c164545`）。
- 原证据。读代码（未运行 Unity）：`M15FinalRollCallHost.cs:234` 与 `M16EpilogueHost.cs:161-163` 在存档写入并读回成功后立刻销毁视图，所以 `M15FinalRollCallView.FormatCompletedBody`（石碑刻字结果）和 M16 Completed 阶段的收尾文字（按站立位置与沈砾去留）在游戏里永远不会显示。
- 影响（修复前）。最后一次点名之后的刻碑结果、全剧最后一句话都被跳过，玩家点完选项后画面直接关闭。
- 修复。M16 由 #1994（`0f193143`）完成：Completed 时保留视图，`CloseEndingButton`（「结束尾声」）关闭，`ReturnFinaleFlowHost` 在结尾关闭前不进入 Completed。M15 同样处理：存档仍在选定刻碑那一刻写入并读回；视图停在 Completed，显示刻碑结果与点名收尾，唯一按钮为「继续」/“Continue”（复用第一格选项按钮 `CloseEndingButton`，被 pager 托到最后一页，焦点落在它上面）；点「继续」才由 `M15FinalRollCallHost.HandleEndingDismissed` 清空并销毁视图。`ReturnFinaleFlowHost` 在 M15 结果页仍打开时既不关闭 M15 画布也不打开 M16，点「继续」后的下一次 `TryOpenNextStage` 打开 M16。丢失确认后的重试也会让会话读回已存记录（该路径的写入函数一旦被调用就中止，结构上不会重复写入），从而同样进入结果页。防误触：M15 与 M16 的结果页在运行时（编辑器测试不受影响）若正文仍在打字或还有下一页，按「继续」/「结束尾声」只会翻页或补完正文；结果页出现或翻到最后一页后 0.5 秒内的关闭也会被忽略，所以双击、连按 Submit / 手柄 A 或“即时”文字速度都不会让玩家没读就跳过。`ReturnFinaleFlowHost` 只在 M15 视图确实停在 Completed、M16 视图会话确实处于 Completed 阶段时才挡住推进。测试：M15 主机/视图/流程与全港口端到端测试改为先点「继续」，新增 `M15FinalRollCallHostTests.FinalSteleChoiceKeepsEndingOpenUntilContinue` 与 `ReturnFinaleFlowHostTests.M15EndingStaysOpenUntilContinueThenFlowOpensM16`。
- 证据。#2053 两个候选 SHA 的 Unity ORK P0 均通过：`a08959a61597ff5fbd75a8cf8abb2c32ebce8d76`（[Run 47685667256](https://github.com/jinze909/rpg/actions/runs/47685667256)）与最终 `8b4245bb01aa1f0a2bb36d1f6ffbd20069ea79d9`（[Run 47688890949](https://github.com/jinze909/rpg/actions/runs/47688890949)，evidence、bootstrap、story-frames 成功）。`refs/story-frames/codex/pending/m15-ending-continue`（`bf89b059`，SOURCE_SHA 为 `8b4245bb`）中的 `m15-ending-returned-alive-en/zh` 与 `m16-ending-pier-en/zh` 已逐张检查：标题与正文不重叠，「继续」/“Continue”与「结束尾声」/“Close the epilogue”在面板内不遮挡正文，中英文字形清晰。
- 限制。这些截图由 `CaptureStoryCanvas` 只抓画布，上半屏为纯黑；M15/M16 结果页目前本来也没有世界背景（不在临潮石碑或码头就地演），属于后续表现改进，不是本条缺陷。
- 后续（已完成）。M16 傍晚石碑前写出 M15 实际刻字：`M16EpilogueSession.SteleInscription` 读入 M15 存档的 `M15SteleInscription`，`M16EpilogueView.FormatSteleReadback` 按刻名字 / 加一行“他们活着回来了” / 空出一行分别写出，保留原碑文时不加句。#2062 合入 `80812270d182c0ee3ba1ec6a0227cf381b0f3241`，同 SHA [Run 47699336971](https://github.com/jinze909/rpg/actions/runs/47699336971) 通过；`m16-evening-saved-stele-en/zh` 已检查，第一页即写出新刻的一行，标题、正文与页码不重叠。
- 下一行动。无必需项。可选表现改进：M15 刻碑结果页与 M16 尾声改到临潮石碑、码头就地演（需要世界背景与新截图）。

## TITLE-001 · 标题画面只留开始故事与设置（2026-12-07，2026-12-12 关闭）

- 类型与状态。已关闭。主修复 #2109 合入 `3b422330`（同 SHA [Run 47762024681](https://github.com/jinze909/rpg/actions/runs/47762024681)），下方“后续”三项也都已合入。
- 问题。① 玩家标题画面上有试验场按钮、「[F2 / Pad A] 进入试炼」提示和移动 / 固定阵位开关，都是开发对照用的入口。② 标题截图上副标题与菜单被火星、光晕和烟团盖住：`RpgLiveTavernHearthFireflyMoteOverhaul` 常驻宿主在原点留有禁用的 Hearth 渲染器；Bootstrap 里本身有 `PartyMovement2D`，火星扫描误以为是探索场景，又不看渲染器是否启用，就给它们挂了火星池；烟雾扫描再按名字给火星池挂烟。
- 修复。标题只剩「开始故事」、音效、语言、存档、读档，焦点导航闭合，默认焦点在「开始故事」。试验场只能经 `RpgDevTrialEntry.OpenDevTrial()` / `OpenTrial()`（2026-12-10 从标题移出）进入：编辑器内可用，独立构建只认精确参数 `-rpg-dev-trial`（`RunPlayerRegression` 统一传入）。阵位对照仍可用 `OrkPartyBridge.SetPreferredFixedFormation` 在代码里切换，BASELINE 中阵位对照仍是待验证假设。火星扫描跳过禁用渲染器且标题可见时不扫；烟雾扫描标题可见时隐藏烟团、不扫。
- 证据计划。新增 `TitleMenuOffersOnlyStoryAndSettingsInEnglish/InChinese`、`BootstrapTitleKeepsFireAndSmokeDormantAndDevEntryStartsRoleEncounter`、`DevTrialEntryRequiresTheExactCommandLineArgument`；截图 `entry-title-16x9`、`entry-title-portrait`、`entry-title-32x9`。
- 后续（均已完成，2026-12-12 核对）。① 由 #2128 补了超宽屏两列导航；② 由 #2161 删除 `ShouldRefreshBindingPrompt`、#2266 把测试改名为 `RpgTitleGamepadEntryTests.GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation` 并更新收集器名单（收集器测试里针对旧名的反向断言已无意义，2026-12-12 删去）；③ 由 #2118、#2127 修复。原记录：① 32:9 下「开始故事」在左列、设置在右列，导航仍按上下环走，空间方向不直观，应为超宽屏补左右导航。② `SoundwellEntrance.ShouldRefreshBindingPrompt`（2026-12-09 核对：该方法已不在任何 .cs 中，此项可关闭）生产中已无调用，只剩反射测试在用；`FormationPreferenceGamepadSubmitTogglesModeWithoutEnteringTrial` 名称与现行为不符，应一并清理改名并更新收集器名单。③ 已有问题：`RpgLiveChimneyAndBrazierSmokePlumesOverhaul` 防递归只排除自己的烟团，探索场景每个火堆的 `CampfireEmber_*` / `HearthWarmGlow` 都会被登记成烟源，烟团重复叠加并占满 `MaxEmitters`。

## TEST-ORDER-001 · 试验场首帧换肤时序（2026-12-07）

- 状态。已修复并合入 `codex/dev`，代码提交 `98b23be00e0145e80ea7a1c2cf1532a40d809bda`。[PR #2154](https://github.com/jinze909/rpg/pull/2154)
- 原因。常驻的 `RpgLiveUiArtSkinOverhaul` 在 `sceneLoaded` 后每隔 0.15 秒扫描 UGUI。试验场在 `Start` 创建操作 HUD，晚于场景加载扫描。重载后的烟测在首次就绪时拍摄，因此截图可能先于下一次扫描。金边是换肤器为按钮和提示框附加的常显黄铜边。
- 历史证据。#2142 的 `bc6f1e76` 和 `f57d529b` 中，`soundwell/14-localized-zh-Hans.png` 有边。#2115 的 `fd6d047f` 中，`trial/14-localized-zh-Hans.png` 无边，但同一运行的 `trial/01-ringing.png` 和 `trial/02-wrapped-searching.png` 均有边，说明同一烟测内的换肤器已在工作。JUnit 日志记录了类名变更后的执行顺序变化。[有边运行 47913625961](https://github.com/jinze909/rpg/actions/runs/47913625961) · [有边运行 47919932443](https://github.com/jinze909/rpg/actions/runs/47919932443) · [重载帧无边运行 47926212254](https://github.com/jinze909/rpg/actions/runs/47926212254)
- 修复与验收。操作 HUD 构造结束时同步换肤，原轮询继续兜底。同 SHA 的 Unity P0 verify 通过 3113 项，零失败、零跳过。回归在暂停自动扫描时验证首次进入与重载后首帧均有边，显式重扫后装饰仍各一份。修复后第 14 张图恢复了两张旧有边图上采样的全部 4811 个框色像素，第 01、02 张图与对应历史框色签名一致。[验证运行](https://github.com/jinze909/rpg/actions/runs/47941436964) · [原生截图及日志](https://github.com/jinze909/rpg/actions/runs/47941436964/artifacts/16114864865)

## COMBAT-001 · S00 多敌人战斗的表现层仍有部分只看第一个敌人（2026-12-07，2026-12-08 收窄）

- 类型与状态。PR1 让 `OrkPartyBridge` 支持多个真实 ORK 敌人。PR2（`codex/pending/s00-bridgehead-tutorial`）把桥头战改成 3 名真实 ORK 持矛兵的脚本教学战，并修掉原问题 ① 和 ②：`BuildBattleReadout` 逐个列出敌人 HP；`WhitewaterDefenseEncounter` 显示 3 张敌人卡（名字、HP 条、带数字的意图、倒下状态），防误退判断改看 `AllEnemiesDefeated`，桥上 3 个人影各自受击、各自倒下，`Stop` 会释放额外敌人并清掉 `rpg.combat.s00.*` 变量。PR2 尚未通过同 SHA 的 Unity CI，以上为待验证状态。
- PR3（[PR #2431](https://github.com/jinze909/rpg/pull/2431)，2026-12-11）已做。① 每个持矛兵头顶有一块深底细边的意图牌，文字直接取自他的敌人卡（如“刺 2”“晃缆 10”“蓄力”“失衡”），所以和卡片、ORK 实际结算一致；“预告 = 实际”的测试没有放宽，录屏走查在每回合比对牌与卡。牌由 `WhitewaterDefenseIntentMarkers` 按世界相机投影摆放，避开所有人影、彼此不重叠、不进标题框和敌人卡，不持有任何战斗状态。② T2 举盾、T4 稳缆第一次出现的那一回合，按钮右端有琥珀色“新 / NEW”小标签，先弹一下再脉动，下回合消失（`S00CommandNewBadge`）。③ 回合指示：每个持矛兵出手后约 0.6 秒，他的敌人卡和头顶牌换成金色粗边。`RpgBattleTurnIndicatorDirector` 的顶部横幅没有改，仍不分敌人。④ 竖屏（宽高比低于 0.9）时战斗界面整体放大（320×800 为 2.2 倍），敌人卡、主角卡和指令面板移到桥面下方，头顶牌同比放大；多宽高比焦点测试覆盖 16:9 之外的比例。
- 截图小问题已修。T4 中文三行标题框收进 64 个单位高，下沿在桥栏上方；切换语言时伤害飘字随之换字体；主角伤害飘字在横屏位于主角卡上方，不压血条，竖屏从敌人卡行上方的水面升起；HP 条在布局变化（如 16:9 换竖屏）后按比例重排，不再伸出卡片；胜利时倒下敌人的血条为空。
- 截图检查（f767fe13，Unity ORK P0 通过）。中英文 × 16:9 与竖屏（960×2400，即 320×800 放大 3 倍）各 18 张，覆盖 T1、T2（举盾“新”标签）、T4（稳缆“新”标签和三行标题）、T5 蓄力、T6 重刺、胜利、失败重试，全部打开看过。
- 敌人卡伤害飘字（2026-12-12 修复，分支 `codex/pending/s00-enemy-card-float-position`）。原先飘字从卡片左侧升起：最早压住名字，#2461 挪进左侧头像栏后又压住头像、“-”号伸出卡片左边框。现在飘字在卡片右下角、HP 条右侧的一栏里升起：意图行和 HP 条在这栏之前结束，名字行保持全宽，飘字始终在名字行下方、卡片下沿上方，不压名字、意图、HP 条和头像。只改表现，ORK 结算不变。EditMode `WhitewaterDefenseEncounterTests.S00EnemyDamageCueRisesBesideTheHpBarClearOfNameBarAndPortrait` 按实际字形墨迹（加描边）检查 -4、-10、-99 在中英文和 16:9、320×800、9:16、4:3、21:9、32:9 下整段上升过程；录屏走查在 T1 命中后截 `s00-tutorial-enemy-damage-rising-{zh,en}[-portrait]` 四张（飘字定在 0.9 秒上升过程的 0.3 秒处），每张截图时断言飘字在名字下、HP 条和意图右侧、卡片内；四张都打开看过。#2531 合入 `5087fdf4`，候选 `b901f2ba` 同 SHA 通过 Unity ORK P0（[Run 49015265328](https://github.com/jinze909/rpg/actions/runs/49015265328)）。
- 仍开着。金色出手边框只持续约 0.6 秒，截图都在玩家选指令时拍，所以没有截图证据，只有 EditMode 测试。
- 竖屏取景已改（[PR #2451](https://github.com/jinze909/rpg/pull/2451)，2026-12-12，Unity ORK P0 在 044499e8 通过，以 c75b3be3 合入 codex/dev）。竖屏战斗时世界铺满屏幕，按能放下 240 个美术像素宽的最大整数倍放大（960 宽为 4 倍，原先截图 3 倍、真机只画 320×180 一条），镜头向持矛兵一侧偏 1.25、向下偏 5 个世界单位，桥和人影落在标题框和卡片之间的中部，桥上方水面明显变少。横屏取景不变（截图测试断言横屏无偏移），ORK 结算不变。中英文 8 个时刻的竖屏截图都打开看过：人影、头顶牌都在画面内，不压界面。截图里的竖屏取景由测试按真机规则模拟（截图会关掉 Pixel Perfect），真机竖屏效果未在真手机上看过；比 960×2400 更宽或更矮的竖屏没有截图，只按公式算过不出框。
- 已知限制。如果额外敌人死亡时 ORK 按原型设置销毁了它的物体（S00 运行期间 `deathKeepPrefab` 为 true，所以不会出现），ORK 会在它还属于敌方组时注销它，那么它出生时的空 Group 会留在 ORK 的组列表里，无害。
- 未知。教学战是否好玩、新玩家第一次能否看懂头顶意图牌与提示、T4 晃缆 10 点伤害是否显得不公平、真实显示器与真实手机上的可读性，都没有验证。自动测试只能证明预告数字与 ORK 实际结算一致，不能证明好玩。
- 证据。`S00BridgeheadTutorialOrkTests`、`WhitewaterRescueChoiceInputTests`（手柄打完 7 回合、T4 落败重试，每回合比对头顶牌与卡片、检查“新”标签出现与消失、截图里牌不压人物和面板）、`WhitewaterDefenseOverheadIntentMarkerTests`、`WhitewaterDefenseNewCommandBadgeTests`、`WhitewaterDefenseEncounterTests`（含 HP 条重排）、`WhitewaterDefenseMultiAspectFocusTests`，以及 36 张 `s00-tutorial-*-{zh,en}[-portrait]` 截图。结果以合入 SHA 的 Unity ORK P0 为准（见 PR #2431）。
- 下一行动。有真人试玩时观察新玩家是否先看头顶牌还是右上角卡片，以及右下角飘字是否看得到。

## OPS-CLEANUP-002 · 闲置 72 小时规则仍会关闭 Claude Code 会话的 PR（2026-12-09）

- 类型与状态。随 [PR #2261](https://github.com/jinze909/rpg/pull/2261) 修复（由 #2246 移到 `codex/pending/cleanup-keep-claude-session-prs`）。`.github/scripts/pending_cleanup.py` 的规则 2（闲置 72 小时即关闭）原先不区分提交是否带 `Claude-Session:` 尾注，与 AGENTS.md 的 Claude Code 优先级冲突。
- 修复内容。闲置规则豁免任一提交带整行会话尾注（URL 形式，允许 CRLF 行尾）的 PR。提交列表读取失败、JSON 或结构异常、为空，或达到 250 个提交上限时，一律保留 PR 并记录，不让整次清理崩溃，也不误关；只对已闲置的 PR 拉提交；已交付规则不变。`tools/test_collect_unity_p0.py` 的三个回归在旧脚本上失败、新脚本通过。
- 证据。Unity ORK P0 以合入 SHA 的结果为准（见 PR #2261）。生产环境中的清理运行尚未覆盖到这条路径。

## AGENT-TEXT-001 · 指令文本精简后的未验证项（2026-12-09）

- 类型与状态。`claude/sleepy-galileo-ep3egd` 把 AGENTS.md 缩到约 2 KB，删除角色、技能和流程文件，机械规则改由 `tools/repo_rules/check.py`（24 项）和 `Repo rules` 工作流执行；架构/规格文档按逐条分类删去复述代码的部分，见[逐条清单](../docs/technical/agent-text-eval/INVENTORY.md)。
- 证据缺口。① 已补：该分支为 5 个 `.meta` 补了末尾换行，经 [PR #2260](https://github.com/jinze909/rpg/pull/2260) 合入 `757bef339797702e62c1c655628eabc205499d4f`；最终候选 `fefae6baf19a1671c38936bab5455c327eeb9934` 的 Unity ORK P0 [Run 48276283127](https://github.com/jinze909/rpg/actions/runs/48276283127) 同 SHA 通过。② 消融每格只有 3 次、两个任务，并且只测了 Claude；B 的地图与 UI 指引在这两个任务里没有被考到，删除只说明它不值得常驻上下文，不说明它是错的。
- 下一行动。地图或 UI 任务里反复出现同类缺陷时，把它做成测试或检查，而不是加回散文。

## STORY-M04-FOG-RESET-001 · 雾海结算跨越新航次重置窗口（2026-12-09，2026-12-12 关闭）

- 类型与状态。已关闭。M04 存档回调生命周期缺陷，修复已合入。
- 问题。雾海面板仍打开时，外港返回流程可清除 M04 的启航标志与离港记录，但下一次实际启航前不会增加单调航行序号。旧面板回调原先只复核视图与序号，因而可能在这个窗口继续写入旧航次的雾海结果。
- 影响。上一航次的雾海事实可能污染已经重置、尚未重新启航的新访次，并错误影响 M04→M05 的推进状态。
- 修复。统一以视图存活、航行序号、M03 当前路线、M04 已确认离港记录和实际启航标志核验当前航程；初次提交、每个结果字段写入前及导航前均复核。新增回归在写入 pending signature 后、下一次启航前重置全部出航事实，断言旧回调不再写入或导航。
- 证据。基线 SHA 7a8a04412ca37392069be04b3a323dd2734a8362 的 Unity ORK P0 [Run 48286197602](https://github.com/jinze909/rpg/actions/runs/48286197602) 通过，但不包含本修复，不能作为修复验收。候选必须在最终完整 SHA 上通过 Repo rules 与 Unity ORK P0。
- 验收。[PR #2264](https://github.com/jinze909/rpg/pull/2264) 合入 `fd04a5daf05eea86cb3bba9df12a273c98ad296c`；候选 `b522943840f3882a7c2bc996822b0d9c7c17318f` 的 Repo rules 与 Unity ORK P0 [Run 48297471834](https://github.com/jinze909/rpg/actions/runs/48297471834) 同 SHA 通过。P0 的证据收集要求全部 EditMode 测试逐项通过，新增的重置窗口回归包含在内。
- 下一行动。无必需项。

## S00-RETIRE-001 · 旧 S00 锁破规则退役后的残留（2026-12-09，2026-12-11 清理完成）

- 类型与状态。PR #2269 删除了 S00 三声钟 / 锁破规则；①②③ 均已修复或核实，不再有必需代码清理。
- 已修。① 渡口地图代码 `RpgLargeMapLayouts.WhitewaterCrossingMapLayout`、`RpgLargeMapChunkRenderer.BuildForWhitewaterCrossing`、`RpgLargeMapMinimapAndBeaconHud.BuildForWhitewaterCrossing` 由 PR #2322（64a11bd5）删除，相关测试同步移除或改用 `BuildForEchoWell`；同 SHA Unity ORK P0 [Run 48600197408](https://github.com/jinze909/rpg/actions/runs/48600197408) 通过。保留 `WhitewaterCrossingMinWidth`/`WhitewaterCrossingMinHeight`（`RpgWorldLandmarksAndQuests` 仍在用）。`RpgMapLayouts.BuildWhitewaterCrossing` 等四区大地图里的白水渡数据不属于锁破残留，按 RUNTIME-REACH-001 保留。
- 已修。② 本候选从 `RpgPixelArtManifest` 类与资源资产移除未使用的 `S00PlayerParry` 和 `bladeRepelTrailFrames` 引用；同时从两张共享图集的 sprite 元数据中删除对应的 1 个与 3 个孤立切片。共享纹理及仍在使用的招式、格挡火花、锁破和声波脉冲切片保留。清单测试继续检查剩余 11 个 S00 动作与 3 组通用战斗反馈帧。
- 已核实。③ 当前 `BattleClashVfxDirector.FormatContextSubtitle` 对 `WhitewaterSolo`、`WhitewaterBridgehead` 与 `Generic` 均返回空字符串，测试也明确断言白水渡模式没有副标题；旧的 "HOLD UNTIL THE THIRD BELL" 文案已不在此方法中，无需再删除代码。
- 证据缺口。非声井、非白水渡的单人兜底 ORK 战斗不再显示旧三声钟 HUD；这条可见变化没有对应截图，仍记为未运行。
## S00-FX-001 · S00 教学战斗特效的已知限制（2026-12-09）

- 类型与状态。PR #2270 把暴击星爆、格挡火花、破甲碎裂、重击预警接到教学战斗；以下为已知限制，未修。
- 限制。① 破甲与格挡火花是单实例：第 8 回合起三名矛兵同回合都刺击时，举盾会连续触发三次，前两次破甲被打断，只看得清最后一名。最优 7 回合路线不会遇到。② 破甲锚在矛兵静止位置，冲刺回退的约 0.3 秒内碎片与人影错位。③ 特效用默认精灵材质，可能被白水渡的蓝色夜光压暗。
- 证据。三张 `s00-tutorial-fx-*-en` 截图逐张检查；日志里出现 `RPG_S00_FX_CAPTURE_MISSED` 表示该张因长帧未截到，不算通过。

## FX-FONT-001 · 战斗伤害飘字用系统字体（2026-12-09，已修）

- 类型与状态。美术缺陷，已关闭：`5ae1313ff` 起飘字导演已走 `RpgUiLocalization.PresentationFont`，系统字体只作缺失时的后备。
- 问题（修复前）。正在使用的 `RpgFloatingCombatPopupsDirector`（声井战斗 `OrkRoleEncounter` 调用）用 `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`（即 Arial）绘制伤害数字，违反像素字体规则。未接线的 `RpgLiveCombatFloatingDamageNumbersOverhaul` 同样如此。
- 后续。候选 `codex/pending/ui-text-font-helper` 新增 `RpgUiLocalization.ResolveUiTextFont()`，Directors 与三个 Live 类改用它（像素字体在时字体不变；场景过渡帘的标题在场景加载时改用不抛异常的 `ResolveUiTextFontOrBuiltin()`）；`RpgUiTextFontGuardTests` 用只减不增的白名单守住其余 83 个文件。[PR #2313](https://github.com/jinze909/rpg/pull/2313) 合入 `b3823e57659c104339ba2cd0608e9b92efdbe3fd`，同 SHA Unity ORK P0 [Run 48570499489](https://github.com/jinze909/rpg/actions/runs/48570499489) 通过。

## S00-FX-002 · 蓄力预警几乎不可见（2026-12-09，2026-12-11 已修）

- 类型与状态。美术缺陷，随 [PR #2431](https://github.com/jinze909/rpg/pull/2431) 修复。原截图 `s00-tutorial-fx-windup-en`（#2270，62a505bf）里，琥珀色圆环压在人影胸口后面，"!" 没有显示，亮度被夜光压暗。
- 修复。旧圆环和它的材质已撤掉。蓄力或重刺的持矛兵头顶意图牌变成琥珀底、深色字、带 "!" 并脉动，和敌人卡同一句话。
- 证据。截图 `s00-tutorial-t5-windup-*` 和 `s00-tutorial-t6-heavy-*`（中英文 × 16:9 与竖屏，f767fe13）里琥珀牌清楚可见；录屏走查断言 T5、T6 的 "!" 已显示。结果以合入 SHA 的 Unity ORK P0 为准。
- 未知。真实显示器上，夜间场景里琥珀牌是否抢过主角和沈砺的视线，没有验证。

## ISO-ECHO-001 · 主线读取声井救援配置（2026-12-10，已修）

- 类型与状态。技术债，已修。[PR #2304](https://github.com/jinze909/rpg/pull/2304) 合入 `e83197d4de6a02fd61e95b87b01f322bf6626fd1`；候选 `c6d772f2700a3d5b9a9e865998b47109160b89f5` 的 Unity ORK P0 [Run 48523167865](https://github.com/jinze909/rpg/actions/runs/48523167865) 同 SHA 通过。
- 修复。`RescueQuestGuid`/`RescueExperience`/`RescueSettled`/`SettleRescue` 从 `OrkPartyBridge` 移到试验场子类 `EchoWellOrkParty`（脚本与 GUID 不变）；主线只保留 `ExperienceStatus` 与 `PrototypeCombatantGuid`。旧原型存档的经验转移改由虚属性 `TransferLegacyPrototypeExperience` 决定，基类恒为 false，只有试验场在救援已结算时开启。救援后续 `EchoWellRescueAftermath` 只接受 `EchoWellOrkParty`。`RpgTitleTrialIsolationTests.MainlinePartyBridgeDoesNotOwnTheTrialRescue` 禁止 `OrkPartyBridge.cs` 再提及这些成员和 `EchoWellRescueConfig`。
- 剩余。S00 `Bootstrap` 的基类队伍不再为「救援已结算 + 旧 0 号战斗者存档」转移经验；玩家无法进入试验场，此路径只影响开发存档。`tools/refactor/rename_manifest.json` 仍记录旧的 `Trial/EchoWellPartyConfig` 目标，只是历史改名记录，不再运行。
- 下一步。试验场战斗驱动 `OrkRoleEncounter`、`RoleCombatView`、`RoleBattleAtmosphereAndJuiceDirector`、`RpgEchoWellBattleEffects` 已移入 `Runtime/Sandbox/EchoWellTrial/`（GUID 不变）。主线仍按类型名引用 `OrkRoleEncounter`：`OrkPartyBridge`、`RpgBattleTurnIndicatorDirector` 和两个 Live 表现类，要等主线有队伍战斗后再拆。

## FX-LAZY-001 · 退出时不创建特效的检查没有自动化证据（2026-12-10，2026-12-12 关闭）

- 类型与状态。已关闭。[PR #2309](https://github.com/jinze909/rpg/pull/2309) 合入 `47a220a2fe80a9a8d43c1e8ccb9ac3323297d6ac`；候选 `223d6c29c07a57d4677177971296ad1225530a99` 的 Unity ORK P0 [Run 48552364648](https://github.com/jinze909/rpg/actions/runs/48552364648) 同 SHA 通过（第二次尝试；第一次 bootstrap 失败后重跑）。`GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode` 登记在 `tools/collect_unity_p0.py` 的 `ADDITIONAL_UNITY_TESTS`，证据收集要求它出现且通过，所以 P0 通过即包含它的通过结果。
- 问题。34 个特效公开创建入口已统一检查 `RpgLazyEffectHost.CanCreate`。EditMode 测试 `GlobalHostEntryPointsCreateNothingOutsidePlayMode` 只能覆盖"非运行状态"那一半；"正在退出"那一半（`s_quitting`）只靠读代码确认，21 个原本已查 `isPlaying` 的入口在旧代码上同样能通过该测试。
- 补法。Play Mode 测试 `GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode` 在空场景进入 Play Mode，反射置 `s_quitting = true`（字段改名会直接失败），调用与 EditMode 测试同一批入口（共用扫描方法），确认没有新建根对象，`finally` 复位；随后以 `RpgLiveCombatAmberAnvilSlamOverhaul.EnsureLiveInstance` 做对照，确认未退出时确实会建宿主；同时在退出状态下读取全部懒加载特效的 `Instance`，确认同样不建宿主。
- 常驻特效。6 个常驻特效（如 `RpgLiveLootPickupCoinSparkleOverhaul`）的 `EnsureRuntimeInstance` 原来只查 `isPlaying`，退出时宿主若已被销毁会重建；本候选在已有实例检查之后加了 `CanCreate` 判断，已有宿主照常返回，退出时不再新建。同一测试的 `AssertEagerHostExitBoundary` 对这 6 个特效逐个销毁已存在的宿主，再在退出状态下调用 `EnsureRuntimeInstance`，断言不重建；门开后能恢复为单个宿主。
- 下一行动。无必需项。

## RUNTIME-REACH-001 · 大量运行时代码没有接入玩家流程（2026-12-12 更新）

- 类型与状态。部分接通。② 战役地图及首个名册案可从主线进入。其余缺口分开验证。静态可达性检查由 [PR #2327](https://github.com/jinze909/rpg/pull/2327) 合入（`c6f517647e718a5dce4cfb8a860f89ceca6ad3a1`，该 dev SHA 的 Unity ORK P0 [Run 48623421481](https://github.com/jinze909/rpg/actions/runs/48623421481) 通过），防止再新增孤立代码。
- 最初排查（2026-12-10）。① `ReturnCampaignEntryHost` 除自身文件外只在三个 EditMode 测试里出现，运行时从未构造；因此 `ReturnMidgameFlowHost`、`ReturnFinaleFlowHost`、三个 hub、`ReturnStoryLedger*`、M07–M16 的 Host/Session/View、RC01–RC05 与 ST01–ST06 只有测试能走到。② 大地图 `RpgMapPlayModeController` 不在任何场景、prefab 或 asset 里（脚本 GUID 无引用），运行时代码也没有 `AddComponent` 它；`RpgInputAdapter` 只在注释里提到它，同文件的 `RpgMapInputFrame` 才被引用。连带 `World/Map` 37 个文件、`UI/Hud` 的 22 个 `RpgMap*` 面板、`RpgMapSaveSlotManager` 与 `RpgMapSaveSnapshotSerializer` 都不可达。③ 117 个懒加载特效（`Presentation/Live` 85、`Presentation/Directors` 32）只有 `SubsystemRegistration` 静态复位钩子，没有调用方创建它们。④ 意外项：M04 在玩家链上，但 `M04RosterReconciliationView` 与 `M04VoyageBatchPlan` 不可达；`RpgMapMenuRouter`、`M08DockTruthSession` 是可达文件中的孤立类型。
- 当时数据。`python3 tools/refactor/reachability.py --stats`（ac8000bcc，7d9f2ab5c 同样通过）：Sandbox 以外 484 个运行时文件中 268 个不可达，共 103,480 行（Live 85 个 / 35,076 行，Directors 32 / 14,057，Story/Main 40 / 11,902，Story/Regional 39 / 10,285，Story/Campaign 9 / 2,519，World/Map 37 / 14,737，UI/Hud 22 / 12,510，World/Stage 2 / 1,362，Core/Save 2 / 1,032）；另有 4 个可达文件中的孤立类型。根为 55 个类型：`Bootstrap.unity` 的四个脚本（`RpgTitleEntrance`、`WhitewaterDefenseEncounter`、`OrkPartyBridge`、`PartyMovement2D`）、`Assets/Game/Resources` 的四个 ScriptableObject 脚本，以及 47 个带实际工作的 `RuntimeInitializeOnLoadMethod`（只复位静态字段的 `SubsystemRegistration` 钩子不算）。`EchoWellTrial.unity` 虽在构建设置里启用，但只能从编辑器或 `-rpg-dev-trial` 进入，不算根；ORK/Makinom 数据（解码 `byteData`）与资源文本里没有提到任何运行时类型名。
- ② 地图往返。[PR #2534](https://github.com/jinze909/rpg/pull/2534) 合入 `28237e66`，候选 `27ebc54a` 的 [Unity ORK P0](https://github.com/jinze909/rpg/actions/runs/49018398844) 通过。M07 返航、M08 工坊交订金并确认清晨告示后，可从名册出发，过桥、暂停，返回原名册。核对了中英文 × 四种宽高比的八张行走帧。静态名单移除 55 项。战役只将落脚点交给 Makinom，存档沿用 ORK。旧地图菜单和单独存档槽没有随之启用。
- ② 白苇渡口。[PR #2541](https://github.com/jinze909/rpg/pull/2541) 合入 [`dba6fc29`](https://github.com/jinze909/rpg/commit/dba6fc295eb7c553bbd3e73fedd67973b530ac66)，候选 `a322d35d` 的 [Unity ORK P0](https://github.com/jinze909/rpg/actions/runs/49022388078) 通过。玩家到蓝棚前可尝葱油饼，调查、决定名册、读完告别后回原地，再回主线。PlayMode 核对案件只写 RC-01 六键各一次，离图单独写落脚点，重返不重复接案。对话背景按实际视口等比裁切，核对渡口、初遇和告别三帧。
- 防回归。`tools/refactor/reachability.py --check tools/refactor/unreachable_allowlist.txt` 与 `tools/refactor/test_reachability.py`（`Repo rules` 工作流的工具测试会运行）把最初的 272 项列为只减不增的名单：新增不可达的运行时文件或类型会失败，接线后仍留在名单上的条目也会失败。分析按名字匹配（注释不算，字符串字面量算），宁可漏报，不误报；通过反射按拼接字符串找类型的情况检测不到，目前运行时代码没有这种用法。
- 待验证。该入口只覆盖第一则告示之后、M09 登桌之前。其他区域、角色线、后续主线和特效仍需逐条检查实际入口。静态可达性与自动往返无法证明地图好玩，也无法判断这段路是否打断主线节奏。

## M07-VOYAGE-001 · M07 回航一节已实现，续玩与 M08 入口已接上，几处剧本出入待办（2026-12-11 更新）

- 类型与状态。剧情实现，部分修复。[PR #2361](https://github.com/jinze909/rpg/pull/2361) 实现了 `docs/narrative/SCENE_SCRIPT_M07.md` 第四节“回航：船舵榫与三类名册”，合入 `8bf334e6b56f9ea8e97294823a75d68ce94501d9`；候选 `7bde5c86e58940cb28d4b0e57f89e63c5e9966e8` 的 Unity ORK P0 [Run 48708312797](https://github.com/jinze909/rpg/actions/runs/48708312797) 同 SHA 通过。下列遗留项未做。
- 已做。码头点名确认后 M07 记录照旧立即写入，面板不再关闭，转入新阶段 `M07ExtractionStage.ReturnVoyage`：四页只能前进的回航（起航、舵榫、午后的雾、名册），中英文齐全；剧本第三节幕末与第四节的台词逐字保留（说话行加引号以便名牌显示）。舵榫一页按已存的 `TaoJiRescued` 分支：她被接出时播放修舵榫、三遍“家里缺个会修东西的人”与和沈砾的四句，否则由船工敲回舵榫、不出现她的台词；阿鸢的弦声只在 M05 靠岸记录可读时出现；名册一页按实际记录写离岛人数、停机线另记的五百人与梁伯三种结果（留下 / 本人点头上船 / 沈砾写的“本人不愿，被强带”），不提易达。名册合上时写入新键 `rpg.story.m07.return-voyage`（`M07ExtractionFacts.ReturnVoyageKey`：0 未回航，1 回航时陶霁不在，2 陶霁在舵边；2 只在点名接出她时有效），重试幂等、换了航次不写；两处新航次重置（`ReturnStoryLedger.TryResetAllDownstreamVoyageFacts`、`ReturnOpeningContinuation.TryResetPreviousOutboundFacts`）经 `M07ExtractionFacts.TryResetForNewVoyage` 清除它，孤立的该键算作 M07 残留。回航期间 M06 矿营地图与主角隐藏（不销毁），面板上方的空白区显示 FogSea 海面卡（`FogSeaStage.ShowAmbient`，无听雾会话；第一、二、四页无雾，第三页雾 0.5），名册合上后才释放矿营并进入 M08；暂停照常可用。`survivor_taoji` 仍在点名确认时写入，剧本该行改为“点名确认、跳板收起时记”。 ST06 开线现由 `ST06TaoJiHomecomingHost.TryOpen` 经 `ST06TaoJiHomecomingSession.TryCreateFromSavedFacts` 强制要求 `M07ExtractionFacts.ReturnVoyageKey == 2`（陶霁在舵边）；键 `0`（未回航）与键 `1`（回航时陶霁不在）均拒绝开线，`ST06TaoJiHomecomingFacts.IsValidRecord` 在结算时再次校验。EditMode `M07AndST06TornCommitLockTests` 新增键 `0/1/2` 与 Host.TryOpen 回归覆盖。
- 遗留。① 已由候选 `codex/pending/title-continue-after-m07` 处理（见下条 TITLE-CONTINUE-001）：回航中途退出后，标题“继续”从回航第一页（起航）重开；旧存档（有 M07 记录、没有回航键，哪怕已过 M08）也先补播一次回航；`ReturnMidgameFlowHost.EvaluateNextRequiredStage` 在回航键为 0 或不可读时返回 None，M08 等回航名册合上才开。② 剧本“回航时还要看她上的是哪条船”的分船舱位没有建模（全员视为同一班船）；“岸边无人候船则不喊‘下一班我来接’”也未区分，固定播放。③ 旧版 M06 营救计划存档（没有逐封送信记录）里陶霁不会到场，也就没有她修舵榫的一页，与现有点名一致。④ 剧本出入（creative-director 标出，未改）：鲁斯的四种结局与剧本的优先行动不完全对应；强带梁伯时，剧本第 132 行沈砾当面阻拦、在名字旁写“本人不愿，被强带”的那一幕没有播出，名册页只留下这行字。当前代码已包含并由 `M07RollCallChoiceAndRosterTests` 覆盖：易达可按路线循环选择带走 / 交监察 / 不带（非监察路线不提供交接）；欧林会被点名；只有回到跳板的陶霁才会被点名。 另有两处剧本出入：剧本第 304 行要求岸上已无人等候时沈砾不喊“下一班我来接”，现在起航页总会喊（是否存在全员登船的路线待确认）；强带梁伯时，剧本第 132 行沈砾当面阻拦、在名字旁写“本人不愿，被强带”的那一幕没有播出，名册页只留下这行字。
- 证据。EditMode `M07ReturnVoyageTests`（阶段顺序与记录先于回航写入、逐字台词对照剧本、舵榫与阿鸢分支、名册三种梁伯与停机线、回航键幂等/换航次/失败重试、重置与孤立键、矿营隐藏与海面雾度、每页暂停、中途退出、海面卡在 960×540 与 320×800 等比例下不压底部面板）及相关 M06/M07 测试已更新；码头走查 `[UnityTest]` `M04PreflightCastOffHandoffTests`（CI 只跑 EditMode 平台） 新增 `m07-return-voyage-rudder.png`（已列入 `tools/collect_unity_p0.py` 的必需帧），EditMode 另出 `m07-return-voyage-p2-taoji-{zh,en}`、`m07-return-voyage-p2-taoji-portrait-{zh,en}`、`m07-return-voyage-p4-zh`。Unity ORK P0 在 f1236299 上通过；横屏中英 P2、P4 与竖屏 320×800 P2 截图已人工查看：雾海卡片与底部面板不重叠，无重复标题；竖屏正文字号偏小、卡片上方留白较多，待竖屏可读性统一调整时处理。收集脚本只把 `m07-return-voyage-rudder.png` 列为必需帧，其余五张 EditMode 截图会发布但不强制检查（与 `m07-rus-portrait-*` 等现有做法一致）。
- 下一步。ST06 键 0/1/2 开线门槛的 EditMode 回归已随上述同 SHA P0 通过。M07 回航截图的人工复核记录停在 `f1236299`，最终合入 SHA 的截图未重新逐张查看。随后处理分船舱位与无人候船台词的剧本出入。

## TITLE-CONTINUE-001 · 标题“继续”只覆盖 M07 之后，几处边界待办（2026-12-11）

- 类型与状态。功能已合入，边界待办。[PR #2373](https://github.com/jinze909/rpg/pull/2373) 合入 `4af81a011779ed0a19933814d0506a425a3adae9`；候选 `e0aea90a8211d4b7a668ce48c16a15a156d684f8` 的 Unity ORK P0 [Run 48855885542](https://github.com/jinze909/rpg/actions/runs/48855885542) 同 SHA 通过。
- 已做。`ReturnStoryResume.Evaluate` 只读存档事实，给出 None / 回航（M07 记录可读、回航键 0、M06 计划与 M05 靠岸可读）/ 战役入口（回航键 1 或 2 且与记录一致）。标题在菜单面板里“开始故事”上方显示“继续”（只在有续玩点时创建，隐藏时销毁），有它时默认焦点在它；每 0.2 秒轮询、读档后与从剧情返回时重新判断；读档中或离开标题时不可按。“继续”复用 M06 场景宿主的 M07 之后流程（`M06MineCampSceneHost.TryCreateResume`，不建矿营地图、镜头与玩法输入），回航名册合上后进入战役入口；没有可开的章节就打开故事账册，账册也打不开就回标题。有续玩点时按“开始故事”先弹确认（中文“从头开始会覆盖你出海之后的进度。确定吗？”，按钮“从头开始”/“返回”，焦点在“返回”，Esc / 手柄 B 等同返回）。
- 遗留。① “继续”只在 Makinom 当前内存里有 M07 记录时出现；重启游戏后要先在标题按“读取检查点”，而那份检查点只在玩家按过“保存检查点”时才有。后续：从剧情回到标题时自动存档。② “从头开始”并不立即清除进度：清除发生在新航次选定时（M03 陆钧交接处的 `TryResetPreviousOutboundFacts`）。确认“从头开始”后在 S00 / M00 / M01 / M02 中途退出，回到标题仍会看到“继续”，原进度仍在。③ M08 工坊之后原来只能打开故事账册（`RealDaybreakObserved` 没有接线）；候选 `codex/pending/m08-linchao-night-town` 已接上（见 M08-NIGHT-TOWN-001）：工坊之后走夜间临潮，睡到天亮后由码头告示栏打开 M08 首份告示。告示之后的 M09 泊位桌由候选 `codex/pending/m09-berth-table-inputs` 接上（见 M09-BERTH-INPUTS-001）：读完告示后白天的码头继续走，在祁雀货栈门口打开床位表；姜婶家院门通往故事账册（可从那里出发进大地图），合上账册回到码头。④ M05、M06 与 M07 夜间（点名之前）中途退出尚不能续玩：这些阶段没有续玩点，“继续”不出现，只能从头开始。⑤ 已由 [PR #2458](https://github.com/jinze909/rpg/pull/2458) 修复（合入 `5f227649f4e650e4e3fad979a0cd2351cfb1f74a`，候选 `77d76589` 的 [Run 48910444067](https://github.com/jinze909/rpg/actions/runs/48910444067) 同 SHA 通过）：`ReturnFinaleFlowHost` 与 `ReturnHarborCommandHubHost.TryOpenNextFinaleStage` 要求回航已记，故事账册在回航键为 0 时不把 M08 写成下一章，均有回归。原记录：只给 `ReturnMidgameFlowHost.EvaluateNextRequiredStage` 加了回航门槛；其他终章入口（如 `ReturnHarborCommandHubHost.TryOpenNextFinaleStage`、故事账册里的下一章提示）没有重新加门槛，回航键为 0 时账册仍可能把 M08 写成下一章。⑥ 已完成整个故事的存档“继续”只会打开故事账册。 另：M08 工坊、码头夜谈与首份告示面板（含续玩进入的工坊）背后现在是临潮小镇（工坊为白天，之后为夜间与清晨，见 M08-NIGHT-TOWN-001）；告示之后到床位表之前的走查与床位表面板背后也是白天的临潮；故事账册与床位表之后的章节面板背后仍是全黑背景。
- 证据。EditMode `ReturnStoryResumeTests`（续玩点各分支含撕裂事实与旧存档、回航从第一页重开且名册按已存记录、回航键只写一次与提交后抛异常重试、换航次与回航已记时拒绝、M08 门槛、续玩宿主不建矿营且交给战役入口、暂停退出、账册兜底与过期续玩点）；Bootstrap `[UnityTest]` `RpgTitleContinueTests`（“继续”出现与焦点、16:9 / 320×800 / 32:9 布局不重叠与导航、确认框返回不改任何事实、续玩回航到 M08 再回标题、从头开始进入 S00）。截图 `entry-title-continue-{zh,en}`、`entry-title-continue-portrait-zh`（320×800）、`entry-title-continue-32x9-zh`、`entry-title-start-over-{zh,en}`、`m07-resumed-voyage-castoff-zh`、`m08-resumed-campaign-entry-zh` 已列入 `tools/collect_unity_p0.py` 必需帧（按尺寸检查）；尚未有人逐张查看。 Unity ORK P0 在 84c20249 上通过（3389 项中唯一失败的标题测试已修：进入运行模式后再读语言）；8 张截图已人工查看：标题“继续”在中英文、320×800、32:9 下不压其他按钮和文字，确认弹窗暗底细边、无重复标题，续玩回航与续玩 M08 工坊各只有一个面板。截图里的按钮高亮落在测试导航后的音效按钮上，已改为截图前把焦点放回“继续”。
- 下一步。实现：从剧情返回标题时自动存档；M05–M07 夜间的续玩点；“从头开始”是否应立即清除另行决定。验证：同 SHA CI 通过后逐张查看上述截图（标题不重叠、按钮不压画面、字形不粘连）。

## M08-NIGHT-TOWN-001 · M08 工坊之后的夜间临潮（2026-12-11）

- 类型与状态。新玩法增量；候选 `codex/pending/m08-linchao-night-town`（PR [#2434](https://github.com/jinze909/rpg/pull/2434)），待同 SHA Unity CI。本地没有 Unity。
- 已做。M08 工坊面板以白天的临潮为背景（工坊旁白写“白天，临潮街巷”，沈砾在工作台边，所以不在石阶上）。付完押金后入夜，玩家站在码头上，沈砾坐在新标记 `quay_steps`（42,12）的石阶上，三种梁伯路线都一样。走查同时开放三个互动点（`RpgStageWalk` 新增的多点接口，原有单目标走查行为不变）：码头石阶打开原有 M08 码头夜谈（沉默仍是有效回答）；西巷姜婶家院门（`jiang_house_door`）用来歇下；白天的码头告示栏（新标记 `quay_notice_board`（73,15），复用 `notice_board` 道具）打开 M08 首份告示。码头没有任务标记，夜间目标指向回家。码头夜谈仍能打开时（由存档事实加“沈砾在石阶上”判断，不看玩家离她多远），走到院门会显示创意总监定稿的拒绝句，时间不走，目标改为指向码头；之后再歇下显示“姜婶家 · 天亮”卡，切到白天，三名船工围在告示栏前，目标改为告示栏。`RealDaybreakObserved` 与 `ShenLiPresentAtDock` 只来自这座小镇的场景事件，只存在内存里，并归属当前 `ArrivalSequenceKey`；不新增存档键或 Makinom 事实。走查和卡片期间战役入口不会自行打开账册或退出；Esc / 手柄 B 打开剧情暂停，继续后下一帧就能走，从暂停退出不写任何事实。标题“继续”在付押金之后、读告示之前进入夜间小镇（天亮不存档，所以总从夜里开始）。
- 遗留。① 撕裂存档（夜谈回答已写、确认未写）时沈砾不在石阶上，可以直接歇下（创意总监决定）。② 白天时 M00 节日人群也会出现在广场，与告示栏前的船工并存。③ 拒绝卡没有标题（创意总监只给了正文）；卡片按钮“继续 / Continue”不是创意总监提供的文案。④ 竖屏截图按 320×800 对应的逻辑画布 960×2400 拍摄（截图工具要求至少 960×540），与标题续玩截图的 320×800 像素尺寸不同。⑤ 告示之后的 M09 泊位桌已由 PR3 候选 `codex/pending/m09-berth-table-inputs` 接上（见 M09-BERTH-INPUTS-001）：小镇在告示之后不再结束，白天继续走到祁雀门口；船匠费用（PR4）未接。⑥ 工坊白天到入夜、歇下到天亮都是直接切换，没有过渡画面。⑦ `ReturnOpeningContinuation` 销毁时会在 OnDestroy 里释放小镇（停用并销毁走查对象），与该路径现有画布销毁方式一致，尚未在 Unity 中验证。
- 未验证的体验假设（qa-lead 列出）。夜里的安静是否会显得无目的；拒绝句读来是体贴还是唠叨；没有标记时玩家能否自己找到石阶上的沈砾；天亮切换是否看得出来；码头到西巷院门（约 70 格）的走查长度是否合适。自动化不能证明这些成立。
- 已修的问题。① lead-programmer 审查：从标题“继续”直接进入夜路时码头石阶的互动不出现（小镇创建期间宿主尚未持有它，`ShenLiPresentAtDock` 读成否）；改为创建后再刷新地点。② `896bb65d` 的 Unity ORK P0（Run 48868680447）3512 项里只有流程测试失败：被 lambda 捕获的局部变量所在的编译器闭包在进入运行模式前创建，域重载后为空，第 52 行报空引用，32 张帧因此缺失；测试主体改到重载后才开始的独立迭代器。③ 另一会话的静态审查：只有世界被销毁、行走组件还在时，`IsDisposed` 仍为否，宿主每帧等它；改为世界销毁也算小镇已失，并加回归 `LosingOnlyTheTownWorldWhileWalkingReleasesTheTown`。`Begin` 返回空时不再刷新地点，创建中途出错时通过 `ReleaseNightTown` 释放已建对象。
- 截图检查（70509e28，Unity ORK P0 Run 49018040606 通过）。32 张全部打开看过：工坊白天、入夜码头、院门劝回、石阶夜谈、歇下卡、天亮告示栏人群、告示面板、暂停，中英文 × 16:9 / 竖屏。面板都在底部深底细边框，不压主角和沈砾，无重复标题。发现并已修：竖屏中文劝回卡正文被最佳适配缩到约 10 号（一整段无空格中文被当成一个词塞进一行），卡片正文改为固定字号换行。未修（共用组件的原有问题）：① `RpgStageWalk` 底部目标条没有竖屏排版，竖屏下 15 号字在 320×800 真机上只有约 5 像素，M01/M02 行走同样如此；② `RpgStoryPauseView` 打开后不随外部语言切换刷新，所以“zh”暂停截图仍是英文（游戏内只能在暂停菜单里切语言，玩家碰不到）。
- 证据。EditMode `M08LinchaoNightTownTests`（三种路线开局、拒绝只看事实不看距离、沉默后歇下天亮、天亮归属本小镇与本航次、夜里告示栏不开、撕裂存档、工坊背景、走查不开账册不退出与暂停、标记可走可达且旧标记不变、多点接口不影响单目标走查、告示后回到账册）；已更新 `M06ToCampaignEntryHandoffTests`、`ReturnStoryResumeTests`、`RpgWorldStringsTests`。`[UnityTest]` `M08LinchaoNightTownLoopTests.NightTownLoopFromTheWorkshopToTheNoticeCapturesGameView`（已登记）用手柄 A/B、Esc 与摇杆走完整个循环，拍 8 个画面 × 中英 × 16:9 / 竖屏共 32 张（`m08-workshop-backdrop`、`m08-town-night-quay-spawn`、`m08-town-rest-refused`、`m08-town-pause`、`m08-town-dock-truth-on-steps`、`m08-town-rest-card`、`m08-town-day-notice-crowd`、`m08-town-notice-panel`，后缀 `-{zh,en}-{16x9,portrait}`），已列入 `tools/collect_unity_p0.py` 必需帧并按尺寸检查。尚无 CI 结果，截图未经查看。
- 与大地图的衔接（#2534 合入后）。#2534 在故事账册上加了“出发”：告示未读时它直接歇到天亮并打开首份告示（`ReturnCampaignJourney.RestUntilDawn`），读过后进入大地图。小镇存在时账册在读完告示前不会打开，所以“歇到天亮”只在小镇建不起来时兜底；正常流程是小镇走到告示栏、读完告示、回到账册、再“出发”进大地图。`CampaignMapTests` 两项改为先记下告示再从账册出发，天亮与告示由 `M08LinchaoNightTownLoopTests` 覆盖。
- 下一步。实现：PR2–PR4（M09 拆分提交、泊位桌输入、船匠费用）。验证：同 SHA CI 通过后逐张查看 32 张截图（面板不压人物、标题不重叠、竖屏可读、天亮可辨）。

## M09-BERTH-INPUTS-001 · M09 床位表的真实输入与码头上的入口（2026-12-12）

- 类型与状态。玩法增量（M08→M09 衔接 PR3）；候选 `codex/pending/m09-berth-table-inputs`（基于 `codex/dev` `f42e00f8`），待同 SHA Unity CI。本地没有 Unity，未编译、未运行。
- 已做。① 沈砾分工：新键 `rpg.story.m08.shen-division`（0 未定、1 继续同船、2 分头走为保留值，目前没有任何代码写 2），在 M08 首份告示确认时与告示一起写入，先写分工再写告示确认键；告示面板在分工为“继续同船”时先显示剧本原句“沈砾：这一趟，我还跟你走。”（英文 “Shen Li: This run, I'm still going with you.”）。读取：1 为在场，2 为不在，其他非零值读取失败（床位表不开）；没有有效告示时任何分工值都不读，且算作孤立事实（挡住新的 M08 押金与 M07 记录）。写到一半（分工已写、告示未确认）时只接受同一值重试。旧存档规则：告示有效且已确认而分工为 0 时，一律读作“继续同船”（床位表确认前后相同，床位表丢失确认后的重试与以后的章节读到同一结果），只在读取时生效，不回写。剧本的 `shen_relation` 在存档里分成两个键：码头夜谈回答 `rpg.story.m08.shen-relation-response` 与这里的分工。分工值不兼容时，`ReturnMidgameFlowHost` 把告示阶段视为卡住（None），与告示面板拒绝打开一致。两处新航次重置都会清除该键。② 待安排名单 `M09WaitingList`：剧本基础人数 23（`AuthoredBaseRows`，出处 SCENE_SCRIPT_M09.md 第 3、177 行与 STORY_OUTLINE.md 第 243 行），RC-03 在床位表之前结案且兰若排入下一批时加 1；梁伯、陶霁、易达与 M07 路线代价都不改人数（剧本说 23 人已排除首批离岛者与自愿留下者；路线代价扣的是舱容与补给）。M07 记录或回航不可读、RC-03 写到一半或已确认却读不出时为 0，床位表不开。③ 基础铺位为 `M09BerthTableFacts.DefaultBaseBerths`（18），同样在 M07 不可读时为 0。④ `AtSecondBatchTable` 只在当前 `ArrivalSequenceKey` 内、读完告示后的白天小镇里、玩家在祁雀货栈门口（`warehouse_door`，祁雀站在门左一格）坐下且该场景仍占着小镇时为真；换航次、离开门口或小镇释放后为假。打开时记录日志 `[M08] berth table opened at warehouse_door arrival=<n>`。⑤ 小镇生命周期：读完告示后不再释放，白天继续走；告示栏不再可用；目标为“去码头找祁雀；要看账册或出发，回姜婶家院门。”；姜婶家院门（白天）离开小镇打开故事账册（账册上的“出发”进大地图仍可用），合上账册重新建好白天的码头；床位表确认后小镇释放，战役入口照旧往下走。标题“继续”在告示之后、床位表之前直接进入白天码头；小镇建不起来时仍退回故事账册。
- 遗留（范围外）。① 23 人的逐行名单（年龄、伤、同舱意愿）没有写出，只有总数。② 欧林在场与“你又替谁答应了什么？”沈砾/欧林对话未接（床位表无欧林输入）。③ 剧本“二·上一章代价”要求把 M07 路线代价逐项扣入舱容与补给，床位表没有这些账目行。④ 韩峤民用航次应以 `harbor_registration` 为前提，现在不按户籍开关。⑤ M09 第二则预兆（祁雀老友货船被借用）没有播出。⑥ 船匠费用（`ShipwrightFeePaidInWorld`）留给 PR4，仍为否。⑦ 分头走（2）没有场景能写入；分头时告示面板改换的交代句也没有写。⑧ 告示面板横屏的告示正文框高度未改（58），多出一行时依靠最佳适配缩字，未看截图。⑨ 祁雀的立绘缺失时她不站在门口，也不提供互动点，床位表无法从码头打开（只能看到目标却找不到人）。
- 证据。EditMode `M09BerthTableInputsTests`（分工先写后确认、在场/不在/非法值、旧存档规则在床位表确认前后都成立且不回写、孤立分工与撕裂重试、两处重置、告示面板只在继续同船时显示原句、标准 23/18、RC-03 兰若 +1 与自愿留下不加、M07 / 回航 / RC-03 不可读时为 0、`AtSecondBatchTable` 到门前为假到门后为真换航次与释放后为假、从祁雀门口打开床位表并以 18/23 落盘、RC-03 时为 24、分头时沈砾不在、旧存档时在场且不写、各输入失败时床位表不开、院门去账册再回码头、走查与床位表上的暂停、床位表中途退出后“继续”同样输入）；已更新 `M08LinchaoNightTownTests`、`ReturnStoryResumeTests`、`CampaignMapTests`、`RpgWorldStringsTests`。`[UnityTest]` `M08LinchaoNightTownLoopTests` 延长到读完告示、走到祁雀门口、打开床位表、从暂停退出，以及之后的“继续”进入白天码头；新增帧 `m08-town-walk-to-qi-que`、`m09-table-at-quay`（中英 × 16:9 / 竖屏，共 8 张）已列入 `tools/collect_unity_p0.py`。尚无 CI 结果，截图未经查看。
- 未验证的体验假设。玩家读完告示后是否看得出要去码头找祁雀（白天目标同时写明回姜婶家院门可看账册或出发）；从告示栏到货栈门口的距离是否合适；院门通往账册是否好理解。自动化不能证明这些成立。
- 下一步。实现：PR4 船匠费用；补写 23 人名单、欧林在场、路线代价账目与韩峤户籍门槛。验证：同 SHA CI 通过后逐张查看 8 张新截图（床位表不压祁雀与主角、标题不重叠、竖屏可读）。

## TRIAL-FEEL-001 · 试验场战斗提示会套用到任何未登记的 ORK 战斗（2026-12-10，已修）

- 类型与状态。潜在缺陷，当前内容里碰不到；已修。[PR #2337](https://github.com/jinze909/rpg/pull/2337) 合入 `b6c581a6b4875607e69be6559901928301c8de57`；候选 `0b04c697d0737c519db78960a1b2c4d86feef572` 的 Unity ORK P0 [Run 48638404785](https://github.com/jinze909/rpg/actions/runs/48638404785) 同 SHA 通过。
- 问题（修复前）。`Sandbox/EchoWellTrial/BattleFeelAndTelegraphDirector` 随游戏启动自动创建（`AfterSceneLoad`），每帧在全场景查找 `OrkPartyBridge`，只要有 ORK 战斗进行、`RoleEncounter` 为空且 `WhitewaterDefenseEncounter.OwnsBattlePresentation` 为假，就显示威胁横幅、先锋/破阵/支援三格职责提示、伤害飘字、镜头抖动和两段合成音效；它不看 `EchoWellBattlePresentationScope`。主线以后新增的 ORK 队伍战斗会自动出现这套试验场提示，主线每帧也多一次全场景查找。
- 修复。核对后，试验场里能让它生效的战斗只有大门遭遇战：试验场只在两处开 ORK 战斗，大门遭遇战（`TrialFlowController.Input.cs`，开战后立即 `Register`）和 `OrkRoleEncounter`（开战前先设 `RoleEncounter`，本来就被排除）；`Clear` 只在 ORK 判定胜利、`BattleInProgress` 已为假之后调用，所以加门槛不改变试验场里看到的内容。现在它只观察 `EchoWellBattlePresentationScope.Owner`，并要求 `IsRegisteredFor(party)`，原有条件保留；`AfterSceneLoad` 自举改为 `internal static EnsureInstance()`（受 `RpgLazyEffectHost.CanCreate` 约束），由 `TrialFlowController` 在登记大门遭遇战时与另外两个导演一起创建。
- 证据。EditMode `CombatLockBreakRuntimeDirectorTests.TrialBattleDirectorsHaveNoSceneLoadBootstrapAndCreateNothingOutsidePlayMode` 覆盖三个导演：没有场景加载自举，Play Mode 外 `EnsureInstance` 不建宿主。P0 `EchoWellOrkBattleTests.ThreePlayerCombatantsEnterOneOrkTurnBasedBattle` 断言 Bootstrap 进入 Play Mode 后场景里没有它，登记大门遭遇战后恰好一个。没有测试或截图专门断言横幅、职责提示或飘字的内容；试验场战斗截图里的横幅与提示未逐帧比对。
- 剩余。若飘字、镜头抖动以后要给主线战斗用，改成主线自己的表现组件，不要放开这个试验场导演的门槛。

## M09-RUIYA-001 · M09 床位表与东岸夜航互相等待（2026-12-11，已修）

- 类型与状态。流程缺陷，已修；候选 `codex/pending/m09-ruiya-split-commit`，待同 SHA Unity CI。
- 问题（修复前）。M09 床位表要先拿到蕊亚结果（`ReturnMidgameFlowContext.RuiyaOutcome`）才能保存，而东岸夜航只在 M09 尚无任何事实时才能打开，场景里没有别的来源能提供蕊亚结果，床位表与夜航互相卡住；M13 也只从床位表记录里读蕊亚。
- 修复。按 `docs/narrative/SCENE_SCRIPT_M09.md` 第三节（“三·结算”写 `survivor_ruiya`，缺省按“延后”）拆成两次提交：床位表只存舱位与三种交换，不再接收蕊亚（宿主、会话、`ReturnMidgameFlowContext` 与 `HasSceneInputs` 都去掉了这一输入），新签名不含蕊亚并带格式标记；夜航只在床位表已确认、蕊亚未定且没有任何 M10 事实时打开，结束时先经场景回调确认，再由宿主把结果一次写入原有键 `rpg.story.m09.survivor-ruiya`（`M09BerthTableFacts.TryRecordRuiyaOutcome`）。床位表已确认而蕊亚未定时，`M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred` 读作“延后”且不写入；M13 改用它。夜航不是必经阶段：床位表确认后 `EvaluateNextRequiredStage` 仍直接进入第三幕。旧存档：带签名的旧记录按旧签名（含蕊亚）读，没有签名的更早记录须带有效蕊亚值；两者的蕊亚都视为已定，夜航不再打开。孤立的蕊亚值（床位表未确认）仍挡住新的床位表；损坏的蕊亚值使整张床位表不可读。两处新航次重置照旧经 `M09BerthTableFacts.TryResetForNewVoyage` 清除该键。
- 证据。EditMode `M09RuiyaSplitCommitTests`（床位表不写蕊亚且读作延后、中期流程不需蕊亚输入并在床位表后进入第三幕、夜航开启门槛、夜航写入与场景拒绝时不写、M13 读取与默认、旧签名与无签名旧存档、孤立蕊亚值、三种重置），以及更新后的 M09 / M13 / 夜航相关测试。本地没有 Unity，未编译、未运行。
- 遗留。东岸夜航宿主仍未接入任何场景或 `ReturnMidgameFlowHost`（修复前也没有）；接线后它的窗口是床位表确认到首个 M10 事实之间。剧本里沈砾不同行时“由你问”蕊亚、蕊亚上船后的整段对白是否随结果播放，未在此增量核对。
- 下一步。实现：在 M09 场景接线时把夜航放到床位表之后、M10 之前。验证：同 SHA Unity CI 的 EditMode 通过。

## STORY-CHOICE-OUTCOME-001 · 剧情选项后果默认隐藏，章节覆盖已完成（2026-12-12）

- 类型与状态。选项后果偏好已覆盖所有已列章节：默认只显示行动，玩家可在剧情暂停菜单切换「选项后果：不显示 / 显示」，设置保存于 `rpg.settings.choice-consequences.v1`；设置变化会刷新已打开的故事视图。显示时恢复原有中英后果括注。
- 已覆盖。PR [#2491](https://github.com/jinze909/rpg/pull/2491) 覆盖 M10、M11、M12、M14、RC01–RC05、ST01、ST02，并隐藏 M14 阿鸢最后一选正文中的结果句；PR [#2512](https://github.com/jinze909/rpg/pull/2512) 覆盖 M07「账本烧掉一半」「沈砾会拦」；PR [#2513](https://github.com/jinze909/rpg/pull/2513) 覆盖 M06 四个救援方案；PR [#2514](https://github.com/jinze909/rpg/pull/2514) 覆盖 M13 风险摘要中的机械结果剧透，同时保留祁雀的危险警告；PR [#2515](https://github.com/jinze909/rpg/pull/2515) 覆盖 M09 泊位交换的增益与代价。
- 保留不改。条件或状态类括注不算后果：M03「须已盖印」、M02「已查/已谈」、M13「未解锁」、M15「未起名」、M16「N 封未读」、RC02「须叫他石棱」、红盐「可选」等。
- 未裁决。M12、RC04 正文在选项前叙述取舍，是否也算剧透仍待 John 决定；不擅自改写剧情正文。
- 同候选 SHA 验证。以下每项的 Repo rules 与 Unity ORK P0 均在表列候选 SHA 上通过：

| PR | 候选 SHA | Repo rules | Unity ORK P0 |
|---|---|---|---|
| #2491 | `1a97bf7598f829fe6b02a4a1b54d10505f8fe0f7` | [Run #1192](https://github.com/jinze909/rpg/actions/runs/48956163515) | [Run #7959](https://github.com/jinze909/rpg/actions/runs/48956163568) |
| #2512 | `7a6b1bc36e23d1441ded27fd0e3cda97765c7b88` | [Run #1279](https://github.com/jinze909/rpg/actions/runs/48974391039) | [Run #8002](https://github.com/jinze909/rpg/actions/runs/48974391107) |
| #2513 | `10535803d5bbaa741441384966ddfe094835e0fc` | [Run #1301](https://github.com/jinze909/rpg/actions/runs/48978545750) | [Run #8013](https://github.com/jinze909/rpg/actions/runs/48978545745) |
| #2514 | `6b2ff83bae83aa76a287a09492a2d0833bdad22a` | [Run #1288](https://github.com/jinze909/rpg/actions/runs/48976894932) | [Run #8007](https://github.com/jinze909/rpg/actions/runs/48976894994) |
| #2515 | `c790348e91422307315a10c369d160aa9babf80e` | [Run #1306](https://github.com/jinze909/rpg/actions/runs/48980085020) | [Run #8015](https://github.com/jinze909/rpg/actions/runs/48980085101) |

- 补充验收。PR [#2516](https://github.com/jinze909/rpg/pull/2516) 只增加 M09 开放视图在切换偏好时刷新的生命周期回归测试；其候选 `487cf4c59290b3ac8cd30a251538c4f1053a510d` 的 Repo rules 已通过，Unity ORK P0 [Run #8021](https://github.com/jinze909/rpg/actions/runs/48983658068) 当时仍在运行，不把它记作通过。#2515 的运行时实现已在同 SHA P0 通过，不依赖该补充 PR 才成立。
- 边界。开关目前位于剧情暂停菜单，不在标题菜单；没有真人试玩证据，不把自动化验收写成玩家体验或乐趣已验证。
