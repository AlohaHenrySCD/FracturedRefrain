# 穹顶之外 · 四位 AI 守望者

开发规格，基线 `t3/sky-satellite-rework` @ `513c20fbf19b1aec34dd7d9c9a4146975fe18b12`，本机 SDK 和反编译源码均按 tML `v2026.10.3.1` 核对。以下新坐标、招式数值、包号和资源名是本功能的实现约定，尚未完成实机试打。每秒 60 个游戏更新帧，坐标向右、向下为正，1 格 = 16 世界像素。所有区间含两端，程序转 Rectangle 时宽高加一。

四座建筑分别驻守 Gemini、DeepSeek、Claude、ChatGPT。穿过碎穹即可找到她们。对话首键挑战，次键讲规则，战后首键复战，核心右键也可发起。每座独立、不限次数、无需消耗，无前后顺序。按月后战力设计，沿用碎穹的进入条件，调试棱镜进图也能打。每次胜利全队共享一颗宝珠，Claude 掉火之宝珠，DeepSeek 掉水之宝珠，ChatGPT 掉光之宝珠，Gemini 掉暗之宝珠。无钱、心星、Boss 药水、袋、奖杯或新配方。首次胜利还会改变该座对话、核心灯色和浮标文案。四位是番外 Boss，不因机制强度增设停火、降防、降减伤、解除闪避或治疗补偿。

## 世界基线与蓝图

基线见 [碎穹](shattered-firmament.md)、[子世界入口](../../Common/Subworlds/ShatteredFirmamentSubworld.cs)、[地形](../../Common/Subworlds/FirmamentTerrain.cs)、[往返与存盘](../../Common/Systems/ShatteredFirmamentSystem.cs) 和 [卫星](../../Content/NPCs/Bosses/Orbit/SkySatellite.cs)。

- `ShouldSave=true`，3200×1400 格，地表 1650、岩层 1750。出生云顶 X=1595..1605、Y=1170，次行 X=1597..1603、Y=1171。云台 X=1384..1816、Y=598，共 433 格，天域平台 style 22 每 48 格占 17 格。地形版本 4 起，顶部 500 格整片留空。旧图保留 Y=98 的云台。主世界残岛的 Y≈94..115 与此图无关。玩家顶部 Y≥1340 格可返回，勿拦截羽落、棱镜和跨图冷却。
- 卫星自动生成仍暂停，新图中心 Y=551 格（旧图 Y=51 格），起伏 ±12 px，碰撞 576×208 px，巡航中心 X=1600±45 格，追踪限 X=61..3139。玩家**中心** Y=500..670 格进入高空交战（旧图 0..170），低于交战区时 每 150 帧轮选一人狙击，51 帧跟随、33 帧锁定、18 帧生效，宽 60 px，基础 50、大师 300。四座都在低空，照常吃狙击。绝不查 `DownedSkySatellite` 来限制挑战，不用全局“有 Boss”排斥，不改卫星选人、音量、镜头、弹幕或击杀逻辑。

### 坐标和边界

中心 C 为地块坐标，局部 (u,v) 的像素中心为 `16*(C+(u,v))+(8,8)`。K 是永久编号和掩码位号。四座统一建筑包络 B = ±80×±48（161×97 格），保护检查区 P = ±104×±72（209×145 格）。表中 X、Y 分别给出闭区间，以下为地形版本 4 的默认位置。旧版两侧中心 Y=420、中间两座 Y=830。所有建筑保持原尺寸，按实际中心计算边界。

|K / 建筑|默认 C|B 的 X / Y|P 的 X / Y|核心中心格|
|---|---|---|---|---|
|0 Gemini · 信号塔|520,870|440..600 / 822..918|416..624 / 798..942|520,908|
|1 DeepSeek · 潮汐井|1080,1080|1000..1160 / 1032..1128|976..1184 / 1008..1152|1080,1118|
|2 Claude · 折页工坊|2120,1080|2040..2200 / 1032..1128|2016..2224 / 1008..1152|2120,1118|
|3 ChatGPT · 牵丝剧场|2680,870|2600..2760 / 822..918|2576..2784 / 798..942|2680,908|

玩家中心在 A = `|u|≤88, |v|≤56` 所含格内才可交战，出界连续 90 帧退场，越出 P 立即退场。弹幕中心离开 A 销毁。驻守者位于 (-5,37)，核心占 [-1,1]×[37,39]。战斗体从 (0,-16) 出发。

**街机机台。** 四座共用边框、灯牌、扬声器、操作台、灯条、按钮、平台 7 种物块和屏幕、机壳 2 种背景墙。屏幕覆盖 ±68×±39，侧门在 y=-13..18 贯通。所有蓝图物块及两种背景墙涂夜明漆。每座有 24 盏非实心 2×2 主题灯，上下各 8 盏，左右各 4 盏，避开侧门、核心和按钮。屏幕墙以 72% 白光和 28% 主题色混合，每通道约 0.32～0.42，灯牌、灯条、挂灯和核心另外提供局部照明。顶部灯牌由客户端 PostDrawTiles 绘制。Gemini 的枚举、类、资源路径、本地化键和存档仍用 `Neon`。

[SkyAiLayout](../../Common/Systems/SkyAi/SkyAiLayout.cs) 的 Plan 定义现行逐格蓝图，LegacyPlan 仅用于辨认旧址。专用物块按登记位置、蓝图和类型保护，原版平台和玩家建筑不受保护。核心交互校验全部九格，缺格可用 NPC 对话。

### 旧档无损补建是前置条件

[现有 BuildTerrain](../../Common/Systems/ShatteredFirmamentSystem.cs) 只建新图。已有图在 WorldIO 恢复后按空地补建。

1. 新图仍由 `Generate → BuildTerrain(false) → BuildSky` 创建新版地形并写 4，再调 `SkyAiWorldSystem.EnsureSites()`。**已有图**的 `PostReadFile` 在 WorldIO 恢复后、`base.PostReadFile()` 前只调 EnsureSites。`BuildTerrain(true)` 无写入返回。已有图任何版本都不重跑 BuildSky，不改变版本、出生点、地表、云台或卫星进度。老图本来缺云台也不强补云台。缺键按地形版本 0 处理。机台布局版本 `SkyAiLayoutVersion` 独立保存。
2. 仅 `InFirmament && Main.netMode != NetmodeID.MultiplayerClient` 且尺寸相符时，按 K 升序独立处理未建座。已建位优先，不因缺砖、缺核心或坐标无效而重新选址。坏记录隔离该座并报定位错误。缺标记但找到本座自制砖/灯/核心时，只有唯一完整核心、中心合法、固定砖指纹吻合才认领，其他情况只报警，不另建。旧档没有任何本座痕迹才走空地搜索。
3. 候选偏移 `(dx,dy)=(64i,64j)`，i=-3..3，j=-2..2。按 `(i²+j², |j|, j, i)` 升序，首选原位。P 必须距图边至少 64 格，完全在 Y=740..1250（旧图 Y=240..1250），避开 X=1320..1880 的贯通竖井、实际出生点 ±96 格方框、其他已登记或本轮预定 P。35 个原始候选先过滤边界和竖井，四座在默认地图分别剩 21、24、24、21 个（旧图为 28、30、30、28），之后再验占用。只用实际获选中心计算 NPC、核心、战斗和同步。不要搬动或覆盖已有格来强凑四座。
4. 参考 `FirmamentTerrain.Vacant` 并扩展。扫描整块 P，遇 HasTile、非空墙、液体、四线任一、致动器或已虚化、涂色、隐形/发光涂层、半砖或斜坡即拒绝。查 `Main.chest`、`Main.sign` 的占地、`TileEntity.ByPosition` 锚点及已知对象实际占地、活跃玩家碰撞箱。任一相交则跳过。自制格用 `TileFrameX/Y` 直接布帧，街机平台按相邻格写入端点和中段帧。
5. 权威端逐座备份 B 内的格值，直接写入并验证蓝图、墙和保留格，失败整座回滚。新建成功才登记中心。旧档缺 `SkyAiLayoutVersion` 视为 1，在原中心只清除符合旧蓝图、类型和帧的旧件（含 style 22 平台），保留核心，避让异物、已有墙、液体、线材、涂层、实体、家具支撑及玩家。版本 2 不拆旧件、不重算平台帧，仅为墙型、位置和物块帧匹配的机台格补夜明漆，在空闲屏幕墙上补灯。箱子、标牌、物块实体及其支撑、玩家改动均保留，灯位有冲突就跳过整盏。备份与回滚包含 TileWallBrightnessInvisibilityData，写后校验物块和墙的夜明标志。已登记座均成功后才记版本 3，失败在下次读档重试。保留原坐标、击杀位与地形版本。在线时按 ≤48×48 格同步区块，再发 WorldData。

## 文件归属与接口

本节是后续实现的独占写边界。路径均从仓库根算起，`{N}` 精确展开为 `Neon`、`DeepSeek`、`Claude`、`ChatGPT`，大小写固定。每个新 .cs 主类与文件同名。资源与代码可分人，PNG 的唯一清单见文末。

