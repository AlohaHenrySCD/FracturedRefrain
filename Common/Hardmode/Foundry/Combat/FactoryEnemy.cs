using System;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public abstract class FactoryEnemy : ModNPC
{
    public override string LocalizationCategory => "FoundryCombat.NPCs";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Combat/{Name}";
    protected virtual float DrawScale => 1f;
    protected virtual bool FacingLeft => NPC.direction < 0;
    protected virtual bool WindingUp => false;
    protected static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected ref float Timer => ref NPC.ai[0];
    protected bool Confused => NPC.ai[3] < 0;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => !Confused;
    protected float Pace => NPC.ai[3] >= 2 ? 1.35f : 1;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    protected void Configure(int life, int damage, int width, int height, bool flying = false)
    {
        NPC.width = width;
        NPC.height = height;
        NPC.lifeMax = life;
        NPC.damage = damage;
        NPC.defense = 18;
        NPC.aiStyle = -1;
        NPC.knockBackResist = .37f;
        NPC.value = Item.buyPrice(silver: this is FoundryForeman ? 90 : 18);
        NPC.noGravity = NPC.noTileCollide = flying;
        NPC.lavaImmune = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public sealed override void AI()
    {
        if (Authority)
        {
            Player closest = null;
            float distance = 1000 * 1000;
            foreach (Player p in Main.ActivePlayers)
            {
                if (!FoundryPopulation.Inside(p) || p.DistanceSQ(NPC.Center) >= distance) continue;
                closest = p;
                distance = p.DistanceSQ(NPC.Center);
            }
            if (closest == null || !FoundryWorld.Bounds.Contains(NPC.Center.ToTileCoordinates()) ||
                FurnaceTrial.Active)
            {
                ChiefEngineer.Despawn(NPC);
                return;
            }
            if (NPC.target != closest.whoAmI)
            {
                NPC.target = closest.whoAmI;
                NPC.netUpdate = true;
            }
        }
        if ((uint)NPC.target >= Main.maxPlayers) return;
        Player target = Main.player[NPC.target];
        NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
        if (Confused)
        {
            NPC.ai[3] += 2;
            NPC.direction *= -1;
            NPC.velocity.X = NPC.direction * 2;
            if (NPC.noGravity) NPC.velocity.Y = 0;
            return;
        }
        Act(target);
        if (Pace > 1) NPC.ai[3] -= 2;
    }

    protected abstract void Act(Player target);

    protected void Walk(float speed)
    {
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, NPC.direction * speed * Pace, .12f);
        if (NPC.collideY && NPC.collideX) NPC.velocity.Y = -6f;
    }

    protected void Fly(Vector2 point, float speed)
    {
        Vector2 delta = point - NPC.Center;
        Vector2 goal = delta.SafeNormalize(Vector2.Zero) * Math.Min(delta.Length() * .1f, speed * Pace);
        NPC.velocity = Vector2.Lerp(NPC.velocity, goal, .18f);
    }

    protected virtual void Warning(Vector2 screen) { }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var body = TextureAssets.Npc[Type].Value;
        Vector2 center = NPC.noGravity ? NPC.Center : NPC.Bottom - Vector2.UnitY * (body.Height * DrawScale / 2f);
        SpriteEffects flip = FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Color tint = Pace > 1 ? Color.Gold : Color.Lerp(drawColor, Color.White, .5f);
        spriteBatch.Draw(body, center - screenPos, null, tint, NPC.rotation, body.Size() / 2, DrawScale, flip, 0);
        if (WindingUp)
        {
            Color glow = new Color(255, 158, 60, 0) * (.45f + .2f * MathF.Sin(Timer * .3f));
            spriteBatch.Draw(body, center - screenPos, null, glow, NPC.rotation, body.Size() / 2, DrawScale, flip, 0);
        }
        if (Confused) ShiftSigns.Ring(NPC.Center - screenPos, 26, Color.Violet);
        else Warning(screenPos);
        return false;
    }

    private sealed class AfterMech : IItemDropRuleCondition
    {
        public bool CanDrop(DropAttemptInfo info) => NPC.downedMechBossAny;
        public bool CanShowItemDropInUI() => true;
        public string GetConditionDescription() => Condition.DownedMechBossAny.Description.Value;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        bool foreman = this is FoundryForeman;
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<EmberAsh>(), 1, foreman ? 6 : 2, foreman ? 10 : 4));
        npcLoot.Add(ItemDropRule.ByCondition(new AfterMech(), ModContent.ItemType<LivingMagma>(),
            foreman ? 1 : 2, foreman ? 3 : 1, foreman ? 5 : 2));
        npcLoot.Add(ItemDropRule.ByCondition(new AfterMech(), ModContent.ItemType<InfernalSteel>(),
            foreman ? 1 : 3, foreman ? 3 : 1, foreman ? 6 : 2));
        if (foreman || this is IronDemon or ScrapReclaimer)
            npcLoot.Add(ItemDropRule.ByCondition(new AfterMech(), ModContent.ItemType<DemonIchor>(),
                foreman ? 1 : 4, 1, foreman ? 2 : 1));
        npcLoot.Add(ItemDropRule.Common(ItemID.GoldCoin, foreman ? 1 : 8, 1, foreman ? 3 : 1));
        npcLoot.Add(ItemDropRule.Common(ItemID.GreaterHealingPotion, foreman ? 1 : 4, 1, 3));
        npcLoot.Add(ItemDropRule.Common(ItemID.EndurancePotion, foreman ? 3 : 20));
    }

    // ai[3] low bit marks summoned workers and split slimes. Signed higher bits count rally (+) or confusion (-).
    public override bool PreKill() => ((int)NPC.ai[3] & 1) == 0;

    public override void OnKill()
    {
        if (Authority)
            Projectile.NewProjectile(NPC.GetSource_Death(), NPC.Center, Vector2.Zero,
                ModContent.ProjectileType<LooseScrap>(), 0, 0, Main.myPlayer);
    }
}

