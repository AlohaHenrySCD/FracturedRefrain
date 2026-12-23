using System;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class IronDemon : FactoryEnemy
{
    private bool AimLocked => Timer >= 85 && NPC.ai[1] > 0;
    protected override bool FacingLeft => AimLocked ? NPC.ai[1] < NPC.Center.X : base.FacingLeft;
    public override void SetDefaults() => Configure(175, 27, 44, 42, true);

    protected override void Act(Player target)
    {
        if (++Timer < 85)
        {
            Fly(target.Center - new Vector2(NPC.direction * 230, 76), 5.4f);
            return;
        }
        NPC.velocity = Vector2.Zero;
        if (Authority && Timer == 85)
        {
            NPC.ai[1] = target.Center.X;
            NPC.ai[2] = target.Center.Y;
            NPC.netUpdate = true;
        }
        if (Timer < 130) return;
        if (Authority)
        {
            Vector2 aim = new(NPC.ai[1], NPC.ai[2]);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, (aim - NPC.Center).SafeNormalize(Vector2.UnitY) * 10,
                ModContent.ProjectileType<CastSpear>(), 18, 0, Main.myPlayer);
        }
        Timer = 0;
    }

    protected override void Warning(Vector2 screen)
    {
        if (AimLocked)
            ShiftSigns.Dots(NPC.Center - screen, new Vector2(NPC.ai[1], NPC.ai[2]) - screen, Color.Gold);
    }
}

public sealed class ScrapReclaimer : FactoryEnemy
{
    public override void SetDefaults() => Configure(205, 31, 36, 36);

    protected override void Act(Player target)
    {
        Walk(NPC.ai[1] > 0 ? 4.1f : 1.8f);
        NPC.rotation += NPC.velocity.X / 18;
        if (NPC.ai[1] > 0) --NPC.ai[1];
        if (!Authority || ++Timer < 10) return;
        Timer = 0;
        foreach (Projectile scrap in Main.ActiveProjectiles)
        {
            if (scrap.ModProjectile is not LooseScrap || !NPC.WithinRange(scrap.Center, 360)) continue;
            if (NPC.WithinRange(scrap.Center, 36))
            {
                scrap.Kill();
                NPC.life = Math.Min(NPC.lifeMax, NPC.life + NPC.lifeMax / 6);
                NPC.ai[1] = 150;
                NPC.netUpdate = true;
                continue;
            }
            scrap.velocity = scrap.DirectionTo(NPC.Center) * 6;
            scrap.netUpdate = true;
        }
    }

    protected override void Warning(Vector2 screen)
    {
        if (NPC.ai[1] > 0) ShiftSigns.Ring(NPC.Center - screen, 22, Color.Gold);
    }
}

public sealed class FoundryForeman : FactoryEnemy
{
    public override void SetDefaults()
    {
        Configure(470, 36, 34, 46);
        NPC.defense = 26;
        NPC.knockBackResist = .16f;
    }

    protected override void Act(Player target)
    {
        Walk(Timer >= 300 ? 0 : 2.1f);
        if (++Timer < 360) return;
        Timer = 0;
        if (!Authority) return;
        if (FoundryPopulation.Count() < 6 && NPC.ai[1] < 3)
        {
            ++NPC.ai[1];
            FoundryPopulation.Spawn(target, ModContent.NPCType<FurnaceWorker>(), NPC);
        }
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other.ModNPC is not FactoryEnemy || other == NPC || !NPC.WithinRange(other.Center, 480)) continue;
            other.ai[3] = 2 * 240 + ((int)other.ai[3] & 1);
            other.netUpdate = true;
        }
        NPC.netUpdate = true;
    }

    protected override bool WindingUp => Timer >= 300;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        base.ModifyNPCLoot(npcLoot);
        npcLoot.Add(ItemDropRule.Common(ModContent.Find<ModItem>("FracturedRefrain/ForemanHorn").Type));
    }
}

public abstract class FoundryDebris : ModProjectile
{
    public override string LocalizationCategory => "FoundryCombat.Projectiles";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Combat/{Name}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.timeLeft = 120;
        Projectile.hostile = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var image = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(image, Projectile.Center - Main.screenPosition, null, Color.White,
            Projectile.rotation, image.Size() * .5f, 1f, SpriteEffects.None);
        return false;
    }
}

public sealed class CastSpear : FoundryDebris
{
    public override void AI() => Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
}

public sealed class SpilledIron : FoundryDebris
{
    public override bool? CanDamage() => Projectile.ai[0] < 16 ? false : null;
    public override void AI()
    {
        ++Projectile.ai[0];
        Projectile.velocity.Y += .26f;
        Projectile.rotation += .15f;
    }
}

public sealed class LooseScrap : FoundryDebris
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.timeLeft = 450;
        Projectile.tileCollide = false;
        Projectile.netImportant = true;
        Projectile.hostile = false;
    }

    public override bool? CanDamage() => false;
    public override void AI()
    {
        Projectile.rotation += .06f;
        Projectile.velocity *= .96f;
    }
}
