# 菲尔（妮雅·菲尔）· Fer

`Content/NPCs/Fer.cs` 定义核心城镇 NPC **菲尔**。鼠标悬停与对话眉标都只显示「菲尔 / Fer」。她身旁常态伴随浮空拼布旧布偶 **巴纳比先生**（`Content/NPCs/Fer_Barnaby.png`）。

## 入住条件与存盘复活

- 首次入住（免重开档热插拔）：存在有效空房，且满足以下任意一项即入住：
  - 任意存活玩家背包持有 `RefrainBlade`（回响之刃）；
  - 世界已击败史莱姆王或克苏鲁之眼（`NPC.downedSlimeKing || NPC.downedBoss1`）；
  - 当前已有至少 3 名城镇 NPC（`numTownNPCs >= 3`）。
- 存盘复活：`Common/Systems/FerTownRespawnSystem.cs` 维护 `UnlockedFerSpawn`（`SaveWorldData` / `LoadWorldData` / `ClearWorld` + `NetSend` / `NetReceive` 同步）。菲尔在权威端（非多人客户端）首次 `OnSpawn` 时将标志置 `true` 并由专服下发 `MessageID.WorldData`，此后即使退场也会自动重新入住。
- 雕像响应：仅响应女王雕像（`CanGoToStatue(bool toKingStatue) => !toKingStatue`）。

## 好感度与商店

- 群系偏好：爱神圣（`HallowBiome`）、喜森林（`ForestBiome`）、厌海洋（`OceanBiome`）、恨雪原（`SnowBiome`）。
- 邻居偏好：爱派对女孩（`NPCID.PartyGirl`）、喜向导、人形青霄雷龙、老编目员、厌护士（`NPCID.Nurse`）、恨税收官（`NPCID.TaxCollector`）。
- 基础商店（肉前均衡，不超模）：荧光棒、沙滩球、彩纸枪、回忆药水、虫洞药水；击败克苏鲁之眼后解锁敏捷药水与光芒药水。
- 主世界常态且未退席的菲尔通过第二对话按钮提供[空投惊喜机](fer-airdrop.md)（`Airdrop`）。悬停菜单标题可看全名和巴纳比的缩写吐槽。微光态保留商店，空投键暗下并提示巴纳比无力送箱。查看幸福度时隐去巴纳比插话。皮箱或棉被退席时商店、空投、幸福度均暗下，点击只回应藏身台词；已开商店随退席关闭。原版入口同样拦截交易。接球彩排有独立入口。

## 微光变体、浮空巴纳比与一体化交互对话面板

近距离见到未退席的微光菲尔会留下[调查 02](prehardmode-clues.md)，旧档已变身也能触发。巴纳比保持沉默，原微光对话池与退席逻辑不变。

主世界月总前，手持装满微光的[镀银水罐](silver-jug.md)与常态菲尔交谈，首次会听到巴纳比拆穿她，之后只答「你敢。」每位玩家各自记忆本次会话中的菲尔实例，重进可重看。收起水罐恢复原对话，满罐插话不占普通初见，不增加调查记录，也不会让菲尔变身。

手持满罐靠近到 7 格内，闲站的菲尔有安全落脚点时会往后挪两小步。单机或服务端检查实地、液体、视线、对话、彩排与战斗，第二步前再检查一次。沿用城镇居民的速度同步，不更改住房。至少相隔 5 秒且附近 10 格内无人再手持满罐才会重新响应。验收时用双人轮流拿满罐、空罐，另测墙边、断崖、水边、变身、退席和彩排中不触发退步。