|唯一负责人|文件|职责|
|---|---|---|
|公共集成|现有 `Common/Subworlds/ShatteredFirmamentSubworld.cs`、`Common/Systems/ShatteredFirmamentSystem.cs`|只接新旧入口、消除已有图清空、处理下述难度信息。保留可选库隔离，不改 FirmamentTerrain、SkySatellite、Fer、图书馆。|
|公共集成|`Common/Systems/SkyAi/SkyAiWorldSystem.cs`、`SkyAiLayout.cs`、`SkyAiTile.cs`（后两者同目录）|存档、选址、施工、保护和驻守。定义 `enum SkyAiKind : byte`、`TryGetCenter(SkyAiKind, out Point)`、`IsDowned(SkyAiKind)`、`EnsureSites()`。SkyAiTile 为抽象 ModTile。|
|公共集成|`Common/Systems/SkyAi/SkyAiEncounterSystem.cs`、`SkyAiBoss.cs`、`SkyAiProjectile.cs`、`SkyAiSession.cs`（同目录）|每 K 一场，战局号、成员、发包、阶段时钟、瞄准快照、命中准入、清场与结算。其中 SkyAiBoss、SkyAiProjectile 分别继承 ModNPC、ModProjectile，均抽象。|
|公共集成|`Common/Net/PacketType.cs`、`Common/Net/PacketHandler.cs`、新 `Common/Net/SkyAiPackets.cs`|唯一收发入口，复用现有 Mod.HandlePacket，统一长度校验。|
|公共集成|`Content/Tiles/SkyAi/{N}/{N}BrickTile.cs`、同目录 `{N}LampTile.cs`、`{N}CoreTile.cs`|12 个主题物块，另有 Tiles 和 Walls 下的 SkyAi/Arcade 共用件，生成和保护由同一负责人实现。|
|公共集成|`Localization/{zh-Hans,en-US}/Mods.FracturedRefrain.{Common,NPCs,Projectiles,Tiles}.hjson`、`docs/contracts/{packets,shared-hooks}.md`、`docs/features/{shattered-firmament,sky-ai-sanctums}.md`|合并文案及契约，中文与英文模板同键。通知协作者包号、存盘和共享挂钩。|

四位负责人分别只写本行的 `N`。每行共同含 `Content/NPCs/Bosses/SkyAi/{N}/{N}Boss.cs`、`Common/Players/SkyAi{N}Player.cs`。弹幕列文件在 `Content/Projectiles/SkyAi/{N}/`，附属列在 `Common/Systems/SkyAi/{N}/`。禁止相互编辑公共文件，先由公共层固定接口。每座的驻守与战斗形态使用同一 NPC 类型的不同状态。

|N|弹幕 .cs|附属 .cs|
|---|---|---|
|Neon|NeonShard.cs、NeonRail.cs|NeonHudSystem.cs、NeonHitDetection.cs|
|DeepSeek|DeepSeekDrop.cs、DeepSeekWave.cs|DeepSeekLifeSystem.cs、DeepSeekLifeOverlay.cs|
|Claude|ClaudeNeedle.cs、ClaudeDisc.cs、ClaudeWeight.cs、ClaudeRibbon.cs、ClaudeSeed.cs、ClaudeLance.cs、ClaudeMirror.cs|ClaudeArsenal.cs、ClaudeSealGlobalProjectile.cs|
|ChatGPT|ChatGPTPin.cs、ChatGPTThread.cs|ChatGPTLink.cs|

- 公共层提供 `TryChallenge(Player, SkyAiKind, byte source, int observedId)`、`TryGetSession(Player, out SkyAiSession)`、`IsMember(int playerIndex, SkyAiKind kind, int encounterId)`、`Finish(SkyAiSession, bool victory)`、`SendEvent(Player, byte op, int a, int b)`。Session 持有 Kind、Id、Center、BossSlot、成员、Stage、Tick、Target、Aim、Pattern。公共抽象类统一实现原生 override，再调用本座 `RunAttack(SkyAiSession)`、`CanReceiveHit(SkyAiSession)`、`AdjustHit(ref NPC.HitModifiers)`、`OnLifeChanged(SkyAiSession)` 和 `CanFinish(SkyAiSession)`。各座不另绑网络入口。
- 叶类继承 SkyAiBoss，加 `[AutoloadBossHead]`。公开覆写 Kind，protected 覆写 int BaseLife、int BaseDefense、Point BossHitbox。基类自动登记 NPC Type。权威端 `OnEncounterStart(s)` 在首次准备前执行。招募中 Tick 记已过帧，战斗首招从 Tick=0、AttackSeq=1 开始。仅权威端执行 RunAttack，基类自动递增 Tick，招式末帧调用 `s.NextAttack(编号)` 重置时钟并轮选目标。坐标用 `s.At(u,v)`，改瞄准点、Pattern、Stage 或 Locked 后调用 `s.Sync()`。客户端按同步时钟绘制。可覆写 AttackFrame、DrawBossExtra、AcceptItem、AcceptProjectile、WriteExtraBossAI、ReadExtraBossAI。
- 各 ModPlayer 实现 `ISkyAiPlayerHandler`，公开 Kind、bool OnPrepare(s)（可选）、bool OnBegin(s)、void OnEvent(s, byte op, int a, int b)、void OnEnd(s, bool victory)、void OnForceAbort(s)。公共层按 Kind 从本机 ModPlayers 查找，准备/进入返回 false 表示拒绝。SkyAiEncounterSystem.LocalSession 只在本机已入战时提供。异常退出调用 AbortLocal()。OnForceAbort 也可能在仅准备时触发。
- 弹幕覆写 Kind、SetDefaults 和 AI，叶类自行推进 Age。NewProjectile 传 ai0=s.BossSlot、ai1=弹龄、ai2=变体。基类 OnSpawn 自动取 E、AttackSeq、Origin、LockedVector（初始速度）和 Target。用 OnSpawned(source,s)、AllowsHit(player)、WriteExtraProjectileAI、ReadExtraProjectileAI 扩展。ChatGPT 弹幕默认 IgnorePlayerDefense=true。
- 显示名、`NPCs.{N}Boss.Dialogue.{Before,After,Rules,Challenge,Rematch}`、物块 MapEntry（DisplayName 引用同一名称）、`NPCs.NeonBoss.Dodge` 和 `Common.SkyAi.{RulesButton,SiteUnavailable,Start,Outside}` 均提供中英文。Start 以 `{0}` 代入 Boss 名，`Common.SkyAi.Death.{DeepSeek,ChatGPT}` 由 NetworkText.FromKey 显式传入玩家名。Claude 战后手持武器时使用 `Dialogue.AfterWeapon`，以 `{0}` 代入当前物品名，其余使用 After。战后 Gemini 提到猫尾、DeepSeek 提醒满血、Claude 点评武器、ChatGPT 收起断线。规则键明确每座的失败条件和反制动作。参照 [Fer](../../Content/NPCs/Fer.cs) 的 `GetChat / SetChatButtons / OnChatButtonClicked`，本机只选文案、提交意图，不复制住房、商店、战斗或持久化城镇 NPC 逻辑。
- [静态脚本](../../scripts/check_mod.py) 用正则扫描 Content 下所有 `class 名`，含内部、嵌套、抽象类，即使重写 Texture 也要同目录同名 PNG。故 Content 仅列出的 38 个叶类（4 NPC、13 弹幕、19 物块、2 墙），其余辅助类在 Common。PNG 正宽高、偶数、有效 IHDR，逐帧网格另测。无新物品或 Buff。

## 存盘、联机与战局生命周期

### 世界状态

独立 `SkyAiWorldSystem : ModSystem`。ClearWorld 清位、中心和局内缓存，类型注册表保留到 Unload。SaveWorldData 用本地加载/生成时置位的“持有天空数据”标志，不能在单人切图保存源世界时只看 Current。LoadWorldData 只在目标天空读入，主世界不接收这些键。碎穹系统先同步原有三个 bool 和一字节地形版本。新系统 `NetSend / NetReceive` 在所有世界走同一固定布局，非天空发零。

|TagCompound 键 / 类型|语义|
|---|---|
|`SkyAiBuiltMask` / byte|低 4 位各座已落成，缺键 0。高位保留不解释。|
|`SkyAiLayoutVersion` / byte|仅保存于天空。缺键视为 1，旧机台为 2，夜明机台为 3，不追加 WorldData。|
|`SkyAi{N}X`、`SkyAi{N}Y` / int|每座中心的格坐标，缺键 0。已建但缺坐标按坏记录处理，保留原记录，不拿默认位置覆盖。|
|`DownedSkyAiNeon`、`DownedSkyAiDeepSeek`、`DownedSkyAiClaude`、`DownedSkyAiChatGPT` / bool|各自缺键 false，胜利置 true，只读出战后对话，不阻止复战。|

网络依次为 `byte builtMask, byte downedMask`，随后 K=0..3 各 `Int16 x, Int16 y`，共 18 B。不合法中心在网络中按不可用发送（对应 built 位清、中心 0,0），存盘原值保留。每次落成、首次击杀广播 `MessageID.WorldData`，重连由世界数据和原生实体同步恢复。战局、反噬、治疗、UI 和成员绝不写世界或角色自定义存档。沿用 `FracturedRefrain.Firmament` 主世界单向复制，不回写击杀。

