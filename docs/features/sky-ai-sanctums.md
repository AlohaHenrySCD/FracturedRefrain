# 穹顶之外 · 四位 AI 守望者

开发规格，基线 `t3/sky-satellite-rework` @ `513c20fbf19b1aec34dd7d9c9a4146975fe18b12`，本机 SDK 和反编译源码均按 tML `v2026.10.3.1` 核对。以下新坐标、招式数值、包号和资源名是本功能的实现约定，尚未完成实机试打。每秒 60 个游戏更新帧，坐标向右、向下为正，1 格 = 16 世界像素。所有区间含两端，程序转 Rectangle 时宽高加一。

四座建筑分别驻守 Neon、DeepSeek、Claude、ChatGPT。穿过碎穹即可找到她们。对话首键挑战，次键讲规则，战后首键复战，核心右键也可发起。每座独立、不限次数、无需消耗，无前后顺序。按月后战力设计，沿用碎穹的进入条件，调试棱镜进图也能打。无物品、钱、心星、Boss 药水、袋、奖杯或新配方。首次胜利只改变该座对话、核心灯色和浮标文案。四位是番外 Boss，不因机制强度增设停火、降防、降减伤、解除闪避或治疗补偿。

## 世界基线与蓝图

基线见 [碎穹](shattered-firmament.md)、[子世界入口](../../Common/Subworlds/ShatteredFirmamentSubworld.cs)、[地形](../../Common/Subworlds/FirmamentTerrain.cs)、[往返与存盘](../../Common/Systems/ShatteredFirmamentSystem.cs) 和 [卫星](../../Content/NPCs/Bosses/Orbit/SkySatellite.cs)。

- `ShouldSave=true`，3200×1400 格，地表 1650、岩层 1750。出生云顶 X=1595..1605、Y=1170，次行 X=1597..1603、Y=1171。云台 X=1384..1816、Y=98，共 433 格，天域平台 style 22 每 48 格占 17 格。主世界残岛的 Y≈94..115 与此图无关。玩家顶部 Y≥1340 格可返回，勿拦截羽落、棱镜和跨图冷却。
- 卫星中心 Y=51 格，起伏 ±12 px，碰撞 576×208 px，巡航中心 X=1600±45 格，追踪限 X=61..3139。玩家**中心** Y≤170 格进入高空交战，Y>170 每 150 帧轮选一人狙击，51 帧跟随、33 帧锁定、18 帧生效，宽 60 px，基础 50、大师 300。四座都在低空，照常吃狙击。绝不查 `DownedSkySatellite` 来限制挑战，不用全局“有 Boss”排斥，不改卫星选人、音量、镜头、弹幕或击杀逻辑。

### 坐标和边界

中心 C 为地块坐标，局部 (u,v) 的像素中心为 `16*(C+(u,v))+(8,8)`。K 是永久编号和掩码位号。四座统一建筑包络 B = ±80×±48（161×97 格），保护检查区 P = ±104×±72（209×145 格）。表中 X、Y 分别给出闭区间，旧档移动时全套相对平移。

|K / 建筑|默认 C|B 的 X / Y|P 的 X / Y|核心中心格|
|---|---|---|---|---|
|0 Neon · 信号塔|520,420|440..600 / 372..468|416..624 / 348..492|520,458|
|1 DeepSeek · 潮汐井|1080,830|1000..1160 / 782..878|976..1184 / 758..902|1080,868|
|2 Claude · 折页工坊|2120,830|2040..2200 / 782..878|2016..2224 / 758..902|2120,868|
|3 ChatGPT · 牵丝剧场|2680,420|2600..2760 / 372..468|2576..2784 / 348..492|2680,458|

玩家中心在 A = `|u|≤88, |v|≤56` 所含格内才可交战，出界连续 90 帧退场。P 只用于避让、脱战上限和生成隔离，越出 P 立即退场。弹幕中心离开 A 销毁。主战净空 `[-60,60]×[-32,34]` 共 121×67 格，除了下列可穿平台不放实心物、家具或墙。侧门左右贯通，上方中央至少留 25 格。无空气墙、拉回或禁传送。驻守者中心在 (-5,37)，核心占 [-1,1]×[37,39]。进入战斗时飞至 (0,-16)，不上锁玩家。

**逐格施工。** 以下命令均以 C 为原点。S(x1..x2,y1..y2) 填本座实心砖，D(x,y) 放本座 2×2 非实心灯饰，坐标为左上格。L(x1..x2,y) 铺原版 `TileID.Platforms`，style 22。± 代表左右镜像，镜像整个矩形（包括灯饰宽度）。同种 S 交叠只记一次。先生成内存写入表，异种冲突报错，不靠后写覆盖。四座共用 S(-72..72,40..42)、S(-52..52,43..44)、S(-18..18,45..48) 和正中 3×3 非实心核心。其余格保持空，绝不用 `LibraryVaultWall`、`LinedNotebookWall`、`NotebookTile` 或其他图书馆材料。

|座|实心轮廓（下列右半均镜像）|装饰（右半镜像）|平台及打法|
|---|---|---|---|
|Neon|S(72..76,12..42)，S(68..72,-42..-14)，S(64..76,-44..-42)，S(69..70,-48..-45)，对 i=0..3 加 S(74..80,16+5i..17+5i)|D(65,-41)、D(73,10)、D(54,38)|L(±[28,56],14)，L(-18..18,-9)。断开的两截塔身作横扫高度刻度，中央跳台穿扇隙。|
|DeepSeek|对 i=0..4 加 S(56+5i..60+5i,36-4i..39-4i)，S(62..65,-32..-16)，S(66..69,-40..-24)，S(70..73,-48..-32)|D(62,30)、D(63,-34)、D(71,-30)|L(±[33,54],-12)，L(-24..24,20)。下凹鲸尾、双侧鲸须，绕井外沿躲向心浪，中央保留向下穿行通道。|
|Claude|S(66..70,10..39)，S(66..70,-36..-11)，对 i=0..3 加 S(56-10i..70-10i,-39-3i..-36-3i)，S(71..80,32..36)|D(67,8)、D(74,30)、D(44,38)|L(-55..-22,14)，L(-15..15,0)，L(22..55,-14)。阶梯折页屋脊，三段错层留给回旋和重弹。|
|ChatGPT|S(72..76,17..39)，S(72..76,-43..-18)，S(14..80,-46..-43)，S(32..43,-48..-47)，对 x=20,40,60 加 S(x..x+1,-42..-37)|D(20,-36)、D(40,-36)、D(60,-36)、D(73,15)|L(±[26,54],19)，L(±[26,54],-9)。短幕绳悬在台口，四个平台供绕丝、拉扯与等待原版回复。|

按上述闭区间去重，Neon、DeepSeek、Claude、ChatGPT 依次用 1535、1401、1893、1929 格砖，95、93、99、116 格平台，6、6、6、8 组灯饰，各一座核心。此数用来比对施工表。

三类自制物块按本座专用类型及**当前已登记 B 内蓝图坐标**双重识别，常驻保护其自身。实心砖固定帧，核心和灯饰用 `Main.tileFrameImportant`、独立格帧和 `TileFrame` 的 `noBreak=true`，禁岩浆破坏。拒绝 `CanKillTile / CanExplode / CanReplace / Slope`，按中子质和图书馆先例接链 `On_Wiring.DeActive / ReActive`，仅截仍有本座物块的格子，其他调用 orig，卸载解绑。不保护原版平台、玩家建筑和空格。核心按格帧还原左上角再校验 9 格。缺格时不上写修理，仍可用 NPC 对话复战。战斗平台被挖也不自动补回。

