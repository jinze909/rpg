# 已关闭的问题

从 [KNOWN_ISSUES.md](KNOWN_ISSUES.md) 移来的已关闭或已修条目，原文与证据不改。这里不是每次开工都要读的文件；新关闭的条目按原样追加到末尾。

## STORY-VOICE-001 · 剧情台词假设“标准路径”在场的人物（2026-12-05，2026-12-12 关闭）

- 类型与状态。已关闭。三项事实已补（见下方“已修”）；M14 阿鸢第三个按钮已按剧本删去（见“阿鸢第三个按钮”）。
- 问题。M12/M14 台词改为人物开口后（#1946 之后的 M12–M14 候选），有几句按剧本标准路径写：M12 渔棚里姜婶“坐船来了”、伊蕾以监察身份说话；M14 路线 A 伊蕾摆出两张桌子、陆钧“站在栏杆边”。现有 Session/Facts 没有字段记录姜婶是否到场、伊蕾是否仍有监察权限、陆钧此时是否仍在关内，台词无法按剧本（SCENE_SCRIPT_M12 三·姜婶/伊蕾，M14 A·监察/陆钧，CHARACTERS“伊蕾失去权限时”）给出替代版本。
- 阿鸢第三个按钮（2026-12-12 关闭）。原问题：M14 阿鸢高风险时刻剧本只有两种结果（拉回重伤 / 守住失去），代码多一个“喊他撤回船上”按钮，点了记 `crew_ayuan = 安全`。用户把去留交给我们按上下文定，依据文档删去：SCENE_SCRIPT_M14 正文〔分岔·阿鸢〕与实现注记五只写“选项一 / 选项二”两种结果，且前提是“原定安全撤出窗口已经错过”；NARRATIVE_FACTS 的 `crew_ayuan` 写明知情接受风险的节点只在“派人救回但重伤”与“坚持留守而没回来”之间决定；VALIDATION_PLAN N38 只列这两种。保留按钮会让 M13 的独立风险确认在 M14 不付代价就撤销，即 NARRATIVE_GUIDE 第 7 条批评的“安全变成了没有任何东西可以失去”；“总有足够准备的办法让他活着”由 M13 补齐准备与路线 A 保证，不在 M14。改动：`M14FinalPassageView` 高风险时只显示“拼力拉他回来（重伤）”“守住通路（他回不来）”两个按钮（占第一、二格），正文改为“你只剩最后一次选择”；`M14FinalPassageSession.TrySettleAyuanAndCommit` 在 `CanAyuanSufferHighRiskOutcome` 时拒绝 `Safe`；非高风险路径仍只有“上船，走”并记安全。存档读取与 M15/M16 不变（M14 目前玩家走不到，见 RUNTIME-REACH-001，没有既有存档受影响）。测试：`M14FinalPassageTests.NestedSettlementCannotChangeAyuanOutcomeOrReopenTheVerifiedCensus` 断言高风险下 `Safe` 被拒且不写存档，`M14FinalPassageViewHostTests` 与 `M14FinalPassageViewLifecycleTests` 断言第三格隐藏、两项按钮位置与竖屏可点。
- 已修。M12 姜婶是否到场与伊蕾的监察权限由 #2303 加入事实与视图分支（合入 `1025582c`，候选同 SHA [Run 48529209608](https://github.com/jinze909/rpg/actions/runs/48529209608)）；M14 路线 A 伊蕾的权限与陆钧是否在关内由 #2311 加入（合入 `af5507a2`，候选同 SHA [Run 48554972076](https://github.com/jinze909/rpg/actions/runs/48554972076)），#2314 经 `ReturnFinaleFlowHost` 接通（合入 `0b3e51cf`，候选 `5eff65b0` 同 SHA 通过）。注意 M12/M14 目前玩家还走不到（见 RUNTIME-REACH-001），这些分支只有测试覆盖；本次核对没有逐张查看 `m12-*`/`m14-*` 截图。
- 下一行动。无必需项。

## TITLE-001 · 标题画面只留开始故事与设置（2026-12-07，2026-12-12 关闭）

