# 自定义网络包

首字节是 `Common/Net/PacketType.cs` 中的显式 byte 值。0 为 Reserved，空包、保留值或未知类型均不触发玩法。回响之刃配置由 tML 同步。

新增包前查活跃 PR 的编号和改动文件，先约定唯一编号，再在这里记录名称、方向、有序字段及类型、触发条件和校验。禁止复用已发布的编号。修改线格式时同步更新两端和测试。

`Mod.HandlePacket` 只委派给 `PacketHandler`。分发后按方向校验，服务端用 `whoAmI` 确定发送者，校验权限、索引、范围和当前世界状态。客户端只提交意图，不能指定最终伤害、掉落或生成结果。拒绝截断或不合法的数据，验证通过后才改变状态。正常包的读写顺序和字节数必须一致。

新增包至少验证双人往返、错误方向、异常字段和重新加入。能用原生同步的状态优先走原生通道。

## 青霄雷龙

- `1 AzureLoongFateChoice`，客户端 → 服务端，跟一个 `byte choice`（1 斩杀，2 放过）。发送者须在线存活、距瘫倒龙头不超过 220 像素，世界尚未抉择。首个有效请求写入分支，广播 WorldData 后处决或化形。
- `2 AzureLoongSparRequest`，客户端 → 服务端，无字段。发送者须在线存活、距存活的人形青霄雷龙不超过 160 像素，世界已放过且场上没有龙。服务端生成切磋 Boss。
- 世界数据追加一个 byte（0 未选择，1 斩杀，2 放过），存盘键为 `AzureLoongFate`，旧世界缺省 0。龙头 ExtraAI 末尾追加一个 bool 表示切磋。两端须一起更新。
- 双人同时选择相反分支或请求切磋，验证只有一次结算或生成。检查错误方向、截断、多余字段、越界选择、死亡或远距请求不改变世界，重连后分支和切磋标记一致。

## 中子质

- `3 NeutroniumDismantle`，客户端 → 服务端。解离器使用时依次发送 `Int16 x`、`Int16 y`（小端方块坐标，含编号共 5 字节）。服务端按 `whoAmI` 检查存活、可用物品、手持解离器、世界边界、交互范围和目标类型。成功后广播 3×3 方块区域，原生同步一份掉落。两端须一起更新。
- 双人同时拆同一格应只掉一块，重连后保持已拆状态。错误方向、截断、尾随字节、越界或超距坐标、空格、普通砖、死亡或未持工具均应无效。

## 大图书馆

下列请求均为客户端 → 服务端。4、5 号包在编号后依次为小端方块坐标 `Int16 x`、`Int16 y`，含编号恰好 5 字节。按 `whoAmI` 检查在线、存活、可操作。两端须一起更新。

