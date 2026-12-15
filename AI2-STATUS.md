# AI2 当前状态

> 核对基线：`codex/dev` `1c43f10cd9f5bc83a1ba2f8825be69fbf648d3d2`（2026-12-07）。实时分支、PR 和 CI 以 GitHub 为准；下方 SHA 只说明核对时的事实。2026-12-02 之前的逐条交付记录已压缩为摘要，细节见 git 历史、故事卡和[问题记录](production/KNOWN_ISSUES.md)。

## 现在游戏里有什么

- **主线全章有实现**：S00 白水渡序章、M00 临潮纪念日至 M16 尾声均有 Unity 实现；六条地区支线 ST01–ST06 与五个归来者案件 RC01–RC05 由各自的 Hub 进入。剧情事实由 ORK/Makinom 存档拥有，章节之间按实际行动结算（点名、抚恤、航路、出航准备、营救舱位、M15 刻碑、M16 读回刻字等）。
- **就地演出与 2D 世界**：S00 白水渡（104×64 格夜间渡口）、M00/M01/M02 临潮（96×64 格海港小镇，含白天/黄昏/夜晚）、M03 陆钧旧营（96×64 格滩涂营地）是 Tilemap + URP 2D 光照的真实世界，对话就地进行（底部对话框、右侧选项列）。M05 赤盐外港可步行；M06 矿营与四张大地图（声井、赤盐外港、白水渡、矿营）有流式分块、小地图、传送灯标、营地与地标任务。其余章节主要是 UGUI 剧情界面，统一使用剧情分页器。
- **通用系统**：共享暂停菜单（继续、语言、音效、文字速度、对话记录、返回标题并确认）、存档册与读档、竖屏与超宽屏适配（CanvasScaler Expand，960×540 参考区完整显示）、中英文切换（部分文本已迁入 StringTable，见[本地化迁移](docs/technical/LOCALIZATION_MIGRATION.md)）、Fusion Pixel 像素字体。
- **台词**：S00–M16、ST01–ST06、RC01–RC05 的游戏内台词已改为人物开口，去掉系统说明腔（#1920–#1984）。同一说话人的连续台词合并在一页（#2083）。
- **视觉表现**：2026-12-04 至 12-06 合入了大量 `RpgLive*Overhaul` / `*Director` 像素特效（本基线约有 139 个 `RpgLive*Overhaul.cs`，涵盖战斗命中与技能、港口水面、灯光、天气、标题与菜单框等）。单项特效是否改善体验，只以逐张检查过的截图为准，不以合入数量计为验收。
- **证据边界**：自动化回归与截图检查只证明工程路径与画面布局；真人乐趣、理解与疲劳仍未知（见 [EXP-001](production/KNOWN_ISSUES.md#exp-001)）。

## 长期基线

- **剧情写作基线**：《归来》v1.2，39 份 Markdown（含 29 份单章场景稿），由 [PR #66](https://github.com/jinze909/rpg/pull/66) 入库，交付 SHA `b2f6f7dc560d366bd7801c43a560db9aae84fe1c`。场景稿为“正文 + 实现注记”两层格式，由 `tools/narrative/lint_scripts.py` 校验，裁决见 [OPEN_QUESTIONS](docs/narrative/OPEN_QUESTIONS.md)。写作交付不等于 Unity 实现或体验验收。
- **声井救援（故事 003）**：移动版与固定阵位救援闭环均有同 SHA 工程回归（dev `80174a557cd27b0ba2570db0bfdab1e7a8037e13`，[Run 44141955284](https://github.com/jinze909/rpg/actions/runs/44141955284)）。两种模式的公平策略体验与主观乐趣未验收，见[故事卡](production/stories/003-soundwell-turn-rescue.md)。#2109 合入后，声井试验场只作开发入口。
- **截图证据**：CI 把剧情截图发布到 `refs/story-frames/<分支>`，智能体会话 `git fetch` 后逐张检查（会话内无法下载 artifact）。
- **候选规则**：一个修复 = 一个 `codex/pending/*` 分支 = 一个 PR；不需要用户人工审核或试玩。自动清理规则见 `.github/scripts/pending_cleanup.py`。