### 旧档无损补建是前置条件

[现有 BuildTerrain](../../Common/Systems/ShatteredFirmamentSystem.cs) 只建新图。已有图在 WorldIO 恢复后按空地补建。

1. 新图仍由 `Generate → BuildTerrain(false) → BuildSky` 创建原地形并按原逻辑写 3，再调 `SkyAiWorldSystem.EnsureSites()`。**已有图**的 `PostReadFile` 在 WorldIO 恢复后、`base.PostReadFile()` 前只调 EnsureSites。`BuildTerrain(true)` 无写入返回。已有图任何版本都不重跑 BuildSky，不改变版本、出生点、地表、云台或卫星进度。老图本来缺云台也不强补云台。保留 `CurrentTerrainVersion=3` 与原存读约定，缺键的 0 不伪装成 3。
2. 仅 `InFirmament && Main.netMode != NetmodeID.MultiplayerClient` 且尺寸相符时，按 K 升序独立处理未建座。已建位优先，哪怕缺砖、缺核心、坐标无效也不重建。坏记录隔离该座并报定位错误。缺标记但找到本座自制砖/灯/核心时，只有唯一完整核心、中心合法、固定砖指纹吻合才认领，其他情况只报警，不另建。旧档没有任何本座痕迹才走空地搜索。
3. 候选偏移 `(dx,dy)=(64i,64j)`，i=-3..3，j=-2..2。按 `(i²+j², |j|, j, i)` 升序，首选原位。P 必须距图边至少 64 格，完全在 Y=240..1250，避开 X=1320..1880 的贯通竖井、实际出生点 ±96 格方框、其他已登记或本轮预定 P。35 个原始候选先过滤边界和竖井，四座在默认地图分别剩 28、30、30、28 个，之后再验占用。只用实际获选中心计算 NPC、核心、战斗和同步。不要搬动或覆盖已有格来强凑四座。
4. 参考 `FirmamentTerrain.Vacant` 并扩展。扫描整块 P，遇 HasTile、非空墙、液体、四线任一、致动器或已虚化、涂色、隐形/发光涂层、半砖或斜坡即拒绝。查 `Main.chest`、`Main.sign` 的占地、`TileEntity.ByPosition` 锚点及已知对象实际占地、活跃玩家碰撞箱。任一相交则跳过。自制格用 `TileFrameX/Y` 直接布帧，平台在确认空格后非强制放置并只在局部拼帧。
5. 同一世界线程先复查再提交，每座独立。备份 B 加两格拼帧带的值数据（TileTypeData、WallTypeData、TileWallWireStateData、LiquidData、TileWallBrightnessInvisibilityData，通过 `Tile.Get<T>()` 逐值复制，缓存 Tile 本身仍引用原格）。校验写入表、平台类型/样式、核心全部帧和未计划格无变化，失败回滚该座后跳下一候选。成功最后写中心和已建位。不在每帧重试。全被占则仅该位留空，下次加载再试，首人进场给本地化提示。读档期由初始区块和 WorldData 同步，若有在线玩家才按 ≤48×48 格发 `NetMessage.SendTileSquare` 后发 WorldData。无主动清图、重置或运行时强建入口。
## 文件归属与接口

本节是后续实现的独占写边界。路径均从仓库根算起，`{N}` 精确展开为 `Neon`、`DeepSeek`、`Claude`、`ChatGPT`，大小写固定。每个新 .cs 主类与文件同名。资源与代码可分人，PNG 的唯一清单见文末。

|唯一负责人|文件|职责|
|---|---|---|
|公共集成|现有 `Common/Subworlds/ShatteredFirmamentSubworld.cs`、`Common/Systems/ShatteredFirmamentSystem.cs`|只接新旧入口、消除已有图清空、处理下述难度信息。保留可选库隔离，不改 FirmamentTerrain、SkySatellite、Fer、图书馆。|
|公共集成|`Common/Systems/SkyAi/SkyAiWorldSystem.cs`、`SkyAiLayout.cs`、`SkyAiTile.cs`（后两者同目录）|存档、选址、施工、保护和驻守。定义 `enum SkyAiKind : byte`、`TryGetCenter(SkyAiKind, out Point)`、`IsDowned(SkyAiKind)`、`EnsureSites()`。SkyAiTile 为抽象 ModTile。|
|公共集成|`Common/Systems/SkyAi/SkyAiEncounterSystem.cs`、`SkyAiBoss.cs`、`SkyAiProjectile.cs`、`SkyAiSession.cs`（同目录）|每 K 一场，战局号、成员、发包、阶段时钟、瞄准快照、命中准入、清场与结算。其中 SkyAiBoss、SkyAiProjectile 分别继承 ModNPC、ModProjectile，均抽象。|
|公共集成|`Common/Net/PacketType.cs`、`Common/Net/PacketHandler.cs`、新 `Common/Net/SkyAiPackets.cs`|唯一收发入口，复用现有 Mod.HandlePacket，统一长度校验。|
|公共集成|`Content/Tiles/SkyAi/{N}/{N}BrickTile.cs`、同目录 `{N}LampTile.cs`、`{N}CoreTile.cs`|12 个独立 ModTile 叶类，生成和保护由同一负责人实现。|
|公共集成|`Localization/{zh-Hans,en-US}/Mods.FracturedRefrain.{Common,NPCs,Projectiles,Tiles}.hjson`、`docs/contracts/{packets,shared-hooks}.md`、`docs/features/{shattered-firmament,sky-ai-sanctums}.md`|合并文案及契约，中文与英文模板同键。通知协作者包号、存盘和共享挂钩。|

四位负责人分别只写本行的 `N`。每行共同含 `Content/NPCs/Bosses/SkyAi/{N}/{N}Boss.cs`、`Common/Players/SkyAi{N}Player.cs`。弹幕列文件在 `Content/Projectiles/SkyAi/{N}/`，附属列在 `Common/Systems/SkyAi/{N}/`。禁止相互编辑公共文件，先由公共层固定接口。每座的驻守与战斗形态使用同一 NPC 类型的不同状态。

|N|弹幕 .cs|附属 .cs|
|---|---|---|
|Neon|NeonShard.cs、NeonRail.cs|NeonHudSystem.cs、NeonHitDetection.cs|
|DeepSeek|DeepSeekDrop.cs、DeepSeekWave.cs|DeepSeekLifeSystem.cs、DeepSeekLifeOverlay.cs|
|Claude|ClaudeNeedle.cs、ClaudeDisc.cs、ClaudeWeight.cs、ClaudeRibbon.cs、ClaudeSeed.cs、ClaudeLance.cs、ClaudeMirror.cs|ClaudeArsenal.cs|
|ChatGPT|ChatGPTPin.cs、ChatGPTThread.cs|ChatGPTLink.cs|