- `4 GrandLibraryBookshelfToggle` 在右键机关书架或竖井内侧开关时发送。服务端核对世界状态、困难模式、坐标、物块类型及基础交互距离。有人站在门内时不关门。成功后同步 4×5 格虚化状态和 WorldData。
- `5 GrandLibraryBuildStructure` 左键使用无配方测试工具时发送，坐标为一楼地面中心。服务端核对手持工具与世界边界，不限次数与障碍，清理覆盖区旧宝箱/标牌/物块实体后强制生成新馆，分块同步方块（每块至多 48×48），再同步五只纸盒宝箱和 WorldData。持有工具即可改地形，不检查账号权限。
- `12 GrandLibraryClearStructure` 无后续字段，含编号共 1 字节。右键使用无配方测试工具时发送。服务端核对手持工具与 `HasLibrary`，清空当前已登记图书馆的地上、地基、竖井与密室范围内全部方块、背景墙、宝箱与物块实体，重置 `HasLibrary` 与边界记录，分块同步并广播 WorldData。
- 纸盒宝箱使用原生 `ChestUpdates`（34）动作 100，依次传左下格 `chest.x, chest.y + 1`、样式 0、宝箱槽号、`SketchChestTile` 类型。客户端据此还原左上格和容器记录。开箱时以左上格发送 `RequestChestOpen`，服务端向请求者同步 40 格物品与开箱状态。
- 世界同步先写 `bool HasLibrary`。有馆时追加 `SurfaceBounds`、`VaultBounds`（各 4 个 Int16，顺序 X、Y、宽、高）、`BookshelfOrigin`、`EaselOrigin`（各 2 个 Int16，顺序 X、Y）、`bool BookshelfOpen`、`bool DownedBlankNotebook`。存档同名键，旧世界缺省无馆，旧馆缺省未击杀。
- 双人测试错误方向、截断、尾随字节、越界、死亡、距离过远、肉前开启、空手建造和重复建造。检查两端开关、开箱和重连后的门、密室位置一致。
- `6 BlankNotebookSummon` 无后续字段，含编号共 1 字节。使用空白速写本或手持它右键画架时提交相同请求。服务端复查存活、可操作、手持物品、石巨人击杀、已建图书馆、玩家中心在 `VaultBounds` 下层空白画厅内（`Y >= VaultBounds.Bottom - 94`）及场上无笔记本。位置取存档画架，禁用该 Boss 的原生任意召唤入口。
- `7 BlankNotebookCounterHit` 依次为 `byte npcIndex`、`Int32 encounterId`、`Int32 attackSeq`，小端，含编号 10 字节。攻击者客户端过滤仆从、哨兵、召唤子弹、鞭和非近战物品后报告。服务端只在对应战局、节拍和红框内接受同一存活玩家的原生非召唤命中与报告，两者可乱序。原生命中只携带伤害类型，不携带具体弹幕种类。每次举矛最多反刺一次，方向由服务端取玩家位置。报告不携带伤害。
- 双人检查重复召唤、密室外和空手请求、截断、尾随字节、越界 NPC 槽、旧战局和旧节拍、空报命中。对照同一窗口的近战、远程、仆从及哨兵，重连核对击杀标记。包号与世界数据同步变更，客户端和服务端须一起更新。

## 碎穹

以下包都只有一个编号字节，无其他字段。两端须一起更新。

- `8 FirmamentShatterRequest` 和 `9 FirmamentTravelRequest` 由客户端发往当前服务器，分别表示棱镜左键和右键。服务端从 `whoAmI` 取玩家，要求已入场、在线存活、可用物品、手持棱镜、处于主世界或本子世界。两种请求共用 20 帧间隔。主世界左键只在尚未生成时尝试生成，子世界只重播。右键在穹顶之外可直接退出；在主世界须已碎穹，由服务端按高度和库可用性决定传送或切图。
- `10 FirmamentBurst` 由服务端广播给当前世界客户端，只重播音画。宣告走原生本地化聊天，重连只同步状态。
- `11 FirmamentExit` 由子服单发给触底或使用棱镜的玩家。客户端仅在穹顶之外调用库的 Exit。主服通过库发起上行，返回落点、羽落和地形走原生同步。
- WorldData 中本系统依次写三个 bool，分别为碎穹、主世界残岛已生成与子世界钢铁卫星已击杀。存盘键为 `ShatteredFirmament`、`MainWorldRemnantsGenerated`、`DownedSkySatellite`，缺省 false。卫星标记不参与主世界复制，客户端和服务端须一起更新。另存服务端定位用的 int `FirmamentRiftX`，缺省 0。
- 卫星 NPC ExtraAI 在破损、下轮主炮、狙击锁点与起伏相位后追加五个 float 局部角（度，从左至右），再写 float 低空狙击偏角（度）与 byte 剩余帧。主炮悬停期间保持同步的局部角。两端须一起更新。`/satellite` 走原生 World 命令，沿用 WorldData、SyncNPC 和 KillProjectile，包号与存档格式不变。
- 双人同时触发只生成一组地形。验证错向、空包、尾随字节、未持棱镜、未碎穹右键、死亡和重复请求均不越权。核对留守者、返回者与断线重连者的地图和状态，见[碎穹](../features/shattered-firmament.md)。

## 穹顶之外 · AI 圣殿

13..15 与独立的 18 B WorldData 同时上线，客户端与服务端须一起升级。完整时序见[四位守望者](../features/sky-ai-sanctums.md)。以下长度含类型字节，整型按小端写入。K 为 byte（0 Gemini（内部 Neon）、1 DeepSeek、2 Claude、3 ChatGPT），E 为正 Int32 战局号，Q 为每场每连接从 1 开始的 Int32 事件序号。

