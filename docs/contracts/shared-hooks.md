# 共享钩子

当前手动挂接的底层入口如下。原版平衡仅在未加载 `CalamityMod` 时启用。

| 入口 | 使用方 |
| --- | --- |
| `On_Wiring.DeActive`、`On_Wiring.ReActive` | 图书馆、街机房与旧祭坛、林泽室内保护。中子质只挂 `DeActive` |
| `On_WorldGen.ReplaceWall`、`MessageBuffer.OnTileChangeReceived` | 图书馆及街机房与旧祭坛拦截换墙，图书馆另监听物块变更 |
| `On_WorldMap.UpdateLighting`、`On_ScreenDarkness.DrawFront` | 客户端图书馆和隐藏区共用 |
| `On_WorldMap.UpdateType`、`On_Main.DrawMap` | 客户端隐藏区地图采样、Neon 厅地图遮挡 |
| `On_Main.DrawPlayers_BehindNPCs`、`On_Main.DoDraw_WallsAndBlacks`、`Main.OnPreDraw` | 客户端港区与林泽室内切面，图书馆也挂第一项 |
| `On_Main.GetPreferredBGStyleForPlayer`、`On_SkyManager.DrawDepthRange`、`On_SkyManager.ProcessTileColor`、`On_SkyManager.ProcessCloudAlpha` | 客户端「世界仅供参考」的背景和天空优先级 |
| `IL_FilterManager.Update`、`IL_FilterManager.EndCapture` | 客户端「世界仅供参考」的回廊、摄影与翻页滤镜 |
| `IL_Projectile.Damage` | 非专服的 Gemini 闪避和 `ScopeCriticalRoll` 暴击。鞭标记与指挥铃由原版平衡的 `WhipTagBalance` 处理，加载灾厄时由 `ConductorRoll` 接入指挥铃 |
| `IL_Player.ProcessHitAgainstNPC` | 非专服的 `NeonHitDetection` 近战闪避 |
| `On_Player.MinionNPCTargetAim`、`On_Item.CanShimmer` | 分别用于指挥铃选敌和铸造厂试炼物品保护 |
| `IL_Projectile.VanillaAI`、`IL_Player.UpdateManaRegen`、`IL_Player.DashMovement`、`IL_Player.Hurt`（非专服） | 原版平衡的乌鸦、星云、日耀和随机闪避 |
| `On_Player.ItemCheck_UseTeleportRod`、`On_Player.CanNPCBeHitByPlayerOrPlayerProjectile` | 原版平衡的传送和接触判定 |

跨模块联动通过公共层的轻量接口或标记，保留各模块的私有状态。公共底座单独提小 PR，合入后再接功能。

改动 `Common/`、公共 Buff、掉落或发包前，查看活跃 PR 的文件和挂钩点。两人要动同一大类时，约定一个入口，按功能拆 `partial class` 文件。共享 override 依次调用独立方法，避免重复注册或依赖文件顺序。

- [旧借阅卡、微光菲尔和熄灯铃](../features/prehardmode-clues.md)由 `PrehardmodeCluesPlayer` 接收普通架右键，在 `PostUpdate` 检查向导补读、微光见证和地牢实格。仅权威端记录 01、02、05。向导对话与菲尔台词保持原有入口，验证双人各自触发和旧档拆除补查。

- [发条兔先生](../features/clockwork-rabbit.md)由 `LateInvitation.TrySummon` 在权威端校验后生成。战局由独立 Boss AI 维护，换段、转向、易伤和退场沿用原生同步，弹幕按 Boss 槽及战局号清理。`ModifyNPCLoot` 委托 `ClockworkRabbitLoot.Register`，团灭不结算，击杀本身不记调查线索。见[包登记](packets.md)。
- [发条兔战利品](../features/clockwork-rabbit-loot.md)由普通直掉和专家袋共用固定五件表。`RabbitCufflink.UpdateAccessory` 按原生同步的可用功能槽、玩家距离和敌对状态判定配对，仅改变佩戴者自身属性。`RabbitWatchSystem` 验证背包右键与 `ShimmerShore` 后尝试记录 04，展示只给查看者。`MarbleSodaPlayer` 独立处理蓄力、消气和每波共享生命池的命中上限。`ClockworkRabbitPetBuff` 走原版宠物槽。双人核对袋、袖扣配对、照水、换物、同目标散射与宠物显隐。

- [隐藏调查](../features/investigation.md)的进度由 `InvestigationWorldSystem` 统一保存。肉前核实事件后调用 `TryRecord(InvestigationClue)`，雷龙两条路线共用 6。肉后在 `Expedition.Mark` 同步前和 `PostWorldLoad` 调用 `ImportEvidence`，按见闻补记 7～18，双岸合计一项，击杀标记不计入。保留调查册原计数与用途。`ReaderIndexMarginalia` 为借阅索引附上固定页边小字。向导闲聊由 `InvestigationGuideGlobalNPC.GetChat` 提供，只读取入口提示，不能按真结局资格改词、改概率或增加演出。
- [镀银水罐](../features/silver-jug.md)由 `SilverJugPlayer` 核对请求，`SilverJugPool` 在单机或服务端以六格为单位操作真实微光。原生液体更新和 TileSquare 同步，不直接调用隐藏调查。验证双人同取、同倒、换槽与回执超时，见[包登记](packets.md)。
- [发条小飞机](../features/clockwork-plane.md)的 `ClockworkPlaneBuff` 只检查所属玩家的同型仆从。飞机与[粉笔](../features/truant-chalk.md)由持有者发射，按每次掠过或每笔独立处理多体节命中，不能让一位玩家的命中阻止队友输出。

- [午夜末班车](../features/midnight-train.md)由 `MidnightTrainPlayer.PostUpdate` 在权威端按人核验夜间矿车位移并登记 03。客户端 `MidnightTrainSystem` 本地演出，`SetControls` 只接管停稳后车旁小票上的检票右键及其按住期间。测试双人错峰乘车、未读重连、普通铁轨与镇民交互，详见[包登记](packets.md)。

- [菲尔彩排事故](../features/rehearsal.md)在 `FerDialoguePortraitSystem` 原按钮上方单设一行。权威端 `RehearsalSystem.PostUpdatePlayers` 维护一局、判接球和个人首接奖励。`RehearsalShotTracker.SetDefaults` 仅在局内为新弹重置对应槽的接球记录，覆盖远端首次 SyncProjectile。同发穿透和普通同步不重复计分。踏点由 `BellStep.AI` 调用放铃者的 `BounceBellPlayer.TryStep`，每枚仅触发一次，落地冷却按踩中者共享。双人验证同槽连射、同局重连、满包、同帧踩踏和换物，见[包登记](packets.md)。

