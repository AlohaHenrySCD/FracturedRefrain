# 菲尔（妮雅·菲尔）· Fer

`Content/NPCs/Fer.cs` 定义核心城镇 NPC **菲尔**（中文全名显示 `菲尔（奇戏少女）`，英文 `Fer the Whimsy Girl`），身旁常态伴随浮空拼布旧布偶 **巴纳比先生**（`Content/NPCs/Fer_Barnaby.png`）。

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
- 第二对话按钮（`空投惊喜机` / `Airdrop Gacha`）：第一期不接入网络包与空投奖池，常态点击播放菜单音效并展示 41 字全名与巴纳比缩写吐槽；微光态点击不触发巴纳比插话，转而展示微光心虚提示。

## 微光变体与浮空巴纳比

- 启用 `NPCID.Sets.ShimmerTownTransform[Type] = true`，通过 `Profiles.StackedNPCProfile` 切换常态（`Fer.png` / `Fer_Head.png`）与微光态（`Fer_Shimmer.png` / `Fer_Shimmer_Head.png`）。
- 常态：`PostDraw` 仅在非服务端（`Main.netMode != NetmodeID.Server`）于菲尔肩后上方绘制独立贴图 `Fer_Barnaby.png`，随 `NPC.spriteDirection` 翻转并带正弦轻浮与环境光照；退场播报使用 `DeathMessage`。
- 微光态：不绘制浮空巴纳比（布偶改为被紧抱在怀中）；`GetChat()` 独占返回 M4 微光 5 条池（巴纳比 0 发声）；退场播报由 `ModifyDeathMessage` 切换为 `DeathMessageAlt`。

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
- 城镇自卫：`Content/Projectiles/FerSparkleTrick.cs`（基础伤害 18，击退 4，最多穿透/弹跳 2 次，粒子与音效严格限制在 `Main.netMode != NetmodeID.Server`）。

## 联机权威分工

- 存盘解锁写入与世界数据广播仅在 `Main.netMode != NetmodeID.MultiplayerClient` 执行；
- 浮空巴纳比绘制、受击与弹幕星尘粒子、音效仅在 `Main.netMode != NetmodeID.Server` 执行；
- `GetChat()` 初见与连点计数保存于 `ModNPC` 实例字段，仅影响本地客户端对话节奏，不污染其他玩家或专服状态；
- 本期未触及 `Common/Net/PacketType.cs` 与 `PacketHandler.cs`。

## 手工验收清单

1. 本地 `Build + Reload` 后新建或加载现有存档：准备空房并持有 `RefrainBlade`（或已有 3 名 NPC），验证菲尔正常入住、小地图头像显示清晰无白边、鼠标悬停显示「菲尔（奇戏少女）」。
2. 观察常态走路、坐椅、挥手自卫攻击动画，确认面向正确无倒走、肩后浮空巴纳比随朝向翻转且轻柔漂浮。
3. 切换中英文检查商店、幸福度、图鉴、双按钮（第二按钮展示 41 字全名吐槽）、以及雨天/血月/残血/持有 `RefrainBlade` 或 `FrostFork`/在场邻居台词。
4. 将菲尔引入微光池：确认切为睡裙冷白肤色+抱布偶造型、浮空巴纳比消失、微光小地图头像正常、微光对话独占 5 条池且巴纳比不发声、退场播报切为 `DeathMessageAlt`。
5. 联机专服（2 人在线）验证：入住解锁在重进/离场后仍自动重来；双人同时在线触发 `Multiplayer_*` 台词；城镇自卫弹幕与受击粒子无异常报错。

## [待补齐/待替换] 后续清单

- `[待补齐]` 第二期接入「空投惊喜机」投币交互 UI、奖池与空投箱弹幕（届时统一登记 `Common/Net/PacketType.cs` 与 `docs/contracts/packets.md`）。
- `[待补齐]` 接通月后剧情系统后启用 M7（`PostML_*` 7 条）台词触发器。
- `[待补齐]` 如需支持城镇 NPC 表情气泡互相提及，可补充 `FerEmote` 自定义气泡与 `NPCID.Sets.FaceEmote`。
- `[待替换]` 后续如有手绘逐帧精修版贴图或独立派对帽变体（`_Party`），可直接按 `40×1400` 规格替换 `Fer.png` / `Fer_Shimmer.png`。