- `13 SkyAiChallenge` 客户端 → 服务端，7 B。依次为 K、byte source（0 对话、1 核心）、Int32 observedE。空闲要求 0，招募期要求当前 E，本场已拒入或退出的槽不得重报。服务端按连接限频 20 帧，核验天空已建座、在线存活、可操作、未绑定其他场次、驻守槽、对应交互点 128 px 距离及核心交互的九格完整性。
- `14 SkyAiEvent` 服务端 → 指定成员，19 B。依次为 K、E、Q、byte op、Int32 a、Int32 b。0 准备（Boss 槽，剩余 0..120 帧），1 入战（Boss 槽，0），2 DeepSeek 治疗（0..2 类别，递增碰撞号），3 停用，4 退场（0 败退、1 胜利或 2 离开，0）。只按序执行一次，退场按已绑定 E 清理，不依赖 NPC 仍在。没有免费治疗事件。
- `15 SkyAiAck` 客户端 → 服务端，11 B。依次为 K、E、Q、byte result。0 存活完成、1 已死、2 拒绝准备或入战，只匹配该连接待确认的 op 0/1。客户端收到已结束或更早 E 的准备或入战包立即回 2。每 60 帧重发原事件，准备或入战 240 帧超时剔除。死亡以原生同步为准。result 3 仅携本场入战 Q，表示异常撤离。
- `SkyAiWorldSystem` 的 WorldData 固定为 byte builtMask、byte downedMask、按 K 升序的四组 Int16 X、Int16 Y。低四位表示对应座，坏坐标清网络建成位并按 (0,0) 发送，原存盘保留。非天空发全零。仅天空保存 `SkyAiLayoutVersion`（缺键为 1，旧机台为 2，夜明机台为 3）、`SkyAiBuiltMask`、`SkyAi{N}X/Y`、`DownedSkyAi{N}`。主世界只单向复制 `SkyAiGoodWorld`，不改碎穹原三个 bool 顺序，不存战局。
- 天空服务端在原生 28 号包内读 Int16 NPC 槽，仅对本组从声明帧内继续读三个规范的 7-bit Int32（伤害和来源伤害均正、职业索引在 DamageClassLoader 范围内）、sbyte 方向（-1..1）、float 击退（非负有限）、byte 标志（低三位）。截断、溢出、非法值及尾随数据均拦截，始终恢复读指针。身份、区域和受击状态校验通过后交给原生结算，服务端不再抽牌。
- Claude 的 NPC ExtraAI 移除公共字段后的 24 字节弹池。原生 27 的 ClaudeSealGlobalProjectile 在友方、远程、魔法及召唤弹幕的全局位流按序写入丢弃、锁向两位，锁向时另写 Vector2 初始单位方向。OnSpawn 丢弃的弹仍会发送首个 27，接收方同步停用。双方须同时升级，双人核对齐射数和直飞方向。
- ChatGPT 的 NPC ExtraAI 追加 Int32 单人生命上限。ClaudeMirror 的弹幕 ExtraAI 追加 Int32 外观来源（正为射弹、负为物品、零为默认）、Int32 备用物品类型、byte 反弹状态（0..2）。客户端和服务端需同时升级。
- Gemini 的 NPC ExtraAI 在公共成员位图后追加小端 UInt32，每招由权威端同步。低 20 位中 17 位为 1（闪避），其余为 0，旧版校验与新版不兼容，两端须一起升级，非战斗期可为全零。攻击者本机在碰撞后判定，闪避不发送原生 53 或 28，不广播 MISS。游标和冷却仅在本机维护，28 不含可供服务端复算的抽牌记录。
- 单人直通相同校验。双人验证错向、截断、尾随字节、错 K/E/Q、槽复用、重发、过早回执、同时挑战、战斗中断线、重进旁观、原生 28 跨帧截断、拒入后重报和重载中心。

## 穹顶之外 · 乱码祭坛与乱码王

