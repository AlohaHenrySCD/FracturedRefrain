# Fractured Refrain

双人协作的 Terraria tModLoader 模组，内部名 `FracturedRefrain`。
唯一主仓是 GitHub `AlohaHenrySCD/fracturedrefrain`。CT 107 每 60 秒拉取 `main` 编译部署。

## 硬边界

- 不提交凭据、私钥、服务器配置、`*.tmod`、`bin/`、`obj/`。禁止把 `exp/*` 推到 `origin` 或任何 GitHub remote。
- 除纯杂务（错别字、注释、格式化、无关紧要的脚本小修）外，PR 合入 `main` 前必须人工审核确认，AI 禁止自行合并。玩法、机制、数值、贴图、联机改动都须人审。
- 粒子、音效、纯视觉仅在 `Main.netMode != NetmodeID.Server` 时执行。
- 生成 NPC、改世界、掉落、核心随机仅在 `Main.netMode != NetmodeID.MultiplayerClient` 时执行。
- 弹幕/NPC 状态用 `ai[]` 或 `SendExtraAI` / `ReceiveExtraAI`，关键变更设 `netUpdate = true`。自定义包统一登记 `PacketType`。
- 不改无关文件，不重写他人文档，不维护全局 `TODO.md` / `CHANGELOG.md`。

## 按需查阅

- 改功能只读并同步更新对应的 `docs/features/<slug>.md`，新功能单开文件。
- 改联机发包、公共 Buff、掉落或 `Common/` 时，读 `docs/contracts/`，查活跃 PR 的文件列表。两人共写大类优先按功能拆成 `partial class`。
- 讨论方案先 `ls board/`，按文件名选读，跳过 `board/archive/`。未拍板的提案绝不能直接当开发需求实现。
- 贴图与类同名同路径。显示文案写入 `Localization/zh-Hans/` 对应模块的 `.hjson`，同步英文模板。
- 构建、测试、SDK、参考源码和 CT 107 发版按需查 `CONTRIBUTING.md`。
