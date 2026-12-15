# Unity / ORK 的 GitHub Actions 验收

流水线的行为以 [主工作流](../.github/workflows/unity-p0.yml)、[Editor 工作流](../.github/workflows/unity-p0-editor.yml)、[证据复用检查](../tools/reuse_unity_evidence.py) 与 [过时检查](../tools/supersede_dev_run.py) 的代码为准，本页只记读代码看不出来的判断。

- **只认最终 SHA。** 候选与 dev 只认同一最终 SHA 上 “Unity ORK P0” 的 `verify` 结果（收集器给出 `passed-clean-candidate`）。`prepare` 成功、分支绿色、旧 SHA、superseded 运行或 0 个作业的失败都不是验收证据，也不是测试失败。
- **看截图。** 智能体会话下载不了 artifact：用 `git fetch origin refs/story-frames/<分支>` 取回 `story-frames` 发布的截图（`SOURCE_SHA` 记录来源提交）并逐张检查。
- **测试不等于玩家操作。** 测试直接扣 HP 只证明结算逻辑，不能代替玩家 Attack/选目标；Windows 构建报告不代表 Windows 设备上已启动。
- **排队。** dev 用独立的 v3 并发组（#2078），pending 用分支 v2 队列；dev 推送密集时排队是正常的，按各自 SHA 等结果，不取消或改写别人的运行。
- **授权与产物。** 只用现有 Unity 授权 secrets，不读取或打印；产物保留 90 天，失效后补跑，不倒填历史验证。

真实运行、自动输入、智能体审查与主观假设分开记录；缺陷、工具限制与无法证实的体验写入[问题记录](../production/KNOWN_ISSUES.md)。
