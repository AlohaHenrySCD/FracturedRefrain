# 菲尔（妮雅·菲尔）· Fer

`Content/NPCs/Fer.cs` 定义核心城镇 NPC **菲尔**（中文悬停显示 `妮雅 菲尔`，英文 `Fer the Niar` / 对话眉标 `妮雅·菲尔` / `Niar Fer`），身旁常态伴随浮空拼布旧布偶 **巴纳比先生**（`Content/NPCs/Fer_Barnaby.png`）。

## 入住条件与存盘复活

- 首次入住（免重开档热插拔）：存在有效空房，且满足以下任意一项即入住：
  - 任意存活玩家背包持有 `RefrainBlade`（回响之刃）；
  - 世界已击败史莱姆王或克苏鲁之眼（`NPC.downedSlimeKing || NPC.downedBoss1`）；
  - 当前已有至少 3 名城镇 NPC（`numTownNPCs >= 3`）。
- 存盘复活：`Common/Systems/FerTownRespawnSystem.cs` 维护 `UnlockedFerSpawn`（`SaveWorldData` / `LoadWorldData` / `ClearWorld` + `NetSend` / `NetReceive` 同步）。菲尔在权威端（非多人客户端）首次 `OnSpawn` 时将标志置 `true` 并由专服下发 `MessageID.WorldData`，此后即使退场也会自动重新入住。
- 雕像响应：仅响应女王雕像（`CanGoToStatue(bool toKingStatue) => !toKingStatue`）。

## 好感度与商店

- 群系偏好：爱神圣（`HallowBiome`）、喜森林（`ForestBiome`）、厌海洋（`OceanBiome`）、恨雪原（`SnowBiome`）。
- 邻居偏好：爱派对女孩（`NPCID.PartyGirl`）、喜向导（`NPCID.Guide`）、厌护士（`NPCID.Nurse`）、恨税收官（`NPCID.TaxCollector`）。
- 基础商店（肉前均衡，不超模）：荧光棒、沙滩球、彩纸枪、回忆药水、虫洞药水；击败克苏鲁之眼后解锁敏捷药水与光芒药水。
- 第二对话按钮（`空投惊喜机` / `Airdrop Gacha`）：第一期不接入网络包与空投奖池，逻辑抽取为 `Fer.TriggerSecondaryChatButton()` 由原版回调与自定义一体化对话面板共用；常态点击播放菜单音效并展示 41 字全名与巴纳比缩写吐槽，微光态点击不触发巴纳比插话，转而展示微光心虚提示。

## 微光变体、浮空巴纳比与一体化交互对话面板

