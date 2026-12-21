using System;
using System.IO;
using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingLinkBeam : WyrmHazard
{
    private const float Width = 18;
    private Vector2 span;
    private byte slot;
    private int Wait => (int)Projectile.ai[0];
    protected override int Duration => Wait + (int)Projectile.ai[1];
    protected override bool Stationary => true;
    protected override bool Dangerous => Age >= Wait;
    private Vector2 End => Projectile.Center + span.RotatedBy(Math.Max(0, Age - Wait) * Projectile.ai[2]);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void OnSpawn(IEntitySource source)
    {
        base.OnSpawn(source);
        span = Projectile.velocity;
        Projectile.velocity = Vector2.Zero;
        slot = source is EntitySource_Parent { Entity: NPC { ModNPC: UndyingWyrmBase d } } ? (byte)d.Slot : (byte)2;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.WriteVector2(span);
        writer.Write(slot);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        span = reader.ReadVector2();
        slot = reader.ReadByte();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        return Dangerous && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, End, Width, ref distance);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color color = WyrmArt.Soul(slot);
        Vector2 a = Projectile.Center, b = End;
        if (!Dangerous)
        {
            WyrmArt.Dashes(Main.spriteBatch, a, b, Color.Lerp(color, Color.White, .25f), 2 + 2 * Age / (float)Wait);
            if (Projectile.ai[2] != 0)
                WyrmArt.Dashes(Main.spriteBatch, a, a + span.RotatedBy(Projectile.ai[2] * 24), color * .35f, 2);
        }
        else
        {
            WyrmArt.Line(Main.spriteBatch, a, b, color, Width);
            WyrmArt.Line(Main.spriteBatch, a, b, Color.White, Width * .35f);
        }
        return false;
    }
}