- 类型与状态。已关闭。主修复 #2109 合入 `3b422330`（同 SHA [Run 47762024681](https://github.com/jinze909/rpg/actions/runs/47762024681)），下方“后续”三项也都已合入。
- 问题。① 玩家标题画面上有试验场按钮、「[F2 / Pad A] 进入试炼」提示和移动 / 固定阵位开关，都是开发对照用的入口。② 标题截图上副标题与菜单被火星、光晕和烟团盖住：`RpgLiveTavernHearthFireflyMoteOverhaul` 常驻宿主在原点留有禁用的 Hearth 渲染器；Bootstrap 里本身有 `PartyMovement2D`，火星扫描误以为是探索场景，又不看渲染器是否启用，就给它们挂了火星池；烟雾扫描再按名字给火星池挂烟。
- 修复。标题只剩「开始故事」、音效、语言、存档、读档，焦点导航闭合，默认焦点在「开始故事」。试验场只能经 `RpgDevTrialEntry.OpenDevTrial()` / `OpenTrial()`（2026-12-10 从标题移出）进入：编辑器内可用，独立构建只认精确参数 `-rpg-dev-trial`（`RunPlayerRegression` 统一传入）。阵位对照仍可用 `OrkPartyBridge.SetPreferredFixedFormation` 在代码里切换，BASELINE 中阵位对照仍是待验证假设。火星扫描跳过禁用渲染器且标题可见时不扫；烟雾扫描标题可见时隐藏烟团、不扫。
- 证据计划。新增 `TitleMenuOffersOnlyStoryAndSettingsInEnglish/InChinese`、`BootstrapTitleKeepsFireAndSmokeDormantAndDevEntryStartsRoleEncounter`、`DevTrialEntryRequiresTheExactCommandLineArgument`；截图 `entry-title-16x9`、`entry-title-portrait`、`entry-title-32x9`。
- 后续（均已完成，2026-12-12 核对）。① 由 #2128 补了超宽屏两列导航；② 由 #2161 删除 `ShouldRefreshBindingPrompt`、#2266 把测试改名为 `RpgTitleGamepadEntryTests.GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation` 并更新收集器名单（收集器测试里针对旧名的反向断言已无意义，2026-12-12 删去）；③ 由 #2118、#2127 修复。原记录：① 32:9 下「开始故事」在左列、设置在右列，导航仍按上下环走，空间方向不直观，应为超宽屏补左右导航。② `SoundwellEntrance.ShouldRefreshBindingPrompt`（2026-12-09 核对：该方法已不在任何 .cs 中，此项可关闭）生产中已无调用，只剩反射测试在用；`FormationPreferenceGamepadSubmitTogglesModeWithoutEnteringTrial` 名称与现行为不符，应一并清理改名并更新收集器名单。③ 已有问题：`RpgLiveChimneyAndBrazierSmokePlumesOverhaul` 防递归只排除自己的烟团，探索场景每个火堆的 `CampfireEmber_*` / `HearthWarmGlow` 都会被登记成烟源，烟团重复叠加并占满 `MaxEmitters`。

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
- 下一步。试验场战斗驱动 `OrkRoleEncounter`、`RoleCombatView`、`RoleBattleAtmosphereAndJuiceDirector`、`RpgEchoWellBattleEffects` 已移入 `Runtime/Sandbox/EchoWellTrial/`（GUID 不变）。当时主线仍按类型名引用 `OrkRoleEncounter`：`OrkPartyBridge`、`RpgBattleTurnIndicatorDirector` 和两个 Live 表现类，要等主线有队伍战斗后再拆。
- 后续（2026-12-13）。[PR #2546](https://github.com/jinze909/rpg/pull/2546) 合入 `a58593dd`。声井和 S00 通过 RpgBattleActivity 提供回合与表现归属，回合提示、刀光和转场不再引用 OrkRoleEncounter。首次 [Run 49026329751](https://github.com/jinze909/rpg/actions/runs/49026329751) 的到场测试因 EditMode 未触发 OnEnable 失败，显式注册真实来源后候选 `7cf7bf41` 的 [Run 49034555234](https://github.com/jinze909/rpg/actions/runs/49034555234) 通过 3,561 项。
- 建队（2026-12-13）。[PR #2562](https://github.com/jinze909/rpg/pull/2562) 合入 [`6bc04d5a`](https://github.com/jinze909/rpg/commit/6bc04d5a31dff1e61d47432f5d56eba11ffd31b8)。OrkPartyBridge 读取出场名单，声井配置、表现作用域及角色战引用留在 Sandbox，S00 仍由主角单独迎战三敌。首次 [Run 49039252406](https://github.com/jinze909/rpg/actions/runs/49039252406) 发现注册会把新演员名覆盖成原型名，现于注册后恢复。[Run 49042585143](https://github.com/jinze909/rpg/actions/runs/49042585143) 中新用例只提交了一人指令便等伤害，后改为两人分别防御和出击再查本回合死亡。最终候选 `aea09ec1` 的 [Unity ORK P0](https://github.com/jinze909/rpg/actions/runs/49045514268) 通过 3,578 项，零跳过。原型、伤害、行动顺序和胜负仍以 ORK 为准。两人对两敌仅作无剧情实战验证，M07、RC-04、RC-05、M14 未新增战斗入口。
- 画面。逐张比较 [改前](https://github.com/jinze909/rpg/actions/runs/49030560116) 与两次候选的 S00、声井和 HUD 共 131 组同名 PNG，尺寸一致。镜头震动、火光、水面和受击动画有帧差。抽看首敌倒下、失败重试、取胜、声井蓄力和打断，关键数值与指令一致。另有动态卡框差异，见 TEST-ORDER-002。

## FX-LAZY-001 · 退出时不创建特效的检查没有自动化证据（2026-12-10，2026-12-12 关闭）

- 类型与状态。已关闭。[PR #2309](https://github.com/jinze909/rpg/pull/2309) 合入 `47a220a2fe80a9a8d43c1e8ccb9ac3323297d6ac`；候选 `223d6c29c07a57d4677177971296ad1225530a99` 的 Unity ORK P0 [Run 48552364648](https://github.com/jinze909/rpg/actions/runs/48552364648) 同 SHA 通过（第二次尝试；第一次 bootstrap 失败后重跑）。`GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode` 登记在 `tools/collect_unity_p0.py` 的 `ADDITIONAL_UNITY_TESTS`，证据收集要求它出现且通过，所以 P0 通过即包含它的通过结果。
- 问题。34 个特效公开创建入口已统一检查 `RpgLazyEffectHost.CanCreate`。EditMode 测试 `GlobalHostEntryPointsCreateNothingOutsidePlayMode` 只能覆盖"非运行状态"那一半；"正在退出"那一半（`s_quitting`）只靠读代码确认，21 个原本已查 `isPlaying` 的入口在旧代码上同样能通过该测试。
- 补法。Play Mode 测试 `GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode` 在空场景进入 Play Mode，反射置 `s_quitting = true`（字段改名会直接失败），调用与 EditMode 测试同一批入口（共用扫描方法），确认没有新建根对象，`finally` 复位；随后以 `RpgLiveCombatAmberAnvilSlamOverhaul.EnsureLiveInstance` 做对照，确认未退出时确实会建宿主；同时在退出状态下读取全部懒加载特效的 `Instance`，确认同样不建宿主。
- 常驻特效。6 个常驻特效（如 `RpgLiveLootPickupCoinSparkleOverhaul`）的 `EnsureRuntimeInstance` 原来只查 `isPlaying`，退出时宿主若已被销毁会重建；本候选在已有实例检查之后加了 `CanCreate` 判断，已有宿主照常返回，退出时不再新建。同一测试的 `AssertEagerHostExitBoundary` 对这 6 个特效逐个销毁已存在的宿主，再在退出状态下调用 `EnsureRuntimeInstance`，断言不重建；门开后能恢复为单个宿主。
- 下一行动。无必需项。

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
- 遗留。东岸夜航宿主仍未接入任何场景或 `ReturnMidgameFlowHost`（修复前也没有）；接线后它的窗口是床位表确认到首个 M10 事实之间。蕊亚上船后的整段对白仍需在同 SHA 场景验收中核对是否只随“接出”结果播放。
- 对话条件补充（2026-12-12）。夜航 roll call 按开场时的现场事实选择提问者：沈砾同行时由沈砾问；她不在时由玩家问。提问者在打开时快照，不会在同一场对话中途切换；中英文 speaker-page 测试覆盖两条路径。场景接线方仍须提供真实的沈砾在场回调；未提供时默认由玩家提问。
- Unity 回归失败与修复（2026-12-12）。原候选 `211a553d924b7ca184e0a79d537230723ea6137d` 的 [Unity ORK P0 #8137](https://github.com/jinze909/rpg/actions/runs/49029060198) 有 3 项 Editor 断言失败（3,557/3,560 通过），不是编译错误：两个提问者测试未显式设语言，实际运行在默认英文却断言中文；铺位不足测试仍断言旧英文/中文文案。修复候选显式覆盖中英文两种语言，并把铺位不足断言改为与当前视图文案一致；等待新 SHA 同一 Unity P0 复验。
- 下一步。实现：在 M09 场景接线时把夜航放到床位表之后、M10 之前。验证：同 SHA Unity CI 的 EditMode 通过。

## OPS-CLEANUP-002 · 闲置 72 小时规则仍会关闭 Claude Code 会话的 PR（2026-12-09，2026-12-12 关闭）

- 关闭。[PR #2261](https://github.com/jinze909/rpg/pull/2261) 已合入，其头提交在 `codex/dev` 上（2026-12-12 核对），条目原先只写了“修复”而没有标关闭。

- 类型与状态。随 [PR #2261](https://github.com/jinze909/rpg/pull/2261) 修复（由 #2246 移到 `codex/pending/cleanup-keep-claude-session-prs`）。`.github/scripts/pending_cleanup.py` 的规则 2（闲置 72 小时即关闭）原先不区分提交是否带 `Claude-Session:` 尾注，与 AGENTS.md 的 Claude Code 优先级冲突。
- 修复内容。闲置规则豁免任一提交带整行会话尾注（URL 形式，允许 CRLF 行尾）的 PR。提交列表读取失败、JSON 或结构异常、为空，或达到 250 个提交上限时，一律保留 PR 并记录，不让整次清理崩溃，也不误关；只对已闲置的 PR 拉提交；已交付规则不变。`tools/test_collect_unity_p0.py` 的三个回归在旧脚本上失败、新脚本通过。
- 证据。Unity ORK P0 以合入 SHA 的结果为准（见 PR #2261）。生产环境中的清理运行尚未覆盖到这条路径。

## ENG-004 · Unity 产物恢复回滚（2026-12-12 关闭）

- 关闭（2026-12-12 核对）。内容已写明修复与证据，没有待办。

- 已修复。旧恢复工具遇到后面的目标路径冲突时，会留下先前写入的部分文件。现在先确认所有路径并暂存完整产物，再原子替换文件。替换失败后回滚已替换的原件。
- 证据。Python 回归验证目标目录冲突、替换中途失败、旧文件权限与准备模式保留。用真实 Unity 归档恢复出的 8 个文件逐字节匹配生成提交。[原生准备归档](https://github.com/jinze909/rpg/actions/runs/44371817356)

## STORY-VOICE-002 · 终章结算画面玩家看不到（2026-12-12 关闭）

- 关闭（2026-12-12 核对）。条目自身的“下一行动”写明无必需项；可选的就地演出改进不是本条缺陷。

- 类型与状态。表现缺口，已修复并验收（M16 #1994 合入 `0f19314397d84ca23c163c033ebf3ef504363936`；M15 #2053 合入 `f4ecd29e58442b639c4f941809230ad02c164545`）。
- 原证据。读代码（未运行 Unity）：`M15FinalRollCallHost.cs:234` 与 `M16EpilogueHost.cs:161-163` 在存档写入并读回成功后立刻销毁视图，所以 `M15FinalRollCallView.FormatCompletedBody`（石碑刻字结果）和 M16 Completed 阶段的收尾文字（按站立位置与沈砾去留）在游戏里永远不会显示。
- 影响（修复前）。最后一次点名之后的刻碑结果、全剧最后一句话都被跳过，玩家点完选项后画面直接关闭。
- 修复。M16 由 #1994（`0f193143`）完成：Completed 时保留视图，`CloseEndingButton`（「结束尾声」）关闭，`ReturnFinaleFlowHost` 在结尾关闭前不进入 Completed。M15 同样处理：存档仍在选定刻碑那一刻写入并读回；视图停在 Completed，显示刻碑结果与点名收尾，唯一按钮为「继续」/“Continue”（复用第一格选项按钮 `CloseEndingButton`，被 pager 托到最后一页，焦点落在它上面）；点「继续」才由 `M15FinalRollCallHost.HandleEndingDismissed` 清空并销毁视图。`ReturnFinaleFlowHost` 在 M15 结果页仍打开时既不关闭 M15 画布也不打开 M16，点「继续」后的下一次 `TryOpenNextStage` 打开 M16。丢失确认后的重试也会让会话读回已存记录（该路径的写入函数一旦被调用就中止，结构上不会重复写入），从而同样进入结果页。防误触：M15 与 M16 的结果页在运行时（编辑器测试不受影响）若正文仍在打字或还有下一页，按「继续」/「结束尾声」只会翻页或补完正文；结果页出现或翻到最后一页后 0.5 秒内的关闭也会被忽略，所以双击、连按 Submit / 手柄 A 或“即时”文字速度都不会让玩家没读就跳过。`ReturnFinaleFlowHost` 只在 M15 视图确实停在 Completed、M16 视图会话确实处于 Completed 阶段时才挡住推进。测试：M15 主机/视图/流程与全港口端到端测试改为先点「继续」，新增 `M15FinalRollCallHostTests.FinalSteleChoiceKeepsEndingOpenUntilContinue` 与 `ReturnFinaleFlowHostTests.M15EndingStaysOpenUntilContinueThenFlowOpensM16`。
- 证据。#2053 两个候选 SHA 的 Unity ORK P0 均通过：`a08959a61597ff5fbd75a8cf8abb2c32ebce8d76`（[Run 47685667256](https://github.com/jinze909/rpg/actions/runs/47685667256)）与最终 `8b4245bb01aa1f0a2bb36d1f6ffbd20069ea79d9`（[Run 47688890949](https://github.com/jinze909/rpg/actions/runs/47688890949)，evidence、bootstrap、story-frames 成功）。`refs/story-frames/codex/pending/m15-ending-continue`（`bf89b059`，SOURCE_SHA 为 `8b4245bb`）中的 `m15-ending-returned-alive-en/zh` 与 `m16-ending-pier-en/zh` 已逐张检查：标题与正文不重叠，「继续」/“Continue”与「结束尾声」/“Close the epilogue”在面板内不遮挡正文，中英文字形清晰。
- 限制。这些截图由 `CaptureStoryCanvas` 只抓画布，上半屏为纯黑；M15/M16 结果页目前本来也没有世界背景（不在临潮石碑或码头就地演），属于后续表现改进，不是本条缺陷。
- 后续（已完成）。M16 傍晚石碑前写出 M15 实际刻字：`M16EpilogueSession.SteleInscription` 读入 M15 存档的 `M15SteleInscription`，`M16EpilogueView.FormatSteleReadback` 按刻名字 / 加一行“他们活着回来了” / 空出一行分别写出，保留原碑文时不加句。#2062 合入 `80812270d182c0ee3ba1ec6a0227cf381b0f3241`，同 SHA [Run 47699336971](https://github.com/jinze909/rpg/actions/runs/47699336971) 通过；`m16-evening-saved-stele-en/zh` 已检查，第一页即写出新刻的一行，标题、正文与页码不重叠。
- 下一行动。无必需项。可选表现改进：M15 刻碑结果页与 M16 尾声改到临潮石碑、码头就地演（需要世界背景与新截图）。

## TEST-ORDER-001 · 试验场首帧换肤时序（2026-12-07，2026-12-12 关闭）

- 关闭（2026-12-12 核对）。修复已合入 `codex/dev`（PR #2154），回归与同 SHA 证据齐全，没有待办。

- 状态。已修复并合入 `codex/dev`，代码提交 `98b23be00e0145e80ea7a1c2cf1532a40d809bda`。[PR #2154](https://github.com/jinze909/rpg/pull/2154)
- 原因。常驻的 `RpgLiveUiArtSkinOverhaul` 在 `sceneLoaded` 后每隔 0.15 秒扫描 UGUI。试验场在 `Start` 创建操作 HUD，晚于场景加载扫描。重载后的烟测在首次就绪时拍摄，因此截图可能先于下一次扫描。金边是换肤器为按钮和提示框附加的常显黄铜边。
- 历史证据。#2142 的 `bc6f1e76` 和 `f57d529b` 中，`soundwell/14-localized-zh-Hans.png` 有边。#2115 的 `fd6d047f` 中，`trial/14-localized-zh-Hans.png` 无边，但同一运行的 `trial/01-ringing.png` 和 `trial/02-wrapped-searching.png` 均有边，说明同一烟测内的换肤器已在工作。JUnit 日志记录了类名变更后的执行顺序变化。[有边运行 47913625961](https://github.com/jinze909/rpg/actions/runs/47913625961) · [有边运行 47919932443](https://github.com/jinze909/rpg/actions/runs/47919932443) · [重载帧无边运行 47926212254](https://github.com/jinze909/rpg/actions/runs/47926212254)
- 修复与验收。操作 HUD 构造结束时同步换肤，原轮询继续兜底。同 SHA 的 Unity P0 verify 通过 3113 项，零失败、零跳过。回归在暂停自动扫描时验证首次进入与重载后首帧均有边，显式重扫后装饰仍各一份。修复后第 14 张图恢复了两张旧有边图上采样的全部 4811 个框色像素，第 01、02 张图与对应历史框色签名一致。[验证运行](https://github.com/jinze909/rpg/actions/runs/47941436964) · [原生截图及日志](https://github.com/jinze909/rpg/actions/runs/47941436964/artifacts/16114864865)

## TEST-ORDER-002 · 声井大门战动态状态卡首次换肤（2026-12-13）

- 状态。表现差异待处理。改造前 [Run 49030560116](https://github.com/jinze909/rpg/actions/runs/49030560116) 的 `trial/17-ork-step-gate-preview.png` 里卡片尚无装饰框，到 `18-ork-step-companion-gate.png` 有框。[Run 49034555234](https://github.com/jinze909/rpg/actions/runs/49034555234) 第 17 帧已经有框。相同画面第一张卡的 (33,16) 分别为 RGB (28,30,30) 和 (204,164,89)。操作 HUD 的第 14 帧修复仍保留。
- 代码与下一步。EchoWellView 在操作层换肤后才按快照调用 CreateBattleCard，卡片位于单独的 battleCanvas。RpgLiveUiArtSkinOverhaul 扫描间隔 0.15 秒。独立修复应在卡片创建后立即套用现有卡框，验证同帧与重扫各只有一份装饰，保留行动者高亮。未发现此差异改变 ORK 结算。
- 验收。 [PR #2575](https://github.com/jinze909/rpg/pull/2575) 已快进合入 `codex/dev`，最终 SHA `52458f3a126f2add422e7df23c0193e65e0b24cb`。同 SHA Unity ORK P0 [Run #8200](https://github.com/jinze909/rpg/actions/runs/49049385105) 通过 3,579/3,579，零失败、零跳过；Repo rules 的 push [Run #1656](https://github.com/jinze909/rpg/actions/runs/49049385096) 与 PR [Run #1657](https://github.com/jinze909/rpg/actions/runs/49049388351) 均通过。截图 ref `refs/story-frames/codex/pending/echo-well-first-frame-card-rims` 的 `SOURCE_SHA` 与最终 SHA 一致；已逐张检查 [第 17 帧](https://github.com/jinze909/rpg/blob/refs/story-frames/codex/pending/echo-well-first-frame-card-rims/trial/17-ork-step-gate-preview.png) 与 [第 18 帧](https://github.com/jinze909/rpg/blob/refs/story-frames/codex/pending/echo-well-first-frame-card-rims/trial/18-ork-step-companion-gate.png)，两帧四张状态卡均有黄铜内框；首次创建与显式重扫回归通过，行动者高亮保持，装饰不重复且不接收输入。未改变 ORK 战斗结算。
- 下一行动。无必需项。

## DISPLAY-002 · 舞台场景剧情截图的像素发软，玩家画面不受影响（2026-12-13，2026-12-13 已修）

- 类型与状态。截图工具缺陷，不是玩家画面问题（2026-12-13 确认），已修。
- 证据。[Run 49062004117](https://github.com/jinze909/rpg/actions/runs/49062004117)（`601e117b`）的 960×540 剧情截图里，按 3×3 像素块统计“块内颜色一致”的比例：M04 码头、M05 赤盐港、M06 矿营约 0.95–0.98（整数倍放大、边缘锐利）；走 `RpgStageWorld` 的临潮与 S00 场景只有 0.11–0.36（如 `m00-linchao-stage-overview`、`m02-linchao-expanded-*`、`s00-world-bridge-overview`），边缘出现 7 个屏幕像素的渐变，更接近双线性插值。两类截图走不同的截取路径：舞台场景用 `RpgFrameCapture.CaptureWorldWithCanvas`（停用 Pixel Perfect、直接按 3 倍正交尺寸渲染到 960×540 RT），M04–M06 用各自的 GameView 截取。贴图、图集和运行时切图都是 Point 过滤，管线 MSAA 关闭、渲染缩放 1。
- 对照。同一次运行里，开着 Pixel Perfect 截取的舞台场景是锐利的：`RpgFrameCapture.CaptureWorldWithNativePixelCrop` 截的 M02 夜访齐雀 `m02-qi-que-night-native-landscape-640x360`（2 倍）按 2×2 块统计为 0.97，竖屏 `m02-qi-que-night-native-fill-320x800`（1 倍）为 0.98。所以发软多半出在 `CaptureWorldWithCanvas` 停用 Pixel Perfect 后的渲染，而不是舞台本身；临潮白天场景还没有开着 Pixel Perfect 的截图可对照。
- 影响。如果玩家画面也是这样，临潮（M00–M02、M08）和 S00 的像素画会比 M04–M06 糊，违背 M8 像素风。
- 确认。[PR #2601](https://github.com/jinze909/rpg/pull/2601)（P0 [Run 49068618888](https://github.com/jinze909/rpg/actions/runs/49068618888) 在 `990e5b19` 通过，合入 `cb45331e`）在同一测试里把白天临潮同一视角再用 `CaptureWorldWithNativePixelCrop` 截一张：`m00-linchao-stage-overview-native` 为 0.99，旧路径的 `m00-linchao-stage-overview` 为 0.17。开着 Pixel Perfect 时舞台像素锐利。
- 下一步。改 `CaptureWorldWithCanvas`，不再停用 Pixel Perfect，让剧情截图和玩家看到的一样锐利；在此之前，判断舞台画质只看 `*-native` 截图。`RpgStageWorld.cs`、`RpgStageWalk.cs` 当时由其他会话在改，本线程未动。
- 已修。[PR #2607](https://github.com/jinze909/rpg/pull/2607) 让 `CaptureWorldWithCanvas` 保留 Pixel Perfect：按截图尺寸取整数倍放大，临时把参考分辨率设成截图尺寸除以倍数、关掉裁切，截完恢复；另一会话在同一 PR 补了截完恢复 `camera.rect` 与视图矩阵，并加了 M02 回归测试防止截图改动玩家镜头。候选 `9f472a2f` 的 Unity ORK P0 [Run 49083561874](https://github.com/jinze909/rpg/actions/runs/49083561874) 通过，以合并提交 `3291e125` 合入 codex/dev。同一分支在 `4e1033dc` 的剧情截图按 3×3 块重新统计：`m00-linchao-stage-overview` 0.99（与 `-native` 版相同）、`m02-linchao-expanded-0` 0.99、`s00-world-bridge-overview` 0.98、`m02-walk-to-archive` 0.97、竖屏 `m02-qi-que-night-on-location-portrait-en` 0.97。舞台截图现在可直接用来判断画质。
- 下一行动。无必需项。

## WORLD-002 · M02 对话尚未读完时空选择栏遮住临潮背景（2026-12-12，已修）

- 类型与状态。视图缺陷，已修并合入 [PR #2502](https://github.com/jinze909/rpg/pull/2502)，合入提交 `7b272e592542f4373593789b99752600970c73b9`。最终候选 `bf498a87a5f9c5e9a46f93df860a55d0530709c0` 已通过同 SHA 验收。
- 问题。原生 GameView 截图显示，M02 对话仍有未读页时，右侧选择栏按钮虽已隐藏，底板仍遮住临潮背景；仅把 `CanvasGroup.alpha` 设为 0 不会停用底板。
- 修复。`M02BridgeInquiryView.LayoutClueColumn` 与 `M02MissingReturnView.LayoutRequestColumn` 只在存在可用选择且 pager 没有未读页时激活整个底板；其余时候停用底板 GameObject。更新后的 `M02OnLocationTests` 断言未读时底板在层级中停用，读完后重新激活。
- 证据。缺陷截图来自 [Run 47740743447](https://github.com/jinze909/rpg/actions/runs/47740743447) 的 artifact 16027555200：`m02-bridge-keeper-on-location.png`、`m02-walk-to-ferry-warehouse-on-location.png`、`m02-walk-to-front-hall-on-location.png`。修复候选 Repo rules [Run 48983812218](https://github.com/jinze909/rpg/actions/runs/48983812218) 与 Unity ORK P0 [Run 48983812370](https://github.com/jinze909/rpg/actions/runs/48983812370) 均在同一最终 SHA 上通过。旧截图只作为缺陷证据，不冒充修复后截图；本条没有真人体验证据。
- 下一步。无必需代码项；如后续复现空底板，再按当前 M02 视图和同 SHA 证据重新检查。