**传奇校核。** CopyMainWorldData 除 MoonLord、Mode、Hardmode、Shattered 外单向复制 bool `SkyAiGoodWorld`，仅缓存为本功能主世界难度提示。不要改全局种子旗标。若主世界为大师 FTW、子图 `Main.getGoodWorld=false`，仅本组战斗 NPC 在缩放回调按基础×4 代替已乘 3 的数再乘 balance，严禁二次乘 4。子图旗标已真走原倍率。普通大师无补偿。检查复制读取先于开战，客户端以原生同步的战斗 lifeMax 校对，详见下节。

### 自定义包

[包契约](../contracts/packets.md) 和 [共享钩子](../contracts/shared-hooks.md) 分别记录四座守望者（13..15）和乱码祭坛（16..17）的联机行为。双方一起升级。

所有多字节字段小端，长度包括首字节类型，不含 tML 外层。K 为 byte，E 为正 Int32 战局号（0 仅表示请求空闲座），Q 为正 Int32、按 E 和收件人从 1 连续递增。E 在同一次世界运行内跨座唯一，回卷前结束旧会话。服务端以连接及 whoAmI 确定玩家，绝不收客户端自报伤害、血量、弹种、中心或玩家号。

|PacketType|方向|有序字段（类型后）|总长|
|---|---|---|---|
|13 SkyAiChallenge|C→S|byte K, byte source（0 对话、1 核心）, Int32 observedE|7 B|
|14 SkyAiEvent|S→指定成员|byte K, Int32 E, Int32 Q, byte op, Int32 a, Int32 b|19 B|
|15 SkyAiAck|C→S|byte K, Int32 E, Int32 Q, byte result（0 已执行且活、1 已死、2 无法进入、3 异常退场）|11 B|

- 保留 [PacketHandler](../../Common/Net/PacketHandler.cs) 从当前位置回看 `3+(ModNet.NetModCount<256?1:2)` 字节、恢复 Position、验证帧长与流边界的做法。总白名单扩为 `1,2,5,7,10,11,19`。读 type 后在现有客户端提前返回及旧 Dispatch 之前分流，按号再核方向和精确长度。未知值、尾随、截断、错世界、越界、旧连接、旧战局、非成员一律无副作用。单人走同一验证和本机处理，不写包。
- 13 检查已建、在线（服务端 State=10）、active、非 dead/ghost、非 CCed/noItems、无其他参战、距对应驻守者或核心中心 ≤128 px、物块或 NPC 类型及坐标正确。每连接 20 帧限频。仅 `observedE=0` 可从空闲创建，招募期第二人右键核心提交当前 E 加入。重复点击不重置、不开第二只。服务端用本场私有的 RefusedOrLeftMask 记录拒入或离场的玩家槽，同一 E 不再接受该槽，下一场重新开放。近旁玩家不被自动卷入。
- 14 的 op 依次为 0 准备（a=Boss 槽，b=招募剩余帧 0..120），1 入战（a=Boss 槽，b=0），2 DeepSeek 治疗（a=0 水滴、1 波、2 井心，b=本场递增碰撞号），3 停用，4 退场（a=0 败退、1 胜利、2 单人离场或被移出名单，b=0）。同一事件只执行一次。按 K、E、槽、状态、参数校验，实体未到时暂存准备包最多 120 帧，入场先核本机活着且世界正确。退场只需匹配已绑定 E，不依赖仍存在的 NPC。已结束 E 保留终止记录至换图。收到 E 不大于终止记录的准备或入战包立即回 result=2。
- 15 的 result 0..2 只确认准备和入战，result 3 表示异常退场。每 60 帧重发未确认原 Q，240 帧超时移除该成员。治疗和退场不等回执，死亡按原生同步处理。

### NPC、弹幕与清理

1. 权威端 `PostUpdateEverything` 在有效天空世界按已建位去重补齐驻守者。`NPC.NewNPC` 传底部中心，返回值必须 <Main.maxNPCs。固定悬停，`aiStyle=-1`、noGravity、noTileCollide、netAlways、`CheckActive()=>false`，禁自然刷和任意召唤（`NPCID.Sets.MPAllowedEnemies[Type]=false`）。闲时 friendly、dontTakeDamage、非 boss、非 townNPC、`CanChat=true`、`BossHeadSlot` 置 -1。受理挑战先在空槽新生成同类型战斗体，成功再移除旧驻守并同步两槽，失败保留原 NPC。这样按挑战时玩家数重新执行 SetDefaults 和缩放。新 NPC 的 `ai0` 在 OnSpawn 前赋值，据此及 ReceiveExtraAI/AI 同步恢复两态标记。招募期间仍可看规则，关闭发起者的 NPC 对话，不开商店。
2. `NPC.ai[0..3]` = 模式（0 驻守、1 招募、2 战斗、3 结算）、招式编号、招式内帧、目标槽+1（0 无）。ExtraAI 固定顺序 `Int32 E, byte K, byte stage, Int32 lifeMax, Int32 life, Int32 attackSeq, Vector2 aim, byte pattern, byte flags, byte[32] members`，flags 位 0 二阶段、1 锁血、2 等待回执，其余 0。Neon 另附 UInt32 闪避位图，ChatGPT 另附 Int32 单人生命上限，Claude 和 DeepSeek 不附。重连重构当前相位，不重播入战。服务端独占 AI 换招、选人、随机、敌弹和世界写入，关键变化 `netUpdate=true`，客户端只推进可预测计时。DeepSeek、Claude 和 ChatGPT 共用 MoveTo，在末段减速、首次停步和速度明显变化时同步。四位均设 MustAlwaysDraw，保证本体在屏幕外时预警仍可见。每招起始按成员槽循环取活目标，离场后已锁定点不追踪，下一招重选。
3. 招募 120 帧，准备通过才发入战，未就绪不受击。全部入战 ACK 或超时剔除后启动攻击。每人至多绑定一个 E，不同座可同时开战。主动出 A 时警告，禁止场外输出。退场立即移出名单，无存活成员直接败退。跨图之前先做本机清理，尤其是 `FirmamentExit` 和单人 Exit。死亡只移除死者，余者可继续。断线按撤离处理。
4. 普通敌弹为权威端生成的独立 hostile 类型，owner=Main.myPlayer，friendly=false，tileCollide=false，extraUpdates=0，禁止伤害 NPC。用 `CanHitPlayer` 复核同场和成员，走原版受击端碰撞。治疗弹也由权威端生成，标为 hostile 以保护同步方向，damage=0、`CanDamage()=>false`，仅服务端做几何相交并发 14。弹幕 `ai[0..2]` = Boss 槽、年龄、变体，ExtraAI 为 `Int32 E, Int32 attackSeq, Vector2 origin, Vector2 lockedVector, byte target`（255 无），需一人一次的持续治疗区追加 32 B 位图。换招容许已发弹在寿命内飞完，另有清弹约定的除外。校验世界、槽类型、E、有效阶段，失配立即禁判。仅清本场弹，不按 hostile 或 owner 全清。
5. 用 `CanBeHitByItem / CanBeHitByProjectile / CanBeHitByNPC` 拦旁观者、非法 owner 和其他 NPC，玩家弹按 owner 查成员。注意原生 `MessageBuffer.GetData` case 28 收到的是算好的 HitInfo，直接 StrikeNPC，不重算 ModifyIncomingHit。服务端 `ModSystem.HijackGetData` 在 `MessageID.DamageNPC` 声明帧内读目标槽，仅对本组按[包契约](../contracts/packets.md)验证完整 HitInfo，始终还原 Position。拒绝非成员、场外和锁血期命中。通过的 28 号包全部交给原生处理，Gemini 不在服务端重判闪避。服务端本组 `HitEffect` 在扣血后、checkDead 前复核阶段；DoT、直接致死也要在 AI 和 CheckDead 复核。接收端以服务端同步纠偏，不把原生伤害协议当作自定义战局号协议。
6. 胜利只允许有效战局仍有存活成员且 `CanFinish` 通过。权威端在 `ModNPC.PreKill` 调用 Finish，只有成功结算并移除当前战局后才在 Boss 位置生成一颗对应宝珠。复战同样结算，重复回调无效。PreKill 返回 false 截断 `NPC.NPCLoot` 的普通掉落、钱、心星和 OnKill，故不能依赖 OnKill 写标记。设 value=0，无 Banner。ModifyNPCLoot 登记必掉一颗供图鉴展示。未到结算条件由 CheckDead 托住，败退直接停用同步，绝不走胜利。收尾清本场、恢复本机、下一更新补驻守；初胜与复战对话一致保留。所有粒子、音效、头像、贴图请求和 HUD 只在非 Server 执行。
## 本机街机演出

[场景](../../Common/Systems/SkyAi/Arcade/SkyAiArcadeSceneEffect.cs) 只在穹顶之外已建圣殿保护区或本机战局内启用。[街机天空](../../Common/Visuals/SkyAiArcadeSky.cs) 在基础天空前绘制主题渐变、视差星点、频谱剪影和滚动透视网格。离开保护区淡出，进入卫星交战高度立即停用，菲尔领域和不死之龙天空优先。靠近完整空闲核心 480 px 内显示浮标，128 px 内提示右键。投币字样仅作装饰，不消耗钱币。

