using System;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public abstract class TrialActor : ModNPC
{
    public override string LocalizationCategory => "FoundryCombat.NPCs";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Combat/{Name}";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override bool CheckActive() => false;
    public override bool PreKill() => false;
    public override void SetDefaults()
    {
        NPC.width = NPC.height = 32;
        NPC.lifeMax = 55;
        NPC.defense = 6;
        NPC.damage = 22;
        NPC.aiStyle = -1;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.knockBackResist = NPC.value = NPC.npcSlots = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (!TextureAssets.Npc[Type].IsLoaded) return false;
        var body = TextureAssets.Npc[Type].Value;
        spriteBatch.Draw(body, NPC.Center - screenPos, null, Color.White, NPC.rotation,
            body.Size() * .5f, 1f, SpriteEffects.None, 0);
        return false;
    }
}

public sealed class WeaponBlank : TrialActor
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.friendly = NPC.dontTakeDamage = true;
        NPC.damage = 0;
    }

    public override bool CanBeHitByNPC(NPC attacker) => false;

    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
        NPC.timeLeft = 750;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NPC.ai[2] = Math.Min(FurnaceTrial.Duration, NPC.ai[2] + 1);
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Vector2 center = NPC.Center - screenPos;
        string text = Language.GetTextValue(FurnaceTrial.Prefix + "Count", (int)NPC.ai[1],
            (FurnaceTrial.Duration + 59 - (int)NPC.ai[2]) / 60);
        Utils.DrawBorderString(spriteBatch, text, center - Vector2.UnitY * 80,
            NPC.ai[1] > 2 ? Color.Gold : Color.OrangeRed, .85f, .5f);
    }
}

// Independent of both the blank and TrialHazard cleanup on the winning tick.
public sealed class QuenchWave : ModProjectile
{
    private const int Lifetime = 32;
    public override string LocalizationCategory => "FoundryCombat.Projectiles";
    public override string Texture => "FracturedRefrain/Common/Hardmode/Foundry/Combat/WeaponBlank";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.tileCollide = Projectile.friendly = Projectile.hostile = false;
        Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.timeLeft = Lifetime;
    }

    public override bool? CanDamage() => false;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 center = Projectile.Center - Main.screenPosition;
        int pulse = Lifetime - Projectile.timeLeft;
        ShiftSigns.Ring(center, 32 + pulse * 48, Color.White);
        ShiftSigns.Ring(center, 26 + pulse * 43, Color.Gold);
        return false;
    }
}

public sealed class QuenchValve : TrialActor
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/ForgeArms/OverclockCore";
    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.lifeMax = 80;
        NPC.damage = 0;
        NPC.width = NPC.height = 42;
    }

    public override void AI()
    {
        NPC.timeLeft = 750;
        NPC.velocity = Vector2.Zero;
        if (++NPC.ai[1] >= 300 && Main.netMode != NetmodeID.MultiplayerClient)
            ChiefEngineer.Despawn(NPC);
    }

    public override bool PreKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) FurnaceTrial.Quench(this);
        return false;
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Vector2 at = NPC.Center - screenPos;
        ShiftSigns.Ring(at, 25 + 4 * MathF.Sin(NPC.ai[1] * .2f), Color.Gold);
        Utils.DrawBorderString(spriteBatch, Language.GetTextValue(FurnaceTrial.Prefix + "Valve"),
            at - Vector2.UnitY * 54, Color.Gold, .8f, .5f);
    }
}

