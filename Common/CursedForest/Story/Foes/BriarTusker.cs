using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class BriarTusker : ForestFoe
{
    private const int Rush = 42, Winded = 76, Recover = 141;
    private bool Scraping => Age is > 0 and < Rush;
    protected override bool Striking => Age is >= Rush and < Winded;
    protected override bool Exhausted => Age >= Winded;
    protected override int Frames => 9;
    protected override int Pose => Scraping ? 2 + Tick / 5 % 2 : Striking ? 4 + Tick / 4 % 4 :
        Exhausted ? 8 : Math.Abs(NPC.velocity.X) > 1 ? 4 + Tick / 8 % 4 : Tick / 15 % 2;

    public override void SetDefaults()
    {
        Configure(78, 46, 8, 1750, 62);
        NPC.noGravity = NPC.noTileCollide = false;
        NPC.defense = 46;
        NPC.HitSound = SoundID.NPCHit4;
    }

    // Keep the run on the dry stretch between two pools, even if someone baits
    // the boar from the other bank. The player can jump across its lowered head.
    private float Stop => Home.X + Aim * (Home.X < Root * 16 ? 16 : 27) * 16;

    protected override void Act()
    {
        float offset = Home.X - NPC.Center.X;
        if (Age == 0 && Math.Abs(offset) < 12 && NPC.collideY && Watch(480) is { } player &&
            Math.Abs(player.Center.Y - NPC.Center.Y) < 108)
            Begin(player.Center.X < NPC.Center.X ? -1 : 1);

        if (Striking && ((Stop - NPC.Center.X) * Aim <= 0 || NPC.collideX))
        {
            NPC.ai[2] = Winded;
            if (Authority)
                NPC.netUpdate = true;
        }

        if (Age >= Recover)
            Rest();

        if (Age != 0)
            NPC.spriteDirection = (int)Aim;
        else if (Math.Abs(offset) > 2)
            NPC.spriteDirection = Math.Sign(offset);

        NPC.velocity.X = Striking ? Aim * 14 : Age == 0 ? Math.Clamp(offset, -3.5f, 3.5f) : 0;
        if (NPC.velocity.X != 0)
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);

        if (Main.netMode == NetmodeID.Server)
            return;
        if (Scraping || Striking)
        {
            if (Age % 3 == 0)
                Dust.NewDustDirect(NPC.Bottom - new Vector2(22, 6), 44, 4, DustID.WoodFurniture, -Aim * 3, -2);
            Lighting.AddLight(NPC.Center + Vector2.UnitX * Aim * 28, .78f, .2f, .09f);
        }
        if (Age == 10)
            SoundEngine.PlaySound(SoundID.Zombie14 with { Volume = .55f, Pitch = -.45f }, NPC.Center);
        if (Age == Rush)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .6f }, NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Scraping && Main.netMode != NetmodeID.Server)
        {
            Vector2 start = NPC.Center - screenPos;
            Vector2 end = new(Stop - screenPos.X, Floor * 16 - 24 - screenPos.Y);
            ForestInk.Guide(spriteBatch, start, end, Sap, Age / (float)Rush);
        }
        return true;
    }
}
