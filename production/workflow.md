# 工作室开发流程

本流程适配自 [Claude Code Game Studios](https://github.com/Donchitos/Claude-Code-Game-Studios/tree/05ad7c8a5b8aa2aa86bbd3439ae7cf7295cac418) 的角色分层、任务开发、证据验收与接力做法。保留 [MIT 许可](../docs/CLAUDE_CODE_GAME_STUDIOS_LICENSE.txt)。以本仓库的 [18 个角色](team.md) 和 [冻结范围](../BACKLOG.md#冻结范围) 为准。

ChatGPT 从 [对话入口](../CHATGPT.md) 开始，Codex 从 `AGENTS.md` 开始，Claude Code 可用 `/dev-story [story-path]` 和 `/story-done [story-path]`。三个入口共用同一套角色、任务与证据。

## 现代化候选与零费用验收门槛

执行现代 Unity 技术迁移前，先读 [现代 2D RPG 工作室技术基线](../docs/technical/MODERN_2D_RPG_STACK.md)。2026-11-11 用户授权充分验证后修改框架及配置，旧的 ORK/Makinom 全面冻结已撤销。UGUI、单一 RPG 权威和零新增费用继续保留。不能执行的付费/许可方案记录阻塞，采用授权范围内的替代方案。

迁移必须是有玩家/维护收益的单项增量，不得在一个候选中同时换渲染、输入、摄像机与动画，也不能叠加到 CI 失败的其他候选上。Producer 与 technical-director 先列现状 SHA、成本、兼容版本和回滚路径；lead-programmer 审查 `manifest.json`、锁文件、场景和 `.meta`；qa-lead 逐项验证 Unity 编译、ORK 状态、UGUI、Bootstrap/声井重载、相机截图、键鼠/手柄等被影响路径。只接受同一最终 SHA 的真实结果。纯文档路线图不触发安装或“已升级”状态。

## 框架修改与验证

ORK 3.22.0 / Makinom 2.21.0 是当前可复现基线，不是只读边界。游戏配置、技能、菜单、项目数据和必要的框架源码/DLL/设置均允许在独立候选修改；充分验证后合入，无需再逐次请用户批准。

1. 记录具体需求或复现问题、原始 SHA、受影响资产/API/存档与回退提交。优先最小改动，但不因文件属于框架就拒绝处理。
2. 编辑器或公开 API 生成序列化数据；保留 GUID 引用和 `.meta`。源码替换 DLL 时避免重复类型。厂商字节/版本改变时保留原包清单与明确补丁来源，更新可审查的目标完整性校验，不能通过关闭检查掩盖差异。
3. 最终干净 SHA 运行 Unity 导入编译、两次启动、受影响的战斗/交互/UGUI/输入/重载和实际构建；影响存档时检查持久化恢复与兼容性。验证修改前的故障与修改后的结果，记录命令、Run、产物、剩余限制与回退办法。
4. 验证失败则修复或回退，未解决阻断不合入。费用、许可、凭据和仓库可见性仍遵循现行边界，不因本授权自动变化。

## 自主验证与问题记录

不要求用户试玩、人工评审媒体、操作工具或在 GitHub 写反馈。智能体承担已有能力可完成的运行、输入、画面/音频产物和玩家路径检查，发现问题写入 [问题记录](KNOWN_ISSUES.md)，链接受测 SHA/Run、复现、影响与下一行动。缺证据和已确认缺陷分别标记；不可执行的检查记录限制，继续独立工作。

工程完成不依赖真人反馈；主观乐趣、陌生玩家理解等没有实测时保持未知，不用 AI 模拟或自动通关冒充真人结论。用户自愿提供反馈时由智能体归档。现有引兽护送可直接检查，不以完成全部战斗为前置。提示前后表现分别解释，不把明确答案提示下的通关当自主发现。

## Prepare · 选任务

1. Producer 确认实时 `codex/dev` HEAD，读取 [AI2-STATUS](../AI2-STATUS.md)、[BACKLOG](../BACKLOG.md) 和相关 CI。
2. 选一个可验收的增量。记录目标、依赖、改动边界和验收办法。涉及体验或范围时用 creative-director，涉及架构、构建或 CI 时用 technical-director。QA lead 在动手前确定要收集的证据。
3. 具备条件时实际修改并提交可验证的代码/测试/资源增量；某个 CI queued/in_progress 时，可以另选真正独立、不与开着的 PR 重复的工作（见[下方规则](#候选分支清理)），但不要求每轮都新开候选。缺少必需工具时列出具体阻塞。

### 合入顺序与工作量

已绿、满足验收且可安全合入的候选先完成交付，无关治理文档/清理配置随后处理，减少同一补丁因 dev 前移重复整合。独立工作可继续；不从 CI 启动就冻结 dev、不固定并行候选数量。紧急修复和用户立即生效的规则可打断。保留现有综合测试，新增真实行为时按需提取断言，不另设全面测试重构里程碑。

## Implement · 实现

1. 按 [角色表](team.md) 选择专家和负责人。执行者实际可调用子代理时，按 [AGENTS 的强制委派规则](../AGENTS.md#mandatory-subagent-capable-studio-workflow) 把实现、lead-programmer 审查和 qa-lead 验证交给真实的子代理；无法委派时依次完成并如实记录。优先使用 ORK 数据、Makinom Schematics 和 Unity 2D 原生表现层，并保留序列化引用与 `.meta`。
2. 涉及画面时由 art-director 判断是否标注 `ART_REVIEW_REQUIRED`。性能指标由 performance-analyst 解释趋势，保留采集条件和比较基线。
3. Lead-programmer 在每次提交前审查实际差异。能使用 Git 时运行 `git diff --check` 与 `git diff --cached --check`。通过 GitHub 对话写入时，审查基线和完整变更文件，重新确认远端 HEAD 后快进发布。

## Verify · 证据

| 变更类型 | 所需证据 |
| --- | --- |
| Unity 代码、场景、程序集或项目数据 | 锁定版本的 Unity 导入与编译。运行行为变化时验证受影响的玩家路径。 |
| 战斗、移动、交互、存档 | 相关 EditMode 或 PlayMode 测试，或可复现的运行验证。 |
| HUD、菜单、美术与动画 | Play Mode 观察，附相关状态截图或录屏；CI 截图发布在 `refs/story-frames/<分支>`，`git fetch` 后逐张检查标题重叠、按钮遮挡与字形。涉及输入时验证相应键鼠与手柄路径。 |
| P0-b 冒烟、P2 原型验收 | 记录脚本入口、实际结果、日志或 artifact。性能数据附环境和采集条件。 |
| 流程或文档 | 检查配置格式、引用与实际读写路径，在客户端可用时验证入口。 |

### 同 SHA 验收

候选的必需检查是同一最终 SHA 上的 “Unity ORK P0” 工作流。同一最终 SHA 的可信干净验证，只有模式、工作流、环境配置、平台及必需验收范围一致且产物有效可读取时才复用，记录原 Run 与结论。缺失、失效或不一致则正常补跑；prepare 绿色不算 verify。分支特有检查仍执行。显式手动验证不走复用。实现见 [CI 说明](../docs/unity-p0-ci.md)，不通过放宽断言节省运行。

- 每条证据记录所测的完整提交 SHA、检查命令或可复现操作步骤、结果和可追溯链接。CI 按运行的提交 SHA 关联，只有分支名、PR 状态或旧提交的通过结果不能证明当前候选已通过。
- QA lead 分别标记通过、失败、运行中、受阻或未运行。全部必需证据针对同一个候选 SHA 且通过后，才将该候选的故事标为完成。未验收的实现可保留待验证状态。
- 同 SHA 证据和 `green/*` 标签要求该运行的 `bootstrap` 作业成功，或有效的证据复用；只有运行整体是绿色（例如 superseded 运行）不算。
- 验证可发生在发布候选之后。允许另提交纯状态记录，明确记录已验证的候选 SHA。状态提交自身不继承该 SHA 的绿色状态。候选实现改动后重新验证。`green/*` 标签只指向对应的已验证 SHA。

## Handoff · 接力

Producer 更新 `AI2-STATUS.md` 和 `BACKLOG.md` 中发生变化的状态，注明测试 SHA、证据、问题链接、实现下一步和智能体验证下一步。常规提交和已验候选合入已获授权，确认远端分支指向本轮提交并附证据。每次合入核对故事/阶段实际状态；当前摘要不堆历史，历史留在对应记录，保持 [长期基线](session-state/active.md) 简明。

### 合入 dev 的方式（2026-12-07）

1. **首选快进。** 候选已包含最新 dev，且 Unity ORK P0 在该候选 HEAD 上通过时，让 dev 指向**完全相同的 SHA**：`git push origin <候选SHA>:codex/dev`，或 REST `PATCH /repos/jinze909/rpg/git/refs/heads/codex/dev`，body `{"sha":"<候选SHA>","force":false}`。非快进会被拒绝；GitHub 随后自动把 PR 标为已合并。由 push 触发的候选验证可被 dev 运行复用，dev 运行约 1 分钟结束。
2. **dev 已前进。** 把最新 dev 合并进候选。合并若带进 Unity 路径的改动，推送会自动触发验证；若只带进路径过滤之外的文件（文档、叙事工具等），推送不会触发 Unity，就对候选手动 dispatch verify。通过后再快进。验证期间 dev 若又前进，不必再循环：直接用 merge commit 合入（REST `PUT .../pulls/<n>/merge`，`merge_method=merge`），由 dev 运行做集成检查。手动 dispatch 的验证不能被 dev 复用（复用只接受 push 运行），所以这时快进后的 dev 运行仍会完整跑 Unity，除非被更新的推送覆盖。
3. **不用 squash、rebase 或 cherry-pick。** 它们丢掉已验证的候选提交，dev 运行既不能复用证据，也难以对应到候选。
4. **dev 过时运行让位。** dev 的每次推送都排队（`queue: max`，不取消）。运行开跑时，若已有更新的 dev 推送运行（排队中、运行中，或已以 success/failure 结束）且其提交包含本提交，本运行记为 superseded 并跳过 Unity（`tools/supersede_dev_run.py`），dev 通道始终测试最新提交。superseded 运行整体显示为绿色，但**不是其自身 SHA 的证据**；需要单独定位某个旧提交时，对它手动 dispatch verify。若作为覆盖的那个运行后来被取消，对 dev HEAD 手动 dispatch verify。

### CI 排队/运行时可以继续独立开发（2026-11-30 修订）

排队或运行中的 CI 只冻结**该候选的被测 SHA**，不冻结仓库。对已有候选：当前 HEAD 失败就修复并更新同一个 PR；旧 SHA 失败而修复已在排队，就等新结果；同最终 SHA 全部通过就安全交付并关闭 PR。

等待期间**可以**从最新 dev 开始另一个真正独立、有价值、不与其他开着的 PR 重复的增量；**不要求每轮都产出新候选**。没有这样的工作时，如实汇报状态结束本轮。禁止为显得有产出而开分支或 PR、写空提交、重复触发 CI 或改动调度。

### 任务选择：现代化与故事无固定优先级

用户 2026-11-10 已撤销 M1–M11 高于故事 003、玩法和剧情的强制优先顺序。Producer 根据实时 `codex/dev`、现有候选/CI、玩家价值、缺陷风险与真实前置依赖选择下一项可独立验收增量；M 编号只是技术索引，不是全局强制队列。正在受测的候选必须保持 SHA 不变；可同时推进与该结果无依赖的故事或技术增量。真实失败应在相关候选内修复并验证，不能为了更换选题绕过测试或错误地宣称验收通过。

### 候选分支清理

**2026-11-30 用户决定，强制，覆盖此前所有清理措辞。** 起因：此前每次 dev 前移都新开一个“verified … post-X”副本 PR，源 PR 从不关闭，清理又要求“没有开放 PR”才删分支，结果一天堆出上百个 PR、两百多个分支。

**一、一个修复只有一个分支、一个 PR。**
1. 新建 `codex/pending/<故事或领域>-<具体增量>` 之前，先列出开着的 PR；已有同一修复或改动同一批文件的 PR，就续用它。
2. 分支推送后立即开 PR，标题写玩家能看懂的变化。不留没有 PR 的候选分支。
3. dev 前移时，在原分支上合并最新 dev，更新同一个 PR，重新跑一次该 PR 的 CI。**禁止开“verified … on X baseline”“post-X”“integrate verified …”式的副本 PR。** 被测 SHA 在 CI 运行期间不动，CI 结束后再更新。
4. 不设同时开着的 PR 数量上限（用户决定），但同一修复不允许有第二个 PR。

**二、交付即关闭。**
1. 候选内容以任何方式进入 `codex/dev`（快进、合并或直接提交）后，**本轮内关闭源 PR**，评论写明 dev 提交的完整 SHA。
2. 同一修复较旧的 PR、被这次交付取代的 PR，一并关闭并注明原因。
3. 已关闭 PR 的分支不再接受提交；后续工作从最新 dev 新开分支和 PR。
4. 交付报告列出本轮关闭的 PR 编号。不需要全量盘点分支。

**三、自动清理（[close-merged-pending.yml](../.github/workflows/close-merged-pending.yml)）。** 每次 `codex/dev` 被推送、PR 关闭时运行，也可手动运行（可选只预演）。它只处理 `codex/pending/*`，从不碰 `main`、`codex/dev` 和其他分支：
1. **已交付**：开着的 PR，改动的每个文件在 dev 当前版本或 dev 历史中出现过完全相同的内容，且 30 分钟内没有更新 → 关闭 PR，留言说明，删除分支。
2. **闲置**：开着的 PR 超过 72 小时没有更新 → 关闭 PR，留言说明，删除分支。需要时可以从 PR 页面恢复分支、重新打开。任一提交带 Claude Code 会话尾注（整行 `Claude-Session: https://claude.ai/code/session_<id>`）的 PR 不因闲置关闭；提交列表读取失败或可能被截断（超过 250 个）时也保留。
3. **已关闭 PR 的分支**：PR 已关闭或已合并，分支仍在 → 删除分支（提交仍保留在 PR 里）。
4. **没有 PR 的分支**：最后提交超过 48 小时 → 先打 `archive/<分支名>` 标签保存，再删除分支。
5. 每一项都写进 Actions 运行摘要。

注：第 2 条的豁免来自 [AGENTS 的 Claude Code 优先级](../AGENTS.md#claude-code-precedence-user-decision-2026-12-07-binding-on-every-agent)。第 1 条（已交付）对 Claude Code 的 PR 照常适用。非优先方把 Claude Code PR 的内容合进 dev 时，不关闭该 PR，由 Claude Code 会话自己关闭。

**四、限制。** ChatGPT 的 GitHub 连接不能直接删除分支，所以删除交给上面的工作流；关闭 PR 是本轮执行者（ChatGPT、Claude Code 或 Codex）的责任。`GITHUB_TOKEN` 的推送不会触发工作流，但 PR 关闭事件和手动运行可以。不改动任何调度，不申请新的凭据。
