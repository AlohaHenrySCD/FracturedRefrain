using System;
using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.Orbit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class OrbitalSnipe : ModProjectile
{
    private const int Lock = 51, Fire = Lock + 33, FireEnd = Fire + 18, End = FireEnd + 15;
    private const int Reach = 4096, Width = 60;
    private readonly byte[] hits = new byte[(Main.maxPlayers + 7) / 8];
    private int Age => (int)Projectile.ai[2];
    private Vector2 Extent => Projectile.velocity * Reach;

    private int soundStage;
    private bool pendingHit;
    private bool confirmedThisTick;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = Reach;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = End + 10;
    }

    // Native position and velocity sync the lock point and unit direction.
    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer) => writer.Write(hits);

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        bool previous = Hit(Main.myPlayer);
        reader.BaseStream.ReadExactly(hits);
        pendingHit |= !previous && Hit(Main.myPlayer);
    }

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

        confirmedThisTick = pendingHit;
        pendingHit = false;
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
            if (Age >= Fire && Age < FireEnd)
            {
                foreach (Player player in Main.ActivePlayers)
                {
                    int id = player.whoAmI;
                    if (player.dead || player.ghost || player.Center.Y <= SkySatellite.EngagementY || Hit(id) || !Intersects(player.Hitbox))
                        continue;
                    hits[id / 8] |= (byte)(1 << (id % 8));
                    if (id == Main.myPlayer)
                        confirmedThisTick = true;
                    Projectile.netUpdate = true;
                }
            }
        }

        if (Main.netMode != NetmodeID.Server && Age < FireEnd)
        {
            int stage = Age >= Fire ? 3 : Age >= Lock ? 2 : 1;
            if (stage > soundStage)
            {
                soundStage = stage;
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

    private bool Hit(int id) => (hits[id / 8] & (1 << (id % 8))) != 0;

    private bool Intersects(Rectangle box)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(),
            Projectile.Center - Extent, Projectile.Center + Extent, Width, ref distance);
    }

    // Terraria applies hostile projectile damage on the victim's machine.
    public override bool? CanDamage() => confirmedThisTick ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        confirmedThisTick && targetHitbox == Main.LocalPlayer.Hitbox;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Age >= FireEnd)
            return false;

        void Beam(float width, Color color)
        {
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, Projectile.Center - Main.screenPosition,
                new Rectangle(0, 0, 1, 1), color, Projectile.velocity.ToRotation(), new Vector2(0.5f),
                new Vector2(Reach * 2, width), SpriteEffects.None, 0);
        }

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