[街机系统](../../Common/Systems/SkyAi/Arcade/SkyAiArcadeSystem.cs) 用本机准备、正式开战和退场状态驱动倒计时、警戒条、变奏提示与胜败印章。四位在生命降至 50% 时进入 OVERDRIVE。Gemini 战中照常显示计分顶栏、擦弹火花和奖励提示，播放提示音。霓虹故障遮罩叠在这些画面上，退场时撤去，结算照常显示。旁观者没有计分或结算。

[擦弹](../../Common/Systems/SkyAi/Arcade/ArcadeGraze.cs) 按本场敌弹实际形状检测玩家碰撞箱外扩 28 px 的范围，经过而未相交才加 250 分。预警、友弹和其他战局不计，同一枚弹最多一次。成绩只留在本机，最高分保留到模组卸载。死亡即退场，存活通关加 10000 分和最多 18000 分时间奖（每帧减 1，最低 0）。90 秒内且擦弹至少 20 次评 S，150 秒内且至少 10 次评 A，240 秒内或至少 5 次评 B，其余评 C。只有通关会在本机聊天栏播报评级。计分不改生命、伤害、无敌、物品、发包或存档。

联机实测时让两人分别参战和旁观，核对晚加入倒计时、同场死亡、重复挑战、换图清理、Gemini 遮罩范围与结算恢复。另测浅色背景下的井心边缘、Claude 预警宽度、四座进出和高空卫星主炮。不同 UI 缩放下核对顶栏与快捷栏、资源条、Boss 条位置。

## 数值与战斗节拍

以下都是首轮试打参数。核对本机 `decompiled/Terraria/` 下 `NPC.cs:13158..13205,13349..13364,13649..13672`、`DataStructures/GameModeData.cs`、`Projectile.cs:13422`、`ModLoader/CombinedHooks.cs:225..239`。四位均零接触伤害，`CanHitPlayer=false`，击退抗性系数 0。在 SetStaticDefaults 设 `NeedsExpertScaling[Type]=true`（否则 damage=0 可直接跳过缩放）、`DontDoHardmodeScaling[Type]=true`，不标 ProjectileNPC。正常专家×2、大师×3，非旅途 FTW 额外加 1。除 ChatGPT 外，战斗体 `ApplyDifficultyAndPlayerScaling` 只对已缩放生命做 `Round(lifeMax * balance)`，上节传奇兜底除外，防御重置为表值，不再乘大师传入的 bossAdjustment=0.85。人数按生成时当前服务器活跃玩家数，双人 balance=1.35，非参战者也可能计入。原生 23 的满血位会让客户端沿用自己的 lifeMax。ReceiveExtraAI 用权威端同一帧的 lifeMax 和 life 成对校正，避免把半血重置为满血。

|Boss|基础 HP|大师单人 / 双人|传奇单人 / 双人|防御及额外机制|碰撞宽×高 px|
|---|---:|---:|---:|---|---|
|Gemini|4000|12000 / 16200|16000 / 21600|60，每副 20 格牌中 17 格闪避（85%）|36×44|
|DeepSeek|3600|10800 / 14580|14400 / 19440|90，全程恒定 92% 深度压缩减伤|40×44|
|Claude|4500|13500 / 18225|18000 / 24300|恒定 720，无额外 DR|40×46|
|ChatGPT|1600|4800 / 9600|6400 / 12800|30，针、丝与实时反噬均无视防御|36×44|

`NPC.HitModifiers.GetDamage` 默认为有效防御×0.5 先扣，再计暴击及 FinalDamage，普通非暴击保底 1。例，无浮动穿甲和其他修正时 150 单发打 Claude 全程剩 1。DeepSeek 用 `ModifyIncomingHit` 执行 `modifiers.FinalDamage *= 0.08f`，不除第二次。普通 hostile 弹在玩家端先 `DamageVar(raw)×2`，再由 CombinedHooks 乘大师 EnemyDamageMultiplier=3。下表为未浮动、未扣防御减伤的值，排除反射和忽略难度的特殊弹。FTW 生命的 +1 不套给敌弹。治疗与反噬全不走 Hurt。

|敌弹 / 变体|传给 NewProjectile 的伤害|大师标称|
|---|---:|---:|
|NeonShard / NeonRail|26 / 34|156 / 204|
|DeepSeekDrop / DeepSeekWave / 井心|0 / 0 / 0|治疗 +54 / +82 / +108|
|ClaudeMirror 针 / 盘 / 重 / 带 / 种 / 枪|24 / 30 / 36 / 26 / 28 / 34|144 / 180 / 216 / 156 / 168 / 204|
|ChatGPTPin / ChatGPTThread|18 / 22|108 / 132，完全无视防御|
|ChatGPT 反噬|无弹幕伤害|每打掉单人血量的 1%，出手者支付自身上限的 3%|

共用节拍规定如下。招式帧从 0 起，最后一帧后回 0。按招轮选目标。四座生命首次 ≤50% 时锁定二阶段，下一个招式起应用，不中断已画预警。瞄准点在预警开始时取目标中心，注明预判时加上目标速度乘预判帧数。场内普通移动每帧向指定点以 `ClampLength(目标-中心,上限)` 移动，ClampLength 为自写限长函数。冲刺/瞬移另列，位移不得带接触伤害。直线弹均匀速，速度单位 px/帧，预警线等宽覆盖碰撞，线段判定使用 `Collision.CheckAABBvLineCollision`。死亡或胜利立即停发。

### Gemini · 星光追逐

|招式 / 帧|一阶段|二阶段|
|---|---|---|
|0 队列 0..143|每 36 帧换位，预警 20 帧后由三个发射点齐射两轮。|左右反转，增至三轮。|
|1 栅扫 0..119|0、60 帧各锁两横两竖，间距 16 格，预警 36 帧。|三横三竖，间距 12 格。|
|2 双星 0..143|预警 24 帧，随后双向旋转一圈，每 5 帧发射。|反转一圈半，每 4 帧发射。|

每招开始时，单人本机或服务端在 `NextAttack` 内调用 `OnAttackStart`，用 Main.rand 不放回地选出 17 格闪避和 3 格命中，随招式序号置 netUpdate。ExtraAI 位图低 20 位中 1 为闪避，0 为命中，高 12 位为 0。非战斗期可发 0。客户端不洗牌，收到无效牌堆时暂停本机攻击判定。攻击者本机从 `(playerIndex * 7 + cursor) % 20` 取牌，游标从 0 循环递增。重复同步和切招不重置游标或冷却。每副完整循环精确闪避 85%，跨招只抽部分牌时比例可浮动。

`CanBeHitByItem / CanBeHitByProjectile` 先验成员、场区、攻击资格和冷却。原版此时尚未确认碰撞，空挥、未相交弹幕和免疫期不抽牌。非专服端的 NeonHitDetection 在 `IL_Player.ProcessHitAgainstNPC` 通过近战碰撞与视线检查后、`IL_Projectile.Damage` 通过 Colliding 后各接一次判定，挂接失败拒绝本机入场。只有本机玩家及其友弹对 Gemini 的有效接触才消费一格。近战闪避设置该目标的原生剩余挥砍冷却，新挥砍由原版重置。每次弹幕接触按槽记录 identity、type 和冷却截止帧，penetrate=1 用 30 帧，启用局部免疫且冷却为正时取 6..30 帧，其余 12 帧。冷却内静默拒绝。新弹可能复用相同槽、类型和 identity，GlobalProjectile.OnSpawn 清该槽。游标、弹幕表与残影计时随本机退场或战局结束清理。

闪避沿原版未碰撞路径返回，子弹穿过，不插矛、不挂状态、不触发吸血和命中回调、不发送原生 53 或 28。命中照常结算。服务端无法从 28 重建未上报的闪避，信任原生攻击端裁决。只有攻击者本机播放 MISS、青粉火花、残影爆发和音效。平时前 2/4/6 帧的残影与亮边交替闪烁。所有招式持续进攻，切招不清残弹。预警形状在任何 HUD 状态都要可见。

**霓虹故障遮罩。** `NeonHudSystem` 只在本机存活玩家正式参与 Gemini 战斗时生效。每帧根据当前战局和成员资格判断，死亡、撤离、切图或结算即失效。准备期和旁观者不受影响。

- 仅在没有打开设置、Fancy UI、游戏内菜单或玩家聊天时，将当帧的 `Vanilla: Cursor`、`Vanilla: Smart Cursor Targets`、`Vanilla: Gamepad Lock On` 设为不活动。原版每帧重置层状态。保留其余界面与原生输入，包括 ESC、拖物、背包、配装、地图、容器、创造菜单和 F11。全屏地图独立绘制，沿用原版光标。
- `Main.DrawInterface` 按列表正序绘制，设置和 Fancy UI 位于战斗 HUD 之前，打开时可提前结束绘制。正常战斗将 `FracturedRefrain: GeminiNeonOverlay` 插在 `Vanilla: Player Chat` 前，覆盖街机顶栏、Boss 血条、小地图、资源条、背包和快捷栏，保留上方的聊天与死亡提示。菜单打开时改插在 `Vanilla: Ingame Options` 前。绘制始终返回 true。
- 中央战场仅叠 2.5% 薄幕和每 5 像素一行的 4.5% 扫线，四边轮流扫过青粉辉光。左上快捷栏或背包、右上资源与小地图、计分栏和底部 Boss 条按 UI 缩放覆盖 98% 深紫黑底，叠加不透明青、品红、紫、白噪点马赛克和错位撕裂条。竖排魔力星按最大蓝量每 20 点一颗向上取整，最多 20 颗。右侧窄条在 UI 坐标中至少盖到第 30 + 28 × 星数 + 40 行，超出屏幕时截断。视觉噪声用局部随机源，不消耗战斗随机数。