- 启用 `NPCID.Sets.ShimmerTownTransform[Type] = true`，通过 `Profiles.StackedNPCProfile` 切换常态（`Fer.png` / `Fer_Head.png`）与微光态（`Fer_Shimmer.png` / `Fer_Shimmer_Head.png`）。微光态穿条纹睡衣、戴针织帽，25 帧小人沿用常态每帧 40×56 的排列，地图头像为 32×30。
- 常态：`PostDraw` 仅在非服务端（`Main.netMode != NetmodeID.Server`）于菲尔肩后上方绘制独立贴图 `Fer_Barnaby.png`，随 `NPC.spriteDirection` 翻转并带正弦轻浮与环境光照；通过每实例字段 `barnabyOffsetX` / `barnabyOffsetInitialized` 按 `MathHelper.Lerp(..., 0.14f)` 平滑绕飞跟随转身（避免瞬移 40px），并在绘制 Y 坐标叠加 `NPC.gfxOffY` 对齐半砖与斜坡；退场播报使用 `DeathMessage`。
- 微光态：不绘制浮空巴纳比（布偶改为被紧抱在怀中）；`GetChat()` 独占返回 M4 微光 5 条池（巴纳比 0 发声）；肉后另可说海滨公园闭园提示，调查册和巴纳比卡仍可覆盖闲聊。退场播报由 `ModifyDeathMessage` 切换为 `DeathMessageAlt`。
- 一体化灾厄大修风格交互对话面板（`Common/UI/FerDialoguePortraitSystem.cs`，`[Autoload(Side = ModSide.Client)]`）：
  - **接管原版对话框层**：仅当与菲尔处于活跃对话状态（非专服/主菜单/全屏地图/背包/FancyUI/告示牌/箱子编辑、`Main.npcShop == 0` 且 `talkNPC` 指向 `Fer`）时，在 `ModifyInterfaceLayers` 中隐藏 `"Vanilla: NPC / Sign Dialog"` 并插入 `"FracturedRefrain: Fer Dialogue Panel"`；关闭对话或切开商店时恢复原版层并快速平滑淡出（淡出帧绝不设 `mouseInterface = true`）；
  - **一体式复古精雕装帧**：标准宽 `668px`（窄屏排版宽最低 540，若空间不足则整体等比缩小），居中于屏幕上方 `y = 96`，高度随折行后正文行数自动伸缩（常规最小高 232，紧凑版 194），带 `EaseOutCubic` 淡入与 `14px` 上浮滑入；外围统一双层描边、四角鎏金/星光角花与顶部菱形饰扣（常态深海夜蓝 `#121A2B` + 孔雀青 `#33A89E` + 暖鎏金 `#E2BE72`；微光态 `#1A1732` + 梦境淡紫 `#B99EFF` + 冰蓝 `#88D0F5` 呼吸流光）；
  - **左侧立绘嵌窗与右侧排版**。普通窗 148×196，紧凑窗 116×154，四边各留 4 像素，完整绘制 220×288 透明立绘。中缝以竖向渐隐装饰线与右侧分隔。右侧顶部显示角色眉标（微光态附小菱形微光点缀）与渐变细横线。
  - **D-08 小屏**沿用引擎已换算的 UI 坐标。按完整面板高宽及周边 14 像素留白确定缩放，滑入后再次夹紧坐标，鼠标反向换算。长幸福度报告、彩排额外一行和空投菜单均参与计算。
  - **七张立绘**使用 `Assets/UI/FerPortrait_<状态>.png`。初见与闲聊微笑（Smile），夜间犯困（Sleepy），连点惹烦（Annoyed），调查、血月、残血、月前决战提示、暴风雨第一句和闭园提示用认真（Serious）。微光闲聊和微光调查共用睡衣立绘（Shimmer）。退席优先，按藏身处显示皮箱（Suitcase）或棉被（Quilt）。
  - 对话中变身或退席会重取含调查覆写的台词。立绘交叉淡入，吐字时轻跳，惹烦时左右微颤，犯困和躲进棉被时放慢呼吸。加载期间常态默认图 `FerPortrait.png` 与微笑图相同，微光默认图为 `FerPortrait_Shimmer.png`，不叠加情绪牌。
  - **中英混排防溢出折行与打字机**：基于 `FontAssets.MouseText.Value.MeasureString` 对中文逐字与英文按词混合精准折行并保留 `\n` 硬换行（巴纳比括号吐槽以柔和银蓝区分层级）；配备约 3 字/帧无抖动打字机渐显，点击正文区可瞬间显现全文；
  - **一体式 4 键胶囊栏**（悬停提亮与 `SoundID.MenuTick`、边沿检测 + `Main.mouseLeftRelease = false` 防连点）：
    1. **商店**（`LegacyInterface.28`）：刷新 `currentShoppingSettings`，清理 `chest` 与制作栏状态后打开 `Main.SetNPCShopIndex(1)` 槽位（tML 1.4.4 `Main.instance.shop` 长度为 2）并调用 `SetupShop(NPCShopDatabase.GetShopName(npc.type, Fer.ShopName), npc)`；
    2. **空投惊喜机**（`Mods.FracturedRefrain.NPCs.Fer.MysteryBox.Button`）：原版回调与自定义面板共用 `Fer.TriggerSecondaryChatButton()`。菜单显示三档价格、稀有概率、铂金末份规则和背包要求。点击银币或金币档直接投币，铂金币另点确认才扣款。投币菜单开启时暂停吐字，返回后从原位置续读。切换 NPC、微光或退席时关闭投币菜单；
    3. **快乐（幸福度）**（`UI.NPCCheckHappiness`）：调用 `Main.ShopHelper.GetShoppingSettings(Main.LocalPlayer, npc)` 刷新幸福度并显示 `HappinessReport`；
    4. **关闭**（`LegacyInterface.52`）：调用 `Main.CloseNPCChatOrSign()` 关闭对话。
  - 主世界击败克苏鲁之眼后、击败月亮领主前，常态且未退席的菲尔在四键上方另有「接球彩排」入口，按钮提示个人首接赠弹跳铃、单局接满 15 次赠惯性星结。见[菲尔彩排事故与弹跳铃](rehearsal.md)及[联机包登记](../contracts/packets.md)。