- 启用 `NPCID.Sets.ShimmerTownTransform[Type] = true`，通过 `Profiles.StackedNPCProfile` 切换常态（`Fer.png` / `Fer_Head.png`）与微光态（`Fer_Shimmer.png` / `Fer_Shimmer_Head.png`）。
- 常态：`PostDraw` 仅在非服务端（`Main.netMode != NetmodeID.Server`）于菲尔肩后上方绘制独立贴图 `Fer_Barnaby.png`，随 `NPC.spriteDirection` 翻转并带正弦轻浮与环境光照；通过每实例字段 `barnabyOffsetX` / `barnabyOffsetInitialized` 按 `MathHelper.Lerp(..., 0.14f)` 平滑绕飞跟随转身（避免瞬移 40px），并在绘制 Y 坐标叠加 `NPC.gfxOffY` 对齐半砖与斜坡；退场播报使用 `DeathMessage`。
- 微光态：不绘制浮空巴纳比（布偶改为被紧抱在怀中）；`GetChat()` 独占返回 M4 微光 5 条池（巴纳比 0 发声）；退场播报由 `ModifyDeathMessage` 切换为 `DeathMessageAlt`。
- 一体化灾厄大修风格交互对话面板（`Common/UI/FerDialoguePortraitSystem.cs`，`[Autoload(Side = ModSide.Client)]`）：
  - **接管原版对话框层**：仅当与菲尔处于活跃对话状态（非专服/主菜单/全屏地图/背包/FancyUI/告示牌/箱子编辑、`Main.npcShop == 0` 且 `talkNPC` 指向 `Fer`）时，在 `ModifyInterfaceLayers` 中隐藏 `"Vanilla: NPC / Sign Dialog"` 并插入 `"FracturedRefrain: Fer Dialogue Panel"`；关闭对话或切开商店时恢复原版层并快速平滑淡出（淡出帧绝不设 `mouseInterface = true`）；
  - **一体式复古精雕装帧**：标准宽 `668px`（窄屏自适应 `Math.Max(460, Main.screenWidth - 28)`），居中于屏幕上方 `y = 96`，高度随折行后正文行数自动伸缩（最小高 `232px` 完整包住左侧立绘，绝不截字），带 `EaseOutCubic` 淡入与 `14px` 上浮滑入；外围统一双层描边、四角鎏金/星光角花与顶部菱形饰扣（常态深海夜蓝 `#121A2B` + 孔雀青 `#33A89E` + 暖鎏金 `#E2BE72`；微光态 `#1A1732` + 梦境淡紫 `#B99EFF` + 冰蓝 `#88D0F5` 呼吸流光）；
  - **左侧立绘嵌窗与右侧排版**：左侧 `148×196` 嵌窗绘制 `Assets/UI/FerPortrait.png` / `FerPortrait_Shimmer.png`（带 1px 轻柔呼吸感与星光背晕），中缝以竖向渐隐装饰线与右侧分隔；右侧顶部显示纯净角色眉标 `妮雅·菲尔` / `Niar Fer`（微光态附小菱形微光点缀）与渐变细横线；
  - **中英混排防溢出折行与打字机**：基于 `FontAssets.MouseText.Value.MeasureString` 对中文逐字与英文按词混合精准折行并保留 `\n` 硬换行（巴纳比括号吐槽以柔和银蓝区分层级）；配备约 3 字/帧无抖动打字机渐显，点击正文区可瞬间显现全文；
  - **一体式 4 键胶囊栏**（悬停提亮与 `SoundID.MenuTick`、边沿检测 + `Main.mouseLeftRelease = false` 防连点）：
    1. **商店**（`LegacyInterface.28`）：刷新 `currentShoppingSettings`，清理 `chest` 与制作栏状态后打开 `Main.SetNPCShopIndex(1)` 槽位（tML 1.4.4 `Main.instance.shop` 长度为 2）并调用 `SetupShop(NPCShopDatabase.GetShopName(npc.type, Fer.ShopName), npc)`；
    2. **空投惊喜机**（`Mods.FracturedRefrain.NPCs.Fer.MysteryBox.Button`）：调用 `Fer.TriggerSecondaryChatButton()` 更新 `Main.npcChatText` 并重播打字机；
    3. **快乐（幸福度）**（`UI.NPCCheckHappiness`）：调用 `Main.ShopHelper.GetShoppingSettings(Main.LocalPlayer, npc)` 刷新幸福度并显示 `HappinessReport`；
    4. **关闭**（`LegacyInterface.52`）：调用 `Main.CloseNPCChatOrSign()` 关闭对话。

## 多场景台词与自卫攻击

- 双语本地化（`Localization/zh-Hans/Mods.FracturedRefrain.NPCs.hjson` 与 `Localization/en-US/Mods.FracturedRefrain.NPCs.hjson`）完整收录 106 条台词：
  - M1 幸福度 16 键、图鉴 2 段、退场播报 2 条、Census 条件 1 条；
  - M2 初见、昼夜闲聊、短时连续点击惹烦（`rapidChatCount` 实例字段本地节流，不跨玩家污染）、低血量（`< 40%`）；
  - M3 天气与事件（血月、派对、墓地、雷雨、雨天、大风）；
  - M4 微光独占池 5 条；
  - M5 双人联机在场、持有 `RefrainBlade` / `FrostFork`、在场邻居（向导/派对女孩/税收官/护士/服装商/公主）；
  - M6 月前全 Boss 阶段进度（史莱姆王/克眼 → 邪恶 Boss → 蜂王 → 骷髅王 → 血肉墙 → 机械 Boss → 史莱姆皇后 → 光之女皇 → 世纪之花/石巨人 → 天界柱期间）；
  - M7 月后真相台词 7 条已写入 `.hjson` 预留，当前不绑定原版月总击败触发，避免提前剧透；
  - M8 空投惊喜机 15 条台词已写入 `.hjson` 预留。
