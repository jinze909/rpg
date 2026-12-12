# 开发任务清单

**产品最高原则：好玩第一，一切都建立在好玩的基础上。** 内容体量与叙事追求为玩家体验服务；用玩家实际参与、探索、决策和情感投入评估设计，以试玩检验尚未证实的乐趣。系统数量、文本长度和技术完成不能替代体验验证。

**候选与 CI（2026-11-30 修订）：** 一个修复 = 一个 `codex/pending/*` 分支 = 一个 PR；dev 前移就更新原 PR，交付进 dev 后本轮关闭源 PR。排队或运行中的 Unity Run 只锁定其被测最终 SHA 的验收与合入，不冻结 `codex/dev`；可以推进真正独立的增量，但不要求每轮新开候选。只认同一最终 SHA 的 “Unity ORK P0”。不需要用户人工审核或试玩。完整规则见 [AGENTS.md](AGENTS.md) 和 `.github/scripts/pending_cleanup.py`。实时进度见 [AI2-STATUS](AI2-STATUS.md)。

| 阶段 | 本项目交付 | 当前状态（核对基线 dev `3547a7c9`，2026-12-07） |
| --- | --- | --- |
| N0 | 建立“归来”[详细主线](docs/narrative/STORY_OUTLINE.md)、[人物关系](docs/narrative/CHARACTERS.md)与[地区故事](docs/narrative/REGIONAL_STORIES.md) v1.2，含点名、渡口谜线、五张归途中的脸及开场场景稿，供编剧与任务分解。 | 写作基线已入库（29 份场景稿，双层格式，lint 通过）；写作不等于实现或验收 |
| D0 | 深度讨论并写成[一页玩法基线](docs/gameplay/BASELINE.md)，区分已定、暂定与待验证，供后续任务读取。 | 文档审查通过；待验证项仍未试玩 |
| P0 | 验证 Unity 工程和 ORK 启动。[001 · ORK 启动验证](production/stories/001-ork-bootstrap.md) | Unity 6000.6.8f1 干净提交验收通过。[CI](https://github.com/jinze909/rpg/actions/runs/42551491951/job/128948965800) |
| P0-b | 建立脚本化冒烟、同 SHA 验证和基础帧时间、P95、GC 趋势采样。 | 已有冒烟、同 SHA 验证、Editor 趋势采样与 `Rpg.*` Profiler 标记；不等同玩家设备性能验收 |
| G1 | 标题、菜单和 HUD 使用 UGUI，验证键鼠与手柄焦点及分辨率适配。世界渲染走 SpriteRenderer / Tilemap，并检查排序层。 | 标题、共享暂停菜单、存档册、HUD、竖屏/超宽屏适配与手柄焦点已有实现和回归；标题清理 #2109 与探索特效残留修复 #2142 均已合入；完整设备覆盖按实际缺口补验 |
| N1 | 按 v1.2 场景稿推进 Unity 实作与连续性。 | S00、M00–M16、ST01–ST06、RC01–RC05 均有 Unity 实现，跨章事实按存档结算；M04→M05 步行外港 handoff 与存档恢复已有回归（#2068）；终章结果页已修复（STORY-VOICE-002）。整章节奏与真人体验仍未验收（STORY-VOICE-001 已关闭） |
| P2 | 按[首样本设计](docs/gameplay/FIRST_PLAYABLE.md)制作声井救援代表环，公平比较移动／固定阵位。 | [002](production/stories/002-soundwell-signal.md) 与 [003](production/stories/003-soundwell-turn-rescue.md) 均有同 SHA 工程回归（dev `80174a55`，[Run 44141955284](https://github.com/jinze909/rpg/actions/runs/44141955284)）。公平策略体验评估、后续成长/持久化及主观乐趣未验收。自 #2109（已合入 `3b422330`）起试验场只作开发入口 |

## 计划中、未合入

当前计划顺序（2026-12-07 用户与 Claude Code 会话商定的推进计划，不是 AGENTS 意义上的强制优先级）：

1. **运行时全量重构**：已合入（#2115，`1c43f10c`）。
2. **白水渡单人教学战斗**（已合入：#2149、#2155、#2431，2026-12-12 核对）：开场守桥战（现已是主角单人，`WhitewaterSolo`）改为教学战：主角对 3 个 ORK 敌人，攻击、举盾、稳缆按回合逐个解锁（数值已用穷举模拟器验证可解且三个行动缺一不可）。乐趣是待验证假设，与[战斗目标化设计](docs/gameplay/COMBAT_LOCKBREAK_AND_OBJECTIVES.md)第 2 节（缆绳由沈砾负责）不同，需实测后再定。
3. **战斗 UI 现代化**：状态卡、血条、命令栏放在不遮挡地图的保留区。

2026-12-12 核对已完成并移出：镜湾英文统一为 Jingwan（#2156、#2243）；中文避头尾（#2324）；M02 页码遮挡最后一行（#2153）；STORY-VOICE-001 的 M12/M14 在场与权限事实（#2303、#2311、#2314）与 M14 阿鸢第三个按钮（按剧本删去）；TITLE-001 后续三项（#2128、#2118/#2127、#2161、#2266）。

## 地区故事

ST01–ST06 的生命周期与结算保护已合入（#1003、#1005、#1014，候选 `cb711e3b`；#994、#1009、#1012，候选 `6fc08cf1`），各有同 SHA 候选 CI 与 dev CI 记录，见 git 历史。台词已改为人物开口（#1983）。完整剧情连续性与玩家体验仍按场景稿逐项验收。

## M1–M11 现代化（工程已落地；部分阶段仍有验收缺口）

**用户 2026-11-10 决定：M1–M11 不再高于玩法、剧情和故事的优先级。** 技术卡与故事、玩法并列，按玩家价值、实际依赖和活动候选选题；没有任何 M 阶段是故事开发的统一前置。[总追踪 Issue #2](https://github.com/jinze909/rpg/issues/2) 与子票 [#3–#16](https://github.com/jinze909/rpg/issues/3) 留作独立任务与证据来源；逐阶段 2026-11-10 快照见[事实核查](docs/technical/MODERNIZATION_VERIFIED_STATUS.md)，实际在用的包与版本见 `Packages/manifest.json`，技术约束见[技术基线](docs/technical/MODERN_2D_RPG_STACK.md)。

**现行边界（2026-11-11）：** ORK/Makinom 框架和配置允许为明确需求修改，经隔离候选充分验证后合入；UGUI 保留，零新增付费，单一 RPG 权威与许可约束继续有效。

| 技术卡 | 独立增量（只选有实际收益的官方/零新增购买方案） | 状态与门槛（Issue 状态核对于 2026-12-07） |
| --- | --- | --- |
| M1 · URP 2D | 2D Renderer、项目管线、材质/相机/UGUI/场景回归 | **工程交付，#3 closed**；`3a346522` [Run 42744816128](https://github.com/jinze909/rpg/actions/runs/42744816128)。S00/临潮/营地已用 Light2D |
| M2 · Input System | `Both` 兼容、游戏自有 Input Actions/重绑定、键鼠手柄/UGUI 回归 | **#4 open**；声井与剧情场景走 `RpgInputAdapter`，大地图改走 World 动作表、`Assets/Game` 不再读旧 `Input.*`（#1696）。剩余：手柄布局实玩验证 |
| M3 · Cinemachine 3 | 唯一摄像机控制路径，2D 跟随、边界、各宽高比和战斗镜头 | **#5 open**；`RpgCameraRig` 是唯一镜头控制者，各世界走 `InitializeForWorldMap`。2026-12-12 核对玩家流程里的镜头写入：M04 出航前码头原先手写跟随镜头（改 `camera.rect`、正交尺寸与位置），已改走 `RpgCameraRig`（[PR #2533](https://github.com/jinze909/rpg/pull/2533)，Unity ORK P0 在 `a9ded95a` 通过，以 `0113c157` 合入；码头截图逐张看过：16:9 下像素按 3 倍整数放大、铺满画面，顶部和底部提示条盖在画面边缘，不挡主角和船员；竖屏显示 320×180 窗口，与 M05、M06 相同，没有竖屏截图）；`RpgMapRuntimeDriver`、`RpgLive*` 里另有直接写镜头的代码，但都不在玩家流程里（见 RUNTIME-REACH-001），接线时须改走 `RpgCameraRig`。剩余：多比例截图与战斗镜头逐项对照原票 |
| M4 · 2D 动画 | 可见角色待机/移动/战斗/受击闭环 | **#6 open**；主角四向四帧行走（`RpgHeroWalkCycle`）、待机呼吸等已在用；战斗攻击/受击逐帧仍未完成 |
| M5 · Tilemap Extras | 真实区域的 Rule Tile、Tilemap、碰撞与排序 | **#7 open**；声井墙 RuleTile；S00/临潮/营地用运行时生成的 Tile。2026-12-12 证据核对：原票要求的路径都已由每次 Unity ORK P0 跑的测试覆盖——`EchoWellTilemapSetup.Validate`（`RPG_TILEMAP_VALIDATED`：只有一种 RuleTile 占墙、墙格与设计一致、不与旧碰撞重复）、`EchoWellTrialTests.PlayerCanRingWrapRetreatAndRetry`（移动、摇铃、包铃、撤退、重试）、`BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope`（只靠铃的逃生线）、`EchoWellLargeMapExplorationHostTests.EchoWellHostEnforcesAcousticBreakBeforeIronGateOpensAndAllowsExtraction`（开门与撤离）；最近一次同 SHA 通过见 [Run 49010327458](https://github.com/jinze909/rpg/actions/runs/49010327458)。声井自 #2109 起只作开发入口，玩家世界（S00、临潮、营地）用 `RpgStageWorld` 的 Tilemap 渲染，碰撞只由逻辑行走格决定（没有 TilemapCollider2D，不存在双重阻挡）。工程上可关票；玩家世界若改用 RuleTile 另开任务 |
| M6 · Audio Mixer | 音乐/环境/SFX 分组、快照与混音 | **#8 open**；原生 mixer 与 SFX 路由，程序化环境声 `RpgAmbience`（含夜港声）。真实听感未验 |
| M7 · Sprite Atlas V2 | 有精灵和 Draw Call/内存证据时建图集 | **#9 open**；7 个图集（含 M06 矿营、赤盐外港，#1699）。缺前后 Draw Call/内存对照 |
| M8 · Pixel Perfect | 严格像素风下与相机/渲染组合 | **#10 open**；16 PPU / 320×180。视觉验收待审 |
| M9 · Localization | 单一文本权威，多语言验证 | **#11 open**；StringTable 369 个键（首小时与部分 HUD，#1694、#1700）；大量剧情文本仍内联，见[迁移清单](docs/technical/LOCALIZATION_MIGRATION.md) |
| M10 · Memory Profiler | 以复现场景/资源峰值/GC 为证据优化内存 | **#12 closed**；Editor Profiler/GC 多阶段指标，另有 `Rpg.*` 热点标记（#1695）；非玩家机快照 |
| M11 · Build Profiles | 区分 Debug/Test/Release | **#13 closed**；Debug（开发构建）/Test/Release Linux Profiles（#1695）；Release Player 尚未在 CI 构建验证 |
| M12 · Addressables | 仅大型/远程资源管理需求成立后考虑 | 暂缓；保持直接引用 |
| 不列为必修 | DOTS/ECS、HDRP、付费 Asset Store 工具、商业云服务 | 未证明需求的技术暂缓；不新增费用。ORK 版本调整按框架验证规则单独判断 |

**选题原则：** 结合实际玩家收益、当前故障、可独立验收条件选择技术、故事或玩法任务。对正在受测的候选保持 SHA 不变，CI 失败须修复、通过须验收；同时允许推进独立候选。每个增量以同一最终 SHA 的 Unity ORK P0 验收。技术清单不等于一次安装所有包的授权，文档完成也不等于技术卡通过。

## 冻结范围

- 目标是制作成熟好玩的 2D RPG。用户已同意按“归来”主线扩写详细大纲；当前叙事基线见[主文](docs/narrative/STORY_OUTLINE.md)。故事须保留中段真正救回沈砾、后半共同冒险与双向成长，以及能独立成立的地区人物故事。大纲具体细节允许依据后续剧本与试玩改稿。
- 玩法采用区域探索与队伍短回合骨架，具体状态以[玩法基线](docs/gameplay/BASELINE.md)为准；移动/固定阵位、人数、行动预算与排序仍待实验，原型镜头和输入只作工作默认。
- 先前撤销的游戏设定不得从旧提交恢复。主角自定义范围、性别外观、美术尺度、恋爱系统及最终内容时长等未锁定；不得将工作人名地名理解为已完成的游戏资产。
- G1 的 UI 固定使用 UGUI。世界渲染采用 SpriteRenderer / Tilemap。框架职责见 [AGENTS](AGENTS.md)。
- 占位素材标注 `PLACEHOLDER`。需美术复核时标注 `ART_REVIEW_REQUIRED`，并写入问题记录。美术规格随新方向制定。
- 智能体记录设计/迁移影响、证据与可逆决定，依现行产品方向推进；不把例行确认或用户反馈设为开发前提。框架修改在隔离候选中充分验证，实际问题写入[问题记录](production/KNOWN_ISSUES.md)。

当前接力分别维护实现与智能体验证下一步；已验且可合入候选优先交付，无关治理随后。未得到真人反馈不阻止工程验收，也不等于乐趣已被证实。
