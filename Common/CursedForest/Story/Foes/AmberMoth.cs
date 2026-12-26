using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

// Moths leave their perch to light the next few steps for a nearby traveler.
public sealed class AmberMoth : ForestFoe
{
    public override string LocalizationCategory => "ForestStory.NPCs";
    protected override bool Cursed => false;
    protected override int Frames => 6;
    protected override int Pose => Tick / 4 % 6;

    public override void SetDefaults()
    {
        Configure(32, 28, 20);
        NPC.noTileCollide = false;
    }

    protected override void Act()
    {
        if (Authority && Age % 20 == 0)
            Watch(420);
        if (Age == 0)
            NPC.ai[2] = 1;

        float phase = Age * .047f;
        Vector2 goal = Home + new Vector2(MathF.Cos(phase * .4f) * 92, MathF.Sin(phase) * 32);
        if (NPC.HasValidTarget && Main.player[NPC.target] is { } player &&
            player.WithinRange(Home, 380) && Collision.CanHitLine(NPC.position, NPC.width, NPC.height,
                player.position, player.width, player.height))
        {
            goal = player.Top + new Vector2(player.direction * 78 + MathF.Cos(phase) * 32, -38 + MathF.Sin(phase * 2) * 22);
        }
        Vector2 delta = goal - NPC.Center;
        NPC.velocity = Vector2.Lerp(NPC.velocity, delta.SafeNormalize(Vector2.Zero) * Math.Min(delta.Length() * .1f, 8), .13f);
        NPC.rotation = NPC.velocity.X * .06f;

        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(NPC.Center, 1f, .62f, .17f);
        if (Age % 8 == 0)
            Dust.NewDustPerfect(NPC.Bottom, DustID.TintableDustLighted, Vector2.UnitY * .6f, 0,
                new Color(255, 193, 80), .9f).noGravity = true;
    }
}