## 多场景台词与月总级清杂战斗/退席保命系统

- 双语本地化（`Localization/zh-Hans/Mods.FracturedRefrain.NPCs.hjson` 与 `Localization/en-US/Mods.FracturedRefrain.NPCs.hjson`）按以下场景组织：
  - M1 幸福度、图鉴、退场播报。Census 按 tML 示例自动读取 `NPCs.Fer.Census.SpawnCondition`；城镇表情气泡暂用原小地图头像；
  - M2 初见、昼夜闲聊、相邻点击不超过 2 秒时第 4 次惹烦，触发后清计数、冷却 10 秒、低血量（`< 40%`）；
  - M3 天气与事件（血月、派对、墓地、雷雨、雨天、大风）；
  - M4 微光独占池 5 条；
  - M5 双人联机在场、持有 `RefrainBlade` / `FrostFork`、在场邻居（向导/派对女孩/税收官/护士/服装商/公主）。人形雷龙和老编目员在 100 格内与常态菲尔互相提及，双方均为喜欢。雷龙原有舆图和几层天的对话仍限月前；
  - M6 月前全 Boss 阶段进度（史莱姆王/克眼 → 邪恶 Boss → 蜂王 → 骷髅王 → 血肉墙 → 机械 Boss → 史莱姆皇后 → 光之女皇 → 世纪之花/石巨人 → 天界柱期间）。本次进入世界后，新点亮的原版首杀进度在三分钟内有三分之一机会优先抽对应的合资格台词，随后恢复普通权重；
  - M7 月后真相台词 7 条已写入 `.hjson` 预留，当前不绑定原版月总击败触发，避免提前剧透；
  - M8 空投惊喜机沿用 NPC 的标题和全名台词。三档投币、回执和搞怪奖评语见双语 `Mods.FracturedRefrain.FerAirdrop.hjson`；
  - 战斗与退席台词 6 条：`EncoreShout_1` / `EncoreShout_2`（三技能开启喊话）、`RetreatNormal_1` / `RetreatNormal_2`（常态旧皮箱藏身吐槽）、`RetreatShimmer_1` / `RetreatShimmer_2`（微光格纹棉被藏身吐槽，巴纳比 0 发声）。
