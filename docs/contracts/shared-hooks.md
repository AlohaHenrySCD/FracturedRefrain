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

## 不死之龙 V2

- `UndyingWyrmsWorldSystem.PostUpdateProjectiles` 在服务端合并同帧致死，负责 1,200 帧复生、最终汇聚、世界标记 `DownedUndyingWyrms` 与撤退清理。召唤沿用原生 SpawnBossUseLicenseStartEvent。战局用 NPC 与敌弹 ExtraAI 同步，客户端和服务端一起升级。胜利由焚骸合并三龙参战名单后结算一次。经典直掉与宝藏袋共用四选二奖励表。
- `TriadSoulCorePlayer` 在攻击者本机的 OnHitNPCWithItem 和 OnHitNPCWithProj 记命中，按玩家独立维护骨牙、技能冷却、24 帧充能间隔与 240 帧强化。TriadAttackSource 记录特殊箭强化和原生派生来源，模组武器弹幕按各模式区分直接攻击与追击。派生伤害不再充能或激活镰锚。受击本机的 CanBeHitByNPC 只拦截扑杀接触伤，ModifyHurtInfo 扣除最多 80 点织骸护盾。伤害加成只应用一次，飞行时间在 PostUpdateEquips 结算。
- 玩家弹幕由持有者创建。TriadResonanceBolt 的 ai[0] 为 0～2 时表示三色追击，3～5 为施印火花，6 为仅触发镰锚的火花，7 为服务端破环特效。火花 ai[1] 为目标索引，ai[2] 低三位为职业，位 3 表示检查镰锚。服务端用原生 owner、参战记录、目标存活和距离校验，按每枚锚 21 帧限频。折射由服务端创建，ai[2] 保存锚主索引加一。没有新增 PacketType。
- `UndyingTriadMarkNPC` 按 realLife 主体保存三种原生印记与 90 帧共享冷却。服务端施印后检查异色组合，先清印和设置冷却，再登记 PlayerInteraction 并 SimpleStrikeNPC，客户端仅绘制印记色尘与破环效果。
- 挥砍 ai[0..2] 保存连段、锁角和总步数。法印保存引爆态、生成序号与主印引爆数量，按序号最早的印统一判定几何伤害。迷你龙保存魂色、化匣倒计时和协作周期，化匣全程保留召唤槽。主动坍缩和化匣均在弹幕 AI 首帧同步，过期销毁无引爆伤害。
- 双人验证多节目标同帧挂印、伤害归属、独立充能、队友触发镰锚、交错布印和化匣时的槽位与狂暴归属，详见[不死之龙验收清单](../features/undying-wyrms.md#联机验收清单)。