- 公共层提供 `TryChallenge(Player, SkyAiKind, byte source, int observedId)`、`TryGetSession(Player, out SkyAiSession)`、`IsMember(int playerIndex, SkyAiKind kind, int encounterId)`、`Finish(SkyAiSession, bool victory)`、`SendEvent(Player, byte op, int a, int b)`。Session 持有 Kind、Id、Center、BossSlot、成员、Stage、Tick、Target、Aim、Pattern。公共抽象类统一实现原生 override，再调用本座 `RunAttack(SkyAiSession)`、`CanReceiveHit(SkyAiSession)`、`AdjustHit(ref NPC.HitModifiers)`、`OnLifeChanged(SkyAiSession)` 和 `CanFinish(SkyAiSession)`。各座不另绑网络入口。
- 叶类继承 SkyAiBoss，加 `[AutoloadBossHead]`。公开覆写 Kind，protected 覆写 int BaseLife、int BaseDefense、Point BossHitbox。基类自动登记 NPC Type。权威端 `OnEncounterStart(s)` 在首次准备前执行，Claude 在此洗表。招募中 Tick 记已过帧，战斗首招从 Tick=0、AttackSeq=1 开始。仅权威端执行 RunAttack，基类自动递增 Tick，招式末帧调用 `s.NextAttack(编号)` 重置时钟并轮选目标。坐标用 `s.At(u,v)`，改瞄准点、Pattern、Stage 或 Locked 后调用 `s.Sync()`。客户端按同步时钟绘制。可覆写 AttackFrame、DrawBossExtra、AcceptItem、AcceptProjectile、WriteExtraBossAI、ReadExtraBossAI。
- 各 ModPlayer 实现 `ISkyAiPlayerHandler`，公开 Kind、bool OnPrepare(s)（可选）、bool OnBegin(s)、void OnEvent(s, byte op, int a, int b)、void OnEnd(s, bool victory)、void OnForceAbort(s)。公共层按 Kind 从本机 ModPlayers 查找，准备/进入返回 false 表示拒绝。SkyAiEncounterSystem.LocalSession 只在本机已入战时提供。ChatGPT 在本机扣完调用 `SkyAiEncounterSystem.CompleteLink(s)`，权威端以 s.WaitingForAck 判断结清，异常退出调用 AbortLocal()。OnForceAbort 也可能在仅准备时触发。
- 弹幕覆写 Kind、SetDefaults 和 AI，叶类自行推进 Age。NewProjectile 传 ai0=s.BossSlot、ai1=弹龄、ai2=变体。基类 OnSpawn 自动取 E、AttackSeq、Origin、LockedVector（初始速度）和 Target。用 OnSpawned(source,s)、AllowsHit(player)、WriteExtraProjectileAI、ReadExtraProjectileAI 扩展。ChatGPT 弹幕默认 IgnorePlayerDefense=true。
- 显示名、`NPCs.{N}Boss.Dialogue.{Before,After,Rules,Challenge,Rematch}`、物块 MapEntry（DisplayName 引用同一名称）、`NPCs.NeonBoss.Dodge` 和 `Common.SkyAi.{RulesButton,SiteUnavailable,Start,Outside}` 均提供中英文。Start 以 `{0}` 代入 Boss 名，`Common.SkyAi.Death.{DeepSeek,ChatGPT}` 由 NetworkText.FromKey 显式传入玩家名。Claude 战后手持武器时使用 `Dialogue.AfterWeapon`，以 `{0}` 代入当前物品名，其余使用 After。战后 Neon 点评频跳、DeepSeek 提醒满血、Claude 点评武器、ChatGPT 收起断线。规则键明确每座的失败条件和反制动作。参照 [Fer](../../Content/NPCs/Fer.cs) 的 `GetChat / SetChatButtons / OnChatButtonClicked`，本机只选文案、提交意图，不复制住房、商店、战斗或持久化城镇 NPC 逻辑。
- [静态脚本](../../scripts/check_mod.py) 用正则扫描 Content 下所有 `class 名`，含内部、嵌套、抽象类，即使重写 Texture 也要同目录同名 PNG。故 Content 仅列出的 29 个叶类（4 NPC、13 弹幕、12 物块），其余辅助类在 Common。PNG 正宽高、偶数、有效 IHDR，逐帧网格另测。无新物品或 Buff。

## 存盘、联机与战局生命周期

### 世界状态

独立 `SkyAiWorldSystem : ModSystem`。ClearWorld 清位、中心和局内缓存，类型注册表保留到 Unload。SaveWorldData 用本地加载/生成时置位的“持有天空数据”标志，不能在单人切图保存源世界时只看 Current。LoadWorldData 只在目标天空读入，主世界不接收这些键。保持原系统三个 bool 的读写顺序。新系统 `NetSend / NetReceive` 在所有世界走同一固定布局，非天空发零。

|TagCompound 键 / 类型|语义|
|---|---|
|`SkyAiBuiltMask` / byte|低 4 位各座已落成，缺键 0。高位保留不解释。|
|`SkyAi{N}X`、`SkyAi{N}Y` / int|每座中心的格坐标，缺键 0。已建但缺坐标按坏记录处理，保留原记录，不拿默认位置覆盖。|
|`DownedSkyAiNeon`、`DownedSkyAiDeepSeek`、`DownedSkyAiClaude`、`DownedSkyAiChatGPT` / bool|各自缺键 false，胜利置 true，只读出战后对话，不阻止复战。|

网络依次为 `byte builtMask, byte downedMask`，随后 K=0..3 各 `Int16 x, Int16 y`，共 18 B。不合法中心在网络中按不可用发送（对应 built 位清、中心 0,0），存盘原值保留。每次落成、首次击杀广播 `MessageID.WorldData`，重连由世界数据和原生实体同步恢复。战局、反噬、治疗、UI 和成员绝不写世界或角色自定义存档。沿用 `FracturedRefrain.Firmament` 主世界单向复制，不回写击杀。

**传奇校核。** CopyMainWorldData 除 MoonLord、Mode、Hardmode、Shattered 外单向复制 bool `SkyAiGoodWorld`，仅缓存为本功能主世界难度提示。不要改全局种子旗标。若主世界为大师 FTW、子图 `Main.getGoodWorld=false`，仅本组战斗 NPC 在缩放回调按基础×4 代替已乘 3 的数再乘 balance，严禁二次乘 4。子图旗标已真走原倍率。普通大师无补偿。检查复制读取先于开战，客户端以原生同步的战斗 lifeMax 校对，详见下节。

### 自定义包

[包契约](../contracts/packets.md) 和 [共享钩子](../contracts/shared-hooks.md) 登记 13..15。双方一起升级。

所有多字节字段小端，长度包括首字节类型，不含 tML 外层。K 为 byte，E 为正 Int32 战局号（0 仅表示请求空闲座），Q 为正 Int32、按 E 和收件人从 1 连续递增。E 在同一次世界运行内跨座唯一，回卷前结束旧会话。服务端以连接及 whoAmI 确定玩家，绝不收客户端自报伤害、血量、弹种、中心或玩家号。

|PacketType|方向|有序字段（类型后）|总长|
|---|---|---|---|
|13 SkyAiChallenge|C→S|byte K, byte source（0 对话、1 核心）, Int32 observedE|7 B|
|14 SkyAiEvent|S→指定成员|byte K, Int32 E, Int32 Q, byte op, Int32 a, Int32 b|19 B|
|15 SkyAiAck|C→S|byte K, Int32 E, Int32 Q, byte result（0 已执行且活、1 已死、2 无法进入、3 异常退场）|11 B|