public sealed class FurnaceWorker : FactoryEnemy
{
    protected override bool WindingUp => Timer is > 0 and < 54;
    public override void SetDefaults() => Configure(170, 30, 28, 42);

    protected override void Act(Player target)
    {
        if (Timer == 0 && Authority && NPC.WithinRange(target.Center, 180))
        {
            Timer = 1;
            NPC.ai[1] = NPC.direction;
            NPC.netUpdate = true;
        }
        if (Timer == 0) Walk(3.2f);
        else
        {
            NPC.direction = (int)NPC.ai[1];
            NPC.velocity.X = Timer is >= 36 and < 54 ? NPC.direction * 11 * Pace : 0;
            if (++Timer > 76) Timer = 0;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        // This hook runs only on the victim's client. Vanilla controls replicate the resulting velocity.
        if (Main.netMode != NetmodeID.Server && target.whoAmI == Main.myPlayer && !target.noKnockback &&
            Timer is >= 36 and <= 54)
            target.velocity = new Vector2(NPC.ai[1] * 7, -10);
    }

    protected override void Warning(Vector2 screen)
    {
        Vector2 at = NPC.Center - screen + Vector2.UnitX * NPC.direction * 16;
        if (Timer is > 0 and < 36)
        {
            Vector2 end = at + Vector2.UnitX * NPC.direction * 198 * Pace;
            ShiftSigns.Line(at, end, Color.OrangeRed, 3);
            ShiftSigns.Ring(end, 15, Color.Gold);
        }
    }
}

public sealed class RunawayPress : FactoryEnemy
{
    public override void SetDefaults()
    {
        Configure(185, 45, 44, 34, true);
        NPC.knockBackResist = 0;
    }

    private bool Jammed => Timer < 0 && NPC.ai[1] == 0;

    private float Landing(Player target)
    {
        Point tile = target.Bottom.ToTileCoordinates();
        for (int y = tile.Y; y < FoundryWorld.Bounds.Bottom; ++y)
            if (WorldGen.SolidTile(tile.X, y)) return y * 16 - NPC.height / 2f;
        return target.Center.Y;
    }
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => !Confused && Timer is >= 100 and < 112;
    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Jammed) modifiers.FinalDamage *= 2;
    }

    protected override void Act(Player target)
    {
        if (Timer < 0)
        {
            ++Timer;
            NPC.velocity = Vector2.Zero;
            return;
        }
        ++Timer;
        if (Timer < 44)
        {
            Fly(target.Center - Vector2.UnitY * 138, 10);
            return;
        }
        if (Timer == 44 && Authority)
        {
            NPC.ai[1] = target.Center.X;
            NPC.ai[2] = Landing(target);
            NPC.netUpdate = true;
        }
        if (Timer < 100)
        {
            if (NPC.ai[1] > 0) Fly(new Vector2(NPC.ai[1], NPC.ai[2] - 144), 14);
        }
        else
        {
            // OnHitPlayer runs on the victim. Track contact on the server across the whole descent.
            NPC.velocity = Timer < 112 ? Vector2.UnitY * ((NPC.ai[2] - NPC.Center.Y) / (112 - Timer)) : Vector2.Zero;
            if (!Authority) return;
            if (Timer == 100) NPC.ai[1] = 0;
            foreach (Player p in Main.ActivePlayers)
                if (FoundryPopulation.Inside(p) && NPC.Hitbox.Intersects(p.Hitbox)) NPC.ai[1] = 1;
            if (Timer >= 112)
            {
                Timer = -FoundryCombatRules.Recovery(NPC.ai[1] != 0);
                NPC.netUpdate = true;
            }
        }
    }

    protected override void Warning(Vector2 screen)
    {
        if (Jammed) ShiftSigns.Ring(NPC.Center - screen, 28, Color.LimeGreen);
        if (Timer is < 44 or >= 100 || NPC.ai[1] <= 0) return;
        Vector2 target = new Vector2(NPC.ai[1], NPC.ai[2]) - screen;
        ShiftSigns.Line(target - Vector2.UnitY * 144, target, Color.OrangeRed);
        ShiftSigns.Ring(target, 24, Color.Gold);
    }
}