### DeepSeek · 真过量治疗

普通命中只在 AdjustHit 乘 0.08。持续伤害在 UpdateLifeRegen 将负 lifeRegen 乘 2/25，每只 Boss 单独累计除法余数。正的扣血显示粒度也乘 2/25，最少 1 点。原版每扣 1 血消耗 120 单位，单根破晓之光从 -200 变为 -16，粒度从 25 变为 2，每 15 帧扣 2 血，即 8 DPS。

|招式 / 帧|一阶段|二阶段|
|---|---|---|
|0 潮滴 0..149|在 (±36,-20) 轮换，上限 18。0、50、100 帧凝珠，分别 24 帧后射 5 滴，间距 14°，速 12，14×14，寿 135，每滴 +54。|每扇 7 滴，速 14。|
|1 管道 0..179|0、90 帧从同侧发射，预警 42 帧，宽 46 px，速 12.5，缺口高 20 格。触管 +82。|缺口高 15 格，按目标垂直速度预判 12 帧。|
|2 井心|回 (0,0)，上限 16。0 帧标定目标，36..53 帧在锁点半径 96 px 的圆内 +108，54 帧直接接下一波。|再于 18 帧标第二点，54..71 生效，72 帧直接接下一波。|

井心复用 DeepSeekWave 的圆形变体。水滴首次碰任一有效成员消失，同帧按槽序。浪和井心每人每枚一次。权威端对同一人的本座治疗命中间隔 24 帧，未通过间隔不消耗命中。命中发送 op 2，受击本机关联碰撞号和 Q 幂等调用 `Player.Heal(正数)`，只飘一次原生绿色数字。无伤害、闪避、负伤害、药水 CD 或受伤无敌路径。不会关停自然回血、篝火、蜂蜜、红药、吸血、心或队友治疗，不送放血道具，不按默认回复削弱招式。普通失血和禁疗装备依靠其正常作用路径影响真血，未来禁疗若只影响自然回复，不自动推定能拦所有 Heal。

**生命状态机。** 服管参战与治疗碰撞，普通非 SSC 联机中角色本机是生命写入者。SSC（服务端角色）需单独实测生命同步，当前规格不假设 16 号包在两种模式都忽略本机。仅单人或 `Player.whoAmI==Main.myPlayer && Main.netMode!=Server` 执行以下改血。远端只用原生同步显示，不在三端同时加血。

1. Idle → Active。收到 op 1 且本机有效，存入场前真实生命 H0，Max=`statLifeMax2` 必须 >1，置 statLife=1，清本场死亡锁存，保留原有 regen、药物、Buff、装备与冷却。重复准备或同 E 重发不得重置。用 `ModResourceOverlay.PreDrawResourceDisplay` 仅截 drawingLife，drawText=false、返回 false，`DisplayHoverText` 同样只屏蔽生命。另在 Resource Bars 后绘制青色反向量表，1 显示 `0 / Max`，其余显示真实值，满格红闪。蓝条不动，绘制时绝不临时把 statLife 写成 0。
2. Active 下界。正常扣血、卫星伤害和负 regen 仍按原版发生，最终下限 1。`ModPlayer.PreKill` 仅在本机 Active、真实生命≤0 且未在提交过量死亡时写回 1 并返回 false，阻止低端死亡。对直接写成负值却未调用 KillMe 的路径也在采样处钳回 1。`DeepSeekLifeSystem.HijackSendData` 拦截本机参战者生命非正时的 16 号包，避免接收端提前置 dead。其他玩家、普通死亡、其他战局一概放行。
3. Active 上界。当前有效 Max 重算完成后若 statLife≥Max 即锁存 Overflow，随后同帧扣血也不解锁。换装使 Max 降到当前值同样触发。以 `PostUpdateMiscEffects`（装备完成、UpdateLifeRegen 前）、`PostUpdate`、`PostUpdateProjectiles`、`PostUpdateEverything` 及退出前采样。避免拿 ResetEffects 刚重置的中间 Max 误判。原版直接写血不都经过 Heal，**不能只轮询帧末或只拦 HealEffect**。
4. 同帧命中补点。核对 Player.cs:17229、31591、31638、41685、47470，Projectile.cs:25264，MessageBuffer.cs:3038。客户端在 `Player.Heal`、`ApplyLifeAndOrMana`、`UpdateLifeRegen`、`UseHealthMaxIncreasingItem` 各增血写入后记录触顶，护士走 `PostNurseHeal`。用 TerrariaHooks 对应 IL_Player 方法在正向 statLife 写点插入仅观察的局部回调，`IL_Projectile.VanillaAI` 覆盖吸血弹，`IL_MessageBuffer.GetData` 只看 case 66 对本机的治疗。按字段和加法上下文定位，校验匹配数，解绑成对；不改原值、包或其他玩家。回调只锁存，不在网络或绘制栈内 KillMe。基线以外模组同帧直接加满又减回的任意写入无法由通用 ModPlayer 保证，列为兼容测试边界。补点不匹配要报明确错误，拒绝进入该机制，不能默默漏判。
5. Overflow → Dead。在本机下一安全更新点优先于退场、胜利和恢复处理。设 committing、statLife=0，调用一次 `KillMe(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(...)), Max, 0)`，本模块 PreKill 放行，不经 Hurt。成功由 `Kill / UpdateDead` 清战斗状态、保护、量表、事件队列，原生 `PlayerDeathV2`（118）通知服，不先发 16 抢置 dead。其他模组 PreKill 否决时不得死循环或留 0 血，恢复到 1、清本机效果并退出该场（服务端须获知，见下方异常退场）。旅途无敌会让 KillMe 提前返回，准备阶段拒绝该状态。
6. Active → Idle。胜利、败退、主动离开、读图、掉线或丢失战局，先处理已锁存死亡；仍活则一次性恢复 `Clamp(H0,1,当前Max)`，避免用入战洗满血或以假 1 血回主世界。只在生存恢复后发原生 `MessageID.PlayerLifeMana`（16），入战、下界救回和治疗也同步实际值，合并同帧写入。16 同步 statLife 和 statLifeMax，非 SSC 本机通常忽略发给自己的 16；客户端不能靠它接收治疗指令。原生 66 已加过血只观察。服务端不得用过时的生命镜像重复结算。
7. 入战记录 H0 后才写 1，生存退场先恢复真血再清战斗记录。二者和序列化读取共用同一把锁。`PreSavePlayer` 在保存线程单独保留本轮合法生命，退场或死亡不清这份快照，由同线程 `PostSavePlayer` 释放。`IL_Player.Serialize` 替换唯一的 `ldfld Player.statLife`，读取时优先本轮快照，再查战中 H0，否则读实时生命。SerializedClone 仍读实时值，保存不改局内生命。退出用 PreSaveAndQuit、OnWorldUnload、OnEnterWorld、OnRespawn 和 PlayerDisconnect 兜底，处于 Dead 时禁止回填 H0。复活与重连从 Idle 开始，不自动再参战。客户端失去有效场次时本地效果必须能独立解除。
### Claude · 武器封印

封印只针对正式入战且位于场内的本机射手。公共层先验成员、区域和友弹归属，Claude 额外拒绝仆从、哨兵和两者的子弹。保留六种旧友弹类及贴图，移除玩家换弹、抽牌和旧 NPC 弹池同步。双方须同时更新。

- 近战含 MeleeNoSpeed。拦截 Shoot，剑气、天顶剑、悠悠球、投矛和吸血刀不出弹。保留原生实体挥砍判定。泰拉刃只生成 984，永夜刃与真永夜刃只生成贴身 972，断钢剑、真断钢剑和无头骑士剑保留原生剑身。命中入口再按弹种、伤害类型和近战来源拦截养蜂人蜜蜂等派生弹，鞭子优先放行。
- 枪弓每次 Shoot 按当前瞄准方向只打一发，保留伤害、击退、弹速和弹药自身类型，跳过武器的散射、特殊弹种转换和持枪弹。普通枪弓用已结算的弹药源，gunProj 武器补一次 PickAmmo 并按实际弹药重建来源，沿用原生节弹。武器改写弹种、缺少有效射弹或弹药只提供编号偏移时，弓回退木箭，其余回退基础子弹。
- 鞭子优先放行。拦截其他召唤武器的 Shoot，跳过发射前的 FreeUpPetsAndMinions。本人已有仆从、哨兵和相关子弹在 PreAI 清除，不改 Buff 免疫或存档，出场可重招。
- 追踪法弹和制导魔杖固定初向，保留即时速率，静止出生的幽魂烈焰取施法瞄准方向。普通法弹转向 Claude 时也会锁向。普通法器按武器类型记录每次 Shoot 的实际出弹数，单发隔次拦截，齐射在 OnSpawn 丢弃第 2、4、6…发，禁止丢弃弹爆炸或生子弹。联机同步锁向和丢弃状态。
- 无射弹、持续引导以及终极棱镜、蓄能爆破炮、激光机枪、夺命杖、蛇发女妖头、彩虹枪、磁球、猩红魔杖、雨云魔杖、爬藤怪法杖通过 ModifyManaCost 乘 3，保留原生扣蓝时机，不再额外减弹。终极棱镜本体和六束激光保留鼠标转向，子弹继承引导父弹的转向豁免。

