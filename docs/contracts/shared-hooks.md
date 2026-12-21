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
- [大图书馆](../features/grand-library.md) 在 Tile Cleanup 后尝试生成。世界系统按 600 帧检查向导和老编目员住房，保留玩家分房。刷怪速率按玩家中心计算，怪池同时校验玩家与刷怪落脚格均位于密室内，馆外仅移除六种书库怪。密室与竖井外层采用草稿纸块，密室内常驻禁止生成/放置墓碑。**击败空白笔记本前**限制两种密室纸墙（`LibraryVaultWall`、`LinedNotebookWall`）拆除/替换，草稿本物块及纸艺家具继承 `NotebookTile` 在密室内禁挖、禁炸、禁替换、禁斜坡、防岩浆，且随机传送药水通过 `CanBeTeleportedTo("CheckForGoodTeleportationSpot")` 过滤密室落点、法杖按本机目标格及实际落点检查；**击败空白笔记本后**上述密室纸块、背景纸墙、纸艺家具与传送限制全部解封可拆（密室外始终可自由建造）。接入 `On_Wiring.DeActive` / `ReActive` 先检查 `HasTile`，常驻拦截机关书架并在击败空白笔记本前拦截密室内 `NotebookTile`，其余目标继续调用下一层，须与中子质一起测试。逾期减速经 `BlankNotebookPlayer.PostUpdateRunSpeeds` 按受击玩家生效，避免被加速靴覆写。怪物掉落走 `ModifyNPCLoot`，石墨芯受石巨人进度限制。双人分别在馆内外与击败 Boss 前后核对音乐、刷新、传送、纸墙拆解、空箱拆除、密室外建造和独立减速。
- 纸艺家具复用 `NotebookTile` 的密室保护和 tML 单件掉落映射。受保护的固定帧物件在 `TileFrame` 置 `noBreak`，避免分块同步只收到半件时反复尝试拆除。直尺平台仍按相邻格拼接。两类装饰各有三种外观，拆除均返回原物品。仅开门状态额外登记纸门掉落。纸盒箱由 `BasicChest` 管理开盖、非空保护和物品同步。建馆工具先同步地形，再用 `ChestUpdates` 动作 100 同步五只纸盒箱的左下格、槽号和模组物块类型。双人检查开箱取物、改名、重连与密室内外拆除，详见[包登记](packets.md)。
- [空白笔记本](../features/grand-library.md) 由 `BlankNotebookBoss` 在权威端维护唯一生命和时钟。`ai[0..3]` 保存模式、页、节拍下标、帧数，ExtraAI 依次为战局号、攻击序号、强化标记。形态 `realLife` 与 `ai[0]` 指向书本，`ai[1..2]` 按形态存冲刺段号、反击消耗标记或打断伤害和恢复帧。形态 ExtraAI 同步战局号、攻击序号和两个轨迹点。弹幕 `ai[0..2]` 存书本索引、年龄（负值为延迟）、目标或前摇，ExtraAI 同步战局号、攻击序号、起点与向量。切拍后旧弹失效，翻页、脱战和致死清场。红框命中见[包登记](packets.md)。
- `FadedDraftBuff` 持续 240 帧，同名刷新。`BlankNotebookPlayer` 每帧重置标记，在 PostUpdateEquips 只扣一次 25 防御和 0.10 endurance，TransformDrawData 只改变本玩家绘制，不清除其他 Buff。双人分别受击，核对叠加、到期和药水保留。
- `CheckDead` 拦截第一次致死，120 帧后由书本唯一提交原版掉落、Boss 药水与 OnKill。各难度均掉一份图书馆纸材礼包，由 `LibraryPaperBundle.ModifyItemLoot` 注册拆包材料。`GrandLibraryWorldSystem.DownedBlankNotebook` 首次击杀写入并广播 WorldData，旧存档缺键默认 false。验证两人同帧致死、团灭不结算、重连和存档重进。