- 城镇自卫：`Content/Projectiles/FerSparkleTrick.cs`（基础伤害 18，击退 4，最多穿透/弹跳 2 次，粒子与音效严格限制在 `Main.netMode != NetmodeID.Server`，撞墙反弹后在权威端 `Main.myPlayer == Projectile.owner` 设置 `Projectile.netUpdate = true` 以优化联机弹道同步）。

## 联机权威分工

- 存盘解锁写入与世界数据广播仅在 `Main.netMode != NetmodeID.MultiplayerClient` 执行；
- 浮空巴纳比绘制、对话肖像界面（`[Autoload(Side = ModSide.Client)]`）、受击与弹幕星尘粒子、音效仅在客户端/非服务端执行；
- `GetChat()` 初见与连点计数保存于 `ModNPC` 实例字段，仅影响本地客户端对话节奏，不污染其他玩家或专服状态；
- 本期未触及 `Common/Net/PacketType.cs` 与 `PacketHandler.cs`。

## 手工验收清单

1. 本地 `Build + Reload` 后新建或加载现有存档：准备空房并持有 `RefrainBlade`（或已有 3 名 NPC），验证菲尔正常入住、小地图头像显示清晰无白边、鼠标悬停显示干净的「妮雅 菲尔」（不含多余旧称号）。
2. 观察常态走路、坐椅、挥手自卫攻击动画，确认面向正确无倒走、肩后浮空巴纳比转身时平滑绕飞（无 40px 瞬移）且上下半砖/斜坡高度贴合。
3. 与菲尔对话时检查一体化复古奇戏对话大面板：确认原版蓝框被完整接管无重叠割裂、进场淡入上浮与淡出平滑、常态与微光态立绘/边框配色/角色眉标（`妮雅·菲尔` / `Niar Fer`）准确切换、长台词（含巴纳比括号换行）精准折行不越界不截字、打字机流畅且点击正文即显全文。
4. 逐一测试面板底部 4 枚胶囊按钮：点击「商店」正常进入菲尔货架且面板平滑淡出不拦鼠标；点击「空投惊喜机」触发 41 字全名吐槽并重播打字机；点击「幸福度」正常更新并显示双语幸福度报告；点击「关闭」干净收起；切到其他 NPC 时原版对话框不受影响；鼠标悬停面板不穿透挥武器。
5. 切换中英文检查商店、幸福度、图鉴，以及雨天/血月/残血/持有 `RefrainBlade` 或 `FrostFork`/在场邻居与花后/石巨人后精准拆条台词。
6. 将菲尔引入微光池：确认切为睡裙冷白肤色+抱布偶造型、浮空巴纳比消失、微光小地图头像正常、微光对话独占 5 条池且巴纳比不发声、微光面板切为梦境淡紫冰蓝流光配小菱形点缀、退场播报切为 `DeathMessageAlt`。
7. 联机专服（2 人在线）验证：入住解锁在重进/离场后仍自动重来；双人同时在线触发 `Multiplayer_*` 台词；仅与菲尔对话的本地客户端接管并显示对话面板且专服无异常；城镇自卫弹幕撞墙反弹位置同步与受击粒子无异常报错。

## [待补齐/待替换] 后续清单

- `[待补齐]` 第二期接入「空投惊喜机」投币交互 UI、奖池与空投箱弹幕（届时统一登记 `Common/Net/PacketType.cs` 与 `docs/contracts/packets.md`）。
- `[待补齐]` 接通月后剧情系统后启用 M7（`PostML_*` 7 条）台词触发器。
- `[待补齐]` 如需支持城镇 NPC 表情气泡互相提及，可补充 `FerEmote` 自定义气泡与 `NPCID.Sets.FaceEmote`。
- `[待替换]` 后续如有手绘逐帧精修版贴图或独立派对帽变体（`_Party`），可直接按 `40×1400` 规格替换 `Fer.png` / `Fer_Shimmer.png`。