- 粒子、音效、纯视觉只在 `Main.netMode != NetmodeID.Server` 执行，视觉随机不得决定玩法。
- NPC 生成、世界修改、掉落和核心随机只在 `Main.netMode != NetmodeID.MultiplayerClient` 执行。掉落规则只注册一次，不能再在命中逻辑重复发放。
- 弹幕和 NPC 先明确状态的写入方与 `ai[]` 槽位。额外状态用 `SendExtraAI` 和 `ReceiveExtraAI` 成对读写，关键变更在权威端设置 `netUpdate = true`，避免逐帧强制同步。
- 新功能在各自的 `docs/features/<slug>.md` 标明归属、叠加或互斥规则、触发时机和联机验证方法。发包另查[包号分配](packets.md)。
- [余梦碎片](../features/dream-remnant.md)由 `DreamRemnantBagLoot.ModifyItemLoot` 只向月亮领主宝藏袋追加一次固定掉落。不要在月亮领主死亡或开袋回调里再次发放。`DreamRemnantShimmerSystem` 只维护碎片自己的原生微光转化目标，读取本世界月亮领主击败标志和 `InvestigationWorldSystem.CanReachTrueEnding`。双人核对各自开袋、昼夜兑换、未达标时原物捡回及换世界后资格重置。
- 青霄雷龙的 `ThunderInfusionBuff` 持续 8 分钟，同名药剂刷新时间。由 `AzureLoongPlayer.PostUpdateEquips` 按标记加一次 5% 通用伤害，与其他加法增益叠加。双人分别饮用、续时、取消，核对各自面板和到期恢复。御风踏云靴在同一钩子免疫 WindPushed 并清除当帧风推标记。
- 青霄雷龙奖励由龙头死亡时按斩杀分支和非切磋状态判定，经典直掉和专家袋共用奖励表。龙鳞鞭标记持续 240 帧，同名刷新，`LoongWhipTagNPC` 按原版召唤标记倍率加 7，可与其他标记叠加。
- [雷符照水](../features/azure-loong.md)用 `LoongSummonCharm.RightClick` 发起，`ConsumeItem` 返回 false。`ShimmerShore.TryFind` 只找玩家中心 96 像素内最近的可见微光液面格，调用方另查身份、主世界及阶段。`LoongInvestigationSystem` 在权威端尝试记录 06，单独回执后由查看者的 `LoongReflection.PostDrawTiles` 播放倒影或残图。复看替换本机演出，不改雷龙分支。双人核对进度共享、演出独立和换图清理。
- `AzureLoongPlayer` 按玩家计时，雷电剑冷却 28 帧，雷电荆棘由本机 FreeDodge 抵挡接触伤害后冷却 1800 帧。友方弹幕由持有者本机生成，沿用原生同步。电弧 ai[0..1] 保存起点，ai[2] 为目标索引加一，正值魔法、负值远程。双人核对各自冷却、召唤增伤、反击与掉落，见[青霄雷龙](../features/azure-loong.md)。
- 中子质由 `NeutroniumTile.Load` 注册 `On_Wiring.DeActive`，卸载时解除。仅拦截仍存在的中子质，其余目标调用下一层。双人分别用电线和致动魔杖测试上方留空、上方有砖的中子质和相邻普通砖，确认只有普通砖虚化，见[中子质](../features/neutronium.md)。
- [大图书馆](../features/grand-library.md) 在 Tile Cleanup 后尝试生成。世界系统按 600 帧检查向导和老编目员住房，保留玩家分房。刷怪速率按玩家中心计算，怪池同时校验玩家与刷怪落脚格均位于密室内，馆外仅移除六种书库怪。密室与竖井外层采用草稿纸块，密室内常驻禁止生成/放置墓碑。**击败空白笔记本前**限制两种密室纸墙（`LibraryVaultWall`、`LinedNotebookWall`）拆除/替换，草稿本物块及纸艺家具继承 `NotebookTile` 在密室内禁挖、禁炸、禁替换、禁斜坡、防岩浆，且随机传送药水通过 `CanBeTeleportedTo("CheckForGoodTeleportationSpot")` 过滤密室落点、法杖按本机目标格及实际落点检查；**击败空白笔记本后**上述密室纸块、背景纸墙、纸艺家具与传送限制全部解封可拆（密室外始终可自由建造）。接入 `On_Wiring.DeActive` / `ReActive` 先检查 `HasTile`，常驻拦截机关书架并在击败空白笔记本前拦截密室内 `NotebookTile`，其余目标继续调用下一层，须与中子质一起测试。逾期减速经 `BlankNotebookPlayer.PostUpdateRunSpeeds` 按受击玩家生效，避免被加速靴覆写。怪物掉落走 `ModifyNPCLoot`，石墨芯受石巨人进度限制。双人分别在馆内外与击败 Boss 前后核对音乐、刷新、传送、纸墙拆解、空箱拆除、密室外建造和独立减速。
- `GrandLibraryWorldSystem` 在单机或服务端检查地上外壳。首次拆穿时同步 `LibraryShellIntact` 并提示。地上布景依赖这个标记，地下探索遮罩仍按原来的建馆与击杀状态执行。
- `GrandLibraryView` 仅客户端加载。`PostUpdateEverything` 按本机位置与两侧门状态更新立面淡入淡出。`On_Main.DrawPlayers_BehindNPCs` 在绘制角色之前画正面内景、外檐和本机角色背后的立面，进馆时压暗馆外。`On_ScreenDarkness.DrawFront` 在实体绘制后、原方法执行前补齐立面，随加载注册、卸载解除。双人分处馆内外检查各自视角，重载后复测开门与竖井进出。立面不参与碰撞，屋顶碰撞沿用实际砖块。
- `GrandLibraryFog` 仅客户端加载。按生成器的房间边界缓存遮罩，竖井和画厅独立记录。馆外复用立面前景钩子，进入地下后在 `PostDrawTiles` 绘制，保留玩家和来袭弹幕。战斗期间密室内临时撤除遮罩。加载和卸载时成对挂接、解除 `On_WorldMap.UpdateLighting`，只过滤未探索区域的新增照明采样，不修改光源或清空旧地图。客户端 `GrandLibraryExploration` 用角色存档 `Visits` 按世界 GUID、世界 ID 和馆址保存一个 Int64，低 32 位对应房间，第 32、33 位分别为索道和画厅，缺键默认未探索。无世界存档或网络改动。双人复测分头探索、重连、重载和击杀解封。
- 纸艺家具复用 `NotebookTile` 的密室保护和 tML 单件掉落映射。受保护的固定帧物件在 `TileFrame` 置 `noBreak`，避免分块同步只收到半件时反复尝试拆除。直尺平台仍按相邻格拼接。两类装饰各有三种外观，拆除均返回原物品。仅开门状态额外登记纸门掉落。纸盒箱由 `BasicChest` 管理开盖、非空保护和物品同步。建馆工具先同步地形，再用 `ChestUpdates` 动作 100 同步五只纸盒箱的左下格、槽号和模组物块类型。双人检查开箱取物、改名、重连与密室内外拆除，详见[包登记](packets.md)。
- [空白笔记本](../features/grand-library.md) 由 `BlankNotebookBoss` 在权威端维护唯一生命和时钟。`ai[0..3]` 保存模式、页、节拍下标、帧数，ExtraAI 依次为战局号、攻击序号、强化标记。形态 `realLife` 与 `ai[0]` 指向书本，`ai[1..2]` 按形态存冲刺段号、反击消耗标记或打断伤害和恢复帧。形态 ExtraAI 同步战局号、攻击序号和两个轨迹点。弹幕 `ai[0..2]` 存书本索引、年龄（负值为延迟）、目标或前摇，ExtraAI 同步战局号、攻击序号、起点与向量。切拍后旧弹失效，翻页、脱战和致死清场。红框命中见[包登记](packets.md)。
- `FadedDraftBuff` 持续 240 帧，同名刷新。`BlankNotebookPlayer` 每帧重置标记，在 PostUpdateEquips 只扣一次 25 防御和 0.10 endurance，TransformDrawData 只改变本玩家绘制，不清除其他 Buff。双人分别受击，核对叠加、到期和药水保留。
- `CheckDead` 拦截第一次致死，120 帧后由书本唯一提交原版掉落、Boss 药水与 OnKill。各难度均掉一份图书馆纸材礼包，由 `LibraryPaperBundle.ModifyItemLoot` 注册拆包材料。`GrandLibraryWorldSystem.DownedBlankNotebook` 首次击杀写入并广播 WorldData，旧存档缺键默认 false。验证两人同帧致死、团灭不结算、重连和存档重进。
- 菲尔的 `FerDrowsyGlobalNPC`（`Common/NPCs/FerDrowsyGlobalNPC.cs`，`InstancePerEntity = true`）仅挂载非友好/非小动物/非 Boss 敌怪，通过 `BitWriter`/`BitReader` 压缩同步 1 bit 打盹标记；`PreAI` 减速定身、`HitEffect` 在权威端触发 115px 范围 240 惊醒爆裂伤害（严格跳过 Boss 与 `realLife` Boss 体节）、`OnKill` 在菲尔常态星空领域内触发召唤/叠层卡尔顿。双人联机验证敌怪头顶困倦星尘、惊醒爆裂同步与领域内击杀长卡尔顿，见[菲尔](../features/fer-npc.md)。
- 星月夜巡匣的 `StarryEncorePlayer`（`Common/Players/StarryEncorePlayer.cs`）按玩家维护 `EncoreCooldown`（1200 帧）、`AutoKaltonCooldown`（18 帧）与 `KaltonSustainTimer`（300 帧），不新增 `PacketType`；三技能领域锚点 `PlayerStarryDomain` 由归属客户端生成并走原生弹幕同步（`FerStarrySkySceneEffect` 据此在客户端触发安可星夜天穹）。`ModifyHurt` 与 `OnHurt` 仅在受击本机（`Main.myPlayer == Player.whoAmI`）查询归属活跃 `PlayerStarryDomain` 与最低耐久 `PlayerKalton`（`ai[1]`），将 70% 伤害转移并同步 `ai[1]`（归零炸开 1.8× 护主圆舞曲并 50% 重生，客户端绘制 22 帧替伤光丝）。双人联机验证各自冷却、队友侧低透明度界环、替伤与卡尔顿爆裂同步，见[星月夜巡匣](../features/starry-encore-valise.md)。
- 碎穹由 `ShatteredFirmamentSystem.PostUpdateEverything` 在单人或服务端检测月总进度、触顶、触底和返回落点。仅主世界能生成残岛，`FirmamentTraveler` 按玩家维护冷却。可选子世界独立保存，主世界进度只向子世界复制。地形版本 4 起，天穹生成、圣殿和祭坛选址、卫星轨道与镜头共用 `FirmamentTerrain.SkyTop`，版本 5 起顶部 500 格为[室内隐藏区](../features/city-interiors.md)，暂不开放入口。版本随 WorldData 同步，旧图不迁移。`FirmamentScene` 管理独立天空，`FirmamentEffects` 在客户端叠加震屏和碎裂界面。双人验证一次生成、同屏演出、独立往返和重连，见[碎穹](../features/shattered-firmament.md)。

