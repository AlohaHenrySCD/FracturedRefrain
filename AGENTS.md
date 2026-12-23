# Fractured Refrain

双人协作的 Terraria tModLoader 模组，内部名 `FracturedRefrain`。
唯一主仓是 GitHub `AlohaHenrySCD/fracturedrefrain`。CT 107 每 60 秒拉取 `main` 编译部署。

## 硬边界

- 不提交凭据、私钥、服务器配置、`*.tmod`、`bin/`、`obj/`。禁止把 `exp/*` 推到 `origin` 或任何 GitHub remote。
- 双人互信开发，不卡人工审批：小改动（文档、调参、明确小修）可直接推 `main`；多步功能或改动 `Common/`、网络包、存盘结构时切分支提 PR。同仓协作者的非 Draft PR 通过 `pr-check-and-merge` 静态检查后自动 Squash Merge；希望先等人看时标为 Draft 或加 `do-not-merge` 标签。
- AI 在主分支或 PR 中不得擅自改动与当前任务无关的模块；动到联机协议、存盘兼容或公共骨架时，须明确提示另一方。
- 难度与数值设计以**大师模式**为主（兼顾传奇，不以经典模式为主要调平基准）；配置 Boss 血量与敌对弹幕伤害时按大师实际倍率校核。
- 粒子、音效、纯视觉仅在 `Main.netMode != NetmodeID.Server` 时执行。
- 生成 NPC、改世界、掉落、核心随机仅在 `Main.netMode != NetmodeID.MultiplayerClient` 时执行。
- 弹幕/NPC 状态用 `ai[]` 或 `SendExtraAI` / `ReceiveExtraAI`，关键变更设 `netUpdate = true`。新增自定义包按[个人号段](docs/contracts/packets.md)在 `PacketType` 登记，由模块通过 `PacketHandler.Register` 独立注册收包。
- 跨模块联动走公共层的轻量接口或标记，禁止直接访问对方模块的私有字段。公共底座改动单独提小 PR，先合入再接功能。
- 不改无关文件，不重写他人文档，不维护全局 `CHANGELOG.md`；待办按作者分区记入根目录 `TODO.md`（各自记在自己名下）。

## 主代理与子代理分工

- 主代理负责厘清需求、拆分任务、协调依赖、组织审查、验证结果并向用户汇报。具体设计和代码编写一律委派给子代理。
- 设计子代理负责玩法、剧情、数值和技术方案的具体设计。实现子代理按已确认的方案编写和修改代码，配套更新测试、本地化与功能文档。
- 小改动、调参、缺陷修复和审查后的返工也遵循上述分工。主代理可以运行检查、指出问题并验收，需修改方案或代码时交回相应子代理。

## 按需查阅

- 改功能只读并同步更新对应的 `docs/features/<slug>.md`，新功能单开文件，包格式和钩子契约随功能维护，不再追加到公共大表。`docs/dormant/` 存放已暂停内容，未明确重启时不读、不照抄。
- 新版「穹顶之外」顶部 500 格是隐藏区，四间街机房已占用部分区域。其余留给城市按模块布置室内，不预划房间。街道可横穿，室内互不可见。设计城市或修改天穹生成前先读[城市室内规范](docs/features/city-interiors.md)。
- 改联机发包、公共 Buff、掉落或 `Common/` 时，读 `docs/contracts/`，查活跃 PR 的文件列表。两人共写大类优先按功能拆成 `partial class`。
- 讨论方案先 `ls board/`，按文件名选读，跳过 `board/archive/`。未拍板的提案绝不能直接当开发需求实现。
- 贴图与类同名同路径。新功能在 `Localization/zh-Hans/` 单开 `Mods.FracturedRefrain.<模块>.hjson`，同步英文模板。
- 构建、测试、SDK、参考源码和 CT 107 发版按需查 `CONTRIBUTING.md`。