仅天空子世界处理 16、17 号包，长度含类型字节，多字节字段小端。客户端与服务端须一起升级。宝珠编号 0 火、1 水、2 光、3 暗，与守望者的 K 顺序不同。状态和演出见[乱码祭坛](../features/sky-ai-sanctums.md#右上角乱码祭坛神殿与乱码王glitch-king)。

- `16 GlitchAltarPlace` 客户端 → 服务端，10 B。依次为 `byte op, byte orb, byte slot, UInt16 stack, Int32 id`。op 为 0 Reserve、1 Paid、2 Cancel。slot 为背包 0..49，stack 是扣除前堆数，范围 1..Item.CommonMaxStack，id 为正数，Reserve 按连接严格递增。请求不携带玩家号或坐标。
- `17 GlitchKingSync` 服务端 → 客户端，7 B。依次为 `byte op, byte orb, Int32 id`。0 Grant、1 Reject、2 Accepted 单发，匹配本机该宝珠的待办 id。3 Placed 广播实际 orb 和 0，须已有对应 WorldData 位才播镶嵌效果。4 Summoned 在 SyncNPC 后广播，orb 固定 0，id 改为 NPC 槽，须已建且槽内为活跃乱码王才触发召唤演出。
- 先发原生 SyncEquipment 再 Reserve。服务端检查发送者在线存活、可操作、距完整祭坛中心 ≤160 px、该槽物品种类和堆数正确、宝珠未占用、无仪式和存活乱码王。每种宝珠只许一笔预留。Grant 后持有者复检原连接仍活跃、角色与请求匹配且仍可镶嵌，只扣一次，再发 SyncEquipment 和 Paid。Paid / Cancel 须匹配连接、玩家、宝珠、槽、原堆数和 id。Cancel 释放预留。Paid 复查距离、可用性和原槽恰少一颗（单颗时为空），通过才置位、同步 WorldData、广播 Placed 并回复 Accepted。
- 本机等待授权超过 240 帧取消，服务端预留超过 600 帧拒绝，连接失效释放。Paid 未获终态且原连接在线时每 120 帧重发相同 Paid，不再扣款。服务端按玩家和珠种保留最近一次 Accepted / Reject（含预留超时），连接、槽、原堆数与 id 均匹配才重放回执。每种宝珠最多一笔待办，终态只消费一次。
- 仅收到匹配的 Reject 且确已扣款时退款。先试原槽及其余背包格，满包时用 QuickSpawnItem 提交原生掉落。角色存档 `GlitchAltarRefunds` 为 byte，按 orb 编号用低四位记录未能入包或提交掉落的退款，缺省 0。进图及存活帧重试入包，未补发前禁止再投同种。断线时结果未知的 Paid 不补发。原生 SyncItem 提交后没有单独的落地确认，不能据超时再退一次。
- `GlitchAltarSystem` 独立写入固定 8 B WorldData，不改四座原有 18 B。顺序为 `bool built, Int16 x, Int16 y, byte mask, byte ticks, bool downed`。非天空全零，未建时前 7 B 为零。接收端核对合法中心、低四位 mask、ticks 0..119。1..89 帧须满槽，90..119 帧须空槽。天空存盘键为 `GlitchAltarBuilt`、`GlitchAltarX`、`GlitchAltarY`、`PlacedOrbMask`、`DownedGlitchKing`，旧档缺省 false 或 0。仪式中存满槽，不存计时和战局。
- 乱码王 NPC ai[0..2] 为招式号、招内帧和加速标记，敌弹 ai[0..2] 为本体槽、年龄和变体（弹球为反弹次数）。NPC ExtraAI 按序写 `Int32 encounter, UInt32 mask, Int32 lifeMax, Int32 life`，战局号为正，低 20 位恰有 16 个 1，高位清零。敌弹 ExtraAI 为 `Int32 encounter, bool fast, Vector2 origin, Vector2 aim`。战局错配、失去本体或越界的弹幕失效。MISS、诅咒和武器来源在玩家本机判定。
- 武器弹出只在持有者本机锁定 WeaponId，绘制可拾回的投影。原件始终留在背包或鼠标槽，不用 SyncItem、SyncEquipment 或物品 ModData。实例号和锁不存盘、不发包。
- 双人验证错向、截断、尾随、越界、旧 id、同时投同种或不同种宝珠、换槽、超距、满包退款及断线。分别在吞噬前后重进，核对仅召唤一次、场上 NPC 槽满或第 120 帧无人存活时保留四珠，以及弹武器时本机原件、旁观端地面物品均无增减。
