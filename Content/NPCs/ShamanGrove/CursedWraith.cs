using System;
using System.IO;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Projectiles.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.ShamanGrove;

internal sealed class CursedWraith : SwampEnemy
{
    private const int Warn = 46, Strike = Warn + 18, Cycle = 124;
    // Stop near the locked target instead of driving the mist deep underground.
    private int RushTicks => Element == 0 ?
        Math.Clamp((int)MathF.Round(Vector2.Distance(first, second) / 13.5f), 3, 26) : 26;
    private int Recover => Strike + RushTicks;
    private int Element => (int)NPC.ai[0];
    private int Tick => (int)NPC.ai[1];
    private Vector2 first, second;
    private Vector2 Direction => (first - NPC.Center).SafeNormalize(Vector2.UnitX);

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 4;

    public override void SetDefaults()
    {
        NPC.width = 30;
        NPC.height = 36;
        NPC.aiStyle = -1;
        NPC.noTileCollide = NPC.noGravity = true;
        NPC.lifeMax = 1050;
        NPC.defense = 34;
        NPC.damage = 46;
        NPC.knockBackResist = .24f;
        NPC.value = Item.buyPrice(silver: 9);
        NPC.HitSound = SoundID.NPCHit36;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override void OnSpawn(IEntitySource source)
    {
        base.OnSpawn(source);
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.ai[0] = Main.rand.Next(4);
            Sync();
        }
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(first);
        writer.WriteVector2(second);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        first = reader.ReadVector2();
        second = reader.ReadVector2();
    }

    private Vector2 OutsideWard(Vector2 point)
    {
        int edge = Grove.VillageEdge(Side);
        point.X = edge + Side * Math.Max(6 * 16 + NPC.width / 2 + 1, (point.X - edge) * Side);
        return point;
    }

    private void Lock(Player target, int turn)
    {
        first = target.Center;
        second = Element == 0 ? NPC.Center : first;
        if (Element == 2)
            first += target.velocity * 22;
        if (Element == 3)
        {
            Vector2 toward = Direction;
            Vector2 center = NPC.Center + toward * Math.Min(220, NPC.Distance(first));
            Vector2 offset = toward * 96 + toward.RotatedBy(MathHelper.PiOver2) * (turn * 76);
            first = OutsideWard(center + offset);
            second = OutsideWard(center - offset);
        }
        NPC.ai[2] = Direction.ToRotation();
        Sync();
    }

    protected override void Hunt(Player target)
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!authority && Tick == Warn - 1)
        {
            NPC.velocity = Vector2.Zero;
            return; // Wait for the synchronized path.
        }
        NPC.ai[1]++;
        int turn = (NPC.whoAmI & 1) == 0 ? 1 : -1;
        Vector2 delta = target.Center - NPC.Center;
        if (Tick < Warn)
        {
            Vector2 approach = (delta - new Vector2(0, 104)).SafeNormalize(Vector2.UnitX);
            NPC.velocity = Vector2.Lerp(NPC.velocity, approach.RotatedBy(.33 * turn) * 8, .085f);
            return;
        }
        if (Tick < Strike)
        {
            NPC.velocity = Vector2.Zero;
            if (Tick == Warn && authority)
                Lock(target, turn);
            return;
        }
        if (Tick < Recover)
        {
            int age = Tick - Strike;
            Vector2 aim = NPC.ai[2].ToRotationVector2();
            if (age == 0)
                Sync();
            switch (Element)
            {
                case 0:
                    NPC.velocity = aim * MathHelper.Lerp(8, 19, age / (RushTicks - 1f));
                    break;
                case 1:
                    if (age == 0)
                        NPC.velocity = aim * Math.Min(18, NPC.Distance(first) / 12f);
                    if (age == 12)
                    {
                        NPC.velocity *= .12f;
                        for (int sign = -1; sign <= 1; sign += 2)
                            Fire<WraithBolt>(new Vector2(sign * 2.8f, -.65f));
                        Sync();
                    }
                    break;
                case 2:
                    NPC.velocity = Vector2.Zero;
                    if (age is 0 or 16)
                    {
                        Vector2 shot = age == 0 ? aim : (second - NPC.Center).SafeNormalize(aim);
                        for (int i = -1; i <= 1; i++)
                            Fire<WraithBolt>(shot.RotatedBy(.21f * i) * 9);
                        Sync();
                    }
                    break;
                case 3:
                    Vector2 point = age < 13 ? first : second;
                    NPC.velocity = (point - NPC.Center) / (13 - age % 13);
                    if (age == 13)
                        Sync();
                    break;
            }
            return;
        }
        if (Tick == Recover)
        {
            if (Element == 0)
                Fire<FrostMist>(Vector2.Zero);
            NPC.velocity *= .36f;
            Sync();
        }
        NPC.velocity = Vector2.Lerp(NPC.velocity.RotatedBy(turn * .058), delta.SafeNormalize(Vector2.UnitX) * 6, .055f);
        if (Tick >= Cycle)
        {
            NPC.ai[1] = 0;
            Sync();
        }
    }

    private void Fire<T>(Vector2 velocity) where T : ModProjectile
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Projectile.GetNextSlot() < Main.maxProjectiles)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                ModContent.ProjectileType<T>(), WraithBolt.RawDamage, 0, Main.myPlayer, Element, Side);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo) => WraithElement.Inflict(target, Element);

    protected override void Visuals()
    {
        NPC.rotation = NPC.velocity.X * .025f;
        WraithElement.Trail(NPC.Center, NPC.velocity, Element, Tick >= Strike && Tick < Recover ? 5 : 3);
        if (Tick is >= Warn and < Strike)
        {
            Vector2 radius = (Tick * .4f).ToRotationVector2() * (Strike - Tick + 5);
            for (int sign = -1; sign <= 1; sign += 2)
                Dust.NewDustPerfect(NPC.Center + radius * sign, DustID.RainbowTorch,
                    -radius * sign * .12f, 0, WraithElement.Tint(Element), 1.5f).noGravity = true;
        }
        if (Tick == Warn)
            SoundEngine.PlaySound(SoundID.Item8 with { Volume = .55f, Pitch = -.38f }, NPC.Center);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color tint = WraithElement.Tint(Element);
        if (Tick is >= Warn and < Strike && Element == 3)
        {
            void Segment(Vector2 start, Vector2 end)
            {
                Vector2 line = end - start;
                batch.Draw(TextureAssets.MagicPixel.Value, start - screenPos, new Rectangle(0, 0, 1, 1),
                    tint * .8f, line.ToRotation(), new Vector2(0, .5f), new Vector2(line.Length(), 2), SpriteEffects.None, 0);
                batch.Draw(TextureAssets.MagicPixel.Value, end - screenPos, new Rectangle(0, 0, 1, 1),
                    tint, MathHelper.PiOver4, new Vector2(.5f), 7, SpriteEffects.None, 0);
            }
            Segment(NPC.Center, first);
            Segment(first, second);
        }
        batch.Draw(TextureAssets.Npc[Type].Value, NPC.Center + new Vector2(0, NPC.gfxOffY) - screenPos,
            NPC.frame, drawColor.MultiplyRGB(tint), NPC.rotation, new Vector2(32, 28), NPC.scale * .86f,
            NPC.spriteDirection > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        return false;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode != NetmodeID.Server)
            NPC.frame.Y = frameHeight * ((int)(++NPC.frameCounter / 6) % 4);
    }
}