- 保留 [PacketHandler](../../Common/Net/PacketHandler.cs) 从当前位置回看 `3+(ModNet.NetModCount<256?1:2)` 字节、恢复 Position、验证帧长与流边界的做法。总白名单扩为 `1,2,5,7,10,11,19`。读 type 后在现有客户端提前返回及旧 Dispatch 之前分流，按号再核方向和精确长度。未知值、尾随、截断、错世界、越界、旧连接、旧战局、非成员一律无副作用。单人走同一验证和本机处理，不写包。
- 13 检查已建、在线（服务端 State=10）、active、非 dead/ghost、非 CCed/noItems、无其他参战、距对应驻守者或核心中心 ≤128 px、物块或 NPC 类型及坐标正确。每连接 20 帧限频。仅 `observedE=0` 可从空闲创建，招募期第二人右键核心提交当前 E 加入。重复点击不重置、不开第二只。服务端用本场私有的 RefusedOrLeftMask 记录拒入或离场的玩家槽，同一 E 不再接受该槽，下一场重新开放。近旁玩家不被自动卷入。
- 14 的 op 依次为 0 准备（a=Boss 槽，b=招募剩余帧 0..120），1 入战（a=Boss 槽，b=0），2 DeepSeek 治疗（a=0 水滴、1 波、2 井心，b=本场递增碰撞号），3 ChatGPT 链接（a=段号 1..4，b=180），4 退场（a=0 败退、1 胜利、2 单人离场或被移出名单，b=0）。同一事件只执行一次。按 K、E、槽、状态、参数校验，实体未到时暂存准备包最多 120 帧，入场先核本机活着且世界正确。退场只需匹配已绑定 E，不依赖仍存在的 NPC。已结束 E 保留终止记录至换图。收到 E 不大于终止记录的准备或入战包立即回 result=2。
- 15 的 result 0..2 只确认 op 0、1、3，result 3 见异常退场通道。0/1 在准备完成、效果实际生效后确认，3 在本机 180 帧全额结清后确认，死亡走原生死亡同步并允许提前报 1。结果 2 只可拒绝准备或入战。服务端核 Q 正是该连接待确认事件，3 的存活回执还要满足已过 180 服务帧、在线且活。过早到达暂存到期复核，不能凭 ACK 自报击杀。重复 Q 只重发已完成的 ACK。每 60 帧重发未确认原 Q，准备/入战 240 帧未确认时移除对应成员，最后一人移除判败。反噬 420 帧未确认按异常撤离判整场失败。重发旧 Q 不再施加效果。2/4 走有序连接，不等回执。治疗和链接按序入队，退场先处理已收效果，再终止本机计时。断线销毁连接队列，重连只旁观，不能把旧状态套给复用槽。

### NPC、弹幕与清理

1. 权威端 `PostUpdateEverything` 在有效天空世界按已建位去重补齐驻守者。`NPC.NewNPC` 传底部中心，返回值必须 <Main.maxNPCs。固定悬停，`aiStyle=-1`、noGravity、noTileCollide、netAlways、`CheckActive()=>false`，禁自然刷和任意召唤（`NPCID.Sets.MPAllowedEnemies[Type]=false`）。闲时 friendly、dontTakeDamage、非 boss、非 townNPC、`CanChat=true`、`BossHeadSlot` 置 -1。受理挑战先在空槽新生成同类型战斗体，成功再移除旧驻守并同步两槽，失败保留原 NPC。这样按挑战时玩家数重新执行 SetDefaults 和缩放。新 NPC 的 `ai0` 在 OnSpawn 前赋值，据此及 ReceiveExtraAI/AI 同步恢复两态标记。招募期间仍可看规则，关闭发起者的 NPC 对话，不开商店。
2. `NPC.ai[0..3]` = 模式（0 驻守、1 招募、2 战斗、3 结算）、招式编号、招式内帧、目标槽+1（0 无）。ExtraAI 固定顺序 `Int32 E, byte K, byte stage, Int32 lifeMax, Int32 life, Int32 attackSeq, Vector2 aim, byte pattern, byte flags, byte[32] members`，flags 位 0 二阶段、1 锁血、2 等待回执，其余 0。Neon 另附 UInt32 闪避位图，Claude 另附 24 个 byte 的弹池顺序，其余两座不附。重连重构当前相位，不重播入战。服务端独占 AI 换招、选人、随机、敌弹和世界写入，关键变化 `netUpdate=true`，客户端只推进可预测计时。DeepSeek、Claude 和 ChatGPT 共用 MoveTo，在末段减速、首次停步和速度明显变化时同步。四位均设 MustAlwaysDraw，保证本体在屏幕外时预警仍可见。每招起始按成员槽循环取活目标，离场后已锁定点不追踪，下一招重选。
3. 招募 120 帧，准备通过才发入战，未就绪不受击。全部入战 ACK 或超时剔除后启动攻击。每人至多绑定一个 E，不同座可同时开战。主动出 A 时警告，禁止场外输出，已有反噬继续。退场立即移出名单，无存活成员直接败退。跨图之前先做本机清理，尤其是 `FirmamentExit` 和单人 Exit。未结清的 ChatGPT 段有人活着撤离时整场判败，防逃债过段。死亡只移除死者，余者可继续。断线按撤离处理。
4. 普通敌弹为权威端生成的独立 hostile 类型，owner=Main.myPlayer，friendly=false，tileCollide=false，extraUpdates=0，禁止伤害 NPC。用 `CanHitPlayer` 复核同场和成员，走原版受击端碰撞。治疗弹也由权威端生成，标为 hostile 以保护同步方向，damage=0、`CanDamage()=>false`，仅服务端做几何相交并发 14。弹幕 `ai[0..2]` = Boss 槽、年龄、变体，ExtraAI 为 `Int32 E, Int32 attackSeq, Vector2 origin, Vector2 lockedVector, byte target`（255 无），需一人一次的持续治疗区追加 32 B 位图。换招容许已发弹在寿命内飞完，另有清弹约定的除外。校验世界、槽类型、E、有效阶段，失配立即禁判。仅清本场弹，不按 hostile 或 owner 全清。
5. 用 `CanBeHitByItem / CanBeHitByProjectile / CanBeHitByNPC` 拦旁观者、非法 owner 和其他 NPC，玩家弹按 owner 查成员。注意原生 `MessageBuffer.GetData` case 28 收到的是算好的 HitInfo，直接 StrikeNPC，不重算 ModifyIncomingHit。服务端 `ModSystem.HijackGetData` 在 `MessageID.DamageNPC` 声明帧内读目标槽，仅对本组按[包契约](../contracts/packets.md)验证完整 HitInfo，始终还原 Position。拒绝非成员、场外和锁血期命中。通过的 28 号包全部交给原生处理，Neon 不在服务端重判闪避。服务端本组 `HitEffect` 在扣血后、checkDead 前校正分段底线；DoT、直接致死也要在 AI 和 CheckDead 复核。接收端以服务端同步纠偏，不把原生伤害协议当作自定义战局号协议。
6. 胜利只允许有效战局仍有存活成员且 `CanFinish` 通过。权威端在 `ModNPC.PreKill` 一次性 Finish、置击杀位、通知成员，返回 false 截断 `NPC.NPCLoot` 的普通掉落、钱、心星和 OnKill，故不能依赖 OnKill 写标记。设 value=0，无 Banner、无额外掉落规则。未到结算条件由 CheckDead 托住，败退直接停用同步，绝不走胜利。收尾清本场、恢复本机、下一更新补驻守；初胜与复战对话一致保留。所有粒子、音效、头像、贴图请求和 HUD 只在非 Server 执行。
## 本机街机演出

