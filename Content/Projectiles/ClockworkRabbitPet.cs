using System;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class ClockworkRabbitPet : ModProjectile
{
    private const int Stride = 20;
    private const int PauseTicks = 30;
    private const int StepTicks = 14;
    private const int MaxPairs = 4;
    private const int PawOffset = 3;
    private const int PairRadius = PawOffset + 2; // Include the outline of each 5 px paw.
    private int runDirection;
    private int printCount;
    private int stillTicks;
    private Vector2? lastFoot;
    private float nextPrintX;

    private enum Pose { Sit, Crouch, Leap, Doze }
    private const int DozeTicks = 240;
    private static Asset<Texture2D> windingKey;
    private int idleTicks;

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        Main.projFrames[Type] = Main.projFrames[ProjectileID.Bunny];
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            windingKey = ModContent.Request<Texture2D>(Texture + "_Key");
    }

    public override void Unload() => windingKey = null;

    public override void SetDefaults()
    {
        Projectile.CloneDefaults(ProjectileID.Bunny);
        AIType = ProjectileID.Bunny;
    }

    public override bool? CanDamage() => false;

    public override bool PreAI()
    {
        // Sample the previous collision result. Bunny AI adds gravity even when standing still.
        if (Main.netMode != NetmodeID.Server)
        {
            TrackAshSteps();
            bool resting = Projectile.tileCollide && Projectile.frame != 7 &&
                Projectile.velocity.Y == 0 && Math.Abs(Projectile.velocity.X) <= 0.8f;
            idleTicks = resting ? Math.Min(DozeTicks, idleTicks + 1) : 0;
        }
        return true;
    }

    private static bool DryAsh(float x, int row)
    {
        int column = (int)(x / 16);
        if (!WorldGen.InWorld(column, row, 1))
            return false;
        Tile floor = Main.tile[column, row];
        return floor.HasUnactuatedTile && floor.TileType == TileID.Ash && !floor.IsHalfBlock &&
            floor.Slope == 0 && Main.tile[column, row - 1].LiquidAmount == 0 &&
            !WorldGen.SolidTile(column, row - 1);
    }

    private void ClearSteps()
    {
        lastFoot = null;
        runDirection = printCount = stillTicks = 0;
    }

    private float PrintX(int index) => nextPrintX - (index + 1) * runDirection * Stride;

    private void TrackAshSteps()
    {
        Vector2 foot = Projectile.Bottom;
        int row = (int)((foot.Y + 2) / 16);
        if (row < Main.UnderworldLayer || !Projectile.tileCollide || Projectile.frame == 7 ||
            foot.Y > row * 16 || !ShatteredFirmamentSystem.InMainWorld ||
            !DryAsh(foot.X, row) || NPC.AnyNPCs(NPCID.WallofFlesh))
        {
            ClearSteps();
            return;
        }

        foot.Y = row * 16;
        if (lastFoot is not Vector2 previous || previous.Y != foot.Y ||
            Math.Abs(foot.X - previous.X) > 16 || !DryAsh(nextPrintX, row))
        {
            ClearSteps();
            nextPrintX = foot.X;
        }
        else if (Math.Abs(foot.X - previous.X) > 0.8f)
        {
            int direction = Math.Sign(foot.X - previous.X);
            if (stillTicks >= PauseTicks || direction != runDirection)
            {
                printCount = 0;
                nextPrintX = previous.X;
                runDirection = direction;
            }
            stillTicks = 0;
            // Reveal each pair a stride behind the rabbit so it stays visible when it stops.
            if ((foot.X - nextPrintX) * runDirection >= Stride)
            {
                printCount = Math.Min(printCount + 1, MaxPairs);
                nextPrintX += runDirection * Stride;
            }
        }
        else if (printCount > 0 && ++stillTicks == PauseTicks + StepTicks)
        {
            printCount--;
            nextPrintX -= runDirection * Stride;
            stillTicks = PauseTicks;
        }
        // Check both outer pixels of every pair, including the one just added.
        for (int i = 0; i < printCount; i++)
        {
            float x = PrintX(i);
            if (!DryAsh(x - PairRadius, row) || !DryAsh(x + PairRadius, row))
            {
                ClearSteps();
                return;
            }
        }
        lastFoot = foot;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || !owner.HasBuff<ClockworkRabbitPetBuff>())
        {
            Projectile.timeLeft = 1;
            if (Main.netMode != NetmodeID.Server)
                ClearSteps();
        }
        else
            Projectile.timeLeft = 2;
    }

    // Bunny AI uses frames 0..6 for a stride and 7 for flying. Leave those
    // indices intact for the next AI tick and map them only when rendering.
    private Pose CurrentPose
    {
        get
        {
            if (!Projectile.tileCollide || Projectile.frame == 7 || Math.Abs(Projectile.velocity.Y) > 0.5f)
                return Pose.Leap;
            if (Math.Abs(Projectile.velocity.X) > 0.8f)
                return Projectile.frame is >= 2 and <= 5 ? Pose.Leap : Pose.Crouch;
            return idleTicks >= DozeTicks ? Pose.Doze : Pose.Sit;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        float turn = 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5);
        if (printCount > 0 && lastFoot is Vector2 foot)
        {
            float pulse = stillTicks < PauseTicks ? 0f :
                MathF.Sin(MathHelper.Pi * (stillTicks - PauseTicks + 1) / (StepTicks + 1));
            turn -= pulse * 0.8f;
            for (int i = 0; i < printCount; i++)
            {
                Vector2 at = new Vector2(PrintX(i), foot.Y) - Main.screenPosition;
                Color color = Color.Lerp(new Color(173, 128, 92), new Color(255, 226, 151),
                    i == 0 ? pulse : 0f);
                DrawPaw(at + new Vector2(-PawOffset, 1), color);
                DrawPaw(at + new Vector2(PawOffset, 2), color);
            }
        }
        Pose pose = CurrentPose;
        bool right = Projectile.direction > 0;
        Vector2 feet = Projectile.Bottom + new Vector2(0, Projectile.gfxOffY) - Main.screenPosition;
        Vector2 socket = pose switch
        {
            Pose.Crouch => new(10, -18),
            Pose.Leap => new(12, -20),
            Pose.Doze => new(8, -16),
            _ => new(6, -14)
        };
        if (right)
            socket.X = -socket.X;
        Texture2D key = windingKey.Value;
        float angle = (right ? -1 : 1) * (0.94f + turn);
        Main.EntitySpriteDraw(key, feet + socket, null, lightColor, angle,
            new Vector2(key.Width / 2f, key.Height - 2), 1f, SpriteEffects.None);
        Texture2D body = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(body, feet, new Rectangle(0, 56 * (int)pose, 56, 56), lightColor, 0,
            new Vector2(28, 54), 1f, right ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        return false;
    }

    private static void DrawPaw(Vector2 at, Color color)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        int x = (int)at.X, y = (int)at.Y;
        Rectangle source = new(0, 0, 1, 1);
        Main.spriteBatch.Draw(pixel, new Rectangle(x - 2, y - 2, 5, 5), source, new Color(49, 32, 33, 210));
        Main.spriteBatch.Draw(pixel, new Rectangle(x - 1, y, 3, 2), source, color);
        Main.spriteBatch.Draw(pixel, new Rectangle(x - 1, y - 2, 1, 1), source, color);
        Main.spriteBatch.Draw(pixel, new Rectangle(x + 1, y - 2, 1, 1), source, color);
    }
}