- **严格无法攻击 Boss 红线**：统一封装 `FerKalton.IsValidNonBossTarget(NPC)`（判定 `active && !friendly && !townNPC && !CountsAsACritter && !immortal && !dontTakeDamage && !boss && !NPCID.Sets.ShouldBeCountedAsBoss[type]`，并校验 `realLife` 本体、Boss 图鉴分组与头像、原版机械挂件和教徒衍生物的行为标签及生成来源），卡尔顿接触伤、碰碰撞圆舞曲、打盹与惊醒爆裂、以及星光戏法全链路严格跳过 Boss，对 Boss 绝不锁定且 0 伤害。独立部件用本体的 AI 来源生成可自动继承豁免；没有父来源和本体链接的独立部件需登记到 `NPCID.Sets.BossBestiaryPriority`。
- **穿墙卡尔顿召唤体（`Content/Projectiles/FerKalton.cs`）与星空领域**：
  - 生命 600、防御 35。常态以菲尔为中心，在 600 像素（37.5 格）内统计可追击的非 Boss 敌怪。零到四只时保持安静，五只起丢星星、召卡尔顿和放闹钟。已开战时四只也会继续打，清零或全部离开范围后收场。八只起才触发盛大安可和星空，低血量不会提前开大。微光态或退席停止护家，取消投掷和在途星弹的命中、溅射，低血量藏身独立生效。
  - 普通星星基础伤害按肉前、肉后、首个机械 Boss、世纪之花、石巨人、月亮领主依次为 30、55、80、100、120、150。沿用投掷动画，由权威端选择非 Boss 目标并发射，避开原版城镇居民额外难度与进度倍率。下述各技能标注月后满额值，之前统一按当前星星伤害除以 150 缩放。
  - 盛大安可期间启用**原版天塔柱级五件套《星月夜》沉浸氛围 + 前景零灰膜丝光星尘界环**：客户端由 `Common/Visuals/FerStarrySky.cs`（`FerStarrySky` + `FerStarrySkySystem` + `FerStarrySkySceneEffect`，温和优先级 `SceneEffectPriority.Environment` 不抢占 Boss 天空，且严守 `[TML-06]` 不调用 `ManageSpecialBiomeVisuals`）提供完整 5 件套：
    1. **深邃午夜底幕**：最深层切换 `EffectMatrix`（仅保留重力翻转、隔离 Zoom 偏移裁切）并以 `TextureAssets.MagicPixel` 绘制带 `40px` 外扩的 8 段群青夜空垂直渐变，大白天进入领域亦能立刻沉入梦幻星夜；
    2. **无限无缝涡云海 + 三边柔边 2K 穹顶**：`SkyVanGoghWind`（2560×1120 满幅 360° wrap-X 涡流云海）前后多铺一格实现全宽屏无缝循环，上方居中叠以三边柔滑羽化的 `SkyVanGoghBase` 2K《星月夜》穹顶（`SamplerState.LinearClamp` 平滑采样 + 轻柔视差漂移），彻底根治任何缩放/超宽屏下的右边界竖切硬线；
    3. **72 颗穿插远山前后的多层 3D 视差星尘**：预分配 `ParallaxStar[72]`（`Depth ∈ 1.4..9.2`，零每帧 GC），顺着原生背景批次按深度区间绘制，近景大星附带 `BloomCircle` 柔晕；
    4. **全图星辉染色与退云**：重写 `OnTileColor` 将昼夜砖块、远山与人物柔润染成星夜蓝辉而不糊暗弹幕，并由 `GetCloudAlpha` 渐隐原版云层；
    5. **`FilterMiniTower` 屏幕氛围滤镜**：客户端加载原版四柱内置 `ScreenShaderData("FilterMiniTower")`，随 `_encoreStrength` 动态调节不透明度与星夜蓝金色，并在 `OnWorldUnload` / `Unload` 安全停用与重置；
    前景 `Fer.DrawStarlightDomain` 彻底摒弃圆盘贴纸与灰膜，以 `EnergyBeam` 绘制平时 `600px` / 三技能 `850px` 纤细青蓝×暖金微浪星尘界环（入地自动羽化）、24/42 颗四芒星尘、2/4 道流星与三技能扩张冲击波；
  - 卡尔顿（`FerKalton.png`，4 帧纵条）无视地形穿墙（`tileCollide = false`），高耐久 `1200`、最高叠层 `3`（上限平时 5 / 三技能期 8，满上限自动给未满层卡尔顿叠层并回满耐久，高叠层在客户端显示 `BloomCircle` 柔光底辉与环绕旋转 `StarFlare4Pt` 星芒）；
  - 护家时每 140 帧（三技能期 75 帧）及领域内击杀非 Boss 敌怪（`FerDrowsyGlobalNPC.OnKill`，内置 45 帧冷却）生成或叠层卡尔顿；领域内穿墙高速扑咬非 Boss（接触伤 `145 × (1 + 0.25 × (StackLevel - 1))`），无目标时在 `55..210px` 俏皮画弧蹦跳巡游；
  - **碰碰撞圆舞曲**：耐久归零、临近到期或被菲尔的 `FerSparkleTrick` 碰触主动点爆时进入 40 帧旋转爆裂（背后叠加双层高速旋转 `MagicVortex` 柔白×孔雀青旋涡），在倒计时 `36 / 24 / 12` 帧对 `150px` 内非 Boss 敌怪造成 3 段范围伤害（`210 × (1 + 0.35 × (StackLevel - 1))`）并同步绽放 `ShockwaveRing` 柔边爆裂环，尾帧判定邻近重生（菲尔主动点爆 100% 必定，否则 40% 概率，遵守当前上限）。
