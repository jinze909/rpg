# AI2 当前状态

> **优先级（2026-12-07 用户决定）**：Claude Code 会话（提交带 `Claude-Session:` 尾注）与其他 AI 冲突时以 Claude Code 为准；运行时重构期间冻结 `Soundwell` 目录的文件增删移动。全文见 [AGENTS.md](AGENTS.md#claude-code-precedence-user-decision-2026-12-07-binding-on-every-agent)。

> 核对基线：`codex/dev` `7dde55cfc405ab19552641d94cb3b8f1e19faa48`（#2106，2026-12-07）。实时分支、PR 和 CI 以 GitHub 为准；下方 SHA 只说明核对时的事实。2026-12-02 之前的逐条交付记录已压缩为摘要，细节见 git 历史、故事卡和[问题记录](production/KNOWN_ISSUES.md)。

## 现在游戏里有什么

- **主线全章有实现**：S00 白水渡序章、M00 临潮纪念日至 M16 尾声均有 Unity 实现；六条地区支线 ST01–ST06 与五个归来者案件 RC01–RC05 由各自的 Hub 进入。剧情事实由 ORK/Makinom 存档拥有，章节之间按实际行动结算（点名、抚恤、航路、出航准备、营救舱位、M15 刻碑、M16 读回刻字等）。
- **就地演出与 2D 世界**：S00 白水渡（104×64 格夜间渡口）、M00/M01/M02 临潮（96×64 格海港小镇，含白天/黄昏/夜晚）、M03 陆钧旧营（96×64 格滩涂营地）是 Tilemap + URP 2D 光照的真实世界，对话就地进行（底部对话框、右侧选项列）。M05 赤盐外港可步行；M06 矿营与四张大地图（声井、赤盐外港、白水渡、矿营）有流式分块、小地图、传送灯标、营地与地标任务。其余章节主要是 UGUI 剧情界面，统一使用剧情分页器。
- **通用系统**：共享暂停菜单（继续、语言、音效、文字速度、对话记录、返回标题并确认）、存档册与读档、竖屏与超宽屏适配（CanvasScaler Expand，960×540 参考区完整显示）、中英文切换（部分文本已迁入 StringTable，见[本地化迁移](docs/technical/LOCALIZATION_MIGRATION.md)）、Fusion Pixel 像素字体。
- **台词**：S00–M16、ST01–ST06、RC01–RC05 的游戏内台词已改为人物开口，去掉系统说明腔（#1920–#1984）。同一说话人的连续台词合并在一页（#2083）。
- **视觉表现**：2026-12-04 至 12-06 合入了大量 `RpgLive*Overhaul` / `*Director` 像素特效（本基线约有 138 个 `RpgLive*Overhaul.cs`，涵盖战斗命中与技能、港口水面、灯光、天气、标题与菜单框等）。单项特效是否改善体验，只以逐张检查过的截图为准，不以合入数量计为验收。
- **证据边界**：自动化回归与截图检查只证明工程路径与画面布局；真人乐趣、理解与疲劳仍未知（见 [EXP-001](production/KNOWN_ISSUES.md#exp-001)）。

## 最近合入（2026-12-06 至 12-07）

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
| [#2109](https://github.com/jinze909/rpg/pull/2109) | `codex/pending/title-hide-dev-trial` | 标题清理：玩家标题只留「开始故事」与设置；试验场只能经开发入口进入（编辑器内，或独立构建带精确参数 `-rpg-dev-trial`）；修复标题上被误挂的火星和烟团。随 PR 新增 TITLE-001，记录三项后续 | `72770763` 同 SHA Unity ORK P0 运行中 |
| [#2107](https://github.com/jinze909/rpg/pull/2107) | `codex/pending/m14-final-census-recheck` | M14 最终结算前重新核对平民人数 | 运行中 |
| [#2108](https://github.com/jinze909/rpg/pull/2108) | `codex/pending/m13-retired-departure-write-guard` | 已退场的 M13 出发会话不再写入 | 运行中 |
| [#2110](https://github.com/jinze909/rpg/pull/2110) | `codex/pending/m16-ending-voyage-ack-guard` | M16 结尾确认防止在航程已退场时写入 | 运行中 |
| [#2103](https://github.com/jinze909/rpg/pull/2103) | `codex/pending/live-combat-violet-lightning-arc-overhaul` | 战斗紫电链特效（Phase 138） | 同 SHA 通过，待合入 |

只认同一最终 SHA 的 “Unity ORK P0”；分支名、PR 状态或旧 SHA 的绿色都不算。

## 计划中、未合入

1. **运行时全量重构**（计划中，未合入；分支 `codex/pending/rename-runtime-namespace`，脚本 `tools/refactor/rename_runtime.py`）：
   - 代码从平铺的 `Assets/Game/Soundwell/` 改为 `Assets/Game/Runtime/{Core, UI, World, Combat, Presentation/Live|Directors, Story/S00|Main/Mxx|Regional|Campaign|Shared/FogSea, Sandbox/EchoWellTrial}`。
   - 命名空间改为 `Rpg.Runtime`；通用类加 `Rpg` 前缀；Soundwell 改名为 EchoWell（中文“声井”不变）。
   - 存档键改为 `rpg.settings.*` / `rpg.story.*` / `rpg.world.*` / `rpg.trial.echo-well.*`；CI 标记改为 `RPG_*`。
   - 一个原子 PR，用同 SHA Unity ORK P0 验收。重构合入前，文档里的 `Soundwell` 路径和类名保持原样，由该 PR 的脚本统一处理。
2. **重构之后**：白水渡开场做成单人教学战斗（3 个 ORK 敌人；攻击、盾、拉缆绳按回合逐个解锁；设计依据见[战斗目标化设计](docs/gameplay/COMBAT_LOCKBREAK_AND_OBJECTIVES.md)第 2 节）；随后做战斗 UI 现代化（状态卡、血条、命令栏，遵守 AGENTS 的视觉与 UI 验收要求）。
3. **其他待办**：
   - 镜湾的英文统一为 Jingwan（目前仍有少量 “Mirror Bay”，如 `M02HarborDesk.cs` 与 `tools/localization/strings/m00_rollcall_meeting.json`）。
   - 放宽场景稿舞台说明的冒号位置（`tools/narrative/lint_scripts.py`）。
   - 中文避头尾（剧情分页换行）。
   - M02 页码遮挡对话最后一行。
   - STORY-VOICE-001（见[问题记录](production/KNOWN_ISSUES.md)）：M12/M14 台词假设按标准路径在场的人物；M14 阿鸢高风险时刻有三个按钮，而剧本只有两种结果，第三个（“喊他撤回”）去留**需用户决定**。
   - TITLE-001 后续三项（随 #2109 登记）：32:9 下补左右导航；清理 `ShouldRefreshBindingPrompt` 等遗留代码与名不副实的测试名；修正烟源重复登记。

## 下一步

- **实现下一步**：先让 #2109 和上表候选按各自同 SHA CI 结果交付或修复；然后开运行时重构的原子 PR；之后做白水渡单人教学战斗。
- **智能体验证下一步**：#2109 合入前逐张检查 `entry-title-16x9` / `entry-title-portrait` / `entry-title-32x9`；#2077 的 `m02-*-on-location*` 截图尚无逐张检查记录，需补查门、建筑、角色与文字是否被遮挡；重构 PR 需核对存档键迁移与旧存档兼容。

## 长期基线

- **剧情写作基线**：《归来》v1.2，39 份 Markdown（含 29 份单章场景稿），由 [PR #66](https://github.com/jinze909/rpg/pull/66) 入库，交付 SHA `b2f6f7dc560d366bd7801c43a560db9aae84fe1c`。场景稿为“正文 + 实现注记”两层格式，由 `tools/narrative/lint_scripts.py` 校验，裁决见 [OPEN_QUESTIONS](docs/narrative/OPEN_QUESTIONS.md)。写作交付不等于 Unity 实现或体验验收。
- **声井救援（故事 003）**：移动版与固定阵位救援闭环均有同 SHA 工程回归（dev `80174a557cd27b0ba2570db0bfdab1e7a8037e13`，[Run 44141955284](https://github.com/jinze909/rpg/actions/runs/44141955284)）。两种模式的公平策略体验与主观乐趣未验收，见[故事卡](production/stories/003-soundwell-turn-rescue.md)。#2109 合入后，声井试验场只作开发入口。
- **截图证据**：CI 把剧情截图发布到 `refs/story-frames/<分支>`，智能体会话 `git fetch` 后逐张检查（会话内无法下载 artifact）。
- **候选规则**：一个修复 = 一个 `codex/pending/*` 分支 = 一个 PR；不需要用户人工审核或试玩。详见[工作室流程](production/workflow.md#候选分支清理)。
