using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestShade : ForestFoe
{
    private const int Release = 50;
    private bool Charging => Age is > 0 and < Release;
    protected override int Frames => 6;
    protected override int Pose => Charging ? 4 + Tick / 5 % 2 : Tick / 9 % 4;
    public override string LocalizationCategory => "ForestStory.NPCs";

    public override void SetDefaults() => Configure(44, 54, 17, 1150, 46);

    protected override void Act()
    {
        if (Age == 0 && Watch(530) is { } target &&
            Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1))
        {
            Begin((target.Center - NPC.Center).ToRotation());
            NPC.velocity = Vector2.Zero;
        }

        if (Age == Release && Authority)
        {
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Aim.ToRotationVector2() * RainSpine.Speed,
                ModContent.ProjectileType<RainSpine>(), 26, 0f, Main.myPlayer);
        }
        if (Age >= 145)
            Rest();

        NPC.spriteDirection = MathF.Cos(Aim) < 0 ? -1 : 1;
        if (!Charging)
        {
            float phase = ++NPC.localAI[0] * .035f;
            Vector2 perch = Home + new Vector2(24 * MathF.Sin(phase), -30 + 12 * MathF.Sin(phase * 2));
            NPC.velocity = (perch - NPC.Center) * .1f;
        }

        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(NPC.Center, Charging ? new Vector3(.8f, .1f, .28f) : new Vector3(.12f, .42f, .54f));
        if (Age == 12)
            SoundEngine.PlaySound(SoundID.Item21 with { Volume = .5f }, NPC.Center);
        if (Age == Release)
            SoundEngine.PlaySound(SoundID.Item17 with { Volume = .6f }, NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Charging && Main.netMode != NetmodeID.Server)
        {
            Vector2 start = NPC.Center - screenPos;
            Vector2 end = start + Aim.ToRotationVector2() * (RainSpine.Speed * RainSpine.Lifetime);
            ForestInk.Guide(spriteBatch, start, end, Sap, Age / (float)Release);
        }
        return true;
    }
}
