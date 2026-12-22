using System;
using FracturedRefrain.Content.NPCs.Bosses.Orbit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles;

public sealed class OrbitalSnipe : SatelliteBeam
{
    private const int Lock = 51, Fire = Lock + 33, FireEnd = Fire + 18, End = FireEnd + 15;
    protected override int Width => 60;
    protected override Vector2 Start => Projectile.Center - Projectile.velocity * Reach;
    protected override bool Eligible(Player player) => player.Center.Y > SkySatellite.EngagementY;
    private int soundStage;

    public override void AI()
    {
        int source = (int)Projectile.ai[0];
        int target = (int)Projectile.ai[1];
        bool sourceAlive = (uint)source < Main.maxNPCs && Main.npc[source].active &&
            Main.npc[source].ModNPC is SkySatellite;
        if (Age >= End || (uint)target >= Main.maxPlayers || (Age < Fire && (!sourceAlive || !HasAlivePlayer())))
        {
            Projectile.Kill();
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && Age < Fire &&
            Main.player[target].Center.Y <= SkySatellite.EngagementY)
        {
            Projectile.Kill();
            return;
        }

        if (Age < Lock)
        {
            Player player = Main.player[target];
            if (player.active && !player.dead && !player.ghost)
                Projectile.Center = Vector2.Lerp(Projectile.Center, player.Center, 0.45f);
        }
        Projectile.ai[2]++;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (Age == Lock || Age == Fire)
                Projectile.netUpdate = true;
        }
        if (Age is 1 or Fire && sourceAlive && Main.npc[source].ModNPC is SkySatellite gunship)
            gunship.AimOrbital(Projectile.Center);
        CheckHits(Age >= Fire && Age < FireEnd);

        if (Main.netMode != NetmodeID.Server && Age < FireEnd)
        {
            int stage = Age >= Fire ? 3 : Age >= Lock ? 2 : 1;
            if (stage > soundStage)
            {
                soundStage = stage;
                if (stage is 1 or 3 && sourceAlive && Main.npc[source].ModNPC is SkySatellite satellite)
                    satellite.FlashSniper();
                SoundEngine.PlaySound(stage == 3 ? SoundID.Item122 : SoundID.MaxMana, Projectile.Center);
            }
        }
    }

    private static bool HasAlivePlayer()
    {
        foreach (Player player in Main.ActivePlayers)
            if (!player.dead && !player.ghost)
                return true;
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Age >= FireEnd)
            return false;

        if (Age < Fire)
        {
            bool locked = Age >= Lock;
            float pulse = locked ? 0.75f + 0.25f * MathF.Cos(Age * 0.8f) : 0.55f;
            Beam(Width, Color.Red * (locked ? 0.22f : 0.12f));
            Beam(locked ? 16 + (Fire - Age) * 1.2f : 12, Color.Red * (pulse * 0.4f));
            Beam(locked ? 8 : 4, Color.Red * (locked ? 1 : 0.8f));
            if (locked)
                Beam(4, Color.White * pulse);
            Texture2D sight = TextureAssets.Projectile[Type].Value;
            Main.spriteBatch.Draw(sight, Projectile.Center - Main.screenPosition, null,
                locked ? Color.White : Color.OrangeRed, locked ? 0 : Age * 0.03f,
                sight.Size() / 2, locked ? 0.8f : 1f, SpriteEffects.None, 0);
        }
        else
        {
            Beam(Width * 2, Color.Red * 0.35f);
            Beam(Width, Color.Crimson);
            Beam(Width * 0.55f, Color.White);
        }
        return false;
    }
}