public sealed class StrayGear : TrialActor
{
    private const int Windup = FoundryCombatRules.Windup, Travel = FoundryCombatRules.Travel, Fuse = FoundryCombatRules.Fuse;
    private int Kind => (int)NPC.ai[1];
    private Vector2 Offset(float progress)
    {
        float x = NPC.ai[2] * (1 - progress);
        if (Kind == 2) x += Math.Sign(NPC.ai[2]) * progress * 64;
        float y = Kind == 1 ? -88 * Math.Abs(MathF.Sin(progress * MathHelper.TwoPi)) : 0;
        return new Vector2(x, y);
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => NPC.ai[3] > Windup && Kind != 2;

    public override void AI()
    {
        NPC.timeLeft = 750;
        int slot = (int)NPC.ai[0];
        if ((uint)slot >= Main.maxNPCs || Main.npc[slot] is not { active: true, ModNPC: WeaponBlank } core)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) ChiefEngineer.Despawn(NPC);
            return;
        }
        float age = ++NPC.ai[3];
        float progress = MathHelper.Clamp((age - Windup) / Travel, 0, 1);
        NPC.velocity = core.Center + Offset(progress) - NPC.Center;
        NPC.rotation += Math.Sign(NPC.ai[2]) * (age <= Windup ? .08f : .32f);
        if (Main.netMode == NetmodeID.MultiplayerClient || age < FoundryCombatRules.GearImpact(Kind)) return;
        if (Kind == 2)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero,
                ModContent.ProjectileType<SlagBlast>(), FoundryCombatRules.Blast, 0, Main.myPlayer);
        core.ai[1] = Math.Max(0, core.ai[1] - 1);
        core.netUpdate = true;
        ChiefEngineer.Despawn(NPC);
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Vector2 at = NPC.Center - screenPos;
        if (NPC.ai[3] <= Windup)
        {
            Vector2 goal = at - Offset(0);
            for (int i = 0; i < 24; i++)
                ShiftSigns.Line(goal + Offset(i / 24f), goal + Offset((i + 1) / 24f),
                    Kind == 1 ? Color.Cyan : Color.OrangeRed);
        }
        if (Kind != 2) return;
        ShiftSigns.Ring(at, 20, Color.OrangeRed);
        if (NPC.ai[3] < Windup + Travel) return;
        ShiftSigns.Ring(at, SlagBlast.Radius, Color.OrangeRed);
        ShiftSigns.Ring(at, SlagBlast.Radius * MathHelper.Clamp((Windup + Travel + Fuse - NPC.ai[3]) / Fuse, 0, 1), Color.White);
    }
}

public abstract class TrialHazard : ModProjectile
{
    public override string LocalizationCategory => "FoundryCombat.Projectiles";
    protected abstract int Size { get; }
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Combat/{Name}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.tileCollide = false;
        Projectile.hostile = Projectile.netImportant = Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 100;
    }

    public override bool? CanDamage() => Projectile.ai[0] <= 0 ? false : null;
    public override void AI()
    {
        float age = ++Projectile.ai[0];
        if (age > 0) Projectile.velocity.Y = 16;
        if (age >= 18) Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center - Main.screenPosition;
        if (Projectile.ai[0] <= 0)
        {
            Color color = Projectile.ai[0] < -20 ? Color.Gold : Color.OrangeRed;
            Vector2 side = Vector2.UnitX * Size * .5f;
            Vector2 drop = Vector2.UnitY * (17 * 16);
            ShiftSigns.Line(at - side, at - side + drop, color);
            ShiftSigns.Line(at + side, at + side + drop, color);
        }
        var image = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(image, at, null, Color.White, 0, image.Size() * .5f, 1f, SpriteEffects.None);
        return false;
    }
}

public sealed class TrialHammer : TrialHazard
{
    protected override int Size => 80;
}

public sealed class TrialPour : TrialHazard
{
    protected override int Size => 28;
}

public sealed class SlagBlast : TrialHazard
{
    internal const int Radius = 92;
    protected override int Size => Radius * 2;
    public override string Texture => "FracturedRefrain/Common/Hardmode/Foundry/Combat/StrayGear";
    public override void AI()
    {
        if (++Projectile.ai[0] > 10) Projectile.Kill();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Projectile.WithinRange(Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight()), Radius);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        ShiftSigns.Ring(Projectile.Center - Main.screenPosition, Radius, Color.OrangeRed);
        ShiftSigns.Ring(Projectile.Center - Main.screenPosition, Radius * Projectile.ai[0] / 10, Color.Gold);
        return false;
    }
}
