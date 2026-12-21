# 星月夜巡匣 · StarryEncoreValise

终局毕业魔法武器，深度联动妮雅·菲尔（莫菲丝）三技能【盛大安可】与召唤体卡尔顿机制。当前暂不注册 `AddRecipes()` 合成表，便于直接测试与调平。

## 武器面板与核心机制

- **武器文件**：`Content/Items/Weapons/StarryEncoreValise.cs`（`DamageClass.Magic`，基础伤害 `960`，暴击 `24%`，攻速 `useTime = useAnimation = 14`，零蓝耗 `mana = 0`，`ItemRarityID.Purple`，无合成表，工具提示名称带鎏金孔雀青呼吸色）。
- **全穿墙真伤与多乘区吃满**：
  - 全部弹幕与召唤体均设置 `tileCollide = false` 与独立局部无敌帧 `usesLocalNPCImmunity = true`（`localNPCHitCooldown = 4`，互不抢占无敌帧，不顶队友弹幕）。
  - 所有伤害弹幕（`PlayerStarryStream`、`PlayerKalton`、`PlayerStarryBlast`）在 `ModifyHitNPC` 中施加 `modifiers.ArmorPenetration += 99999` 与 `modifiers.DefenseEffectiveness *= 0f`，彻底无视敌怪与 Boss 防御，同时完整继承玩家魔法增伤、暴击、饰品触发及多乘区加成。

### 左键：星月流束 + 自动卡尔顿

- **宽幅星浪冲击波齐射（`Content/Projectiles/PlayerStarryStream.cs`）**：
  - 常态双发、盛大安可期间三发齐射，伤害提升至 `1.65×`；优先锁定光标附近可攻击目标（无视墙体，单 Boss 自动汇聚）。
  - **两阶段零弹幕膨胀**：`ai[0] == 0` 飞行阶段以 `48×48` 碰撞体与 5 层椭圆叠加宽幅青金星浪冲击波（常态宽约 `90px` / 安可 `125px`）强追踪 `1400px` 内目标；首次命中立刻切入 `ai[0] == 1` 原地星爆态（`timeLeft = 16`、`extraUpdates = 1`、`localNPCHitCooldown = 4`，稳吃 4 段全额溅射真伤，溅射半径常态 `190px` / 盛大安可 `250px`）。
- **自动卡尔顿（`Content/Projectiles/PlayerKalton.cs`）**：
  - 左键射击且 `AutoKaltonCooldown <= 0` 时每 `18` 帧自动召出 1 只 `PlayerKalton`（`minion = false` 不占召唤栏，上限常态 `5` 只 / 盛大安可 `8` 只）。
  - 卡尔顿允许锁定任何敌怪与 Boss（侦测半径 `1600px`），碰撞盒扩展为 `108×108` 溅射星环区，每只每秒造成 `15` 段独立无敌帧真伤；每累计命中 `12` 次（`ai[0]`）原地炸开一轮 6 段 `PlayerStarryBlast`（`210px` 半径）并触发高速陀螺旋转演出（`ai[2]`）。

### 右键：三技能【盛大安可】

- **冷却与零包触发**：`20` 秒冷却（`EncoreCooldown = 1200` 帧），零魔力消耗，在归属客户端（`Main.myPlayer == player.whoAmI`）生成持续 `15` 秒（`900` 帧）的领域锚点弹幕 `PlayerStarryDomain`，依托原生弹幕同步广播给服务端与全体客户端，不新增自定义 `PacketType`。
- **全员点爆与满编重生**：立刻引爆场上全部归属该玩家的 `PlayerKalton` 释放 6 段圆舞曲真伤星爆（`PlayerStarryBlast`）并重置为满耐久 `1000`（`ai[1]`），随后补满至 `8` 只环绕跃出。
- **领域天穹联动与星陨雨**：
  - `Common/Visuals/FerStarrySky.cs` 中的 `FerStarrySkySceneEffect` 检测玩家附近或归属本地玩家的 `PlayerStarryDomain`，立即唤醒 2K《星月夜》满幅苍穹、`OnTileColor`、`FilterMiniTower` 与视差星尘。
  - `PlayerStarryDomain` 每 `14` 帧在视野内最近敌人上方召下一道盛大安可强化 `PlayerStarryStream` 追踪星陨（对联机队友自动降透明度至 `0.45×` 防遮挡）。
- **70% 伤害转移与护主反炸（`Common/Players/StarryEncorePlayer.cs`）**：
  - 处于活跃 `PlayerStarryDomain` 期间，`ModifyHurt` 查找耐久最低的活跃 `PlayerKalton` 并将 `70%` 所受伤害转移（`modifiers.FinalDamage *= 0.30f`）。
  - `OnHurt` 扣除对应卡尔顿的 `ai[1]` 耐久并 `netUpdate = true`，客户端拉出 `22` 帧（约 `0.35` 秒）金青双螺旋替伤光丝；若耐久归零，原地炸开 `1.8×` 威力的 `260px` 护主反炸圆舞曲，并以 `50%` 概率满耐久原地重生。

## 联机权威分工

- 武器发射、`PlayerStarryDomain` 召唤与续期、`PlayerKalton` 命中计数与圆舞曲爆裂、领域星陨召唤以及 `StarryEncorePlayer.ModifyHurt` / `OnHurt` 替伤耐久扣减均严格在归属端（`Main.myPlayer == player.whoAmI` / `Projectile.owner`）结算，并通过原生弹幕创建/销毁与 `ai[0..2]` + `netUpdate = true` 同步，零新 `PacketType`。
- `FerStarrySky` 天穹、界环渲染、双螺旋替伤光丝、武器名呼吸着色、粒子与音效严格限制在 `Main.netMode != NetmodeID.Server` 执行。

## 手工验收清单

1. 本地 `Build + Reload` 后通过作弊/测试工具获取 `StarryEncoreValise`（确认暂无合成表），检查中英文名与 Tooltip 无剧透字样及名称呼吸色。
2. 左键对木桩与多体节 Boss 连续射击：确认穿墙全追踪、命中切原地 3 段全溅射、自动蹦出最多 5 只卡尔顿、卡尔顿每 12 击触发 6 段圆舞曲及高速陀螺演出。
3. 右键开启【盛大安可】：确认任意地点瞬间召唤《星月夜》天穹与 `560px` 丝光界环、场上卡尔顿齐爆后满耐久补满 8 只、天际持续降下追踪星陨、20 秒冷却与 15 秒持续衔接流畅。
4. 领域内受击测试：确认实际受伤降为 30%、金青双螺旋光丝连向耐久最低卡尔顿、耐久归零时触发 `260px` 1.8× 护主反炸与 50% 原地重生。
5. 联机专服（2 人在线）验证：双方同时/错峰使用武器与右键开大，核对天穹仅对范围/归属端显现、队友侧界环降透明至 `0.45×`、替伤后卡尔顿耐久与销毁/重生在双端同步一致且专服无报错。