[场景](../../Common/Systems/SkyAi/Arcade/SkyAiArcadeSceneEffect.cs) 只在穹顶之外已建圣殿保护区或本机战局内启用。[街机天空](../../Common/Visuals/SkyAiArcadeSky.cs) 在基础天空前绘制主题渐变、视差星点、频谱剪影和滚动透视网格。离开保护区淡出，进入卫星交战高度立即停用，菲尔领域和不死之龙天空优先。靠近完整空闲核心 480 px 内显示浮标，128 px 内提示右键。投币字样仅作装饰，不消耗钱币。

[街机系统](../../Common/Systems/SkyAi/Arcade/SkyAiArcadeSystem.cs) 用本机准备、正式开战和退场状态驱动倒计时、警戒条、变奏提示与胜败印章。前三位半血、ChatGPT 第三段加速，第四段提示终局。Neon 从入战绑定起隐藏街机界面、擦弹火花和提示音，沿用原遮罩，后台照常计分，退场后再显示成绩。旁观者没有计分或结算。

[擦弹](../../Common/Systems/SkyAi/Arcade/ArcadeGraze.cs) 按本场敌弹实际形状检测玩家碰撞箱外扩 28 px 的范围，经过而未相交才加 250 分。预警、友弹和其他战局不计，同一枚弹最多一次。成绩只留在本机，最高分保留到模组卸载。死亡即退场，存活通关加 10000 分和最多 18000 分时间奖（每帧减 1，最低 0）。90 秒内且擦弹至少 20 次评 S，150 秒内且至少 10 次评 A，240 秒内或至少 5 次评 B，其余评 C。只有通关会在本机聊天栏播报评级。计分不改生命、伤害、无敌、物品、发包或存档。

联机实测时让两人分别参战和旁观，核对晚加入倒计时、同场死亡、重复挑战、换图清理、Neon 屏蔽与结算恢复。另测浅色背景下的井心边缘、Claude 预警宽度、四座进出和高空卫星主炮。不同 UI 缩放下核对顶栏与快捷栏、资源条、Boss 条位置。

## 数值与战斗节拍

以下都是首轮试打参数。核对本机 `decompiled/Terraria/` 下 `NPC.cs:13158..13205,13349..13364,13649..13672`、`DataStructures/GameModeData.cs`、`Projectile.cs:13422`、`ModLoader/CombinedHooks.cs:225..239`。四位均零接触伤害，`CanHitPlayer=false`，击退抗性系数 0。在 SetStaticDefaults 设 `NeedsExpertScaling[Type]=true`（否则 damage=0 可直接跳过缩放）、`DontDoHardmodeScaling[Type]=true`，不标 ProjectileNPC。正常专家×2、大师×3，非旅途 FTW 额外加 1。战斗体 `ApplyDifficultyAndPlayerScaling` 只对已缩放生命做 `Round(lifeMax * balance)`，上节传奇兜底除外，防御重置为表值，不再乘大师传入的 bossAdjustment=0.85。人数按生成时当前服务器活跃玩家数，双人 balance=1.35，非参战者也可能计入。原生 23 的满血位会让客户端沿用自己的 lifeMax。ReceiveExtraAI 用权威端同一帧的 lifeMax 和 life 成对校正，避免把半血重置为满血。

|Boss|基础 HP|大师单人 / 双人|传奇单人 / 双人|防御及额外机制|碰撞宽×高 px|
|---|---:|---:|---:|---|---|
|Neon|4000|12000 / 16200|16000 / 21600|60，每副 25 格牌中 20 格闪避|36×44|
|DeepSeek|3600|10800 / 14580|14400 / 19440|90，全程恒定 92% 深度压缩减伤|40×44|
|Claude|4500|13500 / 18225|18000 / 24300|恒定 420，无额外 DR|40×46|
|ChatGPT|1600|4800 / 6480|6400 / 8640|30，四段锁血，针、丝与反噬均无视防御|36×44|

`NPC.HitModifiers.GetDamage` 默认为有效防御×0.5 先扣，再计暴击及 FinalDamage，普通非暴击保底 1。例，无浮动穿甲和其他修正时 150 单发打 Claude 全程剩 1。DeepSeek 用 `ModifyIncomingHit` 执行 `modifiers.FinalDamage *= 0.08f`，不除第二次。普通 hostile 弹在玩家端先 `DamageVar(raw)×2`，再由 CombinedHooks 乘大师 EnemyDamageMultiplier=3。下表为未浮动、未扣防御减伤的值，排除反射和忽略难度的特殊弹。FTW 生命的 +1 不套给敌弹。治疗与链接全不走 Hurt。

|敌弹 / 变体|传给 NewProjectile 的伤害|大师标称|
|---|---:|---:|
|NeonShard / NeonRail|26 / 34|156 / 204|
|DeepSeekDrop / DeepSeekWave / 井心|0 / 0 / 0|治疗 +54 / +82 / +108|
|ClaudeMirror 针 / 盘 / 重 / 带 / 种 / 枪|24 / 30 / 36 / 26 / 28 / 34|144 / 180 / 216 / 156 / 168 / 204|
|ChatGPTPin / ChatGPTThread|18 / 22|108 / 132，完全无视防御|
|ChatGPT 链接|无弹幕伤害|分段每人 75%|

共用节拍规定如下。招式帧从 0 起，最后一帧后回 0。除 ChatGPT 外循环一整轮后重选起始目标。前三座生命首次 ≤50% 时锁定二阶段，下一个招式起应用，不中断已画预警。瞄准点在预警开始时取目标中心，注明预判时加上目标速度乘预判帧数。场内普通移动每帧向指定点以 `ClampLength(目标-中心,上限)` 移动，ClampLength 为自写限长函数。冲刺/瞬移另列，位移不得带接触伤害。直线弹均匀速，速度单位 px/帧，预警线等宽覆盖碰撞，线段判定使用 `Collision.CheckAABBvLineCollision`。死亡或胜利立即停发。

### Neon · 信号干扰

|招式 / 帧|一阶段|二阶段|
|---|---|---|
|0 频跳 0..119|每 40 帧瞬移至 (-40,-18)、(40,-8)、(0,-24)，0..19 帧先显轮廓和瞄准，20 帧发 5 枚相邻 12° 的扇形碎片，速 14，寿 110，碰撞 12×12。|落点左右反转，每扇 7 枚，速 16。|
|1 栅扫 0..119|悬于 (0,-18)，0、60 帧各锁一条贯穿 A 的水平线、竖线，按目标 Y、X 固定。预警 36 帧，后 12 帧生效，宽 24，每束每人至多一次。|各再加一条向中心侧平移 14 格的平行线，两条都预告。|
|2 故障脉冲 / 霓虹突袭 0..89|依次向 (±32,0)、(0,-16) 三点突进，上限 28。0、30、60 帧锁定，18 帧后发 5 枚相邻 12° 碎片，速 16。|左右反转，7 枚，速 18。|

