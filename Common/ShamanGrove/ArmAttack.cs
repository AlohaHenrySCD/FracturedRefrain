using System;
using System.IO;
using FracturedRefrain.Content.NPCs.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

internal abstract class ArmAttack : ModProjectile
{
    public override string LocalizationCategory => "ShamanGrove";
    protected int Side => (int)Projectile.ai[1];
    protected CursedZombieArm Summoner
    {
        get
        {
            int index = (int)Projectile.ai[0];
            if ((uint)index >= Main.maxNPCs || Main.npc[index] is not
                { active: true, life: > 0, ModNPC: CursedZombieArm arm } npc ||
                npc.ai[0] != (int)ArmWeapon.SummoningStaff || Math.Sign(npc.ai[3]) != Side ||
                arm.SpawnId != Projectile.ai[2])
                return null;
            return arm;
        }
    }

    protected void Configure(int size, int duration, bool tiles = true)
    {
        Projectile.width = Projectile.height = size;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.timeLeft = duration;
        Projectile.tileCollide = tiles;
        Projectile.netImportant = true;
    }

    // Orbit, lash extension and mist duration also need the correct age on late joins.
    public override void SendExtraAI(BinaryWriter writer) => writer.Write((ushort)Projectile.timeLeft);
    public override void ReceiveExtraAI(BinaryReader reader) => Projectile.timeLeft = reader.ReadUInt16();

    protected bool OutsideWard(Vector2 point, float radius) =>
        (point.X - Grove.VillageEdge(Side)) * Side > radius;

    // Include visible overhang beyond the damage hitbox.
    protected virtual int WardRadius => Projectile.width / 2;
    private bool InSwamp => Grove.Active && Side is -1 or 1 &&
        Grove.Swamp(Projectile.Center.ToTileCoordinates()) == Side &&
        OutsideWard(Projectile.Center, WardRadius);

    public sealed override bool CanHitPlayer(Player target) => InSwamp && Grove.Swamp(target) == Side;
    internal virtual SpriteEffects Effects => SpriteEffects.None;
    internal virtual float DrawRotation => Projectile.rotation;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Main.spriteBatch.Draw(texture, Projectile.Center - Main.screenPosition, null, lightColor,
            DrawRotation, texture.Size() * .5f, Projectile.scale, Effects, 0);
        return false;
    }

    public sealed override void AI()
    {
        if (!InSwamp || !Advance() ||
            ShouldUpdatePosition() && !OutsideWard(Projectile.Center + Projectile.velocity, WardRadius))
        {
            Projectile.Kill();
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            Trail();
    }

    protected virtual bool Advance() => true;

    protected virtual void Trail()
    {
        Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch, -Projectile.velocity * .18f).noGravity = true;
        Lighting.AddLight(Projectile.Center, .28f, .08f, .45f);
    }
}
