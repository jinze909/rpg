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
