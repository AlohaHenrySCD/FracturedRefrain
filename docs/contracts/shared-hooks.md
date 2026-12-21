# 共享钩子

改动 `Common/`、公共 Buff、掉落或发包前，查看活跃 PR 的文件和挂钩点。两人要动同一大类时，约定一个入口，按功能拆 `partial class` 文件。共享 override 依次调用独立方法，避免重复注册或依赖文件顺序。

- 粒子、音效、纯视觉只在 `Main.netMode != NetmodeID.Server` 执行，视觉随机不得决定玩法。
- NPC 生成、世界修改、掉落和核心随机只在 `Main.netMode != NetmodeID.MultiplayerClient` 执行。掉落规则只注册一次，不能再在命中逻辑重复发放。
- 弹幕和 NPC 先明确状态的写入方与 `ai[]` 槽位。额外状态用 `SendExtraAI` 和 `ReceiveExtraAI` 成对读写，关键变更在权威端设置 `netUpdate = true`，避免逐帧强制同步。
- 新增时在这里标明归属、叠加或互斥规则、触发时机和联机验证方法。发包另查 [包登记](packets.md)。
- 青霄雷龙的 `ThunderInfusionBuff` 持续 8 分钟，同名药剂刷新时间。由 `AzureLoongPlayer.PostUpdateEquips` 按标记加一次 5% 通用伤害，与其他加法增益叠加。双人分别饮用、续时、取消，核对各自面板和到期恢复。御风踏云靴在同一钩子免疫 WindPushed 并清除当帧风推标记。
- 青霄雷龙奖励由龙头死亡时按斩杀分支和非切磋状态判定，经典直掉和专家袋共用奖励表。龙鳞鞭标记持续 240 帧，同名刷新，`LoongWhipTagNPC` 按原版召唤标记倍率加 7，可与其他标记叠加。
- `AzureLoongPlayer` 按玩家计时，雷电剑冷却 28 帧，雷电荆棘由本机 FreeDodge 抵挡接触伤害后冷却 1800 帧。友方弹幕由持有者本机生成，沿用原生同步。电弧 ai[0..1] 保存起点，ai[2] 为目标索引加一，正值魔法、负值远程。双人核对各自冷却、召唤增伤、反击与掉落，见[青霄雷龙](../features/azure-loong.md)。
- 中子质由 `NeutroniumTile.Load` 注册 `On_Wiring.DeActive`，卸载时解除。仅拦截仍存在的中子质，其余目标调用下一层。双人分别用电线和致动魔杖测试上方留空、上方有砖的中子质和相邻普通砖，确认只有普通砖虚化，见[中子质](../features/neutronium.md)。
- 不死之龙由 `UndyingWyrmsWorldSystem`（`ModSystem.PostUpdateProjectiles`）在服务端集中调度三龙战局、统一提交同帧致死与 20 秒满血重生，并保存同步 `DownedUndyingWyrms` 世界标记；三龙不占用新 `PacketType`，全部走原生 `SpawnBossUseLicenseStartEvent` 与 `SendExtraAI`/`ReceiveExtraAI` 同步，最终胜利由 `CinderWyrm` 合并三龙 `playerInteraction` 后唯一结算宝藏袋与经典掉落。`TriadSoulCorePlayer` 与 `TriadSoulHit`（`GlobalNPC.HitEffect`）按玩家独立维护三魂共鸣核 210 帧服务端冷却与循环色相，见[不死之龙](../features/undying-wyrms.md)。