每招开始时，单人本机或服务端在 `NextAttack` 内调用 `OnAttackStart`，用 Main.rand 不放回地选出 20 格闪避和 5 格命中，随招式序号置 netUpdate。ExtraAI 位图低 25 位中 1 为闪避，0 为命中，高 7 位为 0。非战斗期可发 0。客户端不洗牌，收到无效牌堆时暂停本机攻击判定。攻击者本机从 `(playerIndex * 7 + cursor) % 25` 取牌，游标从 0 循环递增。重复同步和切招不重置游标或冷却。每副完整循环精确闪避 80%，跨招只抽部分牌时比例可浮动。

`CanBeHitByItem / CanBeHitByProjectile` 先验成员、场区、攻击资格和冷却。原版此时尚未确认碰撞，空挥、未相交弹幕和免疫期不抽牌。非专服端的 NeonHitDetection 在 `IL_Player.ProcessHitAgainstNPC` 通过近战碰撞与视线检查后、`IL_Projectile.Damage` 通过 Colliding 后各接一次判定，挂接失败拒绝本机入场。只有本机玩家及其友弹对 Neon 的有效接触才消费一格。近战闪避设置该目标的原生剩余挥砍冷却，新挥砍由原版重置。每次弹幕接触按槽记录 identity、type 和冷却截止帧，penetrate=1 用 30 帧，启用局部免疫且冷却为正时取 6..30 帧，其余 12 帧。冷却内静默拒绝。新弹可能复用相同槽、类型和 identity，GlobalProjectile.OnSpawn 清该槽。游标、弹幕表与残影计时随本机退场或战局结束清理。

闪避沿原版未碰撞路径返回，子弹穿过，不插矛、不挂状态、不触发吸血和命中回调、不发送原生 53 或 28。命中照常结算。服务端无法从 28 重建未上报的闪避，信任原生攻击端裁决。只有攻击者本机播放 MISS、青粉火花、残影爆发和音效。平时前 2/4/6 帧的残影与亮边交替闪烁。所有招式持续进攻，切招不清残弹。预警形状在任何 HUD 状态都要可见。

**HUD 只作用于本机存活参战者。** 依据 `Main.SetupDrawInterfaceLayers / DrawInterface`（Main.cs:42734..42953）。`NeonHudSystem.ModifyInterfaceLayers` 过滤当帧列表，以下为精确 `Vanilla: ` 后缀。按 Name 匹配，禁用整局 `Main.hideUI=true` 做法。不要让自绘层返回 false 提前截断后续聊天和光标。

|动作|层名|
|---|---|
|移除主要 HUD|Hotbar、Radial Hotbars、Inventory、Resource Bars、Map / Minimap、Entity Health Bars、Invasion Progress Bars、Info Accessories Bar、Builder Accessories Bar、Settings Button|
|移除余下战斗提示|MP Player Names、Emote Bubbles、Entity Markers、Smart Cursor Targets、Laser Ruler、Ruler、Gamepad Lock On、Tile Grid Option、Town NPC House Banners、Wire Selection、Achievement Complete Popups、Diagnose Net、Diagnose Video、Sign Tile Bubble、Hair Window、Dresser Window、NPC / Sign Dialog、Mouse Text、Debug Stuff、Mouse Item / NPC Head、Mouse Over、Interact Item Icon|
|保留|Interface Logic 1、Interface Logic 2、Interface Logic 3、Interface Logic 4、Ingame Options、Fancy UI、Player Chat、Death Text、Cursor|
|在战斗画面跳过|Hide UI Toggle、Capture Manager Check（避免 F11 或捕获检查提前终止绘制，进入前已在拍照或编辑界面则拒绝准备）|

- Boss 条由 `DrawInterface_15_InvasionProgressBars` 调用 BigBossProgressBar.Draw。资源层也包含 Buff。第三方独立战斗 HUD 以已识别的层名另行过滤，保留未知菜单和聊天扩展，不能保证第三方绕过层列表直绘的内容。插入 `FracturedRefrain: NeonScan` 于 Ingame Options **前**，用 MagicPixel 画间隔 6 px、透明度 0.10 扫描线，每 45 帧持续 3 帧的蓝粉边缘错带（偏移 ≤6 px，覆盖屏幕外缘 8%）。不盖中心预警，不启动第二套 SpriteBatch。设置和聊天在其上。
- `Main.DoUpdate_HandleInput` 在 PlayerInput.UpdateInput 后调用 `ModSystem.PostUpdateInput`。在这里先读 `Triggers.JustPressed.Inventory`、实体 ESC 上升沿，再按情况清 Current/JustPressed 的 Inventory、MapFull、MapStyle、MapZoomIn/Out、MapAlphaUp/Down、Loadout1..3、OpenCreativePowersMenu（键名 ToggleCreativeMenu）、ToggleCameraMode。原版 `TriggersSet.CopyInto` 在 `ProcessTriggers` 前就调用 TrySwitchingLoadout，`SetControls` 也晚于地图处理。补以本机 `SetControls` 清 controlInv 和 `PostUpdateEverything` 收口。禁止用 blockInput、CCed 或 noItems 总开关，保留热栏 1..9、0、滚轮、QuickHeal(H)、QuickMana(J)、QuickBuff(B)、移动、攻击和聊天。
- 入战存一次 mapStyle、hideUI，强制 mapFullscreen=false、mapStyle=0、hideUI=false、playerInventory=false，关闭自身 NPC 对话和安全可关的容器。不要删除鼠标物品。若正拖物品、输入牌子/箱名、重绑按键，准备拒绝本机加入。战中阻断新容器和装备 UI，鼠标物品意外出现先安全退场。大地图和 mapStyle=2 在 Main.cs:59946、60034 有独立绘制，设置窗口也会直接调小地图，需在输入后和绘制前保证地图状态关闭。
- 未编辑聊天且不在菜单时，ESC 或重绑的 Inventory / 手柄背包键单击走 `IngameOptions.Open()`，吞掉同次切包并等待松键。单独记录过滤前的物理按下状态，TriggersPack.Reset 会从已清过的 Current 复制 Old，不能只依赖下一帧 JustPressed 防连开。聊天时 ESC 先交还聊天。已开设置、Fancy UI 或按键绑定时交给原生菜单关闭/返回，地图与换装仍锁。`On_IngameOptions.Close` 和 `On_IngameFancyUI.Close` 在原生返回后同帧关回背包。`On_Player.TileInteractionsUse` 拦截容器、牌子等交互，保留武器右键。无论本地暂停与否都要可关闭设置和保存退出。死亡、离场、超时、源 NPC 丢失、断网、OnWorldUnload、Unload 时下一绘制前撤掉遮罩与输入过滤，恢复原 mapStyle、hideUI，保持地图和背包关闭，绝不强关正在使用的设置菜单。死亡界面按原生显示。

### DeepSeek · 真过量治疗

普通命中只在 AdjustHit 乘 0.08。持续伤害在 UpdateLifeRegen 将负 lifeRegen 乘 2/25，每只 Boss 单独累计除法余数。正的扣血显示粒度也乘 2/25，最少 1 点。原版每扣 1 血消耗 120 单位，单根破晓之光从 -200 变为 -16，粒度从 25 变为 2，每 15 帧扣 2 血，即 8 DPS。