**敌方镜像。** 仅权威端发射 ClaudeMirror，独立伤害，穿地形，每枚对每人至多命中一次。发射时取目标武器或弹药的射弹，按 ContentSamples 的尺寸和缩放分别限制宽高至 14..92 px。客户端按 projFrames 绘制真实贴图，缺失或过小时回退至手持物品，再回退至镜像图集。枪尾只发光，判定按本体体积。反弹招式寿命统一 320 帧，触边后沿反射方向直飞。

|镜像|轨迹，t 为弹龄|普通寿命（帧）|
|---|---|---|
|0 针|速 19 直刺|132|
|1 盘|速 12 飞 40 帧，速 14 返回发射点|75|
|2 重|初速 11，初始 Y 另减 3，每帧 Y 加 0.17，封顶 16|190|
|3 带|中心沿射线速 12，法向位移 `48*sin(2πt/46)`|210|
|4 种|初速 6，前 18 帧每帧乘 0.90，第 18 帧锁向目标，随后速 15 直飞|186|
|5 枪|原点示向 14 帧无判定，之后速 18|154|

**敌方读取。** 招式起始由服务端读取当前目标同步的 `HeldItem`，先按 ItemID，再验合法 shoot 索引并检查 `ProjectileID.Sets.IsAWhip`，最后 `CountsAsClass`。取首个命中，锁定至本招结束并同步 pattern。换装只在下一招改变弹道，贴图与体积按每次发射取样。无武器也有保底，不能靠举工具停火。

|优先级|手持判据|镜像变体|
|---|---|---|
|1|Zenith、Meowmere、Terrarian|1 盘|
|2|LastPrism、LunarFlareBook|5 枪|
|3|StardustDragonStaff|4 种|
|4|RainbowWhip 或任一 IsAWhip|3 带|
|5|SDMG、Celeb2|分别 0 针、2 重|
|6|Summon / Magic / Ranged / Melee，按左至右|分别 4 / 3 / 0 / 2|
|7|空手、工具、其他职业|0 针|

|招式 / 帧|一阶段|二阶段|
|---|---|---|
|0 取样 0..119|30、60、90 帧发射菱形四弹，预判 14 帧。|补中心弹。|
|1 校验 0..119|预警 24 帧，双侧各三发，先收后放。|每侧五发。|
|2 镜像 0..89|18、48、78 帧分别从两侧射出，触边反弹一次。|每侧两枚。|

### ChatGPT · 巫毒木偶

战斗体生成时，`ChatGPTScaling : GlobalNPC` 在公共缩放后去掉 balance，换成活跃人数的线性倍率（至少 1，含旁观者）。经典模式跳过缩放钩子时在开战补算。单人上限随 NPC ExtraAI 同步，战中不按进退场重算。

命中前记目标剩余生命，命中后仅攻击者本机立即扣除 `min(实伤, 命中前余血) × 3 × 当前玩家生命上限 / 单人 Boss 上限`，不足 1 点的余数按整数分子累计。大师单人 4800 血、玩家上限 500 时，每点实伤记 0.3125，连续 4 次各 1 点首次扣 1，累计 16 次扣 5。单人打完整场合计三管血。仅原战局仍在进行时，正伤害刷新绑定战局号的 120 帧回血抑止。两处恢复钩子均复核战局，退场、死亡或结束即清零。生效时压住正 lifeRegen、自然回血和钯金直接计数，保留负恢复与药水治疗。每次实际扣血显示红色负数、粉线闪光和粒子，音效间隔至少 6 帧。扣血绕过 Hurt，存活时帧末合并原生生命同步，致死先锁存扣血额并保留 1 血，同帧不再重复反噬。原生近战 28 号包发出后帧末置零并调用 KillMe，期间治疗或战斗结束都不取消这次反噬。禁负生命再生伤害、木偶吸血与 SoulDrain，保留正常治疗限制。取消四段锁血、链接事件与结清回执。

三招循环，银针和有伤害的丝线均 100% 穿甲，保留其他减伤。预警与判定共用场地裁切后的线段。

|招式|一阶段|二阶段|
|---|---|---|
|0 轨道飞针，220 帧|5 条水平轨道间距 80 px，第 36、50、96、110 帧双向速 15 射针；第 28 帧起每 44 帧追加速 17 预判针。|6 条水平轨道加 2 条纵轨，轨道针速 17，追加第 64、124 帧。起招时锁定轨道。|
|1 裁切笼，160 帧|每 40 帧场心 X 和十字叠加，玩家脚下轮换两种交叉线。预警 28 帧、生效 12 帧，每轮第 10 帧补五针扇射。|玩家位置也同时放 X 和十字。|
|2 操偶丝轮，224 帧|20 帧移到场心后放 3 根贯穿线，预警 28 帧后以每帧 0.012 弧度旋转 176 帧。每 32 帧交替发三针、五针预判扇面。|增至 4 根贯穿线，形成八向丝轮。|

**异常退场通道。** 15 号包另保留 result=3 表示本机已无法维持效果，Q 必须等于该连接当前 E 的入战 op 1 序号，服务端仅接受一次并按主动撤离处理。用于外部 PreKill 否决、战中切无敌等异常。无胜利、回血或豁免请求语义。正常失联由服务器自行检测。

## Art Manifest · 50 张 PNG

宝珠贴图为 `Content/Items/Materials/{Fire,Water,Light,Dark}Orb.png`，16×16 逻辑像素，32×32 实像素。四颗均为红色稀有度材料，最多堆叠 9999，落地时发出微光。另有 9 张与 `Content/{Tiles,Walls}/SkyAi/Arcade/` 叶类同名的机台图集。以下为原有 37 张。

全部路径相对仓库根。表中逻辑尺寸是**单帧**，实像素列分别给出单帧和整张 PNG。所有动画自上而下单列、帧号从 0 起，无帧间距。唯一例外为物块分格，严格按格距切。每一逻辑像素是颜色及透明度完全相同的 2×2 实像素，最近邻放大，透明底、硬轮廓、无抗锯齿、无描边外模糊、无字标水印。以小骷髅参考的少色块、短肢、大头、点眼为尺度，正面偏左，右向镜像。四位均为原创拟人形象。逻辑单像素深色轮廓，面部占头宽约一半，头发和道具各控制在 3 级明暗。先验灰度剪影，再看配色。特效泛光、预告线、扫描线、数值条、残影均运行时绘制，禁止把宽光晕烘入图。

|代号|角色轮廓 / 暗部 / 主色 / 亮色 / 点色|角色造型与图案|
|---|---|---|
|N|#211439 / #432778 / #7742DB / #BA89FF / #FF4DB8、#FFD94A|紫粉长发、猫耳、粉金异色瞳，星空紫裙配弯曲猫尾。|
|D|#101734 / #1941A2 / #2564DF / #56CEFF / #48FFB4|蓝发、白发箍、鲸鳍耳，蓝白女仆装配蓝鲸尾，治疗时浮现绿色十字。|
|C|#321925 / #673039 / #FF8936 / #FFC675 / #FFDF38|橙发别向日葵，礼裙系棕丝带，手捧魔法书。|
|G|#3D3154 / #705696 / #ECE8FF / #FFFFFF / #9544EC、#FF53AE|白发、白龙角、紫瞳，背生龙翼，龙尾卷起，双手牵粉色提线。|

**角色 12 张。** 8 帧共用骨架，0 站立、1 吸气、2 眨眼、3 抬手对话、4 蓄力、5 释放、6 特殊态、7 败退。待机 0/1/0/2 各 18/18/18/4 帧，动作按招式直接选格。动作 6 分别为脉冲、井心、折页、牵线。所有帧锚在画布中心，头部偏移不超过 1 逻辑格，四边至少 1 格透明边，主体命中轮廓靠近数值表。Glow 和本体逐帧同原点，只留发亮区域，其他全透明。头像使用 `[AutoloadBossHead]` 约定的 `_Head_Boss`，一帧独立重画。

