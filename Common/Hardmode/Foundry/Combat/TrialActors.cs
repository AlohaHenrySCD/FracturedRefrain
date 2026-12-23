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
        FoundryStation.DrawIcon(spriteBatch, FurnaceTrial.Weapon((int)NPC.ai[0]), center - Vector2.UnitY * 38, 34);
        string text = Language.GetTextValue(FurnaceTrial.Prefix + "Count", (int)NPC.ai[1],
            (FurnaceTrial.Duration + 59 - (int)NPC.ai[2]) / 60);
        Utils.DrawBorderString(spriteBatch, text, center - Vector2.UnitY * 80,
            NPC.ai[1] > 2 ? Color.Gold : Color.OrangeRed, .85f, .5f);
    }
}

public sealed class StrayGear : TrialActor
{
    public override void AI()
    {
        NPC.timeLeft = 750;
        int slot = (int)NPC.ai[0];
        if ((uint)slot >= Main.maxNPCs || Main.npc[slot] is not { active: true, ModNPC: WeaponBlank } core)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) ChiefEngineer.Despawn(NPC);
            return;
        }
        NPC.velocity = (core.Center - NPC.Center).SafeNormalize(Vector2.Zero) * NPC.ai[1];
        NPC.rotation += Math.Sign(NPC.velocity.X) * .13f;
        if (Main.netMode == NetmodeID.MultiplayerClient || !NPC.WithinRange(core.Center, 26)) return;
        --core.ai[1];
        core.netUpdate = true;
        ChiefEngineer.Despawn(NPC);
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
        if (age > 0) Projectile.velocity.Y = 13;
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
            Vector2 drop = Vector2.UnitY * (17 * 13);
            ShiftSigns.Dots(at - side, at - side + drop, color);
            ShiftSigns.Dots(at + side, at + side + drop, color);
        }
        var image = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(image, at, null, Color.White, 0, image.Size() * .5f, 1f, SpriteEffects.None);
        return false;
    }
}

public sealed class TrialHammer : TrialHazard
{
    protected override int Size => 66;
}

public sealed class TrialPour : TrialHazard
{
    protected override int Size => 24;
}
