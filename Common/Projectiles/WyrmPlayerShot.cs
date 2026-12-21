using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Projectiles;

public abstract class WyrmPlayerShot : ModProjectile
{
    protected Player Owner => Main.player[Projectile.owner];
    protected bool Local => Projectile.owner == Main.myPlayer && Main.netMode != NetmodeID.Server;
    internal virtual int MarkSoul => -1;
    internal virtual bool Derived => false;

    protected void Defaults(int size, int duration, DamageClass damageClass, int cooldown)
    {
        Projectile.width = Projectile.height = size;
        Projectile.timeLeft = duration;
        Projectile.friendly = Projectile.ignoreWater = Projectile.usesLocalNPCImmunity = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.localNPCHitCooldown = cooldown;
        Projectile.DamageType = damageClass;
    }

    protected NPC Nearest(Vector2 at, float range, int skip = -1, int previous = -1)
    {
        NPC best = null;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.whoAmI == skip || n.whoAmI == previous || !n.CanBeChasedBy(Projectile) || !n.WithinRange(at, range))
                continue;
            range = n.Distance(at);
            best = n;
        }
        return best;
    }

    // Prefer the assigned target and skip victims already pierced by this shot.
    protected void Home(float speed, float turn, float range, int preferred = -1)
    {
        bool Available(NPC n) => n.active && Projectile.localNPCImmunity[n.whoAmI] == 0 &&
            n.CanBeChasedBy(Projectile) && n.WithinRange(Projectile.Center, range);
        NPC target = (uint)preferred < Main.maxNPCs ? Main.npc[preferred] : null;
        if (target == null || !Available(target))
        {
            target = null;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!Available(n))
                    continue;
                range = n.Distance(Projectile.Center);
                target = n;
            }
        }
        if (target == null)
            return;

        Vector2 delta = target.Center - Projectile.Center;
        Vector2 aim = delta + target.velocity * MathHelper.Clamp(delta.Length() / speed - 1, 0, 5);
        Vector2 desired = aim.SafeNormalize(Vector2.UnitX) * speed;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, turn);
    }

    protected void Glow(int soul)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Color color = WyrmArt.Soul(soul);
        Lighting.AddLight(Projectile.Center, color.ToVector3() * .5f);
        Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * .07f,
            60, color, 1.15f).noGravity = true;
    }

    protected void MaintainUseTime(int frames)
    {
        if (Owner.itemAnimation < frames)
            Owner.itemAnimation = frames;
        if (Owner.itemTime < frames)
            Owner.SetItemTime(frames);
    }

    protected void Hold(Vector2 direction)
    {
        Owner.ChangeDir(direction.X < 0 ? -1 : 1);
        Owner.heldProj = Projectile.whoAmI;
        MaintainUseTime(2);
        if (Main.netMode != NetmodeID.Server)
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                direction.ToRotation() - MathHelper.PiOver2);
    }

    protected void DrawItem(Vector2 at, float angle, Vector2 pivot, float scale = 1)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Main.instance.LoadItem(Owner.HeldItem.type);
        Texture2D tex = TextureAssets.Item[Owner.HeldItem.type].Value;
        Main.EntitySpriteDraw(tex, at - Main.screenPosition, null, Color.White,
            angle, tex.Size() * pivot, scale, SpriteEffects.None);
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;
}
