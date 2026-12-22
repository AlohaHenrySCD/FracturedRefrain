using System;
using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.SkyAi.GlitchKing;

[AutoloadBossHead]
public sealed class GlitchKingBoss : ModNPC
{
    public override bool IsLoadingEnabled(Mod mod) => GlitchAltarSystem.EncounterEnabled;

    private const int BaseLife = 50;
    private const int DeckSize = 20, Dodges = 16;
    private static int nextEncounter;
    private int emptyTicks, remainder, cursor, visualTick;
    private uint mask;
    internal int Encounter { get; private set; }
    internal bool Fast => NPC.ai[2] != 0;
    private int Attack => (int)NPC.ai[0];
    private bool Enraged => NPC.life * 2 <= NPC.lifeMax;
    private static Vector2 Center => SkyAiLayout.World(GlitchAltarSystem.AltarCenter);

    public override void SetStaticDefaults()
    {
        GlitchAltarSystem.RegisterBossType(Type);
        Main.npcFrameCount[Type] = 16;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 54;
        NPC.lifeMax = BaseLife;
        NPC.defense = 600;
        NPC.damage = 0;
        NPC.knockBackResist = NPC.value = 0;
        NPC.boss = NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.aiStyle = -1;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        int scaled = Main.GameMode == GameModeID.Master && !Main.getGoodWorld && SkyAiWorldSystem.SkyAiGoodWorld
            ? BaseLife * 4 : NPC.lifeMax;
        NPC.lifeMax = (int)MathF.Round(scaled * balance);
        NPC.defense = 600;
    }

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers) => modifiers.FinalDamage *= 0.08f;

    public override void UpdateLifeRegen(ref int damage)
    {
        if (NPC.lifeRegen >= 0)
            return;
        long scaled = NPC.lifeRegen * 2L + remainder;
        NPC.lifeRegen = (int)(scaled / 25);
        remainder = (int)(scaled % 25);
        if (damage > 0)
            damage = Math.Max(1, (int)(damage * 2L / 25));
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Encounter = ++nextEncounter;
        StartAttack(0);
    }

    private void StartAttack(int attack)
    {
        NPC.ai[0] = attack;
        NPC.ai[1] = 0;
        NPC.ai[2] = Enraged ? 1 : 0;
        mask = 0;
        int remaining = Dodges;
        for (int i = 0; i < DeckSize; i++)
            if (Main.rand.Next(DeckSize - i) < remaining)
            {
                mask |= 1u << i;
                remaining--;
            }
        NPC.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Encounter);
        writer.Write(mask);
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int id = reader.ReadInt32();
        uint deck = reader.ReadUInt32();
        int max = reader.ReadInt32(), life = reader.ReadInt32();
        if (Main.netMode != NetmodeID.MultiplayerClient || id <= 0 || life < 0 || max <= 0 || life > max ||
            deck >= 1u << DeckSize || System.Numerics.BitOperations.PopCount(deck) != Dodges)
            return;
        Encounter = id;
        mask = deck;
        NPC.lifeMax = max;
        NPC.life = life;
    }

    private static bool Inside(Player p) => SkyAiEncounterSystem.Alive(p) && GlitchAltarSystem.IsInArena(p.Center);
    private bool CanAttack(int owner) => (uint)owner < Main.maxPlayers && Inside(Main.player[owner]) &&
        (owner != Main.myPlayer || GlitchCurseSystem.Ready && mask != 0);

    // These checks also run for distant attacks. Only the two post-collision hooks draw cards.
    public override bool? CanBeHitByItem(Player player, Item item) =>
        CanAttack(player.whoAmI) && player.CanHitNPCWithMeleeHit(NPC.whoAmI) ? null : false;

    public override bool? CanBeHitByProjectile(Projectile p) =>
        p.friendly && !p.hostile && CanAttack(p.owner) &&
        !p.GetGlobalProjectile<GlitchWeaponSourceGlobalProjectile>().CoolingDown ? null : false;

    private bool DrawHit(SkyAiGlitchPlayer player, GlitchWeaponSource source, Projectile p)
    {
        player.Activate();
        if (source.IsSummonWeapon || p?.IsMinionOrSentryRelated == true)
            player.StripSummons();
        else if (source.Fast || source.ItemType is ItemID.Zenith or ItemID.LastPrism ||
            p != null && GlitchWeaponSourceGlobalProjectile.IgnoresImmunity(p))
            player.RequestDrop(source);

        // Like Neon, the authority shuffles. Each attacker's native hit simulation consumes
        // its own sequence. Ordinary SyncNPC corrections must not rewind the local cursor.
        int index = (Main.myPlayer * 7 + cursor) % DeckSize;
        cursor = (cursor + 1) % DeckSize;
        if ((mask & (1u << index)) == 0)
            return true;
        CombatText.NewText(NPC.Hitbox, Color.Cyan, GlitchCurseSystem.Text("Dodge", "MISS", "MISS"));
        SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.62f, Volume = 0.23f }, NPC.Center);
        return false;
    }

    internal bool AllowCollision(Player player, Item item, int damage, NPC.HitModifiers mods)
    {
        if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return true;
        var curse = player.GetModPlayer<SkyAiGlitchPlayer>();
        var source = GlitchWeaponSource.From(item);
        if (DrawHit(curse, source, null))
            return true;
        mods.ArmorPenetration += player.GetWeaponArmorPenetration(item);
        if (player.parryDamageBuff && item.CountsAsClass(DamageClass.Melee))
            mods.ScalingBonusDamage += 4f;
        if (mods.GetDamage(damage, item.DamageType.UseStandardCritCalcs && player.GetWeaponCrit(item) > 0) > 1)
            curse.RequestDrop(source);
        player.SetMeleeHitCooldown(NPC.whoAmI, player.itemAnimation);
        return false;
    }

    internal bool AllowCollision(Projectile p)
    {
        if (p.owner != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return true;
        var tracker = p.GetGlobalProjectile<GlitchWeaponSourceGlobalProjectile>();
        tracker.Block(p.penetrate == 1 ? 30 : p.usesLocalNPCImmunity && p.localNPCHitCooldown > 0
            ? Math.Clamp(p.localNPCHitCooldown, 6, 30) : 12);
        var curse = Main.LocalPlayer.GetModPlayer<SkyAiGlitchPlayer>();
        if (DrawHit(curse, tracker.Weapon, p))
            return true;
        if (!p.IsMinionOrSentryRelated && !tracker.Weapon.IsSummonWeapon)
        {
            // GetIncomingStrikeModifiers already includes defense debuffs and the 0.08 multiplier.
            // Use the possible crit at nominal damage without rolling RNG or invoking on-hit effects.
            NPC.HitModifiers mods = NPC.GetIncomingStrikeModifiers(p.DamageType, p.direction);
            mods.ArmorPenetration += p.ArmorPenetration;
            if (mods.GetDamage(p.damage, p.DamageType.UseStandardCritCalcs && p.CritChance > 0) > 1)
                curse.RequestDrop(tracker.Weapon);
        }
        return false;
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        if (damageDone > 1 && player.whoAmI == Main.myPlayer)
            player.GetModPlayer<SkyAiGlitchPlayer>().RequestDrop(GlitchWeaponSource.From(item));
    }

    public override void OnHitByProjectile(Projectile p, NPC.HitInfo hit, int damageDone)
    {
        if (damageDone > 1 && p.owner == Main.myPlayer && !p.IsMinionOrSentryRelated)
            Main.LocalPlayer.GetModPlayer<SkyAiGlitchPlayer>().RequestDrop(
                p.GetGlobalProjectile<GlitchWeaponSourceGlobalProjectile>().Weapon);
    }

    public override bool PreKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            GlitchAltarSystem.MarkDowned();
            const string key = "Mods.FracturedRefrain.Common.SkyAi.GlitchKing.Victory";
            string victory = GlitchCurseSystem.Text("Victory", "Glitch King defeated! The corruption remains until you leave.",
                "乱码王已被击败！切换地图后乱码才会消失。");
            if (Main.netMode == NetmodeID.Server)
                ChatHelper.BroadcastChatMessage(Language.Exists(key) ? NetworkText.FromKey(key) : NetworkText.FromLiteral(victory), Color.Cyan);
            else
                Main.NewText(victory, Color.Cyan);
        }
        return false;
    }

    public override void AI()
    {
        GlitchCurseSystem.CurseArena();
        if (Main.netMode != NetmodeID.Server && visualTick++ % 6 == 0)
            ChangeName();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Player target = null;
        foreach (Player p in Main.ActivePlayers)
            if (Inside(p) && (target == null || NPC.DistanceSQ(p.Center) < NPC.DistanceSQ(target.Center)))
                target = p;
        if (target == null)
        {
            NPC.velocity *= 0.9f;
            if (++emptyTicks >= 150)
            {
                NPC.active = false;
                NPC.netUpdate = true;
            }
            return;
        }
        if (emptyTicks > 0 || NPC.target != target.whoAmI)
            NPC.netUpdate = true;
        emptyTicks = 0;
        NPC.target = target.whoAmI;
        int t = (int)NPC.ai[1]++;
        Vector2 aim = Vector2.Clamp(target.Center - Center, new(-1380, -660), new(1380, 660));
        Vector2 destination = Vector2.Clamp(aim + new Vector2(340 * MathF.Sin(t * 0.022f + Attack), -230),
            new(-1330, -580), new(1330, 580));
        Vector2 delta = Center + destination - NPC.Center;
        NPC.velocity = delta.SafeNormalize(Vector2.Zero) * Math.Min(delta.Length() * 0.06f, Fast ? 11 : 8);
        if (t % 15 == 0)
            NPC.netUpdate = true;
        RunAttack(t, aim);
        if (t + 1 >= (Fast ? 240 : 300))
            StartAttack((Attack + 1) % 6);
    }

    private void Fire<T>(Vector2 offset, Vector2 velocity = default, int variant = 0) where T : GlitchKingProjectile =>
        GlitchKingProjectile.Spawn<T>(this, Center + offset, velocity, variant);

    private void RunAttack(int t, Vector2 aim)
    {
        switch (Attack)
        {
            case 0:
                int count = Fast ? 8 : 6;
                if (t == 0)
                    for (int i = 0; i < count; i++)
                        Fire<GlitchInvader>(new((i - (count - 1) * 0.5f) * (Fast ? 340 : 460), -735), variant: i);
                if (t % (Fast ? 44 : 64) == 24)
                    for (int i = Fast ? -4 : -3; i <= (Fast ? 4 : 3); i++)
                        Fire<GlitchCoin>(new(aim.X, -740), Vector2.UnitY.RotatedBy(i * 0.18f) * (Fast ? 15 : 12));
                break;
            case 1:
                if (t == 0 || Fast && t == 110)
                    for (int i = 0; i < (Fast ? 7 : 5); i++)
                        Fire<GlitchFly>(new((i % 2 == 0 ? -1 : 1) * 1080, -630 + i * 195), variant: i);
                if (t == 15 || t == (Fast ? 120 : 162))
                    Bees(Fast ? 3 : 2);
                break;
            case 2:
                if (t % (Fast ? 70 : 100) == 0)
                {
                    int wave = t / (Fast ? 70 : 100);
                    int lanes = Fast ? 15 : 11;
                    float step = 3000f / lanes;
                    int gap = Math.Clamp((int)MathF.Round(aim.X / step) + lanes / 2 + (wave % 2 == 0 ? 1 : -1), 0, lanes - 1);
                    for (int i = 0; i < lanes; i++)
                        if (i != gap)
                            Fire<GlitchTetromino>(new((i - lanes / 2) * step, -751), variant: (i + wave) % 5);
                }
                if (t == 24)
                    for (int sign = -1; sign <= 1; sign += 2)
                        Fire<GlitchBarrel>(new(sign * 1510, 520), new(-sign * (Fast ? 16 : 12), -5));
                break;
            case 3:
                if (t == 0)
                    Ghosts(4);
                if (t == 32 || t == (Fast ? 133 : 176))
                    Bombs(aim, Fast ? 4 : 3);
                break;
            case 4:
                if (t == 0)
                {
                    for (int i = 0; i < (Fast ? 4 : 3); i++)
                        Fire<GlitchPaddleBall>(NPC.Center - Center,
                            (0.59f + i * 1.63f).ToRotationVector2() * (Fast ? 25 : 21));
                    for (int i = 1; i <= (Fast ? 9 : 7); i++)
                        Fire<GlitchCoin>(new(-1500, Math.Clamp(aim.Y, -570, 570)), variant: i);
                }
                break;
            case 5:
                if (t == 0)
                    Ghosts(Fast ? 4 : 2);
                if (t % (Fast ? 80 : 120) == 12)
                {
                    Bees(Fast ? 2 : 1);
                    for (int i = 0; i < (Fast ? 3 : 2); i++)
                        Fire<GlitchFly>(new(-960 + i * 960, -715), variant: i);
                }
                if (t % (Fast ? 92 : 130) == 38)
                    Bombs(aim, Fast ? 3 : 2);
                break;
        }
    }

    private void Bees(int rows)
    {
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < rows; i++)
            Fire<GlitchBee>(new(side * 1470, -620 + 920 * i / (rows == 1 ? 1 : rows - 1)), variant: i);
    }

    private void Ghosts(int count)
    {
        for (int i = 0; i < count; i++)
            Fire<GlitchGhost>(new((i % 2 == 0 ? -1 : 1) * 1224, (i < 2 ? -1 : 1) * 576), variant: i);
    }

    private void Bombs(Vector2 aim, int count)
    {
        Vector2 node = new(MathF.Round(aim.X / 160) * 160, MathF.Round(aim.Y / 160) * 160);
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = i switch
            {
                1 => new(node.X > 0 ? -480 : 480, -160),
                2 => new(160, node.Y > 0 ? -480 : 480),
                3 => new(node.X > 0 ? -800 : 800, 320),
                _ => Vector2.Zero
            };
            Fire<GlitchBomb>(Vector2.Clamp(node + offset, new(-1440, -640), new(1440, 640)), variant: i);
        }
    }

    private static readonly string[] Names =
    [
        "ERR_1UP_COIN", "M1SS1NG_N0", "NULL_FLY.exe", "BEE_OVERFLOW", "ARCADE_#404", "BSOD_X_X",
        "C0RRUPT_R0M", "0xDEAD_SKULL", "TETR0_ERR", "INSERT_???", "GL!TCH_K!NG", "BAD_CRC",
        "SNAKE.OVR", "DROP_TABLE?", "GHOST_0x04", "B0MB_FUSE", "P1XEL_FAULT", "GAME_0VER?",
        "INVADER.SYS", "NO_SIGNAL", "ERR_BARREL", "P0NG_0xFF", "STACK_FULL", "BOOT_FAIL",
        "SPR1TE_NAN", "ROM_0x00", "BUG_X99", "FATAL_1UP", "RETRY_Y/N", "SAVE_LOST",
        "RAM_RUSH", "BAD_SECTOR", "COIN_JAM", "NULL_KING"
    ];

    private void ChangeName()
    {
        int index = (visualTick / 6 * 17) % (Names.Length + 3);
        NPC.GivenName = index switch
        {
            0 => GlitchCurseSystem.Text("AliasKing", "GLITCH [0x??]", "乱码王 [0x??]"),
            1 => GlitchCurseSystem.Text("AliasBlock", "BAD_0x7F", "坏块_0x7F"),
            2 => GlitchCurseSystem.Text("AliasBroken", "???[CORRUPT]", "???[已损坏]"),
            _ => Names[index - 3]
        };
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        int interval = Attack == 5 ? 2 : Enraged ? 3 : 5;
        if (++NPC.frameCounter >= interval)
        {
            NPC.frameCounter = 0;
            int jump = 1 + (visualTick * 13 + visualTick / 17) % 15;
            NPC.frame.Y = (NPC.frame.Y / frameHeight + jump) % 16 * frameHeight;
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D body = TextureAssets.Npc[Type].Value;
        Texture2D glow = ModContent.Request<Texture2D>(Texture + "_Glow").Value;
        Rectangle frame = new(0, NPC.frame.Y, 64, 64);
        Vector2 pos = NPC.Center - screenPos, pivot = new(32);
        if (NPC.frameCounter < 2)
            for (int side = -1; side <= 1; side += 2)
            {
                Color tint = side < 0 ? Color.Cyan : Color.HotPink;
                Vector2 shift = new(side * (8 - (float)NPC.frameCounter * 3), 0);
                batch.Draw(body, pos + shift, frame, tint * 0.24f, 0, pivot, NPC.scale, SpriteEffects.None, 0);
                batch.Draw(TextureAssets.MagicPixel.Value, pos + shift * 3 + new Vector2(0, side * (visualTick % 39 - 19)),
                    new Rectangle(0, 0, 1, 1), tint * 0.48f, 0, Vector2.Zero, new Vector2(14, 2), SpriteEffects.None, 0);
            }
        batch.Draw(body, pos, frame, Color.White, 0, pivot, NPC.scale, SpriteEffects.None, 0);
        batch.Draw(glow, pos, frame, Color.White * 0.8f, 0, pivot, NPC.scale, SpriteEffects.None, 0);
        return false;
    }
}