|PNG 路径|逻辑|实像素帧 / 整图|帧与图案|
|---|---|---|---|
|Content/NPCs/Bosses/SkyAi/Neon/NeonBoss.png|28×28|56×56 / 56×448|8，N，紫粉长发、猫耳、星空紫裙和猫尾，6 两侧星光亮起|
|Content/NPCs/Bosses/SkyAi/Neon/NeonBoss_Glow.png|28×28|56×56 / 56×448|8，N，粉金异色瞳、星光和裙摆光点|
|Content/NPCs/Bosses/SkyAi/Neon/NeonBoss_Head_Boss.png|16×16|32×32 / 32×32|1，N，猫耳、紫发和粉金异色瞳|
|Content/NPCs/Bosses/SkyAi/DeepSeek/DeepSeekBoss.png|30×30|60×60 / 60×480|8，D，鲸鳍耳、蓝白女仆装和蓝鲸尾，6 双袖展开|
|Content/NPCs/Bosses/SkyAi/DeepSeek/DeepSeekBoss_Glow.png|30×30|60×60 / 60×480|8，D，鲸鳍耳高光、双眼和绿色十字|
|Content/NPCs/Bosses/SkyAi/DeepSeek/DeepSeekBoss_Head_Boss.png|16×16|32×32 / 32×32|1，D，蓝发、白发箍和鲸鳍耳|
|Content/NPCs/Bosses/SkyAi/Claude/ClaudeBoss.png|32×32|64×64 / 64×512|8，C，棕丝带礼裙和魔法书，6 魔法书浮至身侧|
|Content/NPCs/Bosses/SkyAi/Claude/ClaudeBoss_Glow.png|32×32|64×64 / 64×512|8，C，向日葵、书页和金色光点|
|Content/NPCs/Bosses/SkyAi/Claude/ClaudeBoss_Head_Boss.png|16×16|32×32 / 32×32|1，C，橙发和向日葵发饰|
|Content/NPCs/Bosses/SkyAi/ChatGPT/ChatGPTBoss.png|30×32|60×64 / 60×512|8，G，白龙角、龙翼和龙尾，6 双臂展开提线|
|Content/NPCs/Bosses/SkyAi/ChatGPT/ChatGPTBoss_Glow.png|30×32|60×64 / 60×512|8，G，龙角高光、紫瞳、翼缘和粉色提线|
|Content/NPCs/Bosses/SkyAi/ChatGPT/ChatGPTBoss_Head_Boss.png|16×16|32×32 / 32×32|1，G，白发、白龙角和紫瞳|

**弹幕 13 张。** 朝右为零角，中心对齐，针类长边沿飞行方向。双帧按 5 帧一格循环，3/4 帧按说明选格。轨迹判定与绘制分开，长束以纹理为发射头，使用 MagicPixel 补等宽判定带。镜像与友弹用不同色边区分。

|PNG 路径|逻辑|实像素帧 / 整图|帧与图案|
|---|---|---|---|
|Content/Projectiles/SkyAi/Neon/NeonShard.png|10×8|20×16 / 20×32|2，N，青粉断片交替|
|Content/Projectiles/SkyAi/Neon/NeonRail.png|14×14|28×28 / 28×84|3，N，空框预警、闭框、白芯开火|
|Content/Projectiles/SkyAi/DeepSeek/DeepSeekDrop.png|10×10|20×20 / 20×40|2，D，球滴伸缩，绿十字常亮|
|Content/Projectiles/SkyAi/DeepSeek/DeepSeekWave.png|14×14|28×28 / 28×84|3，D，浪尖、翻卷、井心圆环，前两帧沿竖浪平铺|
|Content/Projectiles/SkyAi/Claude/ClaudeNeedle.png|14×6|28×12 / 28×12|1，C，白尖铜针|
|Content/Projectiles/SkyAi/Claude/ClaudeDisc.png|16×16|32×32 / 32×32|1，C，四缺口薄盘，代码旋转|
|Content/Projectiles/SkyAi/Claude/ClaudeWeight.png|20×20|40×40 / 40×40|1，C，多面重锤、暗色底面|
|Content/Projectiles/SkyAi/Claude/ClaudeRibbon.png|14×10|28×20 / 28×40|2，C，折带上下翻面|
|Content/Projectiles/SkyAi/Claude/ClaudeSeed.png|12×12|24×24 / 24×48|2，C，闭合种子、追踪展开|
|Content/Projectiles/SkyAi/Claude/ClaudeLance.png|24×10|48×20 / 48×40|2，C，空心蓄力、实心枪头|
|Content/Projectiles/SkyAi/Claude/ClaudeMirror.png|24×24|48×48 / 48×288|6，C，0..5 依次针盘重带种枪，白芯暗红双边，按各自判定居中留白|
|Content/Projectiles/SkyAi/ChatGPT/ChatGPTPin.png|12×6|24×12 / 24×12|1，G，粉线银针、尾孔清晰|
|Content/Projectiles/SkyAi/ChatGPT/ChatGPTThread.png|10×10|20×20 / 20×40|2，G，开结警告、束紧生效|

**建筑 12 张。** 每座三种专用类型。砖是单格固定帧 `(0,0)`、四边无缝、满铺 16×16，使用自定义固定帧而非原版自动拼砖图集。灯饰和核心按 2×2 / 3×3 物块切片，每格 16×16，格间透明 2 px，末尾无 padding。美术先画连续 16×16 / 24×24 逻辑图，再每 8 格插入 1 逻辑格透明沟。运行时本地格 (i,j) 取源矩形 `(18i,18j,16,16)`。绝不把间隔绘入世界。灯和核心用 ModifyLight、局部重绘和代码变色提示可挑战、招募、交战、胜利，不另需 PNG。

|PNG 路径|逻辑含沟|实像素帧 / 整图|帧与图案|
|---|---|---|---|
|Content/Tiles/SkyAi/Neon/NeonBrickTile.png|8×8|16×16 / 16×16|1，N，暗紫面板和青色断槽|
|Content/Tiles/SkyAi/Neon/NeonLampTile.png|17×17|34×34 / 34×34|1，N，双叉脉冲灯|
|Content/Tiles/SkyAi/Neon/NeonCoreTile.png|26×26|52×52 / 52×52|1，N，矩形波监视器，底部支脚|
|Content/Tiles/SkyAi/DeepSeek/DeepSeekBrickTile.png|8×8|16×16 / 16×16|1，D，深海鳞片双弧|
|Content/Tiles/SkyAi/DeepSeek/DeepSeekLampTile.png|17×17|34×34 / 34×34|1，D，透明鲸油滴灯|
|Content/Tiles/SkyAi/DeepSeek/DeepSeekCoreTile.png|26×26|52×52 / 52×52|1，D，水滴舱、鲸尾托座、绿芯|
|Content/Tiles/SkyAi/Claude/ClaudeBrickTile.png|8×8|16×16 / 16×16|1，C，斜折铜片暗铆钉|
|Content/Tiles/SkyAi/Claude/ClaudeLampTile.png|17×17|34×34 / 34×34|1，C，菱形折页灯|
|Content/Tiles/SkyAi/Claude/ClaudeCoreTile.png|26×26|52×52 / 52×52|1，C，折甲夹持六棱镜|
|Content/Tiles/SkyAi/ChatGPT/ChatGPTBrickTile.png|8×8|16×16 / 16×16|1，G，墨绿幕布纹包铜边|
|Content/Tiles/SkyAi/ChatGPT/ChatGPTLampTile.png|17×17|34×34 / 34×34|1，G，粉结吊铃|
|Content/Tiles/SkyAi/ChatGPT/ChatGPTCoreTile.png|26×26|52×52 / 52×52|1，G，十字操偶架悬白心|

## 右上角乱码祭坛神殿与乱码王（Glitch King）

### 选址与四宝珠仪式

右翼神殿默认中心为 `(2990, 760)`，旧图沿用 `(2990, 260)`。建筑占地 **221×121** 格，战斗判定取同心 **237×137** 格，选址和保护范围为 **245×141** 格。左右留门，内部有五层错开的平台。四座机台选址后，权威端按距默认中心由近到远、每 8 格搜索空地，避让其他圣殿、出生区和已有建筑。旧档优先认回完整祭坛和砖纹，发现残片时不另建第二座。建造失败回滚，保护只认蓝图位置上对应的物块和墙。

