# Unity / ORK 的 GitHub Actions 验收

本页描述现有流水线；实时运行以具体候选 SHA/Run 为准，不沿用早期网络或初始化阻塞。

## 队列隔离（2026-12-06，#2078）

工作流名称为 “Unity ORK P0”；候选与 dev 只认同一最终 SHA 上这个工作流的结果。

2026-12-06 旧的 `codex/dev` v2 并发组严重积压：[Run 47477942562](https://github.com/jinze909/rpg/actions/runs/47477942562) 排队约 42 小时 50 分才启动（随后成功，`78183c34` 2,595/2,595 EditMode 通过），同期有大批 dev Run 停在 pending 或在创建作业前失败（0 个作业的失败不是测试失败，也不能当验收证据）。

#2078（`099f16bd`）只把 `refs/heads/codex/dev` 切到独立的 v3 并发组，保留 Windows 分组；`codex/pending/*` 候选仍用原 v2 分支队列。没有取消、删除或改写旧运行。合入后已确认生效：`099f16bd` 的 [Run 47721210757](https://github.com/jinze909/rpg/actions/runs/47721210757) 及之后的 dev Run（如 `f5ff80bc` 的 [Run 47728476021](https://github.com/jinze909/rpg/actions/runs/47728476021)：evidence、bootstrap、story-frames 成功）实际创建作业并通过。dev 推送密集时 v3 组里仍会有多个 Run 排队，按各自 SHA 等待结果。

## 准备与验证

[主工作流](../.github/workflows/unity-p0.yml)对 dev 和 pending 的实现/配置/CI相关路径运行；按分支分组，不把无关候选挤进全仓唯一 pending 槽。保留 workflow_dispatch 显式检查。

[Editor 工作流](../.github/workflows/unity-p0-editor.yml)固定 Unity 6000.6.8f1、GameCI CLI、镜像 digest 和依赖，使用干净检出，不将 Library 缓存当证据。

- `prepare`：在可审查候选中由 Unity 保存配置/资产/包锁，产物最多为 `prepared-candidate`。需要回写时 publish 以受控写权限写回原候选，随后显式检出最终 SHA 执行 verify；不依赖 Token push 自动再触发。
- `verify`：要求已提交配置存在，真实导入、编译、两次 Play、受影响故事测试与独立 batch 成功。收集器检查候选实际声明的必需测试、标记、退出码、画面/构建等产物及干净源文件状态，结果为 `passed-clean-candidate` 才可验收。
- `story-frames`：verify 模式的 bootstrap 成功后，把 `p0/story/*.png` 与 `p0/soundwell/*.png` 截图发布到隐藏引用 `refs/story-frames/<分支>`（每次运行覆盖，`SOURCE_SHA` 记录来源提交）。智能体会话无法下载 artifact，用 `git fetch origin refs/story-frames/<分支>` 取回后逐张检查。
- `windows` 由 Actions 手动触发。使用相同版本的 Unity Windows Build Support 交叉构建 Windows64 Mono Player，检查可执行文件和运行库。报告对应所选提交，Windows 设备上的启动另行验证。
- `prepare` 成功、分支绿色或旧 SHA 结果均不替代最终 SHA 的验证。测试直接扣HP只证明结算后的逻辑，不能代替玩家 Attack/选目标。

## 精确证据复用

dev push 的首次运行（`GITHUB_RUN_ATTEMPT == 1`）若与成功候选具有完全相同的最终 SHA、明确 verify 模式及同等执行条件，可用[证据复用检查](../tools/reuse_unity_evidence.py)验证仍可读取的可信 artifact，记录原始 Run 并跳过重复 Unity 执行。不得仅看 artifact 名称或绿色状态；证据不完整、过期、配置不一致或查询失败时回退正常 Unity。

在复用检查之前，dev push 的首次运行先做[过时检查](../tools/supersede_dev_run.py)：若已有编号更大、仍在排队或运行、或以 success/failure 结束的 dev push 运行，且其提交包含本提交（compare 为 ahead、behind_by 为 0），本运行记为 superseded、写入通知并跳过 Unity。手动触发、重跑和候选分支不受影响；查询失败或无法证明包含关系时照常运行 Unity。superseded 运行不能作为其自身 SHA 的证据。

手动请求、同一 dev Run 的手动重跑（attempt 2 及以后）、prepare 和候选首次验证照常执行 Unity。首次 dev 运行可能在复用查询失败后实际执行 Unity 并失败；重跑不能因排除当前 Run 而借用更早的 pending 绿证据掩盖该失败。缺少有效 attempt 信息同样不复用。复用不替代分支独有验收，也不影响独立的分支清理工作流。旧证据缺少复用所需条件记录时保守补跑，不倒填历史验证。

## 授权与产物

沿用现有 UNITY_EMAIL / UNITY_PASSWORD / UNITY_LICENSE 等及 UNITY_LICENSE_METHOD；只向运行步骤传所选授权方式，不读取或打印秘密。不新增凭据、收费资源或定时调度。验证产物与复用条件记录当前均保留90天；失效后补跑，不把已删除日志当可读取证据。Public 仓库的产物与代码仍受第三方资产许可约束。

## 交付和问题

智能体核对完整 SHA、测试列表、Run、实际结果和画面/路径证据。真实运行、自动输入、智能体审查与主观假设分开记录；不要求用户操作 Unity、试玩或写反馈。缺陷、工具限制与无法证实的体验写入[问题记录](../production/KNOWN_ISSUES.md)，不伪称通过。

相关入口：[工作室流程](../production/workflow.md) · [框架修改与验证](../production/workflow.md#框架修改与验证) · [当前状态](../AI2-STATUS.md)
