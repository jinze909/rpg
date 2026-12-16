# KNOWN_ISSUES 详情

[KNOWN_ISSUES.md](KNOWN_ISSUES.md) 各条的证据与历史，按原文保存。

## SW-001

- 类型与状态。最小真实普攻入口已修复。
- 证据。[`9f130460` 的 Run 43169901831](https://github.com/jinze909/rpg/actions/runs/43169901831) 覆盖 UGUI 攻击、ORK 合法目标、自然胜利、开闸与护送。当前遭遇的攻击目标为唯一借声兽。
- 后续证据。[Run 43305859565](https://github.com/jinze909/rpg/actions/runs/43305859565) 覆盖三人分别执行 ORK 开闸、保护、攻击后继续护送。战中移动后续已有同 SHA 回归；剩余工作为两种阵位的策略对照，见[故事 003](stories/003-soundwell-turn-rescue.md)。
- 队伍战回归。[PR #2546](https://github.com/jinze909/rpg/pull/2546) 与 [PR #2562](https://github.com/jinze909/rpg/pull/2562) 合入 `a58593dd`、`6bc04d5a`，最终候选 `aea09ec1` 的 [同 SHA 验证](https://github.com/jinze909/rpg/actions/runs/49045514268) 覆盖两人对两敌的 ORK 普攻结算、声井战、S00 七回合获胜与第四回合失败重试。历次证据见 [ISO-ECHO-001](KNOWN_ISSUES_CLOSED.md)。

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
- dev 让位（#2144）已实测：dev [Run 49057637378](https://github.com/jinze909/rpg/actions/runs/49057637378)（`23455cb6`）记录被更新的 dev 推送 `05aabff6`（[Run 49057982343](https://github.com/jinze909/rpg/actions/runs/49057982343)）取代，跳过 Unity，不作为自身 SHA 的证据（2026-12-13 核对）。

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
- 剩余。⑥ 部分修复（候选 `codex/pending/gazetteer-search-cards`，2026-12-13）：四境风物总录的检索结果从单行紧凑表格改为桌面双行卡片（6 项/页，标题 14px、详情 12px），面板文字统一经 `RpgUiTheme.CreateLabel`；竖屏 8 项/页的现有紧凑布局保持。其他世界地图面板仍待逐项复核与统一。⑦ Soundwell 试炼竖屏下地图缩得过小、右侧按钮列压住地图；虽已有多项控件修复，仍缺当前同 SHA 的逐张截图结论。
- 后续（2026-12-12）。④ 的暂停菜单接入范围与既有回归保持不变。⑦ 需检查竖屏实际 GameView，确认地图、按钮列和文字不互相遮挡；⑥ 需先检查当前玩家流程可达的世界地图界面，再拆成独立修复。
- 下一行动。⑥ 继续检查玩家流程可达的 Atlas 与其他世界地图面板，逐个拆成独立修复；本候选需同 SHA Unity ORK P0 通过并人工查看桌面搜索首/末页及竖屏截图。⑦ 先取当前 Soundwell 试炼竖屏截图，再决定是否调整；未检查的分辨率或未接入玩家流程的视图不标为通过。

## WORLD-001

- 类型与状态。M02 临潮就地演出的地标取景断言已合入（#2077，dev `798430410bfcb8b8430bf47f3157f76139db4ca3`；最终候选 `d9bc92dc87d65cd538e2c6061ddcd72a7ebc3573` 的 [Run 47740743447](https://github.com/jinze909/rpg/actions/runs/47740743447) 通过）。截图逐张检查已完成，见下方复核记录。
- 证据。#1625 的旧复查只读代码，未运行 Unity。当前代码中 `LinchaoSquareWorld.BuildDecorativeWindowBatch` 每帧最多创建 6 个装饰窗灯；`M02OnLocationTests.TownTimeOfDayDimsTheSkyAndLightsLanternsAndWindows` 检查首帧 6 个、后续队列复用和白天暂停。港务署与祁雀货栈视图已有 `RestoreLostWorldBackdrop`；`M02OnLocationTests.HeldHarborTownWalksOnToQiQueAndRecoversWhenTheTownIsLost` 检查世界丢失后对话页、按钮交互状态与深色背景保留。
- 影响。① ~~夜里仍播白天节日的港口环境声~~（#1637：`RpgAmbience.HarborNight` 程序化夜港声，黄昏交叉混入、入夜完全替换白天港口声）；② ~~韩峤、祁雀没有现今时期的世界精灵，港务署与货栈对话对着空门~~（#1635：`LinchaoDoorCast` 让蒋婶、祁雀、韩峤站在门口，主角就位后转身面对）；③ ~~守桥老人、档案室老书记与营地外的镇民可以被穿过~~（#1636：`RpgStageWorld.IsWalkableStage` 扣除站立角色所占格，临潮五名镇民均在空地上且不截断任何路线；营地人物原本已写入行走遮罩）；④ ~~第一次进入黄昏时一次性创建约 65 个 Light2D，可能有一帧卡顿~~（装饰窗灯每帧最多创建 6 个，故事窗灯和灯笼即时建立，已有回归断言）；⑤ ~~城镇在对话中途丢失时，当前对话保留透明底板到下一场~~（视图恢复深色背景，已有世界丢失回归断言）；⑥ 现有取景断言只检查玩家/同行者和 UI，没有检查会谈门与建筑本身。
- 已合入。#2077 在 M02 全流程测试中加入门格与实际建筑 SpriteRenderer 的视口、屏幕边界及对话框/名牌/选项栏避让检查；覆盖港务署、渡口仓库、档案室、前厅、祁雀货栈，以及已有的 16:9、4:3、9:20、21:9 取景条件。取景断言以 M02 立面 `house_c`（57, 34）为港务署建筑。⑥ 由此关闭。
- 截图复核（2026-12-12，Run 47740743447，artifact 16027555200）。18 张 `m02-*-on-location*.png` 已逐张查看；16:9、4:3、9:20、21:9 下会谈门、建筑与主要人物均在画面内，对话文字没有溢出面板。三张未读页截图仍显示空的右侧选择栏底板，单独记为 WORLD-002。
- 下一行动。WORLD-001 的地标取景复核完成；空选择栏按 WORLD-002 修复与验收。

## DISPLAY-001 · 不同屏幕比例的适配与夜间灯光（2026-12-03）

- 类型与状态。参考区缩放、临潮夜灯和世界探索底部 HUD 已修复。参考区缩放和夜灯由 #1655 合入 `ec4f6c001d120410b6b14d22bad62b2742723726`，候选 `9b9adb5a` 的 [Unity P0](https://github.com/jinze909/rpg/actions/runs/47075557916) 通过。下方“未做”仍开放。
- 问题。① 50 个画布的 CanvasScaler 都用宽高各半匹配（0.5）：21:9（2560×1080、3440×1440）逻辑高度只剩约 467，4:3 逻辑宽度只剩约 832，900 宽的对话框、底部按钮会出屏，各视图只好整体缩小 5%~15% 补救，字也跟着变小。② 临潮入夜截图里灯笼、窗灯没有光晕：代码创建的 Light2D 在原点以默认类型醒来，形状与包围盒要等下一次 LateUpdate 才更新，同帧截图（以及切换时间后的第一帧）不亮。
- 修复。① `SoundwellUiTheme.FitReferenceArea` 统一改为 Expand：960×540 参考区永远完整显示、不缩小，多出的空间只加在一侧（宽屏加在左右，16:10、4:3 加在上下）；`LogicalCanvasSize` 取代各处几何平均公式；`ApplyViewportAspectScale` 在任何比例下都保持原大小。② 点光源先关着建好、就位后再打开，并立即刷新形状与包围盒；切换时间与截图前也刷新。
- 证据计划。`SoundwellUiThemeTests.EveryScreenShapeGetsTheWholeReferenceArea` 覆盖 1920×1080、2560×1440、3840×2160、1366×768、1280×800、1920×1200、2560×1600、1024×768、2560×1080、3440×1440、5120×1440；新增截图 `s00-world-roll-call-{21x9,16x10,4x3}`、`m00-memorial-square-choices-{21x9,16x10,4x3}`；`m02-linchao-night-overview` 应看到灯笼光晕。
- 世界探索底部 HUD。补给栏在 21:9、32:9 与勘测、天气卡对齐底边。16:9、16:10、4:3 和 320×800 下随卡片高度重排。4:3、21:9、320×800 的 HUD 隔离截图在同一修复的两轮验证中逐字节一致。候选 `b7c84d61ea751f4e44f4bdccba176bfb55345f69` 的 3,125 项 Unity 测试全部通过，合入 `064b407dfbe57e31a02dc08677d4f47ea9ad0b07`。该次 dev 运行被后续推送接替，包含修复的 dev 提交 `c12ba9cc6fca2500313e4ae5be564d48c744c6e5` 完成了 3,170 项 Unity 测试。 [PR #2170](https://github.com/jinze909/rpg/pull/2170) · [候选 Unity P0](https://github.com/jinze909/rpg/actions/runs/47989837197) · [dev Unity P0](https://github.com/jinze909/rpg/actions/runs/48146828318)
- 竖屏可读性。后续 `45d5f419` 加大勘测按钮和结果文字，`61cdbce6` 预留天气长文空间。以上 dev 工件的 `map-bottom-hud-portrait.png` 和 `map-bottom-hud-portrait-weather-zh-Hans-GaleStorm.png` 可核对实际排布。
- HUD 贴边（2026-12-12，分支 `codex/pending/hud-edge-anchoring`）。盘点后仍在 960×540 参考区里居中的 HUD 只有三处，都改成跟着真实屏幕边缘走，16:9 位置不变：① S00 白水渡「返回入口」按钮在 21:9、32:9 时贴右上角，4:3 时贴顶边，竖屏也移到右上角（以前悬在地图中间的河面上）；重玩时出现的「跳到临潮纪念日」原来在 16:9 下与它重叠，现在排在它正下方、右边对齐；「返回入口」的文字也跟着切换语言（以前开场时定死）。② S00 章节牌在 4:3、16:10 时贴顶边，不再压在浮桥上。③ M00 纪念广场右上角的目标牌在 21:9 贴右边、4:3 和竖屏贴顶边，目标文字和操作提示随牌移动。世界地图 HUD（状态、小地图、快捷栏、侦察、天气、补给栏）、M04 码头、M05 勘测、M06 矿营、红盐港探索 HUD 和 S00 战斗卡片原本就贴边；各种面板、对话框、选项列和标题卡是居中的弹窗或剧情面板，不算 HUD。临潮步行头栏（`RpgStageWalk`、`LinchaoTownWalk`）由别的会话在改，这次没动。测试：`WhitewaterPreludeTests.S00CornerControlsHugTheScreenCornerOnEveryShape`，`M00MemorialSquareTests` 的贴边断言，截图 `s00-replay-corner-controls-{en,zh}-{16x9,21x9,4x3,portrait}` 与 `m00-objective-screen-corner-{en,zh}-{16x9,21x9,4x3,portrait}`，16 张都打开看过。#2535 合入 `b1a62dcd`，候选 `d208ad7c` 同 SHA 通过 Unity ORK P0（[Run 49014577547](https://github.com/jinze909/rpg/actions/runs/49014577547)）。
- 手机竖屏字号（2026-12-12）。竖屏 320×800 下 S00 与 M00 的逻辑画布是 960×2400，字只有三分之一大小。现在宽高比不超过 0.60 时（与 M12、M01 的手机判断相同），S00 的旁白、提示、三个回答、继续按钮、章节牌、「返回入口」「跳到临潮纪念日」和对话翻页键「▼ 1/5」都用 30 号字（标题 40 号），对话框贴底、回答排在框上方；M00 纪念广场的故事框、名牌、旁白、舞台台词、选项、章节卡和右上角目标牌也用 30 号字（标题 40 号，操作提示 24 号），故事框不压广场人物。横屏与平板竖屏保持原样。同时修了两个顺带发现的问题：S00 章节牌的底色块不跟着边框缩放，横屏和竖屏都多出一道框（现在只有一道）；竖屏 30 号的「▼ 1/5」比按钮内高还高，被 Unity 整行截掉，按钮看起来是空的。测试：`WhitewaterPreludeTests.S00PhoneLayoutGivesEveryControlRoomFor30ptType`、`WhitewaterRescueChoiceInputTests` 的竖屏字号与翻页键文字断言、`M00MemorialSquareTests` 的 `AssertPhoneHud`；截图 `s00-phone-roll-call-answers-{en,zh}`、`s00-replay-corner-controls-{en,zh}-portrait`、`m00-memorial-square-choices-phone`、`m00-objective-screen-corner-{en,zh}-portrait` 都打开看过。M00 #2543 合入 `2b122c98`（候选 `e1385a95`，[Run 49024566894](https://github.com/jinze909/rpg/actions/runs/49024566894)），S00 #2542 合入 `cb98afbd`（候选 `76eaa879`，[Run 49024589648](https://github.com/jinze909/rpg/actions/runs/49024589648)）；两次都是验证期间 dev 又前进，按规则用合并提交落地。
- 未做。界面缩放与字号设置（这次只记录，没有做），以及 1440p（2.67 倍）等非整数倍下的像素字体笔画均匀性。手机竖屏下世界里的人名与地名标签仍是原大小（三分之一），这次没改（S00 与 M00 的暂停面板见下条）。另：S00 进行中切换语言时，只有「返回入口」和「跳到临潮纪念日」两个按钮立即换字，章节牌和当前这句旁白要到重新进入 S00 才换（截图里中文版因此改为切换语言后重新打开 S00 再拍）。S00 对话框的继续按钮在被选中时，界面皮肤的菱形光标压在按钮文字「▼ 1/5」的三角上，看起来像「▶▼」，属于皮肤光标与按钮文字的间距问题，未改。
- 手机竖屏暂停面板（2026-12-14，分支 `work/m00-phone-pause`，待推到 `codex/pending/m00-phone-pause`）。S00 部分在 dev `4a537c89` 上已修：S00 用共享的 `RpgStoryPauseView`，它有竖屏布局（227ebeb7），押送标签也已反向缩放。M00 纪念广场用自己的暂停面板，原来在 320×800 下是 480×388 的卡片、7 像素左右的字、15 像素高的按钮。现在宽高比不超过 0.60 时，卡片改为 820 宽（正常 890 高，确认返回时 586 高），标题 40 号，说明和按钮 30 号（best fit 最小 24），每行按钮 700×134（320×800 下约 45 像素高）、行距 18；暂停中转屏会重新排版，保留确认状态和当前选中项；首次打开就按竖屏排版，不必等转屏。16:9 及更宽的屏幕仍是原来的 480×388 卡片（按钮 326×46、29/19/21 号字）。仍保留 M00 自己的暂停（不换成共享暂停：M00 切换语言时不刷新文字，共享暂停的语言按钮会留下旧文字）。没有新字串。测试：`M00MemorialSquareTests.PhonePauseRowsAreThumbHeightAndApart`（320×800 与 9:16、正常与确认状态），`MemorialOpeningRequiresPhysicalApproachAndRecordsAuthoredActions` 里的 16:9→竖屏→16:9→竖屏 转屏检查（两种状态），`MemorialOpeningIsChainedOnlyAfterTheEarnedThirdBell` 里中英文各一次的竖屏首次打开、Esc/B/点按继续、导航和“隔帧才确认返回”；截图 `m00-pause-phone-{zh,en}`（960×2400）和 `m00-memorial-square-pause`（16:9）已在 `tools/collect_unity_p0.py` 登记为定尺寸画面。状态：代码完成，Unity ORK P0 尚未运行，截图还没有人打开看过。
- 自动化证明不了（M00 竖屏暂停）。① 真机上 30 号像素字读起来是否舒服。② 刘海与圆角：编辑器里 safeArea 就是整个屏幕，卡片离屏幕边缘至少 24 单位，但没有按安全区避让。③ 手柄焦点光标：皮肤光标固定 12 单位（`RpgLiveUiArtSkinOverhaul.cs` 的 `FocusCursorName`，竖屏约 4 像素），在 134 高的按钮上可能几乎看不见，只有按钮的高亮底色可辨，未改（皮肤文件不在本次范围）。④ 宽高比 0.60–1.0（平板竖屏、方屏）仍用横屏的 480×388 卡片，不在本次范围。⑤ 竖屏下的输入检查是在编辑器原屏幕形状上跑的：每次检查前重新套用竖屏排版，但 Esc/B/点按本身走的是同一套代码，没有在真正的竖屏窗口上点到按钮的命中测试。⑥ M00 进行中切换语言不刷新暂停文字（原有行为，中文截图是重新以中文打开 M00 后拍的）。
- 核对（2026-12-16，读代码，未跑 Unity）。“未做”里 S00 进行中切换语言只换两个按钮一条已不成立：`WhitewaterPrelude` 订阅 `RpgUiLocalization.Changed`，`RefreshStageLanguage` 重写标题、副标题、提示、当前旁白和打开的选项。其余“未做”项未核对。

## DISPLAY-003 · M04–M06 在竖屏和非 16:9 屏幕上的取景（2026-12-13）

- 类型与状态。M3 多画面比例核对的发现。M05 竖屏已修，其余开放。
- 已修。M05 赤盐港原先在竖屏手机上只画 320×180 的一条窄带；[PR #2639](https://github.com/jinze909/rpg/pull/2639) 改用和 M04 码头相同的竖屏铺满（144 个美术像素宽、整数 2 倍，镜头尺寸同步），从码头走进赤盐港时放大倍数不变，横屏不变。候选 `25794138` 的 Unity ORK P0 [Run 49097384677](https://github.com/jinze909/rpg/actions/runs/49097384677) 通过，以合并提交 `b8d1ec99` 合入；`m05-red-salt-harbor-walk-320x800` 打开看过，港口从上到下铺满，主角和船员在画面中部。
- 开放 ①。M06 矿营在竖屏手机上仍只画 320×180 窄带：`M06MineCampSceneHost` 调 `InitializeForWorldMap` 时没开竖屏铺满（读代码得出，没有 M06 竖屏世界截图）。该文件由其他会话在改，本线程没动；修法同 #2639（`SetPortraitContentWidth(144)`、`fillPortrait`、`matchLensToPortraitZoom`），并在 `M04PreflightCastOffHandoffTests` 的矿营截图后加 `CaptureNativePortrait`。
- 开放 ②。竖屏 320×800 下 M05 赤盐港的地点牌（如「Repair Stall Yard」）和交互提示（「[E / A] Listen at Repair Stall」）只有三分之一大小，在 `m05-red-salt-harbor-walk-320x800` 里几乎看不清：`RedSaltHarborExplorationHost` 的 HUD 画布按 960×540 参考区 Expand 缩放。DISPLAY-001 已为 S00 与 M00 做了手机字号，M04 码头、M05、M06 的世界 HUD 还没有。HUD 由另一条线负责，本线程只记录。
- 开放 ③。21:9 与 4:3 下 M04 码头、M05 赤盐港、M06 矿营用 Windowbox：320×180 窗口按 3 倍放大居中，两侧（21:9）或上下（4:3）是黑边；临潮和 S00 在同样比例下显示更多世界、没有黑边。像素整数倍正确、主角和 HUD 都在画面里，所以不算坏，但两类场景的观感不一致。证据：[PR #2643](https://github.com/jinze909/rpg/pull/2643) 新增 `m04-live-wharf-gangway-{21x9,4x3}`、`m05-red-salt-harbor-walk-{21x9,4x3}`、`m06-mine-camp-map-{21x9,4x3}`（候选 `5cf5484d` 的 Unity ORK P0 [Run 49100331477](https://github.com/jinze909/rpg/actions/runs/49100331477) 通过），6 张都打开看过。是否改成显示更多世界是取景设计取舍，未改。
- 下一步。① 等 M06 文件空出后照 #2639 修。② 交给负责 HUD 的线。③ 需要时统一 `RpgCameraRig` 横屏非 16:9 的处理。
- 核对（2026-12-16，读代码，未跑 Unity）。① 已修：`M06MineCampSceneHost` 已调 `SetPortraitContentWidth(144)` 并以 `fillPortrait`、`matchLensToPortraitZoom` 初始化镜头（71ed851b）。② 已修：`RedSaltHarborExplorationHost` 宽高比不超过 0.60 时地点牌和交互提示用 40 号字（046be5d2、426445be）。③ 仍开放。
- ③ 已改（2026-12-16，候选 `codex/pending/m04-m06-wide-framing`）。查明原来不只是 M04–M06：所有可走的世界都由 `RpgCameraRig.InitializeForWorldMap` 取景，横屏一律 Windowbox（320×180 按整数倍居中、其余是黑边），临潮和 S00 在 21:9、4:3 下玩家看到的其实也是黑边；它们的 21:9、4:3 截图显示更多世界，是因为截图工具 `RpgFrameCapture.CaptureWorldWithCanvas` 自己把 Pixel Perfect 改成不裁切，和真实画面不同。取舍（不等用户，自定）：选“显示更多世界”，理由是去掉黑边、各世界一致，而且和已逐张看过的临潮/S00 多比例截图一致。做法：横屏时按能放下 320×180 的最大整数倍放大，Pixel Perfect 参考分辨率设为屏幕÷倍数（如 2560×1080 → 426×180、960×720 → 320×240、1366×768 → 341×192），不裁切；镜头半高与平移边界按实际可见范围算，地图边缘外不露背景。16:9 整数倍（960×540、1920×1080）完全不变，仍是 320×180 Windowbox。竖屏不变（M04–M06 铺满，其余保持窗口）。EchoWell 试验场与战斗不走世界取景，不受影响。测试：`RpgCameraRigTests.WorldMapFillsWideAndTallLandscapeScreensWithMoreWorldAtTheSameWholeZoom`（10 种横屏尺寸、地图两角与中间，断言参考分辨率、裁切方式、整数倍不变、镜头半高、画面不出地图，竖屏无铺满仍为窗口）；`M04PreflightCastOffHandoffTests` 里码头和矿营的镜头断言改为按屏幕形状算（Unity 测试运行器屏幕是 640×480，显示 320×240）。截图沿用 #2643 的 `m04-live-wharf-gangway-{21x9,4x3}`、`m05-red-salt-harbor-walk-{21x9,4x3}`、`m06-mine-camp-map-{21x9,4x3}`（真实镜头渲染）。自动化证明不了：超宽屏上多看到的世界是否泄露谜题或遭遇（各地图按 320×180 设计）。

## MAP-RUMOR-PORTRAIT-001 · 地图「风闻与轶事」面板竖屏行内按钮压字（2026-12-13）

- 类型与状态。已修并合入：[PR #2703](https://github.com/jinze909/rpg/pull/2703) 以 `a42f8818` 合入 `codex/dev`，不再等待 Unity ORK P0。原问题：竖屏 320×800 下，风闻行的标题和说明延伸到行宽 0.78，状态按钮从 0.75 开始，「未获取」盖住「前往交谈获取线索」的末尾和人名尾字（`map-rumor-lore-portrait-rumors-zh`）。
- 修法。只改竖屏：`RpgMapFieldRumorAndLoreHudPanel.SpawnActionRow` 的文字栏收到 0.71，按钮从 0.73 开始（宽到「追踪地标」在 42 号字下一行放得下）。字号 54/36/42 与 18/14/16、`resizeTextMinSize`、面板 900×2250 / 900×500 和横屏锚点都没动；文字栏变窄，长名字和长说明会由 best fit 缩小或换行。
- 测试。`RpgMapFieldRumorAndLoreHudPanelPortraitTests` 新增 `RowStatusLabel_NeverOverlapsRowText`、`RowText_LongNamesAndEnglish_StayInsideRect`、`RowStatusLabel_FitsButtonOnOneLineAtFinalFontSize`（两个标签页 × 320×800 与 960×540，按矩形和实际字形范围检查）。英文只是把英文表的字串塞进行里，证明排版放得下，不证明面板上线英文（面板目前固定中文）。英文「Track landmark」在竖屏按钮里会折成两行，测试只要求它完整可见。
- 自动化证明不了。真机上 36 号说明字缩小后是否还看得清；灰色「未获取」能否被读成“还没打听到”而不是坏掉的按钮；英文在真实面板里的效果。

## COMBAT-001 · S00 多敌人战斗的表现层仍有部分只看第一个敌人（2026-12-07，2026-12-08 收窄）

- 类型与状态。PR1 让 `OrkPartyBridge` 支持多个真实 ORK 敌人。PR2（`codex/pending/s00-bridgehead-tutorial`）把桥头战改成 3 名真实 ORK 持矛兵的脚本教学战，并修掉原问题 ① 和 ②：`BuildBattleReadout` 逐个列出敌人 HP；`WhitewaterDefenseEncounter` 显示 3 张敌人卡（名字、HP 条、带数字的意图、倒下状态），防误退判断改看 `AllEnemiesDefeated`，桥上 3 个人影各自受击、各自倒下，`Stop` 会释放额外敌人并清掉 `rpg.combat.s00.*` 变量。PR2 尚未通过同 SHA 的 Unity CI，以上为待验证状态。
- PR3（[PR #2431](https://github.com/jinze909/rpg/pull/2431)，2026-12-11）已做。① 每个持矛兵头顶有一块深底细边的意图牌，文字直接取自他的敌人卡（如“刺 2”“晃缆 10”“蓄力”“失衡”），所以和卡片、ORK 实际结算一致；“预告 = 实际”的测试没有放宽，录屏走查在每回合比对牌与卡。牌由 `WhitewaterDefenseIntentMarkers` 按世界相机投影摆放，避开所有人影、彼此不重叠、不进标题框和敌人卡，不持有任何战斗状态。② T2 举盾、T4 稳缆第一次出现的那一回合，按钮右端有琥珀色“新 / NEW”小标签，先弹一下再脉动，下回合消失（`S00CommandNewBadge`）。③ 回合指示：每个持矛兵出手后约 0.6 秒，他的敌人卡和头顶牌换成金色粗边。`RpgBattleTurnIndicatorDirector` 的顶部横幅没有改，仍不分敌人。④ 竖屏（宽高比低于 0.9）时战斗界面整体放大（320×800 为 2.2 倍），敌人卡、主角卡和指令面板移到桥面下方，头顶牌同比放大；多宽高比焦点测试覆盖 16:9 之外的比例。
- 截图小问题已修。T4 中文三行标题框收进 64 个单位高，下沿在桥栏上方；切换语言时伤害飘字随之换字体；主角伤害飘字在横屏位于主角卡上方，不压血条，竖屏从敌人卡行上方的水面升起；HP 条在布局变化（如 16:9 换竖屏）后按比例重排，不再伸出卡片；胜利时倒下敌人的血条为空。
- 截图检查（f767fe13，Unity ORK P0 通过）。中英文 × 16:9 与竖屏（960×2400，即 320×800 放大 3 倍）各 18 张，覆盖 T1、T2（举盾“新”标签）、T4（稳缆“新”标签和三行标题）、T5 蓄力、T6 重刺、胜利、失败重试，全部打开看过。
- 敌人卡伤害飘字（2026-12-12 修复，分支 `codex/pending/s00-enemy-card-float-position`）。原先飘字从卡片左侧升起：最早压住名字，#2461 挪进左侧头像栏后又压住头像、“-”号伸出卡片左边框。现在飘字在卡片右下角、HP 条右侧的一栏里升起：意图行和 HP 条在这栏之前结束，名字行保持全宽，飘字始终在名字行下方、卡片下沿上方，不压名字、意图、HP 条和头像。只改表现，ORK 结算不变。EditMode `WhitewaterDefenseEncounterTests.S00EnemyDamageCueRisesBesideTheHpBarClearOfNameBarAndPortrait` 按实际字形墨迹（加描边）检查 -4、-10、-99 在中英文和 16:9、320×800、9:16、4:3、21:9、32:9 下整段上升过程；录屏走查在 T1 命中后截 `s00-tutorial-enemy-damage-rising-{zh,en}[-portrait]` 四张（飘字定在 0.9 秒上升过程的 0.3 秒处），每张截图时断言飘字在名字下、HP 条和意图右侧、卡片内；四张都打开看过。#2531 合入 `5087fdf4`，候选 `b901f2ba` 同 SHA 通过 Unity ORK P0（[Run 49015265328](https://github.com/jinze909/rpg/actions/runs/49015265328)）。
- 金色出手提示的截图证据。候选新增 `WhitewaterRescueChoiceInputTests.CaptureEnemyActingCue`：等待真实 ORK 敌方动作点亮卡片，再在同一帧断言对应卡片与头顶意图牌的金色粗边，并捕获中英文 × 横屏/竖屏画面。结论以该候选 SHA 的 Unity ORK P0 为准；真人可读性仍未知。
- 竖屏取景已改（[PR #2451](https://github.com/jinze909/rpg/pull/2451)，2026-12-12，Unity ORK P0 在 044499e8 通过，以 c75b3be3 合入 codex/dev）。竖屏战斗时世界铺满屏幕，按能放下 240 个美术像素宽的最大整数倍放大（960 宽为 4 倍，原先截图 3 倍、真机只画 320×180 一条），镜头向持矛兵一侧偏 1.25、向下偏 5 个世界单位，桥和人影落在标题框和卡片之间的中部，桥上方水面明显变少。横屏取景不变（截图测试断言横屏无偏移），ORK 结算不变。中英文 8 个时刻的竖屏截图都打开看过：人影、头顶牌都在画面内，不压界面。截图里的竖屏取景由测试按真机规则模拟（截图会关掉 Pixel Perfect），真机竖屏效果未在真手机上看过；比 960×2400 更宽或更矮的竖屏没有截图，只按公式算过不出框。
- 已知限制。如果额外敌人死亡时 ORK 按原型设置销毁了它的物体（S00 运行期间 `deathKeepPrefab` 为 true，所以不会出现），ORK 会在它还属于敌方组时注销它，那么它出生时的空 Group 会留在 ORK 的组列表里，无害。
- 未知。教学战是否好玩、新玩家第一次能否看懂头顶意图牌与提示、T4 晃缆 10 点伤害是否显得不公平、真实显示器与真实手机上的可读性，都没有验证。自动测试只能证明预告数字与 ORK 实际结算一致，不能证明好玩。
- 证据。`S00BridgeheadTutorialOrkTests`、`WhitewaterRescueChoiceInputTests`（手柄打完 7 回合、T4 落败重试，每回合比对头顶牌与卡片、检查“新”标签出现与消失、截图里牌不压人物和面板）、`WhitewaterDefenseOverheadIntentMarkerTests`、`WhitewaterDefenseNewCommandBadgeTests`、`WhitewaterDefenseEncounterTests`（含 HP 条重排）、`WhitewaterDefenseMultiAspectFocusTests`，以及 36 张 `s00-tutorial-*-{zh,en}[-portrait]` 截图。结果以合入 SHA 的 Unity ORK P0 为准（见 PR #2431）。
- 保留区（2026-12-16，分支 `codex/pending/battle-ui-reserved-bands`，BACKLOG“战斗 UI 现代化”第一步）。界面原先是半透明面板叠在地图上下边缘（上方的灯、下方的水面和桥右下角）。现在上下各有一条不透明的保留带，边缘一道细铜线：上带从屏幕顶到标题框下沿（16:9 下 70 px，在远侧桥栏 72 px 之上），放标题和三张敌人卡；下带从命令面板上沿（16:9 下 362 px，桥面下沿 359 px）到屏幕底，放主角卡和命令面板；竖屏下带从敌人卡行上沿开始。两条带都在所有面板和头顶意图牌之下绘制，不接收点击，名字里没有 panel/card，实时皮肤不给它们加铜框。镜头和面板位置都没动，只把面板后面的地图换成实心底，ORK 结算不变。测试：`S00BridgeheadHudKeepsTheBridgeOpenOnEveryScreenShape` 在 16:9、4:3、21:9、32:9、9:16、320×800 下断言两条带横贯全屏、不透明、不挡桥面、每个面板和按钮都落在某条带内；录屏走查断言人影和头顶牌不在带下。只做了玩家流程里唯一的战斗（S00 桥头）；声井沙盒和未接入的 Live 战斗没改。
- 下一行动。有真人试玩时观察新玩家是否先看头顶牌还是右上角卡片，以及右下角飘字是否看得到。

## AGENT-TEXT-001 · 指令文本精简后的未验证项（2026-12-09）

- 类型与状态。`claude/sleepy-galileo-ep3egd` 把 AGENTS.md 缩到约 2 KB，删除角色、技能和流程文件，机械规则改由 `tools/repo_rules/check.py`（24 项）和 `Repo rules` 工作流执行；架构/规格文档按逐条分类删去复述代码的部分，见[逐条清单](../docs/technical/agent-text-eval/INVENTORY.md)。
- 证据缺口。① 已补：该分支为 5 个 `.meta` 补了末尾换行，经 [PR #2260](https://github.com/jinze909/rpg/pull/2260) 合入 `757bef339797702e62c1c655628eabc205499d4f`；最终候选 `fefae6baf19a1671c38936bab5455c327eeb9934` 的 Unity ORK P0 [Run 48276283127](https://github.com/jinze909/rpg/actions/runs/48276283127) 同 SHA 通过。② 消融每格只有 3 次、两个任务，并且只测了 Claude；B 的地图与 UI 指引在这两个任务里没有被考到，删除只说明它不值得常驻上下文，不说明它是错的。
- 第二轮（2026-12-15）。比较完整 KNOWN_ISSUES 与索引加日志，各 3 次：中位数都是 10/10，按预注册规则采用索引加日志，并由 `check.py` 的 knownissues 检查保证两文件一致。日志组平均多 5–11 次工具调用、贵约 14%；评审用的是与被测相同的 Opus，不是预注册的 Fable。见[第二轮结果](../docs/technical/agent-text-eval/round2/RESULTS.md)。
- 下一行动。地图或 UI 任务里反复出现同类缺陷时，把它做成测试或检查，而不是加回散文。

## S00-FX-001 · S00 教学战斗特效的已知限制（2026-12-09）

- 类型与状态。PR #2270 把暴击星爆、格挡火花、破甲碎裂、重击预警接到教学战斗；以下为已知限制，未修。
- 限制。① 破甲与格挡火花是单实例：第 8 回合起三名矛兵同回合都刺击时，举盾会连续触发三次，前两次破甲被打断，只看得清最后一名。最优 7 回合路线不会遇到。② 破甲锚在矛兵静止位置，冲刺回退的约 0.3 秒内碎片与人影错位。③ 特效用默认精灵材质，可能被白水渡的蓝色夜光压暗。
- 证据。三张 `s00-tutorial-fx-*-en` 截图逐张检查；日志里出现 `RPG_S00_FX_CAPTURE_MISSED` 表示该张因长帧未截到，不算通过。
- 战斗逐帧（2026-12-13，#2655）。主角出刀、收势、举盾、受击用原有 `s00_player_*` 帧；矛兵受击帧 `bridge_guard_hurt` 由 `tools/art/battle_poses.py` 从待机帧平移生成（头和矛尖后仰 2 像素、肩 1 像素），`ART_REVIEW_REQUIRED`：未经美术复核，可能需要手绘。已知出入：现有 `s00_player_*` 帧手里是刀，剧本里沈砾递给主角的是“税务官”扳手，未改。

## RUNTIME-REACH-001 · 大量运行时代码没有接入玩家流程（2026-12-12 更新）

- 类型与状态。部分接通。② 战役地图及首个名册案可从主线进入。其余缺口分开验证。静态可达性检查由 [PR #2327](https://github.com/jinze909/rpg/pull/2327) 合入（`c6f517647e718a5dce4cfb8a860f89ceca6ad3a1`，该 dev SHA 的 Unity ORK P0 [Run 48623421481](https://github.com/jinze909/rpg/actions/runs/48623421481) 通过），防止再新增孤立代码。
- 最初排查（2026-12-10）。① `ReturnCampaignEntryHost` 除自身文件外只在三个 EditMode 测试里出现，运行时从未构造；因此 `ReturnMidgameFlowHost`、`ReturnFinaleFlowHost`、三个 hub、`ReturnStoryLedger*`、M07–M16 的 Host/Session/View、RC01–RC05 与 ST01–ST06 只有测试能走到。② 大地图 `RpgMapPlayModeController` 不在任何场景、prefab 或 asset 里（脚本 GUID 无引用），运行时代码也没有 `AddComponent` 它；`RpgInputAdapter` 只在注释里提到它，同文件的 `RpgMapInputFrame` 才被引用。连带 `World/Map` 37 个文件、`UI/Hud` 的 22 个 `RpgMap*` 面板、`RpgMapSaveSlotManager` 与 `RpgMapSaveSnapshotSerializer` 都不可达。③ 117 个懒加载特效（`Presentation/Live` 85、`Presentation/Directors` 32）只有 `SubsystemRegistration` 静态复位钩子，没有调用方创建它们。④ 意外项：M04 在玩家链上，但 `M04RosterReconciliationView` 与 `M04VoyageBatchPlan` 不可达；`RpgMapMenuRouter`、`M08DockTruthSession` 是可达文件中的孤立类型。
- 当时数据。`python3 tools/refactor/reachability.py --stats`（ac8000bcc，7d9f2ab5c 同样通过）：Sandbox 以外 484 个运行时文件中 268 个不可达，共 103,480 行（Live 85 个 / 35,076 行，Directors 32 / 14,057，Story/Main 40 / 11,902，Story/Regional 39 / 10,285，Story/Campaign 9 / 2,519，World/Map 37 / 14,737，UI/Hud 22 / 12,510，World/Stage 2 / 1,362，Core/Save 2 / 1,032）；另有 4 个可达文件中的孤立类型。根为 55 个类型：`Bootstrap.unity` 的四个脚本（`RpgTitleEntrance`、`WhitewaterDefenseEncounter`、`OrkPartyBridge`、`PartyMovement2D`）、`Assets/Game/Resources` 的四个 ScriptableObject 脚本，以及 47 个带实际工作的 `RuntimeInitializeOnLoadMethod`（只复位静态字段的 `SubsystemRegistration` 钩子不算）。`EchoWellTrial.unity` 虽在构建设置里启用，但只能从编辑器或 `-rpg-dev-trial` 进入，不算根；ORK/Makinom 数据（解码 `byteData`）与资源文本里没有提到任何运行时类型名。
- ② 地图往返。[PR #2534](https://github.com/jinze909/rpg/pull/2534) 合入 `28237e66`，候选 `27ebc54a` 的 [Unity ORK P0](https://github.com/jinze909/rpg/actions/runs/49018398844) 通过。M07 返航、M08 工坊交订金并确认清晨告示后，可从名册出发，过桥、暂停，返回原名册。核对了中英文 × 四种宽高比的八张行走帧。静态名单移除 55 项。战役只将落脚点交给 Makinom，存档沿用 ORK。旧地图菜单和单独存档槽没有随之启用。
- ② 白苇渡口。[PR #2541](https://github.com/jinze909/rpg/pull/2541) 合入 [`dba6fc29`](https://github.com/jinze909/rpg/commit/dba6fc295eb7c553bbd3e73fedd67973b530ac66)，候选 `a322d35d` 的 [Unity ORK P0](https://github.com/jinze909/rpg/actions/runs/49022388078) 通过。玩家到蓝棚前可尝葱油饼，调查、决定名册、读完告别后回原地，再回主线。PlayMode 核对案件只写 RC-01 六键各一次，离图单独写落脚点，重返不重复接案。对话背景按实际视口等比裁切，核对渡口、初遇和告别三帧。
- ② 白苇戏班后台（ST-01 第一次相遇）。已改为 M02 之后经戏单进入，M08 之后的西路不再有后门入口（见 ST01-WINDOW-001）。原 M08 窗口版本（[PR #2671](https://github.com/jinze909/rpg/pull/2671) 合入）：候选分支 `codex/pending/st01-white-reed-backstage`（基线 dev `641f0321`）：白苇平原、渡口以东，戏台旁开了 2×2 的后门凹口，站进去才出现“溜进戏班后台”。按场景稿一节走完翻纸篓、排练本、账册，问柳蔓和柳翎，选择摊开谈或假绑架，再在侧幕救场；柳翎救场之后才经 Makinom 写入 ST-01 脱身方式两键（选择键在前、确认标记最后），选择之前可随时离开且不写任何事实。告别页只留“回到白苇平原”，回到原地。`CampaignMapTests.WhiteReedBackstageWritesOnlyDepartureAndReturnsThroughTheMap` 与 `ST01WhiteReedBackstageViewTests` 覆盖；静态名单移除 `ST01WhiteReedBackstageHost`、`ST01WhiteReedBackstageSession` 两项。Unity ORK P0 尚未运行，以候选 PR 的同 SHA 结果为准。镜湾第二次相遇仍不可达，见 [ST01-WINDOW-001](#st01-window-001--st-01-第一次相遇的时段与镜湾入口2026-12-13-更新)。
- 防回归。`tools/refactor/reachability.py --check tools/refactor/unreachable_allowlist.txt` 与 `tools/refactor/test_reachability.py`（`Repo rules` 工作流的工具测试会运行）把最初的 272 项列为只减不增的名单：新增不可达的运行时文件或类型会失败，接线后仍留在名单上的条目也会失败。分析按名字匹配（注释不算，字符串字面量算），宁可漏报，不误报；通过反射按拼接字符串找类型的情况检测不到，目前运行时代码没有这种用法。
- 逐条入口核对（2026-12-13，按运行时调用链核对，不看静态可达）。运行时只有两处打开地区故事或名册案：`ReturnCampaignJourney`（M08 告示后到 M09 登桌前的西路，只绑定 RC-01 渡口）和 `ReturnWhiteReedDetour`（M02→M03 的戏单，只绑定 ST-01 后门）。`ReturnCampaignEntryHost.TryOpenRegionalStory` / `TryOpenRosterCase` 在运行时没有调用方，M10–M16 也因为终章委托缺失而打不开（见 ST01-WINDOW-001）。逐条情况：RC-01 可玩（M08–M09 西路）；ST-01 白苇可玩（M02 之后）；ST-01 镜湾、ST-05（镜湾院落）没有入口，前提是第三幕的镜湾；ST-02（芦汀镇）、ST-03 与 ST-04（钟岭）按大纲属于 M02 窗口，但地图上没有这些地点；ST-06（桥西镇木工铺，M07 回航且陶霁在舵边后开放）没有地点；RC-02（镜湾接纳处）2026-12-14 接到 M10 码头（见 RC02-JINGWAN-001）；RC-03（赤盐群岛）、RC-04（外海礁区）没有海上出发入口；RC-05（白苇与钟岭交界）可以接在西路西端，战斗部分由“更多真实战斗”线程实现。
- 2026-12-16 RC-05 接到西路。`ReturnCampaignJourney` 在 M09 登桌前的西路上新绑定两站（`RC05MountainRoadVisit`）：白苇平原北侧的“往钟岭的山路”（2x2 凹口，戏台后门以西）和渡口南边栈板上的“山脚的盐船”。山路口打开 RC-05 面板：伏在关口看报数，答应“扛盐包下山交船”后面板关闭，玩家自己扛着盐包走到盐船，船工点数；再回山路口，案子从半山磨坊开始（老妇人、左手斥候、对峙时可选“护住盐包”打 ORK 小仗或听他们说完、三方会谈）。夜里的报数和船工点数只在本次出行内存里，离开西路要重走；只有结案写存档。PlayMode 测试 `CampaignMapTests.WhiteReedHillPathPlaysTheThirdSquadAndWritesOnlyItsResolution` 沿真实地块走完听完再谈的一条路径，没有在地图里打那场小仗（小仗本身见 RC05-SKIRMISH-001 的测试）。
- ① 第三幕 M10 镜湾（2026-12-13）。候选分支 `codex/pending/m10-jingwan-arrival`：M09 登桌之后不再直接落到名册和退出，而是白天走临潮码头（`M10JingwanArrival`，由 `M06MineCampSceneHost` 构造，并给 `ReturnCampaignEntryHost` 传入真实的 `ReturnFinaleFlowContext`）。渡口告示栏打开原有 M10 第三则告示（`AtLinchaoFerry` 只在停在告示栏时为真）；读完后码头台阶出现去镜湾的渡船和截止卡（“上船，去镜湾”／“还有事要办”，没有计时）；姜婶院门照旧通往名册和西路。上船后过海卡片，再进占位的镜湾码头（`RpgJingwanQuayPlace`，沿用临潮图集）：登记台拦下蕊亚，伊蕾的长凳三选一对名字（错了重来、不扣东西，对上只在内存里为真），商会大厅门口打开原有 `M10AssemblyView`（`AtJingwanAssembly`）；可选的点心铺有祁雀一句话；“坐渡船回临潮”（或离开站点时按交互键）回到码头台阶。整段只写 M10 告示两键；会盟本身照旧由 M10 会话提交。`M10JingwanArrivalTests` 覆盖（四个 EditMode 和一个带截图的 PlayMode），Unity ORK P0 以同 SHA 结果为准。
- 第三幕仍未接通的部分。M11（回澜关）到 M16 的场景委托仍是默认值，M10 会盟提交后回到名册，第三幕停在这里。镜湾码头还没有院落（ST-05）的站点；戏院（ST-01 第二次相遇）见 ST01-WINDOW-001，接纳处（RC-02）见 RC02-JINGWAN-001。
- 第三幕 M12 钟楼（2026-12-16，分支 `codex/pending/m12-bell-tower`）。M11 已由 `446e86ab` 接上（会盟之后乘接驳船到回澜关外），上一条“M11 到 M16 仍是默认值”已不成立。现在 M11 避风湾一夜读完后，不再直接落到名册：关外出现“钟楼下的约谈”卡，玩家把约谈条递进关，才打开原有的 `M12BridgeTruthView`（钟楼下对质、三方的难处、三种立场）。续玩（标题“继续”）在 M11 已存、M12 未存时同样先给这张卡。新类 `M12BellTowerArrival` 只持有场景证据，不写任何事实；出场按存档：沈砾只在 M11 实际由她接应（分工约定不是“不在场”）时守船并发言，陆钧的“你上次也是这么说的”只在 M03 问过断桥时出现，守密回响只在 M03 答应过守密时出现，林素只在 RC-01 已结案时开口。姜婶亲自到场、伊蕾仍有监察权：游戏里还没有任何事件会让姜婶留在临潮或伊蕾失去权限，所以按剧本标准路径接（家书、缺席、无权三个分支的代码仍在，但没有存档来源触发它们）。M12 存下后，M13 的场景委托仍是默认值，第三幕停在 M12 之后的名册。测试：`ReturnFinaleFlowHostTests` 的 `BellTowerSlip*`（出场只读存档、递条前不算到场、换航次即失效、不写存档）和 `ContinueAfterHuilanOffersTheSlipThenLuJun*`（续玩出卡、卡前不能直接开 M12、递条后对质、选“愿知者名册”后存下 M12 记录；沈砾在与不在各一）；截图 `m12-bell-tower-slip-{with-shen,alone}-portrait-{zh,en}`、`m12-bell-tower-confrontation-{with-shen,alone}-portrait-zh` 未列为必需帧，没有人看过。Unity ORK P0 以 PR 的同 SHA 结果为准。
- 待验证。西路入口只覆盖第一则告示之后、M09 登桌之前。其他区域、角色线、后续主线和特效仍需逐条检查实际入口。静态可达性与自动往返无法证明地图好玩，也无法判断这段路是否打断主线节奏。

## M07-VOYAGE-001 · M07 回航一节已实现，续玩与 M08 入口已接上，几处剧本出入待办（2026-12-13 更新）

- 类型与状态。剧情实现，部分修复。[PR #2361](https://github.com/jinze909/rpg/pull/2361) 实现了 `docs/narrative/SCENE_SCRIPT_M07.md` 第四节“回航：船舵榫与三类名册”，合入 `8bf334e6b56f9ea8e97294823a75d68ce94501d9`；候选 `7bde5c86e58940cb28d4b0e57f89e63c5e9966e8` 的 Unity ORK P0 [Run 48708312797](https://github.com/jinze909/rpg/actions/runs/48708312797) 同 SHA 通过。下列遗留项未做。
- 已做。码头点名确认后 M07 记录照旧立即写入，面板不再关闭，转入新阶段 `M07ExtractionStage.ReturnVoyage`：四页只能前进的回航（起航、舵榫、午后的雾、名册），中英文齐全；剧本第三节幕末与第四节的台词逐字保留（说话行加引号以便名牌显示）。舵榫一页按已存的 `TaoJiVesselAssignment` 分支：陶霁在玩家船上时播放修舵榫、三遍“家里缺个会修东西的人”与和沈砾的四句；她乘外港接应船或未登上玩家船时，由玩家船上的船工敲回舵榫，不播放陶霁修舵台词；阿鸢的弦声只在 M05 靠岸记录可读时出现；名册一页保留首批离岛总数与停机线另记的五百人，并由已提交的 M07 事实派生回航页已有具名角色的去向：梁伯（自愿留下 / 点头上船 / 被强带）、欧林、小七（七十二）、陶霁（本船 / 外港接应船 / 候下一班 / 未找到）、沈砾，以及 M05 靠岸记录可读时的阿鸢；易达仍只保留在独立的点名事实中，不加入回航页。未具名首批人员与上层五百人仍为总数，完整逐人名册待有权威人员名单与去向数据后再补。名册合上时写入新键 `rpg.story.m07.return-voyage`（`M07ExtractionFacts.ReturnVoyageKey`：0 未回航，1 回航时陶霁不在，2 陶霁在玩家船舵边，3 陶霁乘外港接应船返航；2/3 只在点名接出她且船只分配与记录一致时有效），重试幂等、换了航次不写；两处新航次重置（`ReturnStoryLedger.TryResetAllDownstreamVoyageFacts`、`ReturnOpeningContinuation.TryResetPreviousOutboundFacts`）经 `M07ExtractionFacts.TryResetForNewVoyage` 清除它，孤立的该键算作 M07 残留。回航期间 M06 矿营地图与主角隐藏（不销毁），面板上方的空白区显示 FogSea 海面卡（`FogSeaStage.ShowAmbient`，无听雾会话；第一、二、四页无雾，第三页雾 0.5），名册合上后才释放矿营并进入 M08；暂停照常可用。`survivor_taoji` 仍在点名确认时写入，剧本该行改为“点名确认、跳板收起时记”。 ST06 开线现由 `ST06TaoJiHomecomingHost.TryOpen` 经 `ST06TaoJiHomecomingSession.TryCreateFromSavedFacts` 要求 M07 回航记录为 `PlayedWithTaoJiAtRudder`（玩家船）或 `PlayedWithTaoJiOnReceiverVessel`（外港接应船）；键 `0`（未回航）、键 `1`（回航时陶霁不在）及不一致/非法记录均拒绝开线，`ST06TaoJiHomecomingFacts.IsValidRecord` 在结算时再次校验。EditMode `M07AndST06TornCommitLockTests` 新增键 `0/1/2/3` 与 Host.TryOpen 回归覆盖。
- 遗留。① 已由候选 `codex/pending/title-continue-after-m07` 处理（见下条 TITLE-CONTINUE-001）：回航中途退出后，标题“继续”从回航第一页（起航）重开；旧存档（有 M07 记录、没有回航键，哪怕已过 M08）也先补播一次回航；`ReturnMidgameFlowHost.EvaluateNextRequiredStage` 在回航键为 0 或不可读时返回 None，M08 等回航名册合上才开。② 分船舱位与码头额外登船（PR #2648）已建模：M05 分别记录玩家船与外港接应船的可用舱位；M07 按已核验的额外舱位限制易达与梁伯登船，并记录陶霁实际回航船只。回航页现按已提交的个体选择派生具名角色去向，不增加第二存档权威；未具名首批乘客与上层撤险者仍按人数记录，完整人员清单尚无权威姓名/编号及去向资料。尚未取得实际玩家走查证据，自动化 CI 不替代体验验收；无人候船台词仍按 M04/M05 已验证的泊位缺口控制：仅当 M04 计划首批人数大于 M05 实际可用救援泊位时，起航页才显示岸边候船与“下一班我来接”，名册页也只在此条件下列出候船者；无缺口或容量未知的预览不作承诺（Unity ORK P0 以最终候选 SHA 为准；实际玩家走查仍缺）。③ 旧版 M06 营救计划存档（没有逐封送信记录）里陶霁不会到场，也就没有她修舵榫的一页，与现有点名一致。④ 剧本出入（creative-director 标出，未改）：鲁斯的四种结局与剧本的优先行动不完全对应。强带梁伯分支已在 `M07ExtractionNightView` 中实现：沈砾当面拦阻；玩家再次坚持后，船工架梁伯上船，沈砾写下“本人不愿，被强带”，梁伯此后不再同主角说话。中英文 EditMode 回归 `M07RollCallChoiceAndRosterTests.ForcedLiangChoiceShowsShenLiObjectionAndResultInBothLanguages` 覆盖退让不提交、坚持后的结果展示，以及结果展示完成后才提交。
- 证据。EditMode `M07ReturnVoyageTests`（阶段顺序与记录先于回航写入、逐字台词对照剧本、舵榫与阿鸢分支、名册三种梁伯与停机线、无人候船与泊位短缺的中英条件分支及未知预览不作承诺、回航键幂等/换航次/失败重试、重置与孤立键、矿营隐藏与海面雾度、每页暂停、中途退出、海面卡在 960×540 与 320×800 等比例下不压底部面板）及相关 M06/M07 测试已更新；码头走查 `[UnityTest]` `M04PreflightCastOffHandoffTests`（CI 只跑 EditMode 平台） 新增 `m07-return-voyage-rudder.png`（已列入 `tools/collect_unity_p0.py` 的必需帧），EditMode 另出 `m07-return-voyage-p2-taoji-{zh,en}`、`m07-return-voyage-p2-taoji-portrait-{zh,en}`、`m07-return-voyage-p4-zh`。Unity ORK P0 在 f1236299 上通过；横屏中英 P2、P4 与竖屏 320×800 P2 截图已人工查看：雾海卡片与底部面板不重叠，无重复标题；竖屏正文字号偏小、卡片上方留白较多，待竖屏可读性统一调整时处理。收集脚本只把 `m07-return-voyage-rudder.png` 列为必需帧，其余五张 EditMode 截图会发布但不强制检查（与 `m07-rus-portrait-*` 等现有做法一致）。
- 下一步。ST06 键 0/1/2 开线门槛的 EditMode 回归已随上述同 SHA P0 通过。M07 回航截图的人工复核记录停在 `f1236299`，最终合入 SHA 的截图未重新逐张查看。同 SHA P0 通过后，补最终候选截图复核；随后补齐具名角色以外的人员清单与逐人去向；这需要先有权威 roster 数据，不能虚构姓名或目的地。

## TITLE-CONTINUE-001 · 标题“继续”只覆盖 M07 之后，几处边界待办（2026-12-11）

- 类型与状态。功能已合入，边界待办。[PR #2373](https://github.com/jinze909/rpg/pull/2373) 合入 `4af81a011779ed0a19933814d0506a425a3adae9`；候选 `e0aea90a8211d4b7a668ce48c16a15a156d684f8` 的 Unity ORK P0 [Run 48855885542](https://github.com/jinze909/rpg/actions/runs/48855885542) 同 SHA 通过。
- 已做。`ReturnStoryResume.Evaluate` 只读存档事实，给出 None / 回航（M07 记录可读、回航键 0、M06 计划与 M05 靠岸可读）/ 战役入口（回航键 1 或 2 且与记录一致）。标题在菜单面板里“开始故事”上方显示“继续”（只在有续玩点时创建，隐藏时销毁），有它时默认焦点在它；每 0.2 秒轮询、读档后与从剧情返回时重新判断；读档中或离开标题时不可按。“继续”复用 M06 场景宿主的 M07 之后流程（`M06MineCampSceneHost.TryCreateResume`，不建矿营地图、镜头与玩法输入），回航名册合上后进入战役入口；没有可开的章节就打开故事账册，账册也打不开就回标题。有续玩点时按“开始故事”先弹确认（中文“从头开始会覆盖你出海之后的进度。确定吗？”，按钮“从头开始”/“返回”，焦点在“返回”，Esc / 手柄 B 等同返回）。
- 遗留。① 已在候选 `work/title-autosave` 实现，待 Unity ORK P0（见下条“自动存档”）：重启后标题直接从存档文件给出“继续”，剧情推进时自动存档。原记录：“继续”只在 Makinom 当前内存里有 M07 记录时出现；重启游戏后要先在标题按“读取检查点”。② “从头开始”并不立即清除进度：清除发生在新航次选定时（M03 陆钧交接处的 `TryResetPreviousOutboundFacts`）。确认“从头开始”后在 S00 / M00 / M01 / M02 中途退出，回到标题仍会看到“继续”，原进度仍在。③ M08 工坊之后原来只能打开故事账册（`RealDaybreakObserved` 没有接线）；候选 `codex/pending/m08-linchao-night-town` 已接上（见 M08-NIGHT-TOWN-001）：工坊之后走夜间临潮，睡到天亮后由码头告示栏打开 M08 首份告示。告示之后的 M09 泊位桌由候选 `codex/pending/m09-berth-table-inputs` 接上（见 M09-BERTH-INPUTS-001）：读完告示后白天的码头继续走，在祁雀货栈门口打开床位表；姜婶家院门通往故事账册（可从那里出发进大地图），合上账册回到码头。④ M05、M06 与 M07 夜间（点名之前）中途退出尚不能续玩：这些阶段没有续玩点，“继续”不出现，只能从头开始。⑤ 已由 [PR #2458](https://github.com/jinze909/rpg/pull/2458) 修复（合入 `5f227649f4e650e4e3fad979a0cd2351cfb1f74a`，候选 `77d76589` 的 [Run 48910444067](https://github.com/jinze909/rpg/actions/runs/48910444067) 同 SHA 通过）：`ReturnFinaleFlowHost` 与 `ReturnHarborCommandHubHost.TryOpenNextFinaleStage` 要求回航已记，故事账册在回航键为 0 时不把 M08 写成下一章，均有回归。原记录：只给 `ReturnMidgameFlowHost.EvaluateNextRequiredStage` 加了回航门槛；其他终章入口（如 `ReturnHarborCommandHubHost.TryOpenNextFinaleStage`、故事账册里的下一章提示）没有重新加门槛，回航键为 0 时账册仍可能把 M08 写成下一章。⑥ 已完成整个故事的存档“继续”只会打开故事账册。 另：M08 工坊、码头夜谈与首份告示面板（含续玩进入的工坊）背后现在是临潮小镇（工坊为白天，之后为夜间与清晨，见 M08-NIGHT-TOWN-001）；告示之后到床位表之前的走查与床位表面板背后也是白天的临潮；故事账册与床位表之后的章节面板背后仍是全黑背景。
- 证据。EditMode `ReturnStoryResumeTests`（续玩点各分支含撕裂事实与旧存档、回航从第一页重开且名册按已存记录、回航键只写一次与提交后抛异常重试、换航次与回航已记时拒绝、M08 门槛、续玩宿主不建矿营且交给战役入口、暂停退出、账册兜底与过期续玩点）；Bootstrap `[UnityTest]` `RpgTitleContinueTests`（“继续”出现与焦点、16:9 / 320×800 / 32:9 布局不重叠与导航、确认框返回不改任何事实、续玩回航到 M08 再回标题、从头开始进入 S00）。截图 `entry-title-continue-{zh,en}`、`entry-title-continue-portrait-zh`（320×800）、`entry-title-continue-32x9-zh`、`entry-title-start-over-{zh,en}`、`m07-resumed-voyage-castoff-zh`、`m08-resumed-campaign-entry-zh` 已列入 `tools/collect_unity_p0.py` 必需帧（按尺寸检查）；尚未有人逐张查看。 Unity ORK P0 在 84c20249 上通过（3389 项中唯一失败的标题测试已修：进入运行模式后再读语言）；8 张截图已人工查看：标题“继续”在中英文、320×800、32:9 下不压其他按钮和文字，确认弹窗暗底细边、无重复标题，续玩回航与续玩 M08 工坊各只有一个面板。截图里的按钮高亮落在测试导航后的音效按钮上，已改为截图前把焦点放回“继续”。
- 自动存档（① 的实现，候选 `work/title-autosave`，基于 #2686 的 `735209e2`；本地无 Unity，未编译、未运行）。玩家关掉游戏再打开，标题直接在“开始故事”上方给出“继续”并带焦点，按下即回到存档里的续玩点。做法：只由 Makinom/ORK 写存档（`Maki.SaveGame.Save`），写的是 Makinom 自带的 AUTO 槽（`SaveGameHandler.AUTOSAVE_INDEX`，文件 `savegameAUTO0.save`，“Save Game Menu”里 `autoSaveSlots`=1），玩家的手动检查点仍只在槽 0，自动存档不再覆盖它；不新增存档键、不用 PlayerPrefs。判断逻辑是纯函数 `ReturnStoryAutosave.Decide`：没有续玩点（S00、M00–M04、撕裂存档）一律不写；续玩点（含战役入口内的章节与已结案数）前进时写一次，从剧情回到标题时再写一次；ORK 战斗中（`ORK.Control.InBattle`）、读档中（`Maki.SaveGame.IsLoading`）或不在 Bootstrap 场景时推迟；进度比盘上文件旧时不写，除非玩家在标题确认过“从头开始”（读取哪份文件就以哪份为准，进度相同允许覆盖）。进度顺序是显式的 `ReturnStoryProgress`（M05 < M06 < M07 夜间 < 回航 < 战役入口，再比章节、已结案数），不依赖枚举数值。开机时内存为空就读盘上 AUTO 槽与槽 0 的事实（只解析 `game/variables/intVars`，不应用、不注册计时器），取进度靠前者（相同取 AUTO）；按“继续”用 Makinom/ORK 自己的 `Load` 读入（`GameLoaded` 之后由重建的标题调用 `BeginResume`）。盘上有航次时，即使内存为空，“开始故事”也先弹确认。轮询在原有 0.2 秒节奏里，剧情进行时才跑（另有推迟待补时）。新 lint `filewrites`：`Assets/Game/Runtime` 里禁止 `File.Write*`/`File.Create*`/`File.Open*`/`FileStream`/`StreamWriter`。
- 自动存档的证据（均未在 Unity 中跑过）。EditMode `ReturnStoryAutosaveTests`：`NoResumePointNeverWritesOrReplaces`、`OlderProgressNeverReplacesNewerFile`、`AdvanceSavesOnceAndDefersInBattleOrLoading`、`ResumePointsHaveAnExplicitStoryOrder`（新增续玩点必须排进顺序，否则失败）、`SavedFileFactsAreReadWithoutApplyingThem`。Bootstrap `[UnityTest]` `RpgTitleAutosaveTests.ContinueAppearsAtBootFromTheSavedFile`（已登记）：写 AUTO 槽、清空内存、重建 Bootstrap 后“继续”出现并带焦点、在“开始故事”之上且不压其他按钮、“开始故事”先问、“继续”经 Makinom 读档回到回航第一页、离开时再写 AUTO 槽且槽 0 不被写；截图 `entry-title-continue-boot-{zh,en}`（960×540）与 `entry-title-continue-boot-portrait-{zh,en}`（320×800）已列入必需帧，尚未有人查看。`RpgTitleContinueTests` 改为断言回到标题写的是 AUTO 槽。测试存档隔离：`RpgStorySaveIsolation`（程序集级 `ITestAction` 在每个测试后删掉测试写下的 `savegame*.save`；`[SetUpFixture]` 在整轮开始时把本机原有存档移到 `Temp/RpgStorySaveIsolation`、结束时放回；两个标题测试开头与结束也显式清理）。
- 自动存档待 Unity CI 确认的点。① `Maki.SaveGame.Load` 在测试里重载 Bootstrap 后，`GameLoaded` 是否如反编译所示在新场景建好之后触发、新标题能否接着打开回航（`RpgTitleAutosaveTests`）。② Unity Test Framework 是否对程序集级 `ITestAction` 调用 `AfterTest`；若不调用，跨测试残留的 AUTO 存档会让后续经过标题的测试看到“继续”或确认框。③ 写 AUTO 槽时 ORK 扩展数据（组、场景名）与槽 0 相同，按反编译推断无差别。④ 剧情中的自动存档不显示“已保存”印章（避免压住剧情面板），只有回到标题时显示。
- 自动化证明不了（qa-lead 列出）。突然退出（剧情中途、两次自动存档之间）丢失的进度玩家能否接受；玩家是否分得清自动存档与手动检查点（两者现在分槽，标题只有一个“读取检查点”按钮读槽 0）；真机 `persistentDataPath` 与旧版存档（槽 0 里由旧版自动写入的回航存档也会被“继续”读到）的升级表现。
- 第二个存档拥有者（范围外，qa-lead 建议记录）。大地图有自己的 PlayerPrefs 存档槽 `RpgMapSaveSlotManager`（`tools/repo_rules/check.py` 的 PlayerPrefs 白名单），与 ORK/Makinom 存档并存，违背“每个状态只存在一处”；“继续”与自动存档都不读写它，读 ORK 存档也不会恢复大地图槽。后续应并入 ORK 存档或说明二者的边界。
- lead-programmer 复审遗留（非阻塞）。① 已处理（见下条“M04 续玩与最新存档”）：原记录“启动时‘继续’选进度最远的存档，不是最新的：确认‘从头开始’后玩到 M05，下次启动仍会打开旧的 M08 手动检查点；可改用 Makinom `savetimestamp`”。② `GameLoaded` 若不触发，静态的 `fileContinuePending` 会让标题菜单一直隐藏（手动读档已有同样模式），宜加超时回退。③ 内存里有 S00–M04 进度（无续玩点）时按“继续”会不经确认丢弃这段进度。④ `filewrites` 规则未覆盖 `File.Move/Copy/Delete`。⑤ 从剧情返回标题后，“读取检查点”不再有自动写入的槽 0 文件可读。⑥ 已修：`PlayerSmoke/OrkSaveRestartSmoke.cs` 由 `P0BootstrapTests.SavedConfigurationAndWiringAreValid` 的玩家重启回归实际运行，候选 `f6663ba6` 上因仍按旧槽 0 行为断言而失败；现改为断言返回标题写入可续玩的 AUTO 存档、不动手动槽 0，玩家确认覆盖后槽 0 才带上航次事实，重启后 AUTO 存档仍可读。
- M04 续玩与最新存档（候选 `work/title-continue-m04`，基于 `a42f8818`；本地无 Unity，未编译、未运行）。玩家在陆钧营地选定 M03 航路后、M05 靠岸之前退出，下次启动标题给出“继续”，打开小豆的码头送别（M04），所选航路保留，不再重打断桥战、不再进陆钧营地。做法：新续玩点 `ReturnStoryResumePoint.M04XiaodouFarewell`，排序最低（`RankOf` = 1，M05 起各点顺延加 1）。`ReturnStoryResume.Evaluate` 在 M05 靠岸未提交时（且无 M07 字段、无孤立 M08+）走 M04 分支：M03 航路可读、M00 小豆提示为 0/1、小豆/杯子/名册值可读、出发记录（若有）与航路一致、已起航必须有已确认出发且雾航未失败或干净未开始，且 M05 起任何事实（靠岸载荷、信件、到访、位置、末班渡、M06 勘察/信件/营救计划）都不存在；否则为 None，避免小豆与杯子步骤在撕裂事实上静默卡住。`BeginResume(M04)` 在 M06 兜底之前分支，直接排队小豆送别，从不调用 `M03LuJunFacts.TryResetForNewVisit`；预检之后若存档已起航（靠岸待定）则回到船上（雾航或靠岸观察），不再关回标题。“开始故事”在内存或可读文件给出任何续玩点（含 M04）时也先弹确认（原先只看出航事实，只有航路的 M04 存档不会触发）。`OpenPrelude` 开新局时，若 M05 靠岸尚未提交，只清 M03 航路三键（已靠岸的旧航次从不读作 M04，航路保留到进营地时清除，`OrkSaveRestartSmoke` 依赖这一点）（其余事实仍按确认框文案留到进营地时清除），所以“从头开始”后在 S00–M02 退出不会用旧航路加新局 M00 答案拼出 M04 续玩点。`ChooseContinueFile` 取可续玩文件中 Makinom 自己写入的存档时间较新者（文件根 `savetimestamp`，`SaveGameHandler.GetSaveData` 写入、`CreateFileInfo` 读回求最新槽；已用 Makinom2.dll 元数据与反编译核对，不新增键），时间相同或缺失时退回进度较远者（相同取 AUTO）。
- M04 续玩的证据（未在 Unity 中跑过）。EditMode `ReturnStoryResumeM04Tests`：`M03RouteWithoutLandingResumesAtM04`、`TornM04OrSuccessorFactsHaveNoResumePoint`、`EarlierProgressStillNoneAndM05OnwardUnchanged`、`M04RanksBelowM05AndAutosavesOnce`、`ContinueOffersTheLatestFileNotTheFurthest`，以及 `[UnityTest]` `ResumedM04KeepsRouteAndReachesTheCrossing`（仅航路 → 码头核验；已确认出发 → 起航面板；已起航 → 雾航；全程不关开场、航路三键不变；截图 `m04-resumed-xiaodou-farewell-zh`）。Bootstrap `[UnityTest]` `RpgTitleContinueM04Tests.ContinueAtBootResumesM04AndBeginAsks`（AUTO 槽 M04 → 重建标题 → “继续”带焦点在“开始故事”之上 → “开始故事”先问 → Makinom 读档后小豆页出现、航路保留 → 暂停退出再写 AUTO → 从头开始后 S00 退出不写、不拼出续玩点；截图 `entry-title-continue-m04-{zh,en}`（960×540）与 `entry-title-continue-m04-portrait-{zh,en}`（320×800））。两个 `[UnityTest]` 已登记，5 张截图已列入 `TITLE_CONTINUE_FRAMES`，尚未有人查看。`ReturnStoryAutosaveTests.ResumePointsHaveAnExplicitStoryOrder` 的顺序加入 M04；其余旧断言（无存档时间时取最远）不变。
- M04 续玩自动化证明不了（qa-lead 列出）。从送别开始是否让玩家觉得自然地“回来了”（送别与杯子会重演，答案重置）；玩家是否看得懂第一幕的“从头开始”确认（文案仍说进营地时才清除）；真机存档与旧存档升级（旧版存档无 `savetimestamp` 时退回取最远；两份存档在同一秒写入时也取最远）。另：存档时间是本机本地时钟秒数，改系统时间会影响取舍。
- 下一步。验证：同 SHA Unity ORK P0 跑通上述测试后逐张查看 4 张开机截图（“继续”在“开始故事”之上、不压检查点/语言/音效按钮、无重复标题、320×800 可读）。实现：“从头开始”是否应立即清除另行决定（② 未做）。验证：同 SHA CI 通过后逐张查看上述截图（标题不重叠、按钮不压画面、字形不粘连）。
- 核对（2026-12-16，读代码，未跑 Unity）。① 自动存档已合入（a48c6450）。④ 已不成立：`ReturnStoryResumePoint` 现有 M04XiaodouFarewell、M05RedSaltHarbor、M06MineCamp、M07ExtractionNight 续玩点。③ 见 M08-NIGHT-TOWN-001。仍待办 ② 与 ⑥。

## M08-NIGHT-TOWN-001 · M08 工坊之后的夜间临潮（2026-12-11）

- 类型与状态。新玩法增量；候选 `codex/pending/m08-linchao-night-town`（PR [#2434](https://github.com/jinze909/rpg/pull/2434)），待同 SHA Unity CI。本地没有 Unity。
- 已做。M08 工坊面板以白天的临潮为背景（工坊旁白写“白天，临潮街巷”，沈砾在工作台边，所以不在石阶上）。付完押金后入夜，玩家站在码头上，沈砾坐在新标记 `quay_steps`（42,12）的石阶上，三种梁伯路线都一样。走查同时开放三个互动点（`RpgStageWalk` 新增的多点接口，原有单目标走查行为不变）：码头石阶打开原有 M08 码头夜谈（沉默仍是有效回答）；西巷姜婶家院门（`jiang_house_door`）用来歇下；白天的码头告示栏（新标记 `quay_notice_board`（73,15），复用 `notice_board` 道具）打开 M08 首份告示。码头没有任务标记，夜间目标指向回家。码头夜谈仍能打开时（由存档事实加“沈砾在石阶上”判断，不看玩家离她多远），走到院门会显示创意总监定稿的拒绝句，时间不走，目标改为指向码头；之后再歇下显示“姜婶家 · 天亮”卡，切到白天，三名船工围在告示栏前，目标改为告示栏。`RealDaybreakObserved` 与 `ShenLiPresentAtDock` 只来自这座小镇的场景事件，只存在内存里，并归属当前 `ArrivalSequenceKey`；不新增存档键或 Makinom 事实。走查和卡片期间战役入口不会自行打开账册或退出；Esc / 手柄 B 打开剧情暂停，继续后下一帧就能走，从暂停退出不写任何事实。标题“继续”在付押金之后、读告示之前进入夜间小镇（天亮不存档，所以总从夜里开始）。
- 遗留。① 撕裂存档（夜谈回答已写、确认未写）时沈砾不在石阶上，可以直接歇下（创意总监决定）。② 白天时 M00 节日人群也会出现在广场，与告示栏前的船工并存。③ 拒绝卡没有标题（创意总监只给了正文）；卡片按钮“继续 / Continue”不是创意总监提供的文案。④ 竖屏截图按 320×800 对应的逻辑画布 960×2400 拍摄（截图工具要求至少 960×540），与标题续玩截图的 320×800 像素尺寸不同。⑤ 告示之后的 M09 泊位桌已由 PR3 候选 `codex/pending/m09-berth-table-inputs` 接上（见 M09-BERTH-INPUTS-001）：小镇在告示之后不再结束，白天继续走到祁雀门口；船匠费用（PR4）未接。⑥ 工坊白天到入夜、歇下到天亮都是直接切换，没有过渡画面。⑦ `ReturnOpeningContinuation` 销毁时会在 OnDestroy 里释放小镇（停用并销毁走查对象），与该路径现有画布销毁方式一致，尚未在 Unity 中验证。
- 未验证的体验假设（qa-lead 列出）。夜里的安静是否会显得无目的；拒绝句读来是体贴还是唠叨；没有标记时玩家能否自己找到石阶上的沈砾；天亮切换是否看得出来；码头到西巷院门（约 70 格）的走查长度是否合适。自动化不能证明这些成立。
- 已修的问题。① lead-programmer 审查：从标题“继续”直接进入夜路时码头石阶的互动不出现（小镇创建期间宿主尚未持有它，`ShenLiPresentAtDock` 读成否）；改为创建后再刷新地点。② `896bb65d` 的 Unity ORK P0（Run 48868680447）3512 项里只有流程测试失败：被 lambda 捕获的局部变量所在的编译器闭包在进入运行模式前创建，域重载后为空，第 52 行报空引用，32 张帧因此缺失；测试主体改到重载后才开始的独立迭代器。③ 另一会话的静态审查：只有世界被销毁、行走组件还在时，`IsDisposed` 仍为否，宿主每帧等它；改为世界销毁也算小镇已失，并加回归 `LosingOnlyTheTownWorldWhileWalkingReleasesTheTown`。`Begin` 返回空时不再刷新地点，创建中途出错时通过 `ReleaseNightTown` 释放已建对象。
- 截图检查（70509e28，Unity ORK P0 Run 49018040606 通过）。32 张全部打开看过：工坊白天、入夜码头、院门劝回、石阶夜谈、歇下卡、天亮告示栏人群、告示面板、暂停，中英文 × 16:9 / 竖屏。面板都在底部深底细边框，不压主角和沈砾，无重复标题。发现并已修：竖屏中文劝回卡正文被最佳适配缩到约 10 号（一整段无空格中文被当成一个词塞进一行），卡片正文改为固定字号换行。未修（共用组件的原有问题）：① `RpgStageWalk` 底部目标条没有竖屏排版，竖屏下 15 号字在 320×800 真机上只有约 5 像素，M01/M02 行走同样如此；② `RpgStoryPauseView` 打开后不随外部语言切换刷新，所以“zh”暂停截图仍是英文（游戏内只能在暂停菜单里切语言，玩家碰不到）。
- 证据。EditMode `M08LinchaoNightTownTests`（三种路线开局、拒绝只看事实不看距离、沉默后歇下天亮、天亮归属本小镇与本航次、夜里告示栏不开、撕裂存档、工坊背景、走查不开账册不退出与暂停、标记可走可达且旧标记不变、多点接口不影响单目标走查、告示后回到账册）；已更新 `M06ToCampaignEntryHandoffTests`、`ReturnStoryResumeTests`、`RpgWorldStringsTests`。`[UnityTest]` `M08LinchaoNightTownLoopTests.NightTownLoopFromTheWorkshopToTheNoticeCapturesGameView`（已登记）用手柄 A/B、Esc 与摇杆走完整个循环，拍 8 个画面 × 中英 × 16:9 / 竖屏共 32 张（`m08-workshop-backdrop`、`m08-town-night-quay-spawn`、`m08-town-rest-refused`、`m08-town-pause`、`m08-town-dock-truth-on-steps`、`m08-town-rest-card`、`m08-town-day-notice-crowd`、`m08-town-notice-panel`，后缀 `-{zh,en}-{16x9,portrait}`），已列入 `tools/collect_unity_p0.py` 必需帧并按尺寸检查。尚无 CI 结果，截图未经查看。
- 与大地图的衔接（#2534 合入后）。#2534 在故事账册上加了“出发”：告示未读时它直接歇到天亮并打开首份告示（`ReturnCampaignJourney.RestUntilDawn`），读过后进入大地图。小镇存在时账册在读完告示前不会打开，所以“歇到天亮”只在小镇建不起来时兜底；正常流程是小镇走到告示栏、读完告示、回到账册、再“出发”进大地图。`CampaignMapTests` 两项改为先记下告示再从账册出发，天亮与告示由 `M08LinchaoNightTownLoopTests` 覆盖。 补丁 `codex/pending/m08-night-town-fallback`：`LosingOnlyTheTownWorldWhileWalkingReleasesTheTown` 现走完兜底整条（账册出发 → 歇到天亮 → 告示前 RC01 不出现、未记已读 → 确认 → 出发进大地图）；小镇在它打开的码头夜谈或首份告示面板背后丢失时，先关掉该面板（关面板不写任何事实）再回到账册，不再卡在点不动的确认上（`LosingTheTownBehindItsNoticeFallsBackToTheLedger`、`…DockTruthFallsBackToTheLedger`）。工坊面板不读小镇，保持打开。
- 下一步。实现：PR2–PR4（M09 拆分提交、泊位桌输入、船匠费用）。验证：同 SHA CI 通过后逐张查看 32 张截图（面板不压人物、标题不重叠、竖屏可读、天亮可辨）。

## M09-BERTH-INPUTS-001 · M09 床位表的真实输入与码头上的入口（2026-12-12）

- 类型与状态。玩法增量（M08→M09 衔接 PR3）；候选 `codex/pending/m09-berth-table-inputs`（PR [#2566](https://github.com/jinze909/rpg/pull/2566)，已合并最新 `codex/dev`，含 #2561 小镇丢失回退、#2552 韩峤户籍门槛、#2547 夜渡）。上一候选 `d78a745b` 的 Unity ORK P0 [Run 49087778657](https://github.com/jinze909/rpg/actions/runs/49087778657) 同 SHA 通过；合入新 dev 后待复验。
- 已做。① 沈砾分工：新键 `rpg.story.m08.shen-division`（0 未定、1 继续同船、2 分头走为保留值，目前没有任何代码写 2），在 M08 首份告示确认时与告示一起写入，先写分工再写告示确认键；告示面板在分工为“继续同船”时先显示剧本原句“沈砾：这一趟，我还跟你走。”（英文 “Shen Li: This run, I'm still going with you.”）。读取：1 为在场，2 为不在，其他非零值读取失败（床位表不开）；没有有效告示时任何分工值都不读，且算作孤立事实（挡住新的 M08 押金与 M07 记录）。写到一半（分工已写、告示未确认）时只接受同一值重试。旧存档规则：告示有效且已确认而分工为 0 时，一律读作“继续同船”（床位表确认前后相同，床位表丢失确认后的重试与以后的章节读到同一结果），只在读取时生效，不回写。剧本的 `shen_relation` 在存档里分成两个键：码头夜谈回答 `rpg.story.m08.shen-relation-response` 与这里的分工。分工值不兼容时，`ReturnMidgameFlowHost` 把告示阶段视为卡住（None），与告示面板拒绝打开一致。两处新航次重置都会清除该键。② 待安排名单 `M09WaitingList`：剧本基础人数 23（`AuthoredBaseRows`，出处 SCENE_SCRIPT_M09.md 第 3、177 行与 STORY_OUTLINE.md 第 243 行），RC-03 在床位表之前结案且兰若排入下一批时加 1；梁伯、陶霁、易达与 M07 路线代价都不改人数（剧本说 23 人已排除首批离岛者与自愿留下者；路线代价扣的是舱容与补给）。M07 记录或回航不可读、RC-03 写到一半或已确认却读不出时为 0，床位表不开。③ 基础铺位为 `M09BerthTableFacts.DefaultBaseBerths`（18），同样在 M07 不可读时为 0。④ `AtSecondBatchTable` 只在当前 `ArrivalSequenceKey` 内、读完告示后的白天小镇里、玩家在祁雀货栈门口（`warehouse_door`，祁雀站在门左一格）坐下且该场景仍占着小镇时为真；换航次、离开门口或小镇释放后为假。打开时记录日志 `[M08] berth table opened at warehouse_door arrival=<n>`。⑤ 小镇生命周期：读完告示后不再释放，白天继续走；告示栏不再可用；目标为“去码头找祁雀；要看账册或出发，回姜婶家院门。”；姜婶家院门（白天）离开小镇打开故事账册（账册上的“出发”进大地图仍可用），合上账册重新建好白天的码头；床位表确认后小镇释放，战役入口照旧往下走（先给可选的 M09 夜渡机会，再走下一主线阶段）。小镇在床位表背后丢失时（与 #2561 的告示、夜谈相同）床位表随之关闭、不写任何键，战役入口退回故事账册，白天的“出发”进大地图，不重建小镇。床位表经同一 `ReturnMidgameFlowHost` 打开，韩峤户籍门槛（#2552，`M02OfficialDockFacts.TryReadEffective`）照常生效。标题“继续”在告示之后、床位表之前直接进入白天码头；小镇建不起来时仍退回故事账册。
- 遗留（范围外）。① 23 人的逐行名单（年龄、伤、同舱意愿）没有写出，只有总数。② 欧林在场与“你又替谁答应了什么？”沈砾/欧林对话未接（床位表无欧林输入）。③ 剧本“二·上一章代价”要求把 M07 路线代价逐项扣入舱容与补给，床位表没有这些账目行。④ （已由 #2552 在床位表宿主里接上户籍门槛，本候选未改。）⑤ M09 第二则预兆（祁雀老友货船被借用）没有播出。⑥ `ShipwrightFeePaidInWorld` 已由 PR4 候选 #2645 接线：仅 `SplitPaths` 分头路线需要玩家到告示栏旁按修船匠报价结清；剧本未给金额，只记录叙事支付确认，不扣 ORK 货币。同船路线仍使用“沈砾教徒弟两天，换一次免费检修”的既有选项。⑦ 分头走（2）没有场景能写入；分头时告示面板改换的交代句也没有写。⑧ 告示面板横屏的告示正文框高度未改（58），多出一行时依靠最佳适配缩字，未看截图。⑨ 祁雀的立绘缺失时她不站在门口，也不提供互动点，床位表无法从码头打开（只能看到目标却找不到人）。 另：运行模式下按钮由白色渐变到底色的问题已在共享的 `RpgUiTheme.CreateButton` 修复（铺位表三个按钮曾因此近乎白底、文字看不清）；自建按钮、只用 `canvasRenderer.SetColor` 预设颜色的同类写法尚未修：`RpgTitleEntrance.cs`（两处）与 `WhitewaterPrelude.Stage.cs`（未预设），渐变为深色到深色或很短，肉眼几乎看不出，后续可抽一个共享的预设方法统一处理。
- 证据。EditMode `M09BerthTableInputsTests`（分工先写后确认、在场/不在/非法值、旧存档规则在床位表确认前后都成立且不回写、孤立分工与撕裂重试、两处重置、告示面板只在继续同船时显示原句、标准 23/18、RC-03 兰若 +1 与自愿留下不加、M07 / 回航 / RC-03 不可读时为 0、`AtSecondBatchTable` 到门前为假到门后为真换航次与释放后为假、从祁雀门口打开床位表并以 18/23 落盘、RC-03 时为 24、分头时沈砾不在、旧存档时在场且不写、各输入失败时床位表不开、院门去账册再回码头、走查与床位表上的暂停、床位表中途退出后“继续”同样输入、小镇在床位表背后丢失时退回账册且不写）；已更新 `M08LinchaoNightTownTests`（含 #2561 两项回退测试：读告示现在同时写分工键）、`ReturnStoryResumeTests`、`CampaignMapTests`、`RpgWorldStringsTests`。`[UnityTest]` `M08LinchaoNightTownLoopTests` 延长到读完告示、走到祁雀门口、打开床位表、从暂停退出，以及之后的“继续”进入白天码头；`M08LinchaoNightTownLoopTests.SplitRouteShipwrightFeeAndPaidBerthsCaptureGameView` 新增 `m09-shipwright-fee-card` 与 `m09-table-shipwright-paid` 两阶段（中英 × 16:9 / 竖屏，共 8 张），已列入 `tools/collect_unity_p0.py`；合入最新 dev 后待同 SHA Repo rules、Python 工具单测与 Unity ORK P0，截图待查看。
- 未验证的体验假设。玩家读完告示后是否看得出要去码头找祁雀（白天目标同时写明回姜婶家院门可看账册或出发）；从告示栏到货栈门口的距离是否合适；院门通往账册是否好理解。自动化不能证明这些成立。
- 下一步。先完成 PR4 候选同 SHA Repo rules、Python 工具单测与 Unity ORK P0；通过后逐张查看新增 8 张截图，核对修船匠报价、已付费床位表、角色遮挡、标题重叠与竖屏可读性。随后再补写 23 人逐行名单、欧林在场与 M07 路线代价账目。

## M09-HANQIAO-001 · 韩峤民用航次未校验有效盖印身份登记（2026-12-12）

- [#2552](https://github.com/jinze909/rpg/pull/2552) 已合入 `28111b73`。候选 `9cde07ff` 的 [Unity ORK P0](https://github.com/jinze909/rpg/actions/runs/49044200043) 通过。重复的 [#2554](https://github.com/jinze909/rpg/pull/2554) 已关闭，原方案将文书校验放在读写共用的 `IsValidRecord`，导致 [162 项测试失败](https://github.com/jinze909/rpg/actions/runs/49033532085/job/150822945190)。
- 新办航次按 [M09 剧本第二节](../docs/narrative/SCENE_SCRIPT_M09.md) 执行。选择韩峤民船需要 M02 在世登记已盖印或失踪归还已获批。M01 表态不足以取得资格。会话只拒绝韩峤这一项，祁雀和船匠的交易保留。写入前 `CanRecord` 对含韩峤的方案复核文书，缺失时不写任何字段，避免留下虚增的铺位或半份存档。
- 旧存档规则。已确认的铺位表按原有航次、签名和内容校验，包括瑞娅随表保存的两种早期格式和夜渡分开结算的格式。读档不追查或补写 M02 文书，保留已确认的韩峤航次、铺位总数与瑞娅结果。未确认的表不能当作旧档放行。
- 回归覆盖直接写入、组合方案、无文书改走其他航次、三种旧档进入 M10，以及无文书的已确认民船记录从 M10 继续到 M16。
- 边界。剧本另要求只有愿意用真名登记的乘客走民用航次；当前 M09 名单接口只提供人数，未提供逐人同意记录。本修复只落实官方航次准入，不把人数推断成乘客同意，也不声称完成逐人分流。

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

## RC01-REGISTRATION-CONSENT-001 · 身份变更必须由本人、两家与官署分别确认（2026-12-12）

- 类型与状态。流程门槛修复已实现，[PR #2545](https://github.com/jinze909/rpg/pull/2545) 记录合入状态与最终 SHA 的验证结果。Session/Host 已补充受渡口与航次约束的两家答复、官署核定入口；真实剧情视图仍待接入。
- 实现。陈砚必须对具体处理亲自点头；“恢复在世”和“归还者新名字”分别要求林素、秋娘对同一方案独立同意，再由伊蕾或韩峤核定。玩家选择不能代替任何人的答复。未齐全时只保存待办选择，不写 `rc01_chen_yan`，可离开并在同一航次回来继续；“保持战死”只需陈砚本人同意。新格式提交带独立审批签名；既有已确认存档仍按旧格式读取。
- 证据。[运行 49039707609](https://github.com/jinze909/rpg/actions/runs/49039707609/job/150848345659) 有 32 项失败，涉及直接写入结案的准备数据、遗漏的对话与确认步骤、新旧签名兼容。回归覆盖两种既有结案存档从账册到 M12 林素回声、M16 陈砚来信的连续流程，并检查延期重开和审批不全时禁止结案。
- 遗留。Facts/Session/Host 现在提供受待办方案与渡口/航次约束的独立答复和核定 API；当前视图尚无林素/秋娘/伊蕾/韩峤的实际对话选择，因此身份变更仍安全停在待办状态；不得由玩家或默认值代填。
- 下一步。将上述 Host API 接入独立对话视图，验证玩家可以带着待办离开、取得答复并返回渡口核验。

## ST01-WINDOW-001 · ST-01 第一次相遇的时段与镜湾入口（2026-12-13 更新）

- 类型与状态。时段已按剧本移到 M02 之后（候选 `codex/pending/st01-m02-playbill`），镜湾入口 2026-12-14 接到 M10 码头（见下“镜湾”）。
- 时段。creative-director 裁决：大纲 M02“独立窗口”与 M02 场景稿“四·地方窗口”把 ST-01 第一阶段放在 M02 结束时。祁雀夜谈结束后，临潮小镇转为第二天傍晚，货栈门外出现一张戏单卡（`RpgStoryChoiceCardView`，键见 `ReturnWhiteReedDetour`）。卡片有两个选项：“往西去白苇平原”会建起原有的西路（`ReturnWhiteReedDetour`，只绑定戏班后门一站，不开 RC-01 渡口案），走到后门后进入原有后台场景；“去海边找陆钧（错过今晚的戏）”直接进入 M03 的营地路。玩家在路上按“返回主线”也会进入 M03。存档事实不变：只有后台谢幕时写 ST-01 脱身两键，跳过、中途离开、暂停都不写。M03 开营前的新航次重置不清除 ST-01。剧本写明戏班“只演这一晚”，所以 M08 之后的西路不再有后门入口，柳家三人也不再出现在路上（`RpgCampaignRoute.ClearTroupe`）。没有新增存档键：截止就是戏单卡上那一次选择，“从头开始”会重新经过这张卡。
- 测试。EditMode 测试 `ST01PlaybillDetourTests` 覆盖以下情况：跳过时不写任何事实且只继续一次；已定局、镜湾事实存在、终章事实存在时都不出卡；新航次重置保留脱身记录；中英文案。`[UnityTest]` `WhiteReedBackstageOpensBetweenM02AndM03AndWritesOnlyTheDeparture` 走完整条流程：祁雀夜谈 → 戏单（黄昏，卡上暂停）→ 西路（路上暂停后回到路上）→ 后台谈开路线 → 返回主线 → 陆钧桌前。它只检查键值，没有逐次记录写入，并新增 `st01-playbill-card-{zh,en}-{16x9,portrait}` 四帧。原先 `CampaignMapTests` 里 M08 后台那一项已删除，RC-01 一项改为断言路上没有戏班。`M03LiveCoastHandoffTests` 与 `M00MemorialSquareTests` 在夜谈后按“错过今晚的戏”。Unity ORK P0 以候选 PR 同 SHA 的结果为准，截图尚未查看。
- 未做（creative-director 要求，留待后续）。① 这一时段的西路仍是白天光照，戏台没有点灯（`RpgCampaignRoute` 没有时段参数）。② 路上的离开按钮仍写“返回主线 / Return”，没有加“（错过今晚的戏）”：该文案在 `RpgCampaignMapHud`，本 PR 开出时 #2686 本地化迁移正在改同一文件；#2686 已合入，后续单独改。③ 蓝棚的葱油饼摊仍作为布景出现，摊位上没有人物。④ 镜湾那边可以用环境交代柳翎的去向（剧院门口的画像），这部分没有做。
- 镜湾（2026-12-14，候选分支 `codex/pending/st01-jingwan-theater`）。第二次相遇接到 M10 镜湾码头西端（`ST01JingwanTheaterVisit`，由 `M10JingwanArrival` 构造）。按 creative-director 裁决：台阶 (10,17) 听老船工说完 → 后台门 (7,19) 读原稿、读删改稿、看彩排（之后柳翎站到后台门口）→ 和柳翎争执（“你当初离开白苇……”只在白苇脱身两键已存时出现）→ 三种凭据各要亲自跑：改戏＝东端旧货仓 (43,19) 订下明晚，再回台阶请街坊买票；保合同＝台阶请船工演后上台，再到后台向管事要一刻钟；公开抵制＝在画像下 (4,18) 念出被删段落（第一次按只提示收不回，再按一次才生效，之后改戏与保合同都不再成立）。回后台“拿给她看”就在同一站换成原有 `ST01TheaterChoiceView`，只有已备好凭据的那一项可选。步骤全在内存里，跨渡船保留、续玩重来；只有最终三选一写 `st_states` 两键。`ST01JingwanTheaterVisitTests`（七个 EditMode）和 `M10JingwanArrivalTests.JingwanTheaterStepsToTheST01ChoiceCapturesGameView`（PlayMode，新增 `m10-st01-*` 十一帧）覆盖；Unity ORK P0 以同 SHA 结果为准。
  - 偏离裁决。① 公开抵制从“台阶第三个按钮”挪到单独的画像站：卡片最多三个选项，台阶同时有买票、请上台、抵制时就没有“继续”可退，而抵制是不能撤回的一步；画像站也正合“站在她的画像下”。② 抵制要按两次（qa-lead 要求），并让另外两条凭据失效（qa-lead 读法，creative-director 未逐条确认）。③ 争执前旧货仓和画像都不给操作；争执之后才开放三种凭据，与裁决一致。④ 存档里留着上次没写完的选择时，只有那一项的凭据备好才出“拿给她看”，因为选择界面没有返回键。
  - 暂定（未入 BASELINE）。先进大厅提交会盟，码头随即释放，戏院本次错过、不写事实、不补全；大厅门卡没有提醒。
  - 占位美术。戏院是仓库外墙加两面红幡，画像用告示栏代替；柳翎沿用白苇时的 `SeranLetterCarrier`，与同一码头上的蕊亚是同一张图；老船工、仓主借用渔夫、老兵、盐贩立绘；管事没有立绘。
  - 自动化证明不了。没走过白苇的玩家会不会在乎柳翎；跑东端货仓是“跑遍了镜湾”还是跑腿，保合同读起来是不是真实的妥协；先进大厅而错过戏院的玩家会不会觉得被罚却不知为何；玩家能否自己找到台阶→后台→货仓／画像这条路（方向提示只写会盟的目标）；画像下的抵制是否让人感到分量。
- 占位美术。路上的柳翎、柳蔓、阿芍借用现有 NPC 精灵（瑟兰送信人、姜婶、矿工家庭卖盐人）。戏台用临潮图集的 `stage`，戏服架用 `stall_red_cloth`。这些都标记为 `PLACEHOLDER` 和 `ART_REVIEW_REQUIRED`。
- 未验证的体验假设。在 M02 和 M03 之间插入一段可选的西行，是否会打断第一幕的节奏？玩家看到“错过今晚的戏”，会不会觉得被催促？这两点自动化都证明不了。

## M10-JINGWAN-001 · 第三幕 M10 镜湾可走进去，占位码头与几处未验证（2026-12-13）

- 类型与状态。已实现，候选 `codex/pending/m10-jingwan-arrival`。入口与流程见 RUNTIME-REACH-001 第三幕一条。creative-director 定场景，qa-lead 定验收标准（15 条），实现后由 lead-programmer 审 diff。
- 与场景裁决的出入。① 过海卡没有复用 `m10.assembly.north.body`，改用一段短文案（`m10.crossing.body`）：会盟面板第一页本来就是那段北上文字，复用会让玩家连读两遍。② 会盟面板读到“三份记录”时，仍有它自己的“对账”按钮；长凳已经对过一次，面板这一步现在和长凳内容重复。③ 过海卡停在临潮码头画面上，没有海上画面。④ 名册门在 M09 之后只能翻看名册，不再有“出发”（`ReturnCampaignJourney` 只在 M08–M09 提供）；提示文案已按此写。
- 占位美术（`PLACEHOLDER`、`ART_REVIEW_REQUIRED`）。码头格子、建筑和船都借临潮图集；书记员、蕊亚、伊蕾、祁雀借用现有 NPC 精灵（修船匠、瑟兰送信人、纪念日老妇、祁雀）。
- 未验证的体验假设。没有计时的截止卡能不能让人感到“会盟一开就来不及”？长凳三选一，玩家能不能从“一个音一个音念了一遍”和“全家人”推出答案，还是只会挨个试？只列站点的占位码头有没有镜湾的地方感？点心铺会不会有人去？这几点自动化都证明不了。
- 后续。院落（ST-05）接到码头上；M11 起的场景委托。戏院已接（见 ST01-WINDOW-001），接纳处已接（见 RC02-JINGWAN-001）。

## RC02-JINGWAN-001 · RC-02 接纳处接到镜湾码头，几处偏离与未验证（2026-12-14）

- 状态。候选分支 `codex/pending/rc02-jingwan-intake`（基于戏院分支）：`RC02JingwanIntakeVisit` 由 `M10JingwanArrival` 构造。按 creative-director 裁决：伊蕾在长凳对上名字后回到接纳处窗口 (20,19)（之前窗口没人）；石棱托着老妇人站在窗口外。窗口打开原有 `RC02ZhengYuanView`，三项核验后“明天再来”，两人往东走到晾网架边的棚屋 (42,14)；在棚屋问三个问题之一都会引出“我叫石棱”，再问“她为什么不说？”才让石棱愿意（`shiLengWillingForAdoption`），“先走了”则不愿意。回窗口后从桌前三选一开始；收养时“等她”且他愿意才叫出“石棱”并可登记；没叫成就“改日再来”关掉窗口，不写任何事实。只有结案时写 RC-02 自己的键。`RC02JingwanIntakeVisitTests`（三个 EditMode）与 `M10JingwanArrivalTests.JingwanIntakeWindowShackAndAdoptionCapturesGameView`（PlayMode，新增 `m10-rc02-*` 七帧）覆盖；Unity ORK P0 以同 SHA 结果为准。
- 偏离裁决。① 棚屋“第二次来访”的〔新〕台词没有用：问完身份后再来，棚屋直接给“她为什么不说？／先走了”，问了就愿意，两次来访合成一次也行。② `RC02ZhengYuanView` 新增“改日再来”与“明天再来”两个出口和桌前开场（剧本 四 的开头），只在码头上传入出口时生效；名册入口的旧流程不变。③ 真郑沅（第五、六节）不在码头上演；`realZhengYuanFound` 读 RC-05 已核验的事实，只换叫名一幕里的一句话。
- 暂定（未入 BASELINE）。先在大厅提交会盟，码头释放，本次 RC-02 错过、不写、不补全；大厅门卡没有提醒。
- 占位美术。没有坡、没有夜景，棚屋用晾网架和陶罐代替；石棱借用老兵立绘、老妇人借用姜婶立绘，伊蕾窗口与长凳两处是同一张图（不同时出现）。
- 自动化证明不了。从窗口走到棚屋读起来是“那天晚上，在他的屋檐下”还是跑腿（光照不变）；玩家会不会在提交会盟前找到接纳处（方向提示只写 M10 目标）；“先走了”之后被推回纸的玩家能不能明白原因，还是觉得撞上了隐藏门槛。

## L10N-ZH-ONLY-001 · 地图面板文案进表后仍只显示中文，新英文未审（2026-12-13）

- 类型与状态。本地化迁移遗留，未修。
- 现状。M9 迁移这一批把地图 HUD 与服务（补给、营地、悬赏、侦察、危险区、天气、远征、地名志、声望、图集、快速旅行、存档槽、快捷菜单、任务簿、小地图）以及世界地标/任务记录的文案搬进 "Rpg UI" 表。这些面板原本只有中文，测试也在英文环境下断言中文，所以代码固定查 `zh-Hans`（`RpgUiLocalization.Get(key, RpgUiLocalization.Chinese)`），屏幕输出与迁移前逐字相同。表里有数百条英文值是这次新写的翻译，没有经过撰稿人复核，目前不会显示。
- 仍内联。地图目录数据（`DisplayNameZh`、`TitleZh`、`DescriptionZh` 等记录字段，区域、悬赏、补给、威胁档案、宝箱捷径、NPC 定义）按迁移文档的“Not UI copy”留在代码里；`RpgAreaArrivalBannerDirector` 中桥头、井、港口和通用标题只有中文，没有写英文。剩余清单见 `python3 tools/localization/inline_copy_inventory.py`。
- 未验证。本批 C# 只做了 Roslyn 语法检查，Unity 编译与 EditMode/PlayMode 以同 SHA 的 Unity ORK P0 为准。部分 key 经私有 helper 传入，`lockeys` 静态检查看不到，已全部钉进 `RpgWorldStringsTests.Keys`。
- 下一步。撰稿人复核英文后，让这些面板跟随当前语言（需同步改测试）；目录数据是否也进表另行决定。

## RC05-SKIRMISH-001 · RC-05 山路小规模战斗的未验证项（2026-12-13）

- 类型与状态。新增第二场由 ORK 结算的剧情战（设计见 [剧情战斗清单](../docs/gameplay/STORY_ENCOUNTERS.md)）：RC-05 磨坊门口对峙时选“护住盐包”，你、郝烈、郑沅对税吏带来的三名差役；选“站到门口，请他们都把话说完”不进战斗。存档只记是否交战（`SkirmishKey`），不加经验、不改队伍，打完恢复原 ORK 玩家组。
- 可达（2026-12-16）。西路“往钟岭的山路”一站可走到磨坊门口的对峙（见 RUNTIME-REACH-001 当日一条）。仍未验证：在西路上打这场小仗时地图 HUD、案子面板与战斗面板的切换，以及正式游戏流程是否在有 `OrkPartyBridge` 的 Bootstrap 场景里，没有自动测试或录屏证据。山路口与盐船的道具、船工人影是占位（ART_REVIEW_REQUIRED），新增的船工点数文案待叙事复核。
- 未知。好不好玩、数值松紧（本地模拟：计划打法三回合、硬打四回合、只普攻约十回合判负）、玩家能否想到用郑沅“喊方位”去破领头差役蓄满的一棍、“被逼退”的措辞是否读得懂，都没有真人验证。PlayMode 测试直接调用导演提交指令，不经点击与手柄；没有真机或手柄证据。
- 表现。战斗是 UGUI 面板（对手卡、我方卡、指令按钮），没有地图上的人影、受击动画与特效；新增细节（三名差役、盐包、喊方位）待叙事复核。
- 技术限制（lead-programmer 审查）。战斗借用场景里的 `OrkPartyBridge` 资源，目前只有 Bootstrap 场景有，别的场景里会显示“暂时打不了”只能退一步；结束时恢复 ORK 玩家组 0 和受控玩家，如果原先的激活组不是 0 不会恢复；原队伍成员在战前没有实体时，ORK 恢复时临时生成的实体会被销毁；`RpgLiveCombatBladeSlashAndHitFlashOverhaul` 按类型找第一个 bridge，战斗期间可能找到这场的 bridge（只影响特效）。
- 下一步。地图接入 RC-05 后补一条从路点走到对峙、打完进入会谈的录屏走查；有真人试玩时观察第二回合领头差役蓄满时玩家的选择。