- **一技能「群星高高挂」与三技能【盛大安可】**：
  - `Content/Projectiles/FerSparkleTrick.cs`：`CanHitNPC` 严格过滤 Boss；权威端碰触 `32px` 内未爆裂卡尔顿立刻触发点爆（`DetonatedByFer = true`）并保留 1 次穿透支持连爆；`ai[0] >= 1f` 的安可强化弹命中或消散时对 `115px` 内非 Boss 敌怪额外造成 70% 溅射伤害；
  - 三技能【盛大安可】：冷却 1500 帧，600 像素内有效敌怪达到 8 只时权威端开启，最长 720 帧（12 秒），清场提前结束，立刻补召 3 只卡尔顿，客户端弹双语 `CombatText` 与星光音效；期间每 22 帧向最多 2 个不同非 Boss 敌怪发射强化星光弹（`damage = 195`），且每 2 次齐射在场上有 `>= 2` 只未爆裂卡尔顿顺手点爆其中 1 只。
- **二技能「闹钟静悄悄」（`Common/NPCs/FerDrowsyGlobalNPC.cs`）**：
  - 护家期间每 480 帧对最近最多 3 只施加 108 帧打盹定身（`velocity *= 0.80f`，双端同步头顶漂浮困倦星尘）并在首目标脚边长出 1 只卡尔顿；
  - 打盹目标受到任意攻击惊醒时，在权威端立刻清除打盹并向周围 `115px` 内所有有效非 Boss 敌怪造成 `240` 范围星光爆裂伤害。同一震波击中的其他打盹敌人只醒来，不再引爆，但领域内击杀仍可补召或叠层。