- 钢铁卫星由碎穹系统在子世界权威端生成，NPC ai[0..1] 为轨道和射击计时。狙击弹 ai[0..2] 为卫星槽、玩家槽和帧数，位置与速度同步锁定点和方向。服务端通过 ExtraAI 同步 32 字节命中位图，每人每束只确认一次。卫星死亡清弹并同步世界数据。FirmamentTraveler.PostUpdateEquips 在子世界设置 slowFall，与原有羽落共用同一标记。双人验证轮选、穿线、清场和重进，见[碎穹](../features/shattered-firmament.md)。

- 主世界碎穹后的[失梦回廊](../features/shattered-firmament.md)由客户端 `MainWorldFirmamentScene` 读取现有碎穹标记，与饰品共用 `LucidDreamcoreBackgroundStyle` 的地表背景槽。`LostArcadeAtmosphere` 独立管理天塔柱和边缘重影滤镜，退出场景及卸载时归零并停用。`LostArcadeAfterimage.FrameEffects` 只为高速移动的本机角色启用原版残影。背景与氛围给饰品可见背景、摄影、菲尔星空和三龙天空让位。双人分别检查地表、地下、切图和饰品开关，不发包、不存档。

- [图书馆洗笔池](../features/grand-library.md#洗笔池)由 `GrandLibraryBuilder.Hall` 随馆建造。`LibraryWashbasin.PostWorldLoad` 只在主世界权威端处理缺少 `LibraryWashbasinFitted` 的标准旧馆。完整悬空池按原液量迁到窗下，缺少旧键 `LibraryWashbasinChecked` 的原样空位可补装。存档时保留旧键并写入新布尔键，避免重复装水。若仅因 NPC 占位跳过，保留原检查状态待下一次载入。液体、平台和纸条走原版地形存储与同步，不改变 WorldData 字段。纸条留言只在本机显示。

## 不死之龙 V2

- `UndyingWyrmsWorldSystem.PostUpdateProjectiles` 在服务端合并同帧致死，负责各龙独立的 1,200 帧复生、最终汇聚、世界标记 `DownedUndyingWyrms` 与撤退清理。召唤沿用原生 SpawnBossUseLicenseStartEvent。战局用 NPC 与敌弹 ExtraAI 同步，客户端和服务端一起升级。胜利由焚骸合并三龙参战名单后结算一次。经典直掉与宝藏袋共用四选二奖励表。
- `TriadSoulCorePlayer` 在攻击者本机的 OnHitNPCWithItem 和 OnHitNPCWithProj 记命中，按玩家独立维护骨牙、技能冷却、15 帧充能间隔与 300 帧强化。TriadAttackSource 记录原生派生来源，模组武器弹幕按各模式区分直接攻击与追击。派生伤害不再充能或激活镰锚。受击本机的 CanBeHitByNPC 只拦截扑杀接触伤，ModifyHurtInfo 扣除最多 120 点织骸护盾并在完全吸收时按受击类型补原版无敌帧。伤害与暴击加成只应用一次，飞行时间与加速度在 PostUpdateEquips / PostUpdateRunSpeeds 结算。
- 玩家弹幕由持有者创建。TriadResonanceBolt 的 ai[0] 为 0～2 时表示三色追击，3～5 为施印火花，6 为仅触发镰锚的火花，7 为服务端破环特效。火花 ai[1] 为目标索引，ai[2] 低三位为职业，位 3 表示检查镰锚。服务端用原生 owner、参战记录、目标存活和距离校验，按每枚锚 10 帧限频。折射由服务端创建，ai[2] 保存锚主索引加一。没有新增 PacketType。
- `UndyingTriadMarkNPC` 按 realLife 主体保存三种原生标记类印记（`IsATagBuff`）与 45 帧共享冷却。服务端施印后检查异色组合，先清印和设置冷却，再登记 PlayerInteraction 并 SimpleStrikeNPC，客户端仅绘制印记色尘与破环效果。
- 挥砍 ai[0..2] 保存连段、锁角和总步数。法印保存引爆态、环绕槽位与焦点，主动坍缩在弹幕 AI 首帧同步，过期销毁无引爆伤害。迷你龙保存魂色、化匣倒计时和协作周期，化匣全程保留召唤槽。
- 双人验证多节目标同帧挂印、伤害归属、独立充能、队友触发镰锚、浮游法印坍缩和化匣时的槽位与狂暴归属，详见[不死之龙验收清单](../features/undying-wyrms.md#联机验收清单)。

## 穹顶之外 · AI 圣殿

旧天穹四座仍关闭。星海的 Claude 机台只供参观，林泽的 Neon 机台开放 Gemini 挑战。战局、原生受击检查、街机演出和 Gemini 挂钩复用以下流程。

- 地形版本 5 起，`FirmamentTraveler` 在移动和传送时限制进入 Y < 500 的隐藏区。`ShatteredFirmamentSystem.PostUpdatePlayers` 处理幽灵和越界回落。客户端 `HiddenArcadeView` 限制镜头，挂接 `On_WorldMap.UpdateLighting`、`On_WorldMap.UpdateType` 和 `On_ScreenDarkness.DrawFront` 隐藏机台，卸载时解除。和图书馆共用的钩子须继续调用下一层。

- [街机演出](../features/sky-ai-sanctums.md#本机街机演出) 只在客户端运行。SkyAiArcadeSceneEffect 管理 SkyAiArcadeSky，只在获准入场且身处保护区时激活，离场重置。SkyAiEncounterSystem 在本机准备成功和退场清理后分别通知 SkyAiArcadeSystem。PostUpdateEverything 观察战局与弹幕，ModifyInterfaceLayers 在设置层前绘制世界浮标和计分。Gemini 战中保留计分、擦弹演出和提示音。SkyAiBoss.DrawBossBehind 在本体与 Glow 前绘制 Gemini 残影。双人核对旁观、死亡、复战、切图和退场，演出本身不新增网络字段或奖励。

- [公共层](../features/sky-ai-sanctums.md) 在 `Common/Systems/SkyAi/`。SkyAiWorldSystem 在版本 5 及以后的天穹生成或补建四座隐藏机台。星海生成时由港口调用 BuildHarborArcade 建造 Claude 机台，TryGetSite 对其提供结构保护。生成和 PostReadFile 另调 EnsureNeon，仅处理林泽固定位置。更早的旧图保留已有建筑和记录。SkyAiEncounterSystem 按座维护独立战局与成员。切图前停止本机效果，单向复制 SkyAiGoodWorld，不改出生云与返回落点。 新增 7 种街机物块和 2 种背景墙。天空存档 SkyAiLayoutVersion 缺键按 1 处理，原址避让玩家物品并逐座校验，失败回滚，版本 2 机台原址补夜明漆与主题灯，完成后升至 3。
- SkyAiWiringSystem 成对绑定及解绑 `On_Wiring.DeActive` 和 `On_Wiring.ReActive`。只截仍存在、类型和已登记蓝图位置均匹配的专用物块，其余调用 orig。原版平台、玩家建筑和邻格不受保护。与图书馆、中子质一起验证挖掘、爆炸、替换、斜坡、致动、缺格和分块同步。 同步挂接 On_WorldGen.ReplaceWall，只拦登记范围内两种机台墙的替换。
- SkyAiEncounterSystem.HijackGetData 在旧天穹和带林泽的星海服务端对本组 `MessageID.DamageNPC` 完整校验声明帧，拒绝非成员、场外和锁血命中，始终恢复 Position，其他 NPC 继续原生流程。原生 28 不含弹种和 E。SkyAiBoss 在 HitEffect、AI 和 CheckDead 复核生命，ModifyNPCLoot 只登记图鉴规则，PreKill 仅在权威端成功结算胜利时生成一颗全队共享的对应宝珠，并禁止原版掉落。双人验证首胜、复战各一颗，败退无掉落。四位均用 MustAlwaysDraw 保留屏外预警，公共 MoveTo 在减速和停步时同步。NPC 与弹幕 ExtraAI、准备和退出时序见[包登记](packets.md)及功能规格。
- `SkyAiCommonPlayer.ModifyHitByProjectile` 只给本场标记 IgnorePlayerDefense 的敌弹加 100% 比例穿甲，保留普通减伤。`PlayerDisconnect` 在服务端移除成员，本机断开或 `UpdateDead` 时清理效果。四位 ModPlayer 分别实现 `ISkyAiPlayerHandler`，公共层按 K 调用 OnPrepare、OnBegin、OnEvent、OnEnd 或 OnForceAbort。仅 DeepSeek 接收治疗事件，ChatGPT 停用 op 3。本机同时只能绑定一场。
- Gemini（内部名 Neon）每招由权威端洗 20 格牌，17 格闪避。CanBeHitByItem 和 CanBeHitByProjectile 在成员与场区检查后过滤冷却。非专服端的 `NeonHitDetection` 用 `IL_Player.ProcessHitAgainstNPC`、`IL_Projectile.Damage` 在实际碰撞后、命中副作用前让攻击者本机抽牌，挂接失败拒绝入场。近战复用原生每目标挥砍冷却，弹幕按槽去重，`GlobalProjectile.OnSpawn` 仅清本场本机新弹对应槽。双人核对本人 MISS、同槽新弹、破晓之光附着和吸血，服务端不重判。
- `NeonHudSystem.ModifyInterfaceLayers` 仅对本机存活的 Gemini 参战者生效。未打开菜单或聊天时仅禁用当帧的 Cursor、Smart Cursor Targets、Gamepad Lock On。GeminiNeonOverlay 在 Player Chat 前覆盖战斗 HUD 与街机层，菜单打开时改在 Ingame Options 前绘制。保留原生输入和其他图层。双人核对旁观、背包拖物、地图、换装、聊天、设置、死亡和退场时的光标与遮罩。

以下三座的战斗实现留作参考。当前不加载 `DeepSeekLifeSystem`、`DeepSeekLifeOverlay` 和 `ChatGPTLink`，保留 `SkyAiClaudePlayer` 但不订阅 `On_Player.FreeUpPetsAndMinions`。星海 Gemini 的碰撞钩子和 Claude 展示机台不受影响。

- DeepSeek 的 `DeepSeekLifeSystem` 在非专服端通过 `IL_Player.Heal`、`IL_Player.ApplyLifeAndOrMana`、`IL_Player.UpdateLifeRegen`、`IL_Player.UseHealthMaxIncreasingItem`、`IL_Projectile.VanillaAI` 和 `IL_MessageBuffer.GetData`（66 号包）观察本机增血。匹配失败禁入。`SkyAiDeepSeekPlayer` 用 ResetEffects、PostUpdateMiscEffects 避开上限重算，PostNurseHeal 观察护士治疗。PostUpdate、系统 PostUpdateProjectiles 和 PostUpdateEverything 复查满血并提交死亡，PreKill 只拦非结算的低血死亡。HijackSendData 仅拦本机参战期间生命非正的 PlayerLifeMana（16），保留 PlayerDeathV2。 DeepSeekWave 的管道宽 46 px，速度 12.5 px/帧，两阶段缺口分别为 20、15 格。
- DeepSeekBoss.UpdateLifeRegen 对负恢复及扣血粒度按 8% 缩放，跨帧保留余数。保存线程在 `PreSavePlayer` 保留本轮生命快照，`PostSavePlayer` 释放。`IL_Player.Serialize` 用同锁读取替换唯一的 statLife 字段读取，跳过 SerializedClone。Kill、UpdateDead、OnRespawn 只清战斗状态，PlayerDisconnect、OnEnterWorld、系统 PreSaveAndQuit 和 OnWorldUnload 兜底退场。`DeepSeekLifeOverlay` 通过 ModResourceOverlay 的 PreDrawResourceDisplay、DisplayHoverText 和 `On_HorizontalBarsPlayerResourcesDisplaySet.DrawLifeBarText`、`On_CommonResourceBarMethods.DrawLifeMouseOver` 隐藏原生生命与提示。DeepSeekLifeSystem.ModifyInterfaceLayers 在 Resource Bars 后绘制反向量表。双人核对三套资源栏、蓝条、临界回血、同帧扣血、自动保存、断线与重生。
- Claude 的 `SkyAiClaudePlayer.Shoot` 在场内射手本机保留贴身挥砍弧，封印远程近战射弹和非鞭召唤。ClaudeBoss.AcceptProjectile 复查近战来源并优先放行鞭。枪弓改为一发原弹药，仅 gunProj 补一次 PickAmmo。普通法器单发隔次拦截，多发由 ClaudeSealGlobalProjectile.OnSpawn 丢弃偶数发。引导和区域法器通过 ModifyManaCost 三倍耗蓝。On_Player.FreeUpPetsAndMinions 保护被拦召唤的槽位。本人已有仆从、哨兵和子弹在 PreAI 清除。PostAI 约束弹药与追踪法弹方向，终极棱镜本体、激光和豁免引导弹的子弹保留转向。ClaudeMirror 仍同步外观和体积。双人核对剑身、弹药、鞭子、离场重招、丢弃弹与旁观者。
- ChatGPT 的 `ChatGPTScaling : GlobalNPC` 仅对木偶在公共缩放后改用活跃人数线性倍率。单人生命上限随 ExtraAI 同步。攻击者本机 `SkyAiChatGPTPlayer.ModifyHitNPC / OnHitNPC` 按有效伤害占单人上限的比例，立即扣自身最大生命的三倍对应份额，余数累计，帧末合并同步。致死反噬先保留 1 血，原生 28 号包发出后由 PostUpdateEverything 调用 FlushRecoil 结算。仅同一战局仍在进行时刷新 120 帧计时，退场立即清零。UpdateLifeRegen 和 NaturalLifeRegen 抑制正恢复与钯金计数，不改药水治疗。保留 `ChatGPTLink` 的 vampireHeal、ghostHeal 拦截和 SoulDrain 免疫。
- 以上手动订阅均由 Load 注册、Unload 成对解除，量表的 Install / Remove 由 DeepSeekLifeSystem 调用。重载后验证无重复触发，另测不同座并发、晚到旁观、死亡重连和跨图清理，卫星应仍可正常狙击。

## 穹顶之外 · 乱码祭坛与乱码王

乱码王已撤下。保留旧档记录和遗址保护，不再生成祭坛、接受投珠或触发召唤。下列战斗钩子为原实现说明。

- `SkyAiWorldSystem` 在四座选址后调用 `GlitchAltarSystem.EnsureAltarSite`。复用 SkyAiWiringSystem 的致动与换墙拦截，按祭坛蓝图和实物类型认领专用块、共用机台部件、屏幕墙和机壳墙。专用块不写回四座类型表。检查原座核心映射和玩家邻格仍正常。
- `GlitchCurseSystem` 订阅 OnBossSpawned，非专服端在 Load / Unload 成对挂接和解除两处 IL。tML v2026.10.3.1 中，`IL_Player.ProcessHitAgainstNPC` 在存入 HitModifiers（`IL_01DE`）后、施加状态前判定，MISS 设挥砍冷却并返回。`IL_Projectile.Damage` 在 Colliding 成功并存入目标 NPC（`IL_0E77`）后判定，MISS 跳回原生碰撞失败分支以恢复 netOffset。按指令序列定位，只处理本机攻击乱码王，其他 NPC 继续原流程。挂接失败时禁止本机攻击该 Boss。与 Gemini 的 NeonHitDetection 共存，重载后核对两者都只抽一次牌。
- `GlitchWeaponSourceGlobalProjectile` 按弹幕实例记录本机在天空发射的武器类型、使用时长、动画时长、实例号、召唤标记与 Buff。同一持有者的子弹继承父弹来源。每弹独立记录碰撞冷却，禁召期间 CanDamage 阻止本人新生仆从和哨兵造成伤害。
- `GlitchCurseGlobalItem` 按物品实例分配本地 WeaponId，随 Clone 保留。PreDrawInInventory、PreDrawInWorld 和 ModifyTooltips 仅在本机中咒时替换图标和提示文字。CanUseItem 按本机实例锁拦截，背包画红色斜杠。以上钩子与 `GlitchWeaponSource.From` 通过 `CanBeCursed` 仅豁免 `LucidSnapshotCase` 本身，佩戴者和其他物品仍按原规则处理。GlitchCurseSystem.PostDrawTiles 画本机投影，不生成物品。
- `SkyAiGlitchPlayer` 仅给乱码王敌弹加 100% 比例穿甲。召唤或战中入场激活本机诅咒，命中与 MISS 共用判定。禁召时 CanUseItem 拦召唤武器，PreUpdateBuffs / PostUpdateBuffs 清理召唤 Buff，后者再设当帧免疫。GlitchCurseSystem.PostUpdateEverything 调用 FinishTick 清除本人仆从和哨兵、处理一次待弹武器并更新投影拾回。SaveData / LoadData 只保存明确拒付的待退宝珠位图，OnEnterWorld / PostUpdate 重试入包，见[包登记](packets.md)。死亡、离场和胜利保留诅咒，OnEnterWorld、ClearWorld、PreSaveAndQuit、OnWorldUnload 或离开天空清除。
- 双人对照场内外背包、掉落和详情，检查切武器后子弹命中、同型备用武器、鼠标槽、星尘守卫重生、鞭与药水 Buff、死亡复活及切图恢复。详见[乱码王](../features/sky-ai-sanctums.md#右上角乱码祭坛神殿与乱码王glitch-king)。

## 世界仅供参考（原梦醒留影匣）

- [世界仅供参考](../features/lucid-snapshot-case.md) 由 `LucidSnapshotPlayer` 按玩家维护装备标记、拖拽、840 帧共用冷却、480 帧摄影及 90 帧翻页和拒死演出。功能栏 `UpdateAccessory` 写入装备与隐藏标记，PostUpdateEquips 赋予控制减免、防击退、免摔、呼吸与持续飞行，PreUpdateMovement 仅操作本地无翼起飞和悬停。UpdateDead 清除演出与进行中的手势，卸装不清冷却。远端伴灵只读原生已解锁功能槽 3..9。客户端 `LucidRealityVisualSystem` 在 PostDrawTiles 和 ModifyInterfaceLayers 绘制，配合 `FerStarrySky` 管理天空和滤镜。自定义包 20..27 见[包登记](packets.md)。
- 仅客户端在 `On_Main.GetPreferredBGStyleForPlayer` 取最终地表背景槽，`On_SkyManager.DrawDepthRange / ProcessTileColor / ProcessCloudAlpha` 在本机梦境或摄影天空启用时接管绘制、染色和云量，缝星天幕同步让位。`LucidFilterPriority` 在 `IL_FilterManager.Update` 和 `EndCapture` 保留外部滤镜更新名额，仅在 `Filters.Scene` 按翻页、摄影（含 Sepia 回退）、梦境顺序选首个激活且可见的滤镜独占绘制，保留 OnPostDraw 与界面。任一挂点不匹配时告警并沿用原版筛选。双人分测满额滤镜、小眼睛、附近摄影、翻页、死亡、卸装和切图后的恢复。
- `LucidSnapshotPlayer` 的 PreKill 只由本机角色拦截非 PvP 的生命归零，DeepSeek 倒血期间禁止拒死、回血和反击，单机与服务端检查本人战局，本机另查 Active。ChatGPT 的致死反噬即使在胜利退场后也须结算。仅本机 `SkyAiChatGPTPlayer.FlushRecoil` 调用 KillMe 期间置位 ResolvingLethalRecoil，PreKill 据此放行反噬，finally 清除标记。普通受击仍可拒死。回满后同步 PlayerLifeMana，设置 120 帧无敌与 1800 帧冷却，单机直接反击。联机仅在原生 HurtInfo 经 OnHurt 记录非 PvP 致命命中后 30 帧内处理一次本人 27 号申请。服务端选定 1400 px 内合法敌人，创建零伤害 `LucidRetakeStar`。纸飞机禁用原生伤害和 PvP，权威端独占施放者与目标引用，逐帧复核装备、目标类型、存活、距离和战局资格，抵达时通过 StrikeNPC 结算一次 192 万，避免原生弹幕伤害 Int16 截断。蓄力、抓条、收弹均为短期交互，不存档，服务端只向本人回执数量、翻页与回血。ProcessTriggers 优先处理血条，普通拖拽保持独立于渲染。
- `NeonHudSystem.IsMaskingActive` 在客户端检查本机功能栏佩戴状态。佩戴时保留准星并跳过 Gemini 遮罩，摘下后按原战局规则恢复。双人验证佩戴、摘下、ESC、鼠标持物、死亡与重连，不影响旁观者、战局回执和闪避判定。
- `LucidRealitySilenceGlobalNPC` 按实体挂载于非友好非小动物及初始友好的圣殿 Boss，OnSpawn 清零，SendExtraAI / ReceiveExtraAI 在字节流写 Int16 沉默计时，在位流依次写 noGravity 和 noTileCollide 各一位。仅权威端决定物理标志，沉默开始、脱离实心砖开启碰撞及结束恢复时设置 netUpdate。客户端只在接收沉默及首次恢复包时应用标志，即使本地计时先归零仍接收恢复。ModifyIncomingHit 对沉默目标施加一次 1.8 倍易伤，`InLucidTrueDamageStrike` 仅在匣子计算命中时忽略防御并抵消小于 1 的正 takenDamageMultiplier。再次摄影刷新时长和剩余段数，由最后一次施放者结算，不叠乘易伤。HitEffect 在权威端记录沉默期间命中伤害，包括最后 45 帧内的 12 段显影，累计最多 1200 万。自然结束时对仍合法的目标结算 192 万加记录值两倍，提前失效无终结。
- `LucidSnapshotCase` 的 `PreDrawTooltip` 在客户端用 `LucidLetterTooltip` 绘制信纸，`PreDrawTooltipLine` 保留词缀、价格和其他模组的附加行。字库未就绪时交回原生绘制。双人分别翻面并改键，确认只影响各自的界面。
- `LucidBattleDialogue` 只管理当前客户端的喊话。由 `LucidRealityVisualSystem` 更新，独立界面层将伴灵投影到屏幕坐标后绘制，换世界时清空。喊话与伤害结算相互独立，不发送新网络包。
- 权威端对翻页、摄影和 `LucidSnapshotBurstSystem` 每段爆裂按 realLife 主体去重。圣殿 Boss 复用 SkyAiBoss.Allows，拖拽目的地也须在场内。所有消弹均核验圣殿弹幕所处战局与施放者成员资格、场区。双人核对普通城镇 NPC、旁观与离场、锁血、重复触发、多人连续摄影、掉线换人和沉默结束后 AI 恢复。

## 裁霞破晓剪

- [裁霞破晓剪](../features/dawnweavers-shears.md)由弹幕归属端处理输入、前冲、穿针与各段伤害。第 11 帧满三针锁定强化后，第 11～16 帧可前冲最多 24 格。普通剪和第 17 帧才锁定的强化剪均不前冲。仅归属客户端在前冲起止用原生 `PlayerControls` 同步位置。双人验证松手、撞墙和切武器后落点一致，旁观端不再执行位移。
- 手持弹幕 `ai[2] == -1` 标识已锁定强化五连剪，掉针不降级，收招或中断时归零。ExtraAI 格式不变，先同步针脚数量和每针的目标槽、相对偏移，再同步回收路径的点数与世界坐标。首剪按零至三枚有效针脚分别冻结 0、2、3、4 个路径点，有针时首点为剪口，连续命中同一主体时重复记录首针锚点。强化剪每隔 2 帧结算一次近剪和仍有效的针脚，末剪有路径才回针，跳过零长段。双人核对中途丢针、遮挡、打断和同一主体被两人同时穿针时的独立结算。
- `DawnweaverSky.PostDrawTiles` 只在客户端跟随满三针合剪的玩家绘制局部黎明。各自的天幕独立跟随，不修改全屏天空。`LucidDreamcoreSkySystem.OwnsSky` 生效时跳过绘制。双人分别核对同时合剪、与巡夜匣天幕同屏、切武器、死亡和重新加入后的画面与各自伤害。

## 缝星巡夜匣

- [缝星巡夜匣](../features/stitched-starlight-valise.md)与星月夜巡匣共用攻击和绘制逻辑。两种匣子通过独立的 `ModPlayer` 和精确弹幕类型区分冷却、随从和领域。仅归属端发射、触发圆舞曲和结算替伤。两种领域同时生效时优先由星月夜巡匣替伤。
- 星浪的 `ai[0..2]` 依次记录星爆状态、安可标记、追击目标槽加一。卡尔顿的三个槽依次记录命中计数、耐久、旋转剩余帧，ExtraAI 依次写入 Byte 追击目标槽加一和 UInt16 破损次数。圆舞曲的 `ai[0]` 记录半径。
- `StitchedStarryDomain` 的 `ai[0]` 记录星陨计时，`ai[1]` 记录已过帧数，供中途加入者恢复剩余时间。客户端按该领域绘制局部天幕，不激活完整版天空。无新增自定义包、世界数据或玩家存档字段。双人复测同时开安可、切武器、转火、替伤和重连。

## 原版物品平衡

- [原版物品平衡](../features/vanilla-balance.md) 由 `Common/VanillaBalance/` 管理，同开 `CalamityMod` 时整组不注册。物品默认值、装备、Buff 和提示由各组 GlobalItem、GlobalBuff 和 ModPlayer 调整。冷却使用原生 Buff 同步，攻击者本机按命中时手持物结算召唤惩罚。冲击枪激光用原生 27 号包同步的 `ai[2]` 记录上次伤害，负值表示十倍已触发，命中设 `netUpdate`。鞭炮复用原生标记移除，幽灵面具仅处理原生套装来源的追踪弹。无新包号、ExtraAI 或存档字段。
- `VanillaWeaponProjectiles` 在 `IL_Projectile.VanillaAI` 中只调整乌鸦追敌时的目标速度，保留原版转向惯性和 DeepSeek 治疗钩子。`WhipTagBalance` 修改 `IL_Projectile.Damage` 的原生召唤标记累加，保留 Gemini 和乱码王碰撞过滤。饰品在非专服端过滤 `IL_Player.Hurt` 的两处随机闪避，本机 `ConsumableDodge` 处理共用冷却。`ArmorBalanceSystem` 修改 `IL_Player.UpdateManaRegen` 星云计数阈值与 `IL_Player.DashMovement` 耀斑冲刺，匹配失败记录警告并保留对应原值。
- `UtilityBalancePlayer` 挂接 `On_Player.ItemCheck_UseTeleportRod`，原生传送和图书馆校验通过后才延长混沌。借 `On_Player.CanNPCBeHitByPlayerOrPlayerProjectile` 拦盾冲和踩踏，配合玩家与 NPC 命中钩子禁止 Boss 战打假人，不覆盖其他免疫。所有手动挂接在卸载时解除。双人重载后复测闪避、套装、叠鞭、切武器、假人和传送，见功能文档。

## 肉后至月初可选支线

协作者注意，本次追加了[包 64～66](packets.md)、世界数据、物品同步和全局掉落。两端需同步更新。旧世界缺键从零开始，已存在的建筑不自动改造。新增代码位于 Common/Hardmode，设计与测试索引见[交付清单](../features/hardmode-delivery.md)。

| 世界系统 | 存档键 | WorldData 顺序 |
| --- | --- | --- |
| Expedition | HardmodeEvidence，Int32 位集，按 Record 定义 | UInt16 证据，世界共享 |
| UnderworldTransit | HellStation，Point 像素坐标 | 仅权威端 |
| NightShiftSystem | NightShiftUsed，bool | bool 当夜使用、byte 阶段、打卡、配额、UInt16 间歇、Vector2 工钟及西东两站，共 30 B。读档不续战 |
| FoundryWorld | SeventhFoundryBounds，Rectangle | X、Y、宽、高各 Int16 格，空矩形表示未建 |
| FoundryAccess | SeventhFoundryPatterns，byte | byte 位 0～4 分别为刀、枪、风箱、吊灯、泵 |
| Workshop | ForgeJobs、ForgeProduction 为 Int32，ForgeAir、ForgeStock 为 byte | UInt16 工序、byte 风压、库存、工位、锻造剩余帧，共 6 B。锻造中读档退回已上坯 |
| Salvage | ScrapQueue、ScrapDelay，Int32 | 仅权威端轮转与计时 |

- SupplyDrops、Witnesses 为全局掉落和击杀记录入口。空白笔记本补给包含在馆内参战者，每人发放后恢复原币值。ArchiveComputer 只追加调查，不替换原电脑交互。调查、泵站、锻造、发奖与出生点位均由单机或服务端判定。
- 调查册使用 HardmodeEvidence 原有的最高两位。位 14 记录菲尔的门窗对白，位 15 记录旧门票。旧档已有叠票密文时补记门票，保存键、WorldData 长度和顺序不变。借阅索引翻页、票面朝向和读数界面只在本机处理。联机双方需支持包 65 的动作 14、15。
- 泡芙船长 ai 为球场中心 X、基准 Y、回合计时、腹部状态。ExtraAI 顺序为场次、生命上限、生命、轮次四个 Int32，待发第二球、漏接两个 bool，接球数 Int32，再写两球。每球 byte 阶段，非空时追加 byte 年龄、起终两 Vector2、byte 接手人和 bool 接力。海浪绑定槽和场次。
- 午夜工队 ai[3] 负数标记班次，正数为工程师槽加一。总工程师 ai 为场次、时钟、断臂位集、离场计时，负时钟表示过载。双臂 ai[0..1] 绑定本体槽和场次。本体与双臂各追加两个 Int32 传生命上限和生命。清场只认本次归属。
- 高炉守卫的 WeaponBlank 用 ai[0..2] 同步图纸、耐久、计时，StrayGear 用 ai[0..1] 绑定武器坯和速度。参与名单仅权威端保留。ForgeWeapon 以 ForgeRefit 和 1 B 同步改造。TrialStamp 只附于四把地狱武器，键 Trial、同步 bool。仅标记品禁出售与微光。紧急停机和宠物使用原生 Buff。
- 其他玩家主动武器由持有端创建弹幕，装备连击与操作计时不写入世界。多人重点测晚加入、死亡退场、存盘重载、重复领取、改造期间换槽、跨阶段补查和旧档空地二次验空。
- WeaponPoses 仅在客户端绘制时调整本支线武器的唯一手持图层。WeaponTrace 仅在客户端为 ArsenalShot、ForgeShot 采样轨迹与绘制特效，瞬移超过 96 像素时截断。弹幕和直接近战命中共用 WeaponImpact 的本地短闪，不写入攻击状态、网络包或存档。

## 闭园后的郊游线

协作者注意，本轮新增[包 67 和 65 的两种动作](packets.md)、WorldData 字段及世界键 ParkStamps。两端一起更新。[游园手册](../features/park-outings.md)只开放本支线配方，不参与原本的结局和月后入口。

- OutingLog 存一个 byte，缺省零，位 0～2 为灯塔三场，3～5 为地下沙漠、雪原、丛林。第六枚后的总奖由低六位全亮推导。WorldData 同顺序一个 byte，无角色存档。
- TrailRoutes 临时状态不存盘。WorldData 先写 byte 活跃位图，再按沙、冰、林顺序各写一份对应的活跃线路快照，格式为包 67 除类型外的 31 B。局中只在变化时发单条。寻址不改图格，沙堆答案仅在权威端。
- PierLantern 由权威端生成友方投影，ai[0..2] 是难度、局号和帧龄，ExtraAI 依序为雾位图 byte、6 个方向 byte、6 个 UInt16 修订号、3 个曝光 byte，共 22 B。无掉落。午夜大检修、泡芙船长和高炉失控均检查灯塔占用。
- TrailRoute 在 PostUpdatePlayers 记录本机短期轨迹，TrailGuide 与 TrailSign 是持有者生成的无伤弹幕，原生同步。指引 ai[0] 表示探测标识或引路剩余帧，ai[1..2] 为第二段终点，路牌 ai[0] 为八方朝向。手册页、纪念灯箱小车及读票提示只在本机显示。

## 浮光矿与空岛饰品

- [浮光矿](../features/aetherglint.md)由单机或服务端的 `AetherglintSystem.PostUpdateWorld` 在困难模式主世界首次生成，后续黎明余量低于目标一半时最多补 3 簇。协作者请留意新增世界键 `AetherglintSeeded`，仅首次成功后存 true，缺键的旧档可补生。每簇走原生 7×7 图格同步，首次提示走本地化聊天。采矿由 tML 放置物映射掉落单件，无新增自定义包或 WorldData 字段。
- 巡空徽章在 `UpdateAccessory` 加一次通用伤害，常驻 12%，竖直速度绝对值超过 0.5 时改为 20%。云城探针用 `UpdateInfoAccessory` 保留金属探测，在 `UpdateAccessory` 开启全深度原版探宝、`pickSpeed` 减 0.25，并置 `equippedAnyTileRangeAcc`，与加长握爪及其升级品共用 3 格距离加成。
- 折风舵由 `WindturnRudderPlayer.ResetEffects` 每帧清空装备标记，`UpdateAccessory` 重设后在 `PostUpdateRunSpeeds` 按当前重力判断升降。竖直速度非零时 `runAcceleration` 乘 1.35，仅下落时 `runSlowdown` 乘 1.45，不改水平速度上限。骑乘、攀绳或抓钩固定时，徽章保留 12%，折风舵无效。双人核对首次提示、黎明补矿、重连、独立装备和反重力方向判定。

## 四职业成长饰品

- [职业饰品](../features/class-accessories.md)的 `ScopeCriticalRoll` 在攻击者本机的 `IL_Projectile.Damage` 普通暴击分支按开火位置到受击点的距离调整原始单次判定阈值，保留召唤标记及碰撞钩子。`ClassAccessoryPlayer`、`ClassAccessoryShot` 在归属端记录余温、开火点、魔法扣费与命中，按发射来源及同玩家父弹关联，魔力原生同步。
- [指挥铃](../features/conductor-bells.md)在 `On_Player.MinionNPCTargetAim` 原生选敌完成后或本人弹幕命中时开演。`WhipTagBalance` 在同一次晨星和迪朗达尔暴击判定中加入本人的合奏概率，保留鞭炮必暴。灾厄启用时仅由 `ConductorRoll` 尝试扩展原生晨星判定，与本模组鞭标平衡互斥。四条线均未增加网络包或存档字段。

## 星海 · 千帆港

- `HarborInterface` 在客户端 UpdateUI 关闭布鲁诺对话，按开放航区绘制海图和船坞。ModifyScreenPosition 仅为乘员平滑前移镜头。乘员过场使用界面末层，隐藏 HUD 时由成对挂接和解除的 On_ScreenDarkness.DrawFront 补绘。HarborPlayer.SetControls / CanUseItem 限制航行和船坞确认期间的操作，ShipyardPickup.CanPickup 在普通角色本人已就绪时暂缓拾取，避免占用回收空格。服务端和客户端需同步更新港口包及 WorldData。

- `HarborPlayer` 在 PostUpdateEquips 和 PreUpdateMovement 限制本海区飞行，`StarTidePlayer` 处理浮潜。`HarborSystem.PostUpdatePlayers` 校正船、乘员、边界和进出屋状态，并在权威端巡检房屋。星海其他区域通过 ReleaseToStarSea 接收玩家。`HarborRoomGuard` 限制星海已登记室内的门口、外圈及 Claude 机台保护区置物。
- [诅咒林泽](../features/shaman-grove.md)沿用港口的镜头、过门、航船和地图遮挡。航区 3 室外禁空，两个街机厅内均可自由飞行。林泽陆地禁用星汐和极光。客户端 GroveView 复用背景层和墙后立面，并按水量绘制染色。GroveGuard 保护门槛、码头落点、室内外壳与叶座，成对挂接和解除 On_Wiring.DeActive / ReActive，拦截保护格致动。GroveSpawn 在 EditSpawnRate 和 EditSpawnPool 排除村内和室内的自然刷新。双人分别留在沼泽、村内和不同树屋验证。
- `HiddenArcadeView` 复用地图采样、镜头和 ScreenDarkness 绘制钩子，在星海遮挡港区、林泽室内与 Claude、Neon 两处保护区。成对挂接和解除 `On_Main.DrawMap`，仅在 Neon 厅内跳过原版小地图、透明地图和全屏地图。旧天穹仍按原有街机规则。`StarTideSystem` 在本地海区激活 Background 层，`HarborView` 和 `HarborInterface` 分别绘制世界标记、船和交互界面。画面效果不决定登船与传送结果。
- 千帆港立面、拱廊和室内海景玻璃挂在 `On_Main.DoDraw_WallsAndBlacks` 的原版墙面之后，室内只按当前房间的玻璃墙绘制。推门时，`HarborView` 在 `Main.OnPreDraw` 缓存一次街景，在 `On_Main.DrawPlayers_BehindNPCs` 的原版绘制之前淡出外墙，复用 `HiddenArcadeView` 的最终遮挡隔开其他房间。三处仅本机生效。过门由权威端校验后通过 29 号包同时下发房号和落点，联机双方须一起更新。
- `HarborResidentSystem` 权威端补生、去重，居民按房号固定，停业时移到街口。旅店客人由 `HarborStrangerSystem` 另行维护，停业时离开。`HarborResidentTrade` 仅拦截这些居民的无效交易。双人进不同房间、破墙、搭船和断线验证见[千帆港](../features/thousand-sails.md)及[包登记](packets.md)。

## 星海 · 萨满部落

- `HarborInterface` 提交叶座和蓝星交互，`HarborSystem` 同步世界摆叶位，`HarborPlayer` 校验距离、持叶与安全落点。机台授权独立于房号，Constrain 放行保护区内的飞行，死亡、断线、回程和越界时清理授权与战局。GroveView 只在本机 19 号房绘制悬浮叶与微光。

- `GroveResidentSystem.PostUpdateNPCs` 在权威端补齐并去重八位村民，`PostUpdateEverything` 在本机关掉失效的交谈。村民按房间与航区过滤绘制、悬停和交谈，室内跟随树屋淡入。GroveGuard 保护巡游路线和脚下地面。
- `GrovePlayer.SaveData/LoadData` 保存角色见面位图和已领叶子标记，加入时 `SyncPlayer` 恢复到服务端。村长赠予、补领和双人验证见[包登记](packets.md)。
- `GroveSpawn.EditSpawnRate/EditSpawnRange/EditSpawnPool` 在林泽限定自然生成和两岸候选池。两种诅咒怪物在 AI 内检查林界并按岸别限制命中，灵弹越界自毁。原版和其他模组的敌怪不套用该追击逻辑。
