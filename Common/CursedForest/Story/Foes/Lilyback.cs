using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed class Lilyback : ForestFoe
{
    protected override bool Cursed => false;
    protected override int Frames => 5;
    protected override int Pose => NPC.velocity.Y < 0 ? 3 : NPC.velocity.Y > 1 ? 4 :
        Tick % 110 < 6 ? 2 : Tick / 16 % 2;

    public override void SetDefaults()
    {
        Configure(30, 20, 10);
        NPC.noGravity = NPC.noTileCollide = false;
    }

    protected override void Act()
    {
        if (Age > 72)
            Rest();
        if (Age == 0 && Authority && (NPC.collideY || NPC.wet))
        {
            float dx = Home.X - NPC.Center.X;
            if (Math.Abs(dx) > 135)
                Begin(Math.Sign(dx));
            else if (Watch(145) is { } visitor)
                Begin(visitor.Center.X < NPC.Center.X ? 1 : -1);
        }
        if (Age == 1)
            NPC.velocity = new Vector2(Aim * 3, -5.6f);
        if (Age > 1 && NPC.collideY)
            NPC.velocity.X = 0;
        if (Age > 0)
            NPC.spriteDirection = (int)Aim;

        if (NPC.wet)
            NPC.velocity.Y = Math.Max(-5.6f, NPC.velocity.Y - .45f);
        if (Age == 2 && Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.SplashWeak with { Volume = .3f }, NPC.Center);
    }
}
