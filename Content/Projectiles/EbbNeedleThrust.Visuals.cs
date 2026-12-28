using System;
using FracturedRefrain.Common.Hardmode;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class EbbNeedleThrust
{
    private const float Length = FullReach + 28f;
    private static readonly Color Brine = new(36, 188, 209);
    private static readonly Color Foam = new(183, 253, 246);
    private static readonly Color Brass = new(255, 177, 60);
    private int thrustCooldown, returnCooldown;
    private float frontArm;

    private void PoseAndSound()
    {
        // The forward palm guides the shaft. The rear elbow folds as the
        // grip crosses the shoulder, then straightens behind the front hand.
        float drive = Math.Clamp((reach - 210f) / (FullReach - 210f), 0f, 1f);
        float arm = Axis.ToRotation() * Owner.gravDir - MathHelper.PiOver2;
        frontArm = arm + Owner.direction * MathHelper.Lerp(.19f, -.12f, drive);
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArm);
        var stretch = drive < .25f ? Player.CompositeArmStretchAmount.Full : Player.CompositeArmStretchAmount.Quarter;
        Owner.SetCompositeArmBack(true, stretch, arm + Owner.direction * MathHelper.Lerp(2.96f, .24f, drive));

        // Keep the old audio cadence on a sustained flurry.
        if (thrustCooldown > 0)
            thrustCooldown--;
        if (returnCooldown > 0)
            returnCooldown--;
        if (Frame is >= StrikeFrame and < ReturnFrame && thrustCooldown == 0)
        {
            thrustCooldown = 12;
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = .12f, Volume = .35f }, Projectile.Center);
        }
        if (Ready && Frame == ReturnFrame && returnCooldown == 0)
        {
            returnCooldown = 12;
            SoundEngine.PlaySound(SoundID.Item21 with { Pitch = .08f, Volume = .30f }, Projectile.Center);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || (uint)Projectile.owner >= Main.maxPlayers ||
            !Owner.active || Owner.HeldItem.ModItem is not Items.Weapons.EbbNeedle ||
            Owner.heldProj != Projectile.whoAmI || maxReach <= 0f)
            return false;

        Texture2D sprite = TextureAssets.Projectile[Type].Value;
        if (Striking)
            DrawSideTips(sprite);
        if (reach <= 0f)
            return false;

        Vector2 hand = Owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArm);
        if (Owner.gravDir < 0)
            hand.Y = Owner.Bottom.Y + Owner.position.Y - hand.Y;
        hand.Y += Owner.gfxOffY;
        Vector2 point = Projectile.Center + Axis * reach;
        // Keep the butt from sticking out an entire spear length behind the
        // player when braced against a wall. Crop the obstructed blade.
        float clipped = Math.Max(0f, 210f - reach);
        Vector2 axis = (point + Axis * clipped - hand).SafeNormalize(Axis);
        Vector2 normal = new Vector2(-axis.Y, axis.X) * Owner.direction * Owner.gravDir;
        Vector2 butt = point - axis * (Length - clipped);
        float scale = Length / sprite.Width;
        Rectangle source = sprite.Bounds;
        source.Width -= (int)MathF.Ceiling(clipped / scale);
        Main.EntitySpriteDraw(sprite, butt - Main.screenPosition, source, Color.Lerp(lightColor, Color.White, .24f),
            axis.ToRotation(), new Vector2(0, sprite.Height / 2f), scale,
            Owner.direction * Owner.gravDir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);

        // Offsets on the 288 px sprite follow the brass sleeve and quartz.
        Vector2 crystal = butt + axis * (183f * scale);
        if (source.Width > 191)
            WeaponLight.Glow(crystal, 26f, Brine, Ready ? .51f : .18f);

        if (clipped == 0 && Frame is >= StrikeFrame and <= LastHitFrame)
            Wake(point, axis, normal);

        Vector2 curlAxis = axis * ((Length - clipped) / 252f);
        if (Ready)
        {
            // The cue must remain visible between the moving whitecaps.
            float beat = .5f + .5f * MathF.Cos((Frame - ReturnFrame) * .93f);
            if (source.Width > 191)
            {
                WeaponLight.Glow(crystal, 66f, Brine, .46f);
                WeaponLight.Star(crystal, 46f + 25f * beat, Foam, .64f + .34f * beat, Frame * .14f);
            }
            if (source.Width > 162)
            {
                Vector2 band = butt + axis * (157f * scale);
                WeaponLight.Glow(band, 45f, Brass, .36f);
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 mark = band + axis * (i * 5.5f);
                    float height = (i == 0 ? 19f : 13f) + 3f * beat;
                    WeaponLight.Streak(mark - normal * height, mark + normal * 2, 7f, Brass, .96f);
                    WeaponLight.Streak(mark + normal * height, mark - normal * 2, 7f, Brass, .96f);
                }
            }
            Curl(butt, curlAxis, normal, (Frame - ReturnFrame + 1f) / (Duration - ReturnFrame + 1));
        }
        if (Projectile.ai[1] == 2)
            Curl(butt, curlAxis, normal, (Frame - Projectile.ai[2] + 1f) / 7f);
        return false;
    }

    private void DrawSideTips(Texture2D sprite)
    {
        // Only the tip and a thin wake, with alternating highlights. A clipped
        // side thrust ends at its own obstacle even if the middle is clear.
        Rectangle blade = new(sprite.Width - 64, 0, 64, sprite.Height);
        Vector2 pivot = new(blade.Width, blade.Height / 2f);
        SpriteEffects flip = Owner.direction * Owner.gravDir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        for (int i = 0; i < rays.Length; i++)
        {
            if (i == SideCount)
                continue;
            var (axis, length) = rays[i];
            if (length <= 18f)
                continue;
            Vector2 point = Projectile.Center + axis * length;
            bool bright = ((i + Frame) & 1) == 0;
            float fade = (bright ? .46f : .25f) * (Frame < ReturnFrame ? 1f : .74f);
            float trail = Math.Min(length - 18f, bright ? 180f : 120f);
            WeaponLight.Streak(point - axis * trail, point, 9f, Brine, fade);
            float scale = Math.Min(.95f, trail / blade.Width);
            Main.EntitySpriteDraw(sprite, point - Main.screenPosition, blade, Foam * fade, axis.ToRotation(),
                pivot, scale, flip);
            WeaponLight.Star(point, bright ? 20f : 12f, Foam, fade, axis.ToRotation());
        }
    }

    // The even core joins adjacent samples of the curve. Reserve the bright
    // end of the meteor texture for the white foam that rides above it.
    private static void Stroke(Vector2 from, Vector2 to, float width, Color color, float intensity)
    {
        Vector2 span = to - from;
        if (color == Brine)
            WeaponLight.Beam(from - span * .075f, to + span * .075f, width * 1.13f, color, intensity * .92f);
        else
            WeaponLight.Streak(from - span * 1.48f, to + span * .42f, width, color, intensity * .72f);
    }

    private void Wake(Vector2 point, Vector2 axis, Vector2 normal)
    {
        float age = Frame - StrikeFrame;
        float fade = 1f - age * .2f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outward = normal * side;
            float span = (side < 0 ? 194f : 150f) + age * 2f;
            float spread = Width / 2 + age * 1.65f;
            Vector2 last = point;
            for (int i = 1; i <= 7; i++)
            {
                float t = i / 7f;
                Vector2 pos = point - axis * (span * t) +
                    outward * (spread * MathF.Sin(t * 2.54f) + 3f * t);
                Stroke(pos, last, 18f - t * 10f, Brine, fade * (1f - t * .57f));
                if (i <= 5)
                    Stroke(pos + outward * 2f, last + outward * 2f, 5f, Foam, fade * .68f);
                last = pos;
            }
            Vector2 spray = point - axis * (span * .58f + age * 4f) + outward * (spread + 6f);
            WeaponLight.Streak(spray + axis * 21f - outward * 6f, spray, 8f, Foam, fade * .88f);
            WeaponLight.Star(spray - axis * 8f + outward * 3f, 18f, Foam, fade);
        }
        if (Frame < ReturnFrame)
        {
            WeaponLight.Glow(point, 64f, Brine, .53f);
            WeaponLight.Star(point, Frame == StrikeFrame ? 52f : 34f, Foam, .8f, axis.ToRotation() + .24f);
        }
    }

    private static void Curl(Vector2 butt, Vector2 axis, Vector2 normal, float t)
    {
        // Two staggered whitecaps curl back over the shaft as the tide recedes.
        for (int side = -1; side <= 1; side += 2)
        {
            float u = t + (side < 0 ? .06f : -.04f);
            if (u <= 0f || u >= 1f)
                continue;
            float arc = MathF.Sin(u * MathHelper.Pi);
            float fade = Math.Min(1f, arc * 2.8f);
            Vector2 outward = normal * side;
            Vector2 basePoint = butt + axis * (152f - 112f * u);
            Vector2 last = basePoint + axis * 49f + outward * 5f;
            for (int i = 1; i <= 9; i++)
            {
                float a = i * .48f;
                float radius = 31f - i * 2.55f;
                Vector2 pos = basePoint + axis * (radius * MathF.Cos(a)) +
                    outward * (12f + arc * 5f + radius * .52f * MathF.Sin(a));
                Stroke(last, pos, 18f - i, Brine, fade * .82f);
                Stroke(last + outward * 2f, pos + outward * 2f, 6f, Foam, fade * .82f);
                if (i is 3 or 5 or 8)
                {
                    Vector2 drop = pos - axis * (7f * arc) + outward * (i == 5 ? 10f : 6f);
                    WeaponLight.Star(drop, i == 5 ? 24f : 15f, Foam, fade);
                }
                last = pos;
            }
        }
    }
}