- **伤害转移 & 旧皮箱/棉被退席兜底**：
  - `ModifyIncomingHit`（权威端）：常态存在活跃未爆裂卡尔顿时，将 85%（三技能期 95%）伤害转移至耐久最低的卡尔顿（耐久归零直接触发圆舞曲爆裂），客户端使用 `EnergyBeam` + 两端 `BloomCircle`/`StarFlare4Pt` 绘制 18 帧孔雀青×暖金替伤连线；
  - 血量跌至 `<= 25%` 或 `CheckDead()` 拦截致死时进入退席藏身态（常态绘制 `Fer_Suitcase.png` 旧皮箱、微光态绘制 `Fer_Quilt.png` 复古格纹棉被，进箱/进被吸入段通过 `npcProfile.GetTextureNPCShouldUse(NPC)` 正确匹配常态/微光残影并叠加 `BloomCircle` + 双层逆向旋转 `MagicVortex` 旋涡，落定与掀箱跳出伴随 `ShockwaveRing` + `StarFlare8Pt` 八芒礼花；隐藏本体与浮空巴纳比；冻结移动、完全无敌、回收未爆裂卡尔顿；若场上有活跃 Boss 且有绑定房屋则安全瞬移回屋不拉仇恨）；
  - 轻戳皮箱/棉被对话会触发 Q 弹抖动、轻响与独占退席吐槽；当场上无 Boss 且 `420px` 内无敌对威胁持续 240 帧（4 秒）后自动满血伴随星尘纸屑跳出。

## 联机权威分工

**协作者须同步升级客户端和服务端。** 打盹的原生 NPC 额外同步改为按顺序写两位（Boss 衍生、正在打盹），仅打盹时另写一个 byte 表示实际剩余帧。收到同步直接采用剩余值，不再续满 108 帧。来源菲尔槽位只在权威端判定。未增加自定义包，空投 192/193、水罐 195/196 及菲尔本体同步格式不变。