祭坛占 5×3 格，中心在神殿中心正下方 49 格。靠近至 320 px 内可见进度，距祭坛中心 160 px 内右键镶嵌，每次消耗一颗。火、水、光、暗各需一颗，任意顺序，全队共享。优先取选中槽，再查背包 0..49，跳过已镶嵌或正在申请的种类。联机由服务端逐种预留并核对扣款，原连接在线时用同一请求号重发超时的 Paid。明确拒付才退珠，满包尝试落地，未完成的退款随角色存档并在进图或腾出背包后补发。断线时未获终态的扣款不自动退款，详见[包登记](../contracts/packets.md#穹顶之外--乱码祭坛与乱码王)。

第四颗入槽启动 **120 帧**仪式。前 89 帧四珠加速盘旋、汇入裂口，第 90 帧吞噬并清空显示，第 120 帧在神殿中心上方 12 格召唤乱码王。仪式中存档按四珠齐全保存。第 120 帧重新检查场内是否有存活玩家。无人或生成失败都恢复四珠并同步 WorldData，等待 120 帧后可重试。重载或重试均要求祭坛完整、场内有存活玩家且没有乱码王。召唤成功后复战须重新集齐四珠。

### 极低血量与四维叠加

碰撞框 54×54 px，无接触伤害。按四座的难度倍率和人数 balance 缩放，大师双人 150 × 1.35 = 202.5，按 MathF.Round 中点取偶。四项机制同时生效。

|基础生命|大师单人 / 双人|传奇单人 / 双人|
|---|---|---|
|50|150 / 202|200 / 270|

- **防御**固定 600。
- **减伤**使直伤只结算 8%，负生命恢复也按 2/25 缩放，跨帧保留余数。
- **闪避**由权威端每招洗牌，每 20 格中 16 格 MISS。攻击者本机在实际碰撞后按 `(玩家槽 × 7 + 游标) % 20` 抽牌，切招和同步不重置游标。MISS 跳过原生命中副作用，仍触发下述诅咒判定。
- **穿甲**使所有乱码王敌弹忽略玩家 100% 防御，保留其他减伤。场外玩家不受这些弹幕伤害。

无需报名，目标为场内最近的存活玩家。连续 150 帧场内无人存活则退场，击杀由权威端在 PreKill 标记 `DownedGlitchKing`、宣告胜利并阻止普通掉落。战中本体与发光层在 16 种形态间跳帧闪烁，常态每 5 帧、半血及以下每 3 帧，最后一招每 2 帧切换。每 6 帧从 34 个故障代号与 3 个本地化别名中换名。外观和名字仅在本机变化。

### 乱码诅咒、武器与召唤

召唤时和战斗中进入场内的存活玩家都会中咒。背包与地面物品改画八帧乱码贴图，每 6 帧换图，详情逐行改为跳动字符，每 12 帧刷新。仅改本机显示，离开场地、死亡重生、Boss 撤退或胜利都不会解除。切换地图或退出世界时重置诅咒和禁召状态。

- **命中或 MISS 都检查原武器。** 使用时间或动画为 1..10 帧、天顶剑、最终棱镜，以及使用局部或同类型静态免疫且冷却为 0..6 的弹幕（排除 -1、-2）、天顶剑弹和最终棱镜激光，都在抽牌时请求弹出来源武器。其余非召唤攻击命中时看实际伤害，MISS 时按面板伤害、穿甲和可能的暴击估算，大于 1 才请求弹出。空挥不抽牌，同帧只保留第一件，成功弹出后间隔至少 25 帧。
- **帧末弹出。** 原攻击结算后复核本人存活且仍在场内，按类型和本地实例号找到背包或鼠标槽原件。原件保留收藏、前缀、整叠和模组数据。只锁对应实例，换格仍不可用，同型备用武器照常使用。背包显示红色斜杠和拾回提示。
- **本机拾回。** 乱码投影从手中飞向祭坛中央底板，穿过中间平台，落地反弹后停稳。青粉光圈和光柱指示位置。90 帧后本人存活且距投影 ≤48 px 即解锁并播放拾取音效。投影不占掉落槽，其他人无法拾取。切图、退出或重连清空内存锁。
- **召唤优先处理。** 召唤武器、仆从、哨兵或关联弹幕首次接触即禁召，命中和 MISS 都不弹出召唤武器。清除本人仆从、哨兵与对应的非减益召唤 Buff（含星尘守卫），逐帧阻止补回和再次召唤。鞭不按召唤武器清除，普通药水和其他玩家的召唤物保留。

### 六招与十种弹幕

依次循环侵略者与扇形币雨、苍蝇与蜜蜂夹击、落块与木桶、幽灵与炸弹、弹球与蛇形币串、幽灵虫群与炸弹混攻。每招 300 帧，半血及以下从下一招起加速至 240 帧。切招保留旧弹，弹幕中心出界、本体消失或战局号不符时失效。下表大师伤害按 raw × 2 × 3 计算，未计浮动和其他减伤。弹幕 PNG 均在 `Content/Projectiles/SkyAi/GlitchKing/`，尺寸为整张实像素。

|弹幕|轨迹与预警|raw / 大师|PNG|尺寸|
|---|---|---|---|---|
|像素侵略者|横移下压，粉线预告向下射击|20 / 120|GlitchInvader.png|40×64|
|吃豆幽灵|四色沿 72 px 网格直角追踪|22 / 132|GlitchGhost.png|36×144|
|俄罗斯方块|五种形状沿预警列落下，按实心格碰撞|30 / 180|GlitchTetromino.png|48×240|
|打砖块弹球|触边反弹四次后消失|25 / 150|GlitchPaddleBall.png|32×64|
|翻滚木桶|从两侧滚入，沿底层平台高度弹跳|24 / 144|GlitchBarrel.png|36×144|
|像素苍蝇|振翅抖动，交替偏转追击|18 / 108|GlitchFly.png|36×64|
|像素蜜蜂|金线锁定生成时目标位置，分批直冲|26 / 156|GlitchBee.png|36×64|
|十字炸弹|落地后闪烁，提前 36 帧显示十字引线|28 / 本体无伤害，爆炸见光柱|GlitchBomb.png|36×108|
|旋转街机币|扇形散射或沿折线列队穿场|18 / 108|GlitchCoin.png|28×112|
|失真光柱|侵略者下射短弹，或炸弹四向各 880 px 的光柱|28 / 168|GlitchBeam.png|32×64|

### 新增 18 张 PNG

上表 10 张弹幕加以下 8 张，独立于四座守望者的 50 张资源。

|路径|尺寸|用途|
|---|---|---|
|Content/Tiles/SkyAi/GlitchKing/GlitchAltarTile.png|88×52|五格宽祭坛|
|Content/Tiles/SkyAi/GlitchKing/GlitchBrickTile.png|16×16|神殿砖|
|Content/Tiles/SkyAi/GlitchKing/GlitchLampTile.png|34×34|霓虹灯|
|Content/Walls/SkyAi/GlitchKing/GlitchScreenWall.png|468×180|屏幕墙|
|Content/NPCs/Bosses/SkyAi/GlitchKing/GlitchKingBoss.png|64×1024|16 帧本体|
|Content/NPCs/Bosses/SkyAi/GlitchKing/GlitchKingBoss_Glow.png|64×1024|16 帧发光层|
|Content/NPCs/Bosses/SkyAi/GlitchKing/GlitchKingBoss_Head_Boss.png|32×32|地图头像|
|Assets/SkyAi/GlitchItemMask.png|32×256|8 帧物品遮罩|

## 实现验收

- **旧档副本先行。** 缺版本、版本 2、3、未来版本各做空地、默认位带隐形线/墙/标牌/装满物品的箱子/实体、所有通过边界筛选的候选占满、部分已建和坏坐标用例。保存前后逐格比对计划外物块和所有箱牌实体数据，地形版本不变。核对 v2 机台原灯位、补灯数、物块与墙涂层，以及布局版本升至 3。两次重载不重建。首人进服首批区块能看见正确帧，旧档无库回主世界也能加载。新档核四座核心、祭坛、出生云、云台和返回边界，确认顶部 500 格留空。
- **网络。** 单人、两客户端加专服、同时挑战同座和不同座、准备期入场、晚到旁观、槽复用、跨图、死亡重生、重复击杀、战斗中断线。分别送错方向、少一字节、多一字节、旧 E、重发 Q、超距和无效槽，检验 28 号包截断后紧跟正常帧不会串读。Gemini 入战时拖物不中断报名，战中拖物不退场。确认四座各自记录击杀标记、战后对话和灯色可重载，每次胜利全队只掉一颗对应宝珠，败退或撤离无掉落。保留卫星实测低空狙击。
- **数值。** 记录生成时 Mode、getGoodWorld、复制位、balance、lifeMax 和实弹 raw。大师与 FTW 各测单/双人，观察未扣防御的伤害源和最终实损，避免用一次浮动实损反推倍率。Gemini 测固定节拍与延迟 2..8 帧下的长期闪避率和双方血量。空挥和远弹无 MISS，挥砍、同槽连射、穿透、激光按冷却抽牌。双人分别用破晓之光、吸血刀和幽灵兜帽，核对 MISS 只在本人显示且不新增插矛、DoT 或回血，命中正常结算。核对 F11、F1..3、M、Tab、拖物、手柄、改键与快速喝药照常可用，聊天、设置和死亡时光标可见。DeepSeek 测直伤及低频 DoT 的 92% 减伤、单根破晓之光 8 DPS、保存线程跨退场、Max-1 加 1、超量、同帧回血再受伤、降低上限、回血禁用和流血、死亡时断线、切图保存及三套资源显示。核对 DeepSeek 和 Claude 末段停步与场地边缘预警。Claude 测 720 防、泰拉刃贴身与远挥、天顶剑、幻影弓与星旋机枪的耗弹和单发、鞭子、已有仆从和哨兵退场重招。核对利刃台风直飞、月耀每轮留两发、暴雪法杖成对留一、黄金雨与水晶风暴隔发、棱镜持续三倍蓝耗及旁观端无幽灵弹。ChatGPT 测 1 点连击累积、停手 120 帧恢复、药水、溢出伤害封顶、双人按出手者扣血、半血切换、吸血限制、针丝穿甲和最后一击反噬。
- **乱码祭坛与乱码王。** 双人争抢同一槽、分投四珠，检查第 90 帧吞噬、第 120 帧召唤、断线和重载。复核普通武器伤害 1 与 2 的边界、快速武器 MISS、同型备用武器、召唤物清除、跨图解咒、90 帧拾回延迟、移动槽位、锁定期间断线重连与满包退珠。详见[共享钩子](../contracts/shared-hooks.md#穹顶之外--乱码祭坛与乱码王)。
- **美术与构建。** 按清单逐张验 PNG、帧高、透明沟、每 2×2 同色和 Glow 套准。运行 `python3 scripts/check_mod.py`、`dotnet build -p:BuildMod=false`，再按 [贡献说明](../../CONTRIBUTING.md) 在隔离世界 Build + Reload，检查多分辨率、缩放、深浅背景、中文和英文、无头加载及 SubworldLibrary 往返。静态脚本不会验证玩法、图集帧距、插桩兼容性或联机时序。
