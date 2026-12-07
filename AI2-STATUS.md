# AI2 当前状态

> **优先级（2026-12-07 用户决定）**：Claude Code 会话（提交带 `Claude-Session:` 尾注）与其他 AI 冲突时以 Claude Code 为准。全文见 [AGENTS.md](AGENTS.md#claude-code-precedence-user-decision-2026-12-07-binding-on-every-agent)。

> 核对基线：`codex/dev` `1c43f10cd9f5bc83a1ba2f8825be69fbf648d3d2`（2026-12-07）。实时分支、PR 和 CI 以 GitHub 为准；下方 SHA 只说明核对时的事实。2026-12-02 之前的逐条交付记录已压缩为摘要，细节见 git 历史、故事卡和[问题记录](production/KNOWN_ISSUES.md)。

## 现在游戏里有什么

- **主线全章有实现**：S00 白水渡序章、M00 临潮纪念日至 M16 尾声均有 Unity 实现；六条地区支线 ST01–ST06 与五个归来者案件 RC01–RC05 由各自的 Hub 进入。剧情事实由 ORK/Makinom 存档拥有，章节之间按实际行动结算（点名、抚恤、航路、出航准备、营救舱位、M15 刻碑、M16 读回刻字等）。
- **就地演出与 2D 世界**：S00 白水渡（104×64 格夜间渡口）、M00/M01/M02 临潮（96×64 格海港小镇，含白天/黄昏/夜晚）、M03 陆钧旧营（96×64 格滩涂营地）是 Tilemap + URP 2D 光照的真实世界，对话就地进行（底部对话框、右侧选项列）。M05 赤盐外港可步行；M06 矿营与四张大地图（声井、赤盐外港、白水渡、矿营）有流式分块、小地图、传送灯标、营地与地标任务。其余章节主要是 UGUI 剧情界面，统一使用剧情分页器。
- **通用系统**：共享暂停菜单（继续、语言、音效、文字速度、对话记录、返回标题并确认）、存档册与读档、竖屏与超宽屏适配（CanvasScaler Expand，960×540 参考区完整显示）、中英文切换（部分文本已迁入 StringTable，见[本地化迁移](docs/technical/LOCALIZATION_MIGRATION.md)）、Fusion Pixel 像素字体。
- **台词**：S00–M16、ST01–ST06、RC01–RC05 的游戏内台词已改为人物开口，去掉系统说明腔（#1920–#1984）。同一说话人的连续台词合并在一页（#2083）。
- **视觉表现**：2026-12-04 至 12-06 合入了大量 `RpgLive*Overhaul` / `*Director` 像素特效（本基线约有 139 个 `RpgLive*Overhaul.cs`，涵盖战斗命中与技能、港口水面、灯光、天气、标题与菜单框等）。单项特效是否改善体验，只以逐张检查过的截图为准，不以合入数量计为验收。
- **证据边界**：自动化回归与截图检查只证明工程路径与画面布局；真人乐趣、理解与疲劳仍未知（见 [EXP-001](production/KNOWN_ISSUES.md#exp-001)）。

## 最近合入（2026-12-06 至 12-07）

- **#2115** 运行时全量重构（`1c43f10c`，同 SHA [Run 47926212254](https://github.com/jinze909/rpg/actions/runs/47926212254)，3112 项测试通过）：代码从平铺的 `Assets/Game/Soundwell/` 改为 `Assets/Game/Runtime/{Core, UI, World, Combat, Presentation/Live|Directors, Story/S00|Main/Mxx|Regional|Campaign|Shared/FogSea, Sandbox/EchoWellTrial}`，命名空间 `Rpg.Runtime`，通用类加 `Rpg` 前缀，声井英文名改为 Echo Well（中文不变），存档键改为 `rpg.settings.*` / `rpg.story.*` / `rpg.world.*` / `rpg.trial.*` / `rpg.combat.*`，CI 标记改为 `RPG_*`。旧分支用 `python3 tools/refactor/rename_runtime.py --migrate` 迁移（见 `tools/refactor/README.md`）。截图与改名前逐张对照，只有几像素的镜头偏移和动画相位差异；`trial/14-localized-zh-Hans` 的按钮金边随测试顺序变化，记为 [TEST-ORDER-001](production/KNOWN_ISSUES.md#test-order-001--截图随测试顺序变化2026-12-07)。
- **#2142** 标题可见时探索特效（叶子、花瓣、萤火虫、海鸟、路灯、暗角等）不再绑定或绘制（`5a6eb03c`，同 SHA [Run 47919932443](https://github.com/jinze909/rpg/actions/runs/47919932443)）；新增断言：三种比例下世界渲染器不得与标题按钮相交。
- **#2109** 标题清理（`3b422330`，同 SHA [Run 47762024681](https://github.com/jinze909/rpg/actions/runs/47762024681) 通过）：玩家标题只留「开始故事」与设置；试验场只能经开发入口进入（编辑器内，或独立构建带精确参数 `-rpg-dev-trial`）；标题上被误挂的火星和烟团已修复。其截图仍有探索特效压在按钮上，由 #2142 继续修。
- **#2128** 32:9 标题改为两列导航（TITLE-001 第一项）；**#2118**、**#2127** 生成的火星不再被登记为烟源、道具消失时回收烟源（TITLE-001 第三项）。
- **#2108** 已退场的 M13 出发会话不再写入（`692fba6a`）；**#2110** M16 结尾确认在航程退场后不再写入（`7764e207`）。
- 2026-12-07 另有一批特效合入：Phase 140–142 新特效（#2112–#2114），以及约二十项特效锚点生命周期加固（#2117–#2134 等）。
- **#2107** M14 最终结算前重新核对平民人数（`21af1db3`）。
- **#2103** 战斗紫电链特效（Phase 138，`00794c9e`）。
- **#2080** 终章结果页验收记录（`995d73cd`）：STORY-VOICE-002 已修复并验收。M15 刻碑结果页停到玩家点“继续”（#2053），M16 尾声可读完再关闭（#1994），M16 石碑读回 M15 实际刻字（#2062）。
- **#2083** 同一说话人的连续台词留在同一页（`f5ff80bc`，dev [Run 47728476021](https://github.com/jinze909/rpg/actions/runs/47728476021) 通过）。
- **#2084** M13 出航前同伴在海图桌各自说话（`6195323c`，dev [Run 47730682693](https://github.com/jinze909/rpg/actions/runs/47730682693) 通过）；#2088 欧林承认营救安排尚未完成（`66a0aa3b`，dev [Run 47737872730](https://github.com/jinze909/rpg/actions/runs/47737872730) 通过）。
- **#2077** M02 取景断言覆盖会谈的门与建筑本身（`79843041`，候选同 SHA [Run 47740743447](https://github.com/jinze909/rpg/actions/runs/47740743447) 通过）。
- **#2068** M04→M05 步行外港的首次靠岸与存档恢复回归（`fc07d16b`）。
- **#2078** dev 的 Unity ORK P0 改走独立 v3 并发组（`099f16bd`）。此后 dev Run 已实际创建 evidence/bootstrap 作业并通过，见 [CI 说明](docs/unity-p0-ci.md)。
- **#2100** 独立构建随附第三方字体声明（`f435870b`）；#2098 M02 前几页不再显示空的选项底板；#2106 M12 林素证词在披露前保持可选（`7dde55cf`，dev Run 排队中）。

## 进行中的候选（核对时）

| PR | 分支 | 内容 | CI |
| --- | --- | --- | --- |
| [#2111](https://github.com/jinze909/rpg/pull/2111) | `codex/pending/docs-refresh` | 本次文档更新与 Claude Code 优先级 | 同 SHA CI 待跑 |
| [#2144](https://github.com/jinze909/rpg/pull/2144) | `codex/pending/ci-supersede-stale-dev` | dev 的过时 Unity 运行让位给包含它的更新推送；合入 dev 首选快进 | 同 SHA CI 待跑（需先同步重构后的 dev） |
| [#2140](https://github.com/jinze909/rpg/pull/2140)、[#2141](https://github.com/jinze909/rpg/pull/2141) | 其他 AI | M12 保密承诺后果说明、M14 平民通行旁白 | 见各 PR |

只认同一最终 SHA 的 “Unity ORK P0”；分支名、PR 状态或旧 SHA 的绿色都不算。

## 计划中、未合入

1. **白水渡单人教学战斗**（进行中）：主角 10 HP 对 3 个 ORK 敌人（各 5 HP），攻击、举盾、稳缆按回合解锁；敌人意图提前预告，预告与结算走同一规则函数。数值已用穷举模拟器验证：只按攻击 81 种打法全输；不用举盾或不用稳缆都赢不了；新行动在解锁回合都安全；“从本回合开头重试”下无死局；正解 7 回合。晃缆伤害等于主角满血（预告明示），被打中即重试本回合。这与[战斗目标化设计](docs/gameplay/COMBAT_LOCKBREAK_AND_OBJECTIVES.md)第 2 节（缆绳由沈砾负责）不同；乐趣仍是未知。分三个 PR：ORK 多敌人桥接 → 教学机制与数据 → 战斗 UI。随后做战斗 UI 现代化（状态卡、血条、命令栏，遵守 AGENTS 的视觉与 UI 验收要求）。
2. **其他待办**：
   - 镜湾的英文统一为 Jingwan（目前仍有少量 “Mirror Bay”，如 `M02HarborDesk.cs` 与 `tools/localization/strings/m00_rollcall_meeting.json`）。
   - 中文避头尾（剧情分页换行）。
   - M02 页码遮挡对话最后一行。
   - STORY-VOICE-001（见[问题记录](production/KNOWN_ISSUES.md)）：M12/M14 台词假设按标准路径在场的人物；M14 阿鸢高风险时刻有三个按钮，而剧本只有两种结果，第三个（“喊他撤回”）去留**需用户决定**。
   - TITLE-001 剩余一项：清理 `ShouldRefreshBindingPrompt` 等遗留代码与名不副实的测试名（32:9 导航已由 #2128、烟源重复登记已由 #2118/#2127 完成）。

## 下一步

- **实现下一步**：#2111、#2144 同步重构后的 dev 并按同 SHA CI 交付；教学战斗 PR1（`codex/pending/s00-ork-multi-enemy`：ORK 多敌人桥接，修掉“首个敌人先倒下就卡死”）验收后接 PR2、PR3。
- **智能体验证下一步**：#2144 合入后核对头几个 dev 运行确实按包含关系让位并记录；PR1 按 qa-lead 清单核对同 SHA 结果（主角先手、单个敌人独立倒下、停止后无 ORK 残留）；#2077 的 `m02-*-on-location*` 截图尚无逐张检查记录，需补查门、建筑、角色与文字是否被遮挡；

## 长期基线

- **剧情写作基线**：《归来》v1.2，39 份 Markdown（含 29 份单章场景稿），由 [PR #66](https://github.com/jinze909/rpg/pull/66) 入库，交付 SHA `b2f6f7dc560d366bd7801c43a560db9aae84fe1c`。场景稿为“正文 + 实现注记”两层格式，由 `tools/narrative/lint_scripts.py` 校验，裁决见 [OPEN_QUESTIONS](docs/narrative/OPEN_QUESTIONS.md)。写作交付不等于 Unity 实现或体验验收。
- **声井救援（故事 003）**：移动版与固定阵位救援闭环均有同 SHA 工程回归（dev `80174a557cd27b0ba2570db0bfdab1e7a8037e13`，[Run 44141955284](https://github.com/jinze909/rpg/actions/runs/44141955284)）。两种模式的公平策略体验与主观乐趣未验收，见[故事卡](production/stories/003-soundwell-turn-rescue.md)。#2109 合入后，声井试验场只作开发入口。
- **截图证据**：CI 把剧情截图发布到 `refs/story-frames/<分支>`，智能体会话 `git fetch` 后逐张检查（会话内无法下载 artifact）。
- **候选规则**：一个修复 = 一个 `codex/pending/*` 分支 = 一个 PR；不需要用户人工审核或试玩。详见[工作室流程](production/workflow.md#候选分支清理)。