|招式 / 帧|一阶段|二阶段|
|---|---|---|
|0 潮滴 0..149|在 (±36,-20) 轮换，上限 18。0、50、100 帧凝珠，分别 24 帧后射 5 滴，间距 14°，速 12，14×14，寿 135，每滴 +54。|每扇 7 滴，速 14。|
|1 对流 0..149|移至 (0,-22)，上限 14。0、75 帧从左右交替亮起竖浪，预警 30 帧，浪从 x=±60 向对侧速 20、寿 96，宽 24，纵跨 A，留以锁定 y 为中心的 16 格缺口。触浪 +82。|缺口缩至 12 格，缺口中心沿目标垂直速度预判 12 帧，钳到 ±27 格。|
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
### Claude · 弹幕交换

**玩家侧。** `SkyAiClaudePlayer.Shoot(Item, EntitySource_ItemUse_WithAmmo, Vector2, Vector2, int, int, float)` 只在武器发射者本机、成员有效且 item.damage>0、射弹为武器用途时替换。一次有效 Shoot 换一枚，保留动作、弹药、蓝耗和射击间隔。跳过工具、钩爪、坐骑、宠物、无伤照明和非攻击用途。纯挥砍没有 Shoot 时保留原挥砍；已替换武器若还有实体挥砍，以 `CanHitNPCWithItem` 禁止双打 Claude。已有仆从、哨兵及其子弹不递归改写，用 `On_Player.FreeUpPetsAndMinions` 跳过可交换武器发射前的腾槽，不删除队友或已有召唤物，战中只准当场交换弹及未替换的纯挥砍打本座。退出后立即解除限制。

- 服务器用核心随机预洗四组 0..5 的排列，拼为 24 byte，通过 Boss ExtraAI 在准备期下发，入战前校验完整。个人游标从 `playerIndex%24` 起，每次成功发射消费一格，循环读。下一轮 0 号招式重新洗表并同步，射手只读已收完整表，不在客户端抽随机，不逐发往返。实际弹型由新弹的原生 type 同步。
- 核对 `Player.ItemCheck_Shoot`（43511..43836）、`CombinedHooks.Shoot`、`ItemLoader.Shoot`。普通武器沿用传入的 source、damage、knockback，不重复消费。需弹药的 gunProj 武器（幻影弓、星旋机枪等）原版只预选弹药，替换前调用一次 PickAmmo(dontConsume: false)，沿用原生节弹、伤害和击退，按实际弹药 ID 重建物品源。激光机枪、夺命杖、蛇发女妖头由替换逻辑调用一次 CheckMana(pay: true)。无弹或缺蓝时取消发射，不推进游标。本机按传入 position、owner=玩家槽生成自制友弹，速度只取传入方向，零向量用朝向，非有限量拒绝。返回 false 拦截原版分支和 ModItem.Shoot。GlobalItem.Shoot 仍可能自行出弹，不能承诺拦任意外模旁路。天顶剑等特殊原版分支在 CombinedHooks 后，不换原版 type 再让其继续。持续引导武器本次换为单发，解除本次 channel，按原生重用/再次按下出下一发，不生成棱镜持有弹、不追加持续魔耗、不强写 itemTime。前后实测松键、重按、切武器、召唤栏和弹药。
- `Projectile.NewProjectile` 内部顺序是 ApplyStatsFromSource → ProjectileLoader.OnSpawn → 首次 27 号同步。友弹 `OnSpawn` 从物品源写 DamageType=item.DamageType、E 和变体。初始 CritChance=0，沿用已注入的 GetWeaponCrit 和穿甲，不再加第二次，不强迫召唤类暴击，关闭持续更新伤害。友弹 ExtraAI 在公共前缀后追加 `Int32 DamageType.Type, Int32 CritChance, Int32 ArmorPenetration`，接收端先验非负且职业索引 <DamageClassLoader.DamageClassCount，再用 GetDamageClass 还原。友弹保持 friendly=true、hostile=false、非 minion/sentry/whip、不伤玩家和 PvP，原生 owner 发射一次，禁止服务端另生副本。碰撞只对本场 Claude 有效。
- 镜像只由权威端用 `ClaudeMirror` 生成，固定 hostile=true、friendly=false，绝不拷贝原武器 projectile.type、aiStyle、owner、子弹链或玩家伤害。原生 `MessageBuffer.GetData` case 27 服务端会重写 owner 并拒绝 `Main.projHostile[type]`。两个方向必须是不同类型。镜像只共享下表轨迹函数、图形语言和自绘参数。命中每人每枚至多一次，按上表独立原始值出弹。

|变体 / 友弹|实际碰撞 px|轨迹，t 为弹龄|寿命 / 穿透|
|---|---|---|---|
|0 ClaudeNeedle|8×8|速 30 直刺，细长尾迹|68 / 1|
|1 ClaudeDisc|30×30|沿初始方向速 17 飞 28 帧，再沿反向速 21 返回发射点，圆盘自转|52 / 往返各一次，局部命中间隔 18|
|2 ClaudeWeight|36×36|初速 15，初始 Y 另减 4，每帧 Y 加 0.32，封顶 23|105 / 1|
|3 ClaudeRibbon|14×14|中心沿射线速 17，法向位移 `48*sin(2πt/32)`，非累加|110 / 1|
|4 ClaudeSeed|22×22|初速 8，前 18 帧每帧乘 0.90，18 帧锁向目标当前中心，随后速 23 直飞|105 / 1|
|5 ClaudeLance|长 112、宽 16|原点示向 14 帧无判定，之后速 26，尾端至尖端线段碰撞|86 / 1|

均穿地形，穿透指对同一 Boss 的上限。盘使用 `usesLocalNPCImmunity` 和回程标志，镜像仍每人只中一次。种子锁向由其所有者决定并置 netUpdate。镜像图集按变体选格，枪尖与延伸段用自绘线补足实际长度。

**敌方读取。** 招式起始由服务端读取当前目标同步的 `HeldItem`，先按 ItemID，再验合法 shoot 索引并检查 `ProjectileID.Sets.IsAWhip`，最后 `CountsAsClass`。取首个命中，锁定至本招结束并同步 pattern。换装只影响下一招。无武器也有保底，不能靠举工具停火。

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
|0 取样 0..119|移向 (-34,-16)，上限 18，0..29 显示镜像轮廓。30、60、90 向预判 8 帧的锁点各射一发。|每次射 ±9° 两发。|
|1 校验 0..119|移向 (34,-12)，上限 20，0、60 各描一扇，预警 24 帧，发 -18°、0°、18° 三发同类。|各扇为 -30°..30° 间隔 15° 五发。|
|2 折页交叉 / 镜像齐射 0..89|向 (0,-8) 移动，上限 18。0、30、60 帧分别标点，18 帧后从左右相距 32 格的两处向锁点交叉齐射，各一枚。|每侧发 ±9° 两枚。全程防御 420。|

### ChatGPT · 巫毒木偶

**硬分段、段内平滑扣血。** 服务器为每场保存初始最大生命 L、已完成段数和当前段号 s=1..4。段底 `floor(L*(4-s)/4)`，最后一段显示保留 1 点。大师单人实际路标 3600、2400、1200、1（结算再归零）。每到一段给每名存活成员独立挂一次 75% 反噬，无论最后一击属于谁。禁止按命中次数记债，禁止把一人的额度分摊给队友。