public sealed class IronPorter : FactoryEnemy
{
    public override void SetDefaults() => Configure(145, 28, 28, 42);
    protected override void Act(Player target)
    {
        if (Timer <= 0 && Authority)
        {
            Timer = 100;
            NPC.ai[1] = NPC.direction;
            NPC.netUpdate = true;
        }
        --Timer;
        if (NPC.ai[1] != 0) NPC.direction = (int)NPC.ai[1];
        if (NPC.ai[2] > 1) --NPC.ai[2];
        Walk(NPC.ai[2] == 0 ? 3.6f : 1.8f);
    }

    protected override void Warning(Vector2 screen)
    {
        if (NPC.ai[2] > 1)
            ShiftSigns.Ring(NPC.Center - screen, (22 - NPC.ai[2]) * 12, Color.OrangeRed);
        // The molten opening is centered at (18, 8) on the bottom-aligned 44x44 porter.
        if (NPC.ai[2] == 0)
            ShiftSigns.Ring(NPC.Bottom - screen + new Vector2(FacingLeft ? 4 : -4, -36), 12, Color.OrangeRed);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        int facing = Confused ? NPC.direction : (int)NPC.ai[1];
        if (!Authority || !FoundryCombatRules.TankHit(facing, hit.HitDirection, NPC.ai[2] != 0)) return;
        NPC.ai[2] = 21;
        NPC.netUpdate = true;
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other == NPC || other.life <= 0 || other.ModNPC is not FactoryEnemy ||
                !NPC.WithinRange(other.Center, 240)) continue;
            other.AddBuff(BuffID.OnFire3, 240);
            other.SimpleStrikeNPC(180, other.Center.X < NPC.Center.X ? -1 : 1);
        }
    }

    public override void OnKill()
    {
        base.OnKill();
        if (!Authority || NPC.ai[2] != 0) return;
        for (int i = -2; i <= 2; ++i)
            Projectile.NewProjectile(NPC.GetSource_Death(), NPC.Center, new Vector2(i * 2.4f, -6 + Math.Abs(i)),
                ModContent.ProjectileType<SpilledIron>(), FoundryCombatRules.Spill, 0, Main.myPlayer);
    }
}

public sealed class SlagSlime : FactoryEnemy
{
    public override void SetDefaults() => Configure(145, 29, 36, 26);

    protected override void Act(Player target)
    {
        if (!NPC.collideY) return;
        NPC.velocity.X *= .8f;
        if (++Timer == 1 && Authority)
        {
            NPC.ai[1] = NPC.direction;
            NPC.ai[2] = NPC.ai[2] == 0 ? 1 : 0;
            NPC.netUpdate = true;
        }
        if (Timer < 32) return;
        Timer = 0;
        NPC.velocity = new Vector2(NPC.ai[1] * (NPC.ai[2] == 1 ? 7 : 4) * Pace, NPC.ai[2] == 1 ? -5 : -8);
        if (Authority) NPC.netUpdate = true;
    }

    protected override bool WindingUp => Timer > 0;
    protected override void Warning(Vector2 screen)
    {
        if (Timer <= 0) return;
        Vector2 launch = new(NPC.ai[1] * (NPC.ai[2] == 1 ? 7 : 4) * Pace, NPC.ai[2] == 1 ? -5 : -8);
        ShiftSigns.Line(NPC.Center - screen, NPC.Center - screen + launch * 10, Color.Orange, 4);
    }

    public override void OnKill()
    {
        base.OnKill();
        if (!Authority) return;
        for (int side = -1; side <= 1; side += 2)
        {
            int slot = NPC.NewNPC(NPC.GetSource_Death(), (int)NPC.Center.X, (int)NPC.Bottom.Y,
                ModContent.NPCType<SlagDroplet>(), ai3: 1);
            if (slot >= Main.maxNPCs) break;
            Main.npc[slot].velocity = new Vector2(side * 3, -4);
            Main.npc[slot].netUpdate = true;
        }
    }
}

public sealed class SlagDroplet : FactoryEnemy
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Foundry/Combat/SlagSlime";
    protected override float DrawScale => .5f;
    public override void SetDefaults() => Configure(38, 18, 18, 14);
    protected override void Act(Player target) => Walk(3.5f);
    public override void ModifyNPCLoot(NPCLoot npcLoot) { }
    public override bool PreKill() => false;
}