- 存盘解锁写入与世界数据广播仅在 `Main.netMode != NetmodeID.MultiplayerClient` 执行；
- 卡尔顿生成/叠层/耐久扣减/点爆/重生、三技能开关与齐射、打盹定身与惊醒爆裂、领域内击杀触发、伤害转移与退席状态切换均仅在权威端（`Main.netMode != NetmodeID.MultiplayerClient`）结算，并通过 `ModNPC`/`ModProjectile`/`GlobalNPC` 的 `SendExtraAI` + `ReceiveExtraAI` 与 `netUpdate = true` 同步；
- 星空领域前景界环、后景天穹（`Common/Visuals/FerStarrySky.cs`）、替伤连线、皮箱/棉被外观与魔术过渡特效、浮空巴纳比、客户端 VFX 资源表（`Common/Visuals/ModVfxAssets.cs`）、对话肖像界面（`[Autoload(Side = ModSide.Client)]`）、`CombatText`、粒子与音效严格限制在 `Main.netMode != NetmodeID.Server` 执行；
- `GetChat()` 初见与连点计数保存于 `ModNPC` 实例字段，仅影响本地客户端对话节奏，不污染其他玩家或专服状态；
- 复活和战斗沿用原生同步。菲尔额外同步首字节最高位表示护家中，低七位仍是退席状态，两端须同步更新。彩排和弹跳铃使用[网络包 44～46](../contracts/packets.md)。[空投投币与回执](fer-airdrop.md#联机投币与回执)用包 192、193。结算后客户端在投币者身边绘制降落伞、礼盒与奖品，铂金箱多弹一次，渔获箱挂鱼漂并滴水。礼盒不生成实体或二次掉落。投币者在面板看到代表奖品，关闭对话后收到回执则显示聊天提示。

## 手工验收清单

1. 本地 `Build + Reload` 后新建或加载现有存档：准备空房并持有 `RefrainBlade`（或已有 3 名 NPC），验证菲尔正常入住、小地图头像显示清晰无白边、鼠标悬停显示干净的「菲尔」，旧档不出现重名或提前揭晓。
2. 观察常态走路、坐椅、挥手自卫攻击动画，确认面向正确无倒走、肩后浮空巴纳比转身时平滑绕飞（无 40px 瞬移）且上下半砖/斜坡高度贴合。
3. 与菲尔对话时检查一体化复古奇戏对话大面板：确认原版蓝框被完整接管无重叠割裂、进场淡入上浮与淡出平滑、常态与微光态立绘与边框配色准确切换、角色眉标保持「菲尔 / Fer」、长台词（含巴纳比括号换行）精准折行不越界不截字、打字机流畅且点击正文即显全文。
4. 在中英文、800×600 和宽屏下检查商店、空投惊喜机、幸福度及关闭。打开空投或取消铂金确认时核对钱币未变，按住银币或金币档只投一次。检查窄屏价格、空位提示、双人礼盒、满包和余额不足回执。点击返回后仍可单独加入彩排。切换 NPC 时原版对话框正常，悬停不穿透挥武器。
5. 切换中英文检查商店、幸福度、图鉴，以及雨天/血月/残血/持有 `RefrainBlade` 或 `FrostFork`/在场邻居与花后/石巨人后精准拆条台词。
6. 将菲尔引入微光池，检查睡衣造型、怀里的巴纳比、走路和坐下时的脚底位置、微光地图头像及城镇表情取帧。确认浮空巴纳比消失、微光闲聊使用 5 条池且巴纳比不发声、面板切为梦境淡紫冰蓝流光配小菱形点缀、退场播报切为 `DeathMessageAlt`。两档窗口都检查七张立绘的切换、皮箱下角和背晕，尤其核对微光调查仍穿睡衣、微光退席露出棉被，全程无情绪牌。
7. 战斗与清杂验收：在菲尔附近放出多只月总级/血月普通怪，验证后景原生 `CustomSky` 2K 高清《星月夜》油画天穹 + `LinearClamp` 平滑采样 + 差速无缝星风流光（常态清透、2K 真迹双漩涡与暖金大弯月无锯齿平滑呈现、26 颗细腻闪烁微光星尘、云层柔和退散）在远山房屋之后平滑融入，前景零遮挡丝光星尘界环（入地柔和羽化）、24 颗星尘与流星清晰同步显现；验证卡尔顿穿墙扑咬与高叠层星晕、击杀领域内小怪自动长/叠卡尔顿、每 8 秒「闹钟静悄悄」打盹定身与受击惊醒范围爆裂（月后 240）；8 怪起自动触发【盛大安可】喊话 + 天穹升华浓韵 + `850px` 丝光星尘界环扩圈冲击波 + 42 颗星尘与 4 道流星 + 双目标强化星光弹点爆卡尔顿触发「碰碰撞圆舞曲」并 100% 重生。
8. Boss 零伤害与退席保命验收：在菲尔附近召唤 Boss（含多体节蠕虫 Boss 如毁灭者），确认卡尔顿、圆舞曲、打盹与星光弹对 Boss 全部 0 伤害且不锁定；让敌怪/Boss 压低菲尔血量至 25% 以下或致命一击，确认先有卡尔顿 85%/95% 替伤连线，触发兜底后绝不死亡爆尸、常态缩进旧皮箱（微光态缩进格纹棉被）、有 Boss 且有房时瞬移回屋；轻戳箱子/棉被验证 Q 弹抖动与独占双语吐槽；清除周边威胁 4 秒后满血跳出。
9. 联机专服（2 人在线）验证：入住解锁在重进/离场后仍自动重来；双人同时在线触发 `Multiplayer_*` 台词；领域光环、安可喊话、打盹头顶星尘、替伤连线、卡尔顿叠层/圆舞曲及皮箱/棉被藏身与跳出在双端同步一致且专服无报错。

## [待补齐/待替换] 后续清单

- `[待补齐]` 接通月后剧情系统后启用 M7（`PostML_*` 7 条）台词触发器。

- `[待替换]` 后续如有手绘逐帧精修版贴图或独立派对帽变体（`_Party`），可直接按 `40×1400` 规格替换 `Fer.png` / `Fer_Shimmer.png`。