1. 开放时以 `ModifyIncomingHit → SetMaxDamage` 限到段底，抵达立即锁血，`dontTakeDamage=true`。最末段命中或原生致死由 HitEffect / CheckDead 拉回 1，同时进入最后链接。权威端统一 OnLifeChanged 处理越界和同帧并发，只发一次 op 3。段底停受击，丢弃跨段溢出，禁止提前预存下一段伤害。每人最多 1 段未清、0 排队，满攻速也不能同帧跨四段。
2. 收到 op 3 的本机固定 `M=statLifeMax2`，`D=(3*M+2)/4` 取整。以实际游戏更新帧 n=1..180，在 ModPlayer.PostUpdate 扣 `floor(D*n/180)-floor(D*(n-1)/180)`（64 位中间值）。未扣量不会因网络抖动、切装备或帧率变化提前追扣。500 血每段 375，每帧 2 或 3，四段合计 1500。直接减 statLife，既不走 Hurt、闪避、护盾、无敌和减伤，也不生成可触发吸血的命中。归零即时 `KillMe`，本地化死亡原因、原生同步与外部否决兜底同 DeepSeek，但无低血保护、无 H0 回填。
3. 参战全程阻断本机从木偶获取的普通吸血。对 `Projectile.vampireHeal / ghostHeal` 在原生扣 lifeSteal 前检查 victim 是本场 ChatGPTBoss 且 owner 是成员才短路（客户端 On_Projectile 成对接链，其他情况调 orig），防吸血刀、幽灵兜帽边打边抵账。木偶单独免疫 BuffID.SoulDrain，夺命杖直伤照常，不能从木偶叠加回血。已飞出的其他来源、自然恢复、正常药水、队友仍能治疗，不全局写 moonLeech、lifeSteal 或清 Buff。未接入原生两函数的外模吸血另测。
4. 针和丝都由 SkyAiCommonPlayer.ModifyHitByProjectile 对 IgnorePlayerDefense 弹执行 `modifiers.ScalingArmorPenetration += 1f`，只忽略本击 100% 防御，仍走普通受击。SDK 的 DefenseEffectiveness 属于 Player，HurtModifiers.GetDamage 用比例穿甲先清除有效防御。链接直接扣血，连减伤、闪避和无敌帧也绕过。不提供免费治疗，不缩短药水冷却，不放宽治疗限制，依靠原版恢复与绕丝拉扯 3～4 轮。500 血无治疗第二段会死。
5. 180 帧扣完再回 ACK，服务器至少等至 210 帧且余下活人全部结清。存活者退出、超时或未结清断线时该段不得跳过，按本场失败清理。最后一人死亡判败，死亡重生不继承债。前 3 段释放锁、s++，第 4 段由权威端置唯一终结许可、life=0、调用一次 `NPC.checkDead()`，走公共 PreKill。无最终回执不得提前发胜利或清反噬。成员正常损血跟随原生生命变化同步，服务端不另外扣同一笔。

|状态 / 帧|第 1、2 段|第 3、4 段|
|---|---|---|
|0 起针 0..119，未到段底循环|向 (±30,-18) 轮换，上限 14。0、60 标点，30 帧后发 3 针，相邻 16°，速 12，碰撞 10×10，寿 130。|5 针，速 14。|
|1 牵线 0..209，到段底立即转入|清残针，移到 (0,-20)，上限 18。0..35 预告从 (-58,-28) 到 (58,28) 的线，36..47 激活，宽 18，每人一次，随后继续结算反噬。|改为反斜线，48..77 预告第二条正斜线、78..89 激活。90 帧起无新伤害弹。|
|2 收线|若仍等回执，保持锁血。放行后下一段重启起针。|最后段只有结算，无死后遗弹。|

**异常退场通道。** 15 号包另保留 result=3 表示本机已无法维持效果，Q 必须等于该连接当前 E 的入战 op 1 序号，服务端仅接受一次并按主动撤离处理。用于外部 PreKill 否决、战中切无敌、遮罩故障或异常拖物。无胜利、回血或豁免请求语义。未结清链接优先判败。正常失联由服务器自行检测。
## Art Manifest · 37 张 PNG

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

## 实现验收

- **旧档副本先行。** 缺版本、版本 2、3、未来版本各做空地、默认位带隐形线/墙/标牌/装满物品的箱子/实体、所有通过边界筛选的候选占满、部分已建和坏坐标用例。保存前后逐格比对计划外物块和所有箱牌实体数据，版本不变。两次重载不重建。首人进服首批区块能看见正确帧，旧档无库回主世界也能加载。新档核四座核心、出生云、云台和返回边界。
- **网络。** 单人、两客户端加专服、同时挑战同座和不同座、准备期入场、晚到旁观、槽复用、跨图、死亡重生、重复击杀、断开末段。分别送错方向、少一字节、多一字节、旧 E、重发 Q、超距和无效槽，检验 28 号包截断后紧跟正常帧不会串读。拖物拒入后同场再点不阻塞队友，下一场能正常报名。确认只记四个独立标记、战后对话和灯色可重载，背包和地面无新增战利品。保留卫星实测低空狙击。
- **数值。** 记录生成时 Mode、getGoodWorld、复制位、balance、lifeMax 和实弹 raw。大师与 FTW 各测单/双人，观察未扣防御的伤害源和最终实损，避免用一次浮动实损反推倍率。Neon 测固定节拍与延迟 2..8 帧下的长期闪避率和双方血量。空挥和远弹无 MISS，挥砍、同槽连射、穿透、激光按冷却抽牌。双人分别用破晓之光、吸血刀和幽灵兜帽，核对 MISS 只在本人显示且不新增插矛、DoT 或回血，命中正常结算。再测 F11、F1..3、M、Tab、拖物、手柄、改键、聊天、死亡、设置返回与盲喝。DeepSeek 测直伤及低频 DoT 的 92% 减伤、单根破晓之光 8 DPS、保存线程跨退场、Max-1 加 1、超量、同帧回血再受伤、降低上限、回血禁用和流血、死亡时断线、切图保存及三套资源显示。核对 DeepSeek 和 Claude 末段停步与场地边缘预警。Claude 测恒定 420 防御、延迟耗弹耗蓝、表中旗舰、纯近战、连射、引导、鞭和已有召唤物，核伤害职业、暴击、弹药、击退和无重复发射。ChatGPT 测单击 10 倍血量、双人同帧过段、满速连射、吸血刀、幽灵兜帽、夺命杖、针丝对不同防御等伤、每段 180 帧扣足 75%、无免费治疗且药水 CD 不变、第四段同归于尽和超时。
- **美术与构建。** 按清单逐张验 PNG、帧高、透明沟、每 2×2 同色和 Glow 套准。运行 `python3 scripts/check_mod.py`、`dotnet build -p:BuildMod=false`，再按 [贡献说明](../../CONTRIBUTING.md) 在隔离世界 Build + Reload，检查多分辨率、缩放、深浅背景、中文和英文、无头加载及 SubworldLibrary 往返。静态脚本不会验证玩法、图集帧距、插桩兼容性或联机时序。
