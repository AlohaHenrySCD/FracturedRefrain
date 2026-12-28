using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.Arsenal;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode;

public sealed class WeaponPoses : ModPlayer
{
    public override void TransformDrawData(ref PlayerDrawSet drawInfo)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || Main.mapFullscreen || drawInfo.headOnlyRender ||
            drawInfo.shadow != 0 || !Player.active || Player.dead || Player.frozen ||
            Player.itemAnimation <= 0 || Player.itemAnimationMax <= 0 ||
            (uint)Player.whoAmI >= Main.maxPlayers || Main.player[Player.whoAmI] != Player)
            return;

        // heldItem is a visual clone. The furnace edge and both whips already
        // draw along their projectile paths.
        Item item = drawInfo.heldItem;
        if (item?.ModItem is not (ArsenalWeapon or ForgeWeapon or FrostFork or TidalCompass or SporeChimes or SunseekerNegative) || item.noUseGraphic ||
            item.ModItem is GreatFurnace or ArsenalWhip || item.type != Player.HeldItem.type ||
            !ModVfxAssets.TryGet(TextureAssets.Item[item.type], out Texture2D texture))
            return;

        // Look for a unique full item frame. Leave replaced or duplicated layers alone.
        var layers = drawInfo.DrawDataCache;
        float rotation = drawInfo.rotation + Player.itemRotation;
        if (Item.staff[item.type])
            rotation += MathHelper.PiOver4 * Player.direction * Player.gravDir;
        int index = -1;
        for (int i = 0; i < layers.Count; i++)
        {
            DrawData part = layers[i];
            if (part.texture != texture || part.sourceRect != texture.Bounds || part.effect != drawInfo.itemEffect ||
                MathF.Abs(part.rotation - rotation) > .01f)
                continue;
            if (index >= 0)
                return;
            index = i;
        }
        if (index < 0 || layers[index].color.A == 0 || layers[index].scale.X <= 0)
            return;

        int before = layers.Count;
        var pose = new Pose(layers, index, Player);
        pose.Draw(item.ModItem);
        if (index < drawInfo.projectileDrawPosition)
            drawInfo.projectileDrawPosition += layers.Count - before;
    }

    // All coordinates are local to the final item layer, including mount rotation,
    // gravity, facing, prefix scale and the vanilla hand offset. Nothing persists between draws.
    private struct Pose
    {
        private static readonly Color Cyan = new(63, 210, 239, 0);
        private static readonly Color Gold = new(255, 177, 74, 0);
        private static readonly Color Iron = new(249, 75, 26, 0);
        private static readonly Color Ink = new(112, 104, 226, 0);

        private readonly List<DrawData> layers;
        private int index;
        private DrawData held;
        private readonly Vector2 flip;
        private readonly float age, progress, pulse, opacity;
        private readonly bool alternate;
        private readonly int gunMode;

        public Pose(List<DrawData> layers, int index, Player player)
        {
            this.layers = layers;
            this.index = index;
            held = layers[index];
            flip = new Vector2((held.effect & SpriteEffects.FlipHorizontally) != 0 ? -1 : 1,
                (held.effect & SpriteEffects.FlipVertically) != 0 ? -1 : 1);
            age = Math.Max(0, player.itemAnimationMax - player.itemAnimation);
            progress = age / player.itemAnimationMax;
            pulse = .5f + .5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5f + player.whoAmI + progress * 5f);
            opacity = held.color.A / 255f * Math.Min(1f, player.itemAnimation / 3f);
            alternate = player.altFunctionUse == 2;
            gunMode = player.HeldItem.ModItem is ReverseEngineering ? ReverseEngineering.Mode(player) : 0;
        }

        private float Turn => flip.X * flip.Y;
        private Vector2 Forward => held.rotation.ToRotationVector2() * flip.X;
        private Vector2 Down => Forward.RotatedBy(MathHelper.PiOver2) * Turn;
        private float Scale => held.scale.X;

        // Texture coordinates measured on the unflipped PNG.
        private Vector2 Point(float x, float y)
        {
            Vector2 local = new(flip.X < 0 ? held.texture.Width - x : x, flip.Y < 0 ? held.texture.Height - y : y);
            return held.position + ((local - held.origin) * held.scale).RotatedBy(held.rotation);
        }

        private void Light(Asset<Texture2D> asset, Vector2 at, Color tint, float power,
            float width, float height, float rotation = 0)
        {
            if (power <= .01f || !ModVfxAssets.TryGet(asset, out var texture))
                return;
            Vector2 size = texture.Size();
            layers.Insert(index++, new DrawData(texture, at, null, tint * (power * opacity), rotation,
                size * .5f, new Vector2(width, height) * Scale / size, SpriteEffects.None));
        }

        private void Flare(Vector2 at, Color tint, float power, float size) =>
            Light(ModVfxAssets.BloomCircle, at, tint, power, size, size);

        private void Streak(Vector2 start, Vector2 end, Color tint, float power, float width, bool beam = false)
        {
            Vector2 span = end - start;
            if (span.LengthSquared() < .25f)
                return;
            Light(beam ? ModVfxAssets.EnergyBeam : ModVfxAssets.MeteorStreak, (start + end) * .5f,
                tint, power, span.Length() / Scale, width, span.ToRotation());
        }

        // Insert effects behind the grip, replace its original entry once, then add highlights.
        private void DrawGrip() => layers[index++] = held;

        public void Draw(ModItem weapon)
        {
            switch (weapon)
            {
                case TideChapter or UniversalRoar or ThousandFolio or SiegeBreaker:
                    Swing(weapon);
                    break;
                case HellBell or LeviathanHarpoon or ReverseEngineering or FurnaceBellows:
                    Shoot(weapon);
                    break;
                case PerspectiveLaw or ThousandEyes:
                    Bow(weapon is ThousandEyes);
                    break;
                case PolarFuneral or CornerSun or DungeonRequiem or MaxwellBox or Redaction:
                    Cast(weapon);
                    break;
                case FrostFork or TidalCompass or SporeChimes or SunseekerNegative:
                    Focus(weapon);
                    break;
                case TwinSpirits or AncientSwarm or WarFactory or ObsidianChandelier:
                    Summon(weapon);
                    break;
            }
        }

        private void Swing(ModItem weapon)
        {
            float peak = MathF.Sin(progress * MathHelper.Pi);
            held.position += (Down - Forward) * ((4 - peak * 2) * Scale);
            (Vector2 tip, Color tint) = weapon switch
            {
                TideChapter => (Point(47, 8), Cyan),
                UniversalRoar => (Point(47, 5), Gold),
                ThousandFolio => (Point(46, 3), Ink),
                SiegeBreaker => (Point(36, 17), Gold),
                _ => (Point(32, 6), Iron)
            };
            Vector2 blade = tip - held.position;
            float arc = Math.Min(progress * 3.5f, weapon is ThousandFolio ? 1.42f : 1.12f) * Turn;
            Flare(held.position + blade.RotatedBy(-arc * .6f), tint, peak * .28f, 32 + 18 * progress);

            // The charging hammer is drawn separately.
            if (weapon is not SiegeBreaker && peak > .06f)
            {
                const int copies = 2;
                for (int i = copies; i > 0; i--)
                {
                    DrawData echo = held;
                    echo.rotation -= arc * i * .23f;
                    echo.color = tint * (peak * opacity * .19f / i);
                    layers.Insert(index++, echo);
                }

                Vector2 last = tip;
                for (int i = 1; i <= 9; i++)
                {
                    float t = i / 9f;
                    float radius = weapon switch
                    {
                        TideChapter => 1 + .13f * t * MathF.Sin(t * 8 - progress * 6),
                        UniversalRoar => i % 2 == 0 ? 1.03f : .9f,
                        ThousandFolio => 1 + t * .24f,
                        _ => 1 - t * .1f
                    };
                    Vector2 next = held.position + blade.RotatedBy(-arc * t) * radius;
                    float power = peak * (1 - .85f * t);
                    if (weapon is ThousandFolio)
                    {
                        Vector2 scatter = blade.RotatedBy(-arc * t) * (.08f + .13f * (i % 3));
                        Streak(next - scatter, last + scatter * progress, i % 3 == 0 ? Gold : tint, power * .62f, 6);
                    }
                    else if (weapon is UniversalRoar)
                        Streak(next, last, i % 3 == 0 ? Gold : Cyan, power * .7f, 9, true);
                    else
                    {
                        Streak(next, last, Cyan, power * .52f, 19, true);
                        Streak(next, last + (last - held.position) * (.12f * t), Cyan, power * .65f, 8);
                    }
                    last = next;
                }
            }
            DrawGrip();
            Flare(tip, weapon is ThousandFolio ? Gold : tint, .12f + .53f * peak * peak, 22);
        }

        private void Shoot(ModItem weapon)
        {
            bool intake = alternate && weapon is FurnaceBellows;
            bool recall = alternate && weapon is ReverseEngineering;
            bool both = alternate && weapon is HellBell;
            float elapsed = age - (intake ? 26 : 0);
            float flash = Math.Clamp(1f - elapsed / (both ? 8f : 5f), 0, 1);
            (float y, float pull, float kick, Color tint) = weapon switch
            {
                HellBell => (11f, 15f, both ? 7f : 4.5f, Iron),
                FurnaceBellows => (16f, 15f, intake ? 3f : 1.5f, Iron),
                LeviathanHarpoon => (9f, 15f, 4f, Cyan),
                ReverseEngineering when gunMode == 1 => (7f, 17f, 5.5f, Cyan),
                ReverseEngineering when gunMode == 2 => (7f, 17f, .6f, Ink),
                ReverseEngineering => (7f, 17f, 2f, Gold),
                _ => (7f, 11f, 2.6f, Cyan)
            };

            // The hand is the pivot. Slide the stock into it before tracing the muzzle.
            float recoil = recall || elapsed < 0 ? 0 : kick * MathF.Exp(-elapsed * .22f) * MathF.Cos(elapsed * .18f);
            held.rotation -= Turn * recoil * .032f;
            held.position -= Forward * ((pull + recoil) * Scale);
            Vector2 muzzle = Point(held.texture.Width, y);
            Vector2 aim = Forward * Scale;
            Vector2 normal = Down * Scale;
            if (gunMode == 2 && !recall)
            {
                // The two outboard barrels do the firing. Pulse the controller instead.
                DrawGrip();
                Vector2 relay = Point(17, 9);
                for (int side = -1; side <= 1; side += 2)
                    Streak(relay, relay + normal * (side * (15 - 8 * flash)), Ink, flash * .6f, 7);
                Flare(relay, Cyan, .24f + .4f * flash, 19);
                return;
            }
            if (recall || elapsed < 0)
            {
                DrawGrip();
                for (int side = -1; side <= 1; side += 2)
                    Streak(muzzle + aim * 25 + normal * (side * 9), muzzle, Cyan, .25f + .23f * pulse, 8);
                Flare(muzzle, Cyan, .28f + .12f * pulse, 19);
                return;
            }

            Flare(muzzle + aim * (3 + elapsed), tint, flash * .34f, 40 + elapsed * 2);
            DrawGrip();
            if (gunMode == 1)
            {
                // A pulse travels from the grip along both rails as they reset.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 track = muzzle + normal * (side * (4 + 3 * flash));
                    Streak(track - aim * 29, track, Cyan, .32f + .32f * flash, 6);
                    Flare(track - aim * (29 * (1 - progress)), Cyan, .55f, 12);
                }
            }
            if (flash <= 0)
                return;
            Flare(muzzle, Gold, .74f * flash, 27);
            int spread = both ? 1 : 0;
            for (int i = -spread; i <= spread; i += both ? 2 : 1)
            {
                Vector2 origin = muzzle + normal * (both ? i * 4 : 0);
                Vector2 jet = aim.RotatedBy(i * (both ? .1f : .26f)) * (both ? 38 : 24 - 6 * Math.Abs(i));
                bool main = both || i == 0;
                Streak(origin + jet, origin - aim * 4, main ? tint : Gold, flash * .76f, main ? 15 : 8);
            }
            if (weapon is HellBell or LeviathanHarpoon)
                Light(ModVfxAssets.ShockwaveRing, muzzle + aim * (13 - 10 * flash), tint, flash * .42f,
                    9 + elapsed, (both ? 44 : 29) + elapsed * 3, aim.ToRotation());
        }

        private void Bow(bool eyes)
        {
            Color tint = eyes ? Gold : Cyan;
            float release = Math.Max(0, 1 - age / 8);
            held.position -= Forward * ((9 + release * 3) * Scale);
            Vector2 center = Point(held.texture.Width * .5f, 24);
            Vector2 nock = center - Forward * ((9 + release * 6) * Scale);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 limb = Point(eyes ? 28 : 1, 24 + side * 22);
                Streak(limb, nock, tint, release * .45f, 5, true);
                Flare(limb, tint, .19f + pulse * .16f, 14);
            }
            DrawGrip();
            Streak(nock, center + Forward * ((34 - release * 14) * Scale), tint, release * .7f, 8);
            Flare(center, tint, .17f + .44f * release, 20);
        }

        private void Cast(ModItem weapon)
        {
            // The first voice travels from the pipes behind the player, crossing
            // the grip on the fourth tick. The finale follows with two more groups.
            float elapsed = weapon is DungeonRequiem ? age - 4 : age;
            if (weapon is DungeonRequiem && alternate && elapsed >= 4)
                elapsed -= Math.Min(2, (int)(elapsed / 4)) * 4;
            float release = elapsed < 0 ? 0 : Math.Max(0, 1 - elapsed / 10);
            bool staff = weapon is PolarFuneral or CornerSun;
            held.rotation -= Turn * .085f * release;
            if (!staff)
                held.position -= Forward * ((10 + release * 2) * Scale);
            (Vector2 focus, Color tint, int rays) = weapon switch
            {
                PolarFuneral => (Point(30, 10), Cyan, 3),
                CornerSun => (Point(23, 13), Gold, alternate ? 1 : 3),
                MaxwellBox => (Point(24, 18), alternate ? Cyan : Iron, 2),
                DungeonRequiem => (Point(18, 9), Cyan, 4),
                _ => (Point(32, 4), Ink, 1)
            };
            Flare(focus, tint, .23f + .16f * pulse, 36 + pulse * 7);
            DrawGrip();
            Vector2 aim = staff ? (focus - held.position).SafeNormalize(Forward) : Forward;
            for (int i = 0; i < rays; i++)
            {
                float angle = (i - (rays - 1) * .5f) * .36f;
                Vector2 ray = aim.RotatedBy(angle) * Scale;
                if (elapsed < 0)
                    Streak(focus + ray * (8 - elapsed), focus, tint, .25f + pulse * .14f, 7);
                else
                    Streak(focus, focus + ray * (30 - release * 14), tint, .58f * release, 7);
            }
            Flare(focus, tint, .21f + .15f * pulse + .4f * release, 19);
        }

        private void Focus(ModItem weapon)
        {
            float flash = Math.Max(0, 1 - age / 7);
            float lift = MathF.Sin(progress * MathHelper.Pi);
            if (weapon is FrostFork)
            {
                // Channeling can hold the player on a two-tick animation indefinitely.
                // Use a rolling glint rather than retriggering the release flash.
                Vector2 heel = Point(22, 28);
                DrawGrip();
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 tip = i == 0 ? Point(50, 3) : Point(43 + 7 * i, 10 + 7 * i);
                    float sweep = (Main.GlobalTimeWrappedHourly * 1.65f + (i + 1) * .18f) % 1;
                    Vector2 glint = Vector2.Lerp(heel, tip, sweep);
                    Streak(heel, glint, Cyan, .42f * sweep, 6);
                    Light(ModVfxAssets.StarFlare4Pt, tip, Cyan, .18f + .45f * sweep, 15, 15, held.rotation);
                }
                return;
            }

            if (weapon is SporeChimes && held.texture.Width == 52 && held.texture.Height == 48)
            {
                // Keep the leafy stem in the hand. Hinge the hanging bells at the
                // first narrow row below the leaves, in the item's own coordinates.
                const int seam = 16;
                float sway = Turn * (alternate ? .38f : .23f) * MathF.Sin(progress * 7.8f) * (1 - progress);
                Vector2 pivot = Point(26, seam);
                DrawData bells = held;
                bells.position = pivot;
                bells.sourceRect = new Rectangle(0, seam, 52, 48 - seam);
                bells.origin = new Vector2(26, flip.Y < 0 ? 48 - seam : 0);
                bells.rotation += sway;
                held.position = pivot;
                held.origin = new Vector2(26, flip.Y < 0 ? 0 : seam);
                held.sourceRect = new Rectangle(0, 0, 52, seam);
                DrawGrip();
                layers.Insert(index++, bells);
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 bob = pivot + ((Forward * (i * 14) + Down * (i == 0 ? 27 : 16)) * Scale).RotatedBy(sway);
                    float gleam = Math.Max(0, 1 - Math.Abs(progress - (.33f + .13f * i)) * 4);
                    Flare(bob, new Color(255, 101, 167, 0), .18f + gleam * .4f, 19);
                    Streak(bob, bob + Down * (6 + progress * 15) * Scale, Gold, .6f * gleam, 6);
                }
                return;
            }

            if (weapon is SporeChimes)
            {
                DrawGrip();
                return;
            }
            held.rotation -= Turn * (weapon is TidalCompass ? .16f * lift : .09f * flash);
            held.position -= Forward * (2 * flash * Scale);
            if (weapon is TidalCompass)
            {
                Vector2 dial = Point(20, 20);
                Flare(dial, Cyan, .34f + .13f * lift, 48);
                DrawGrip();
                float heading = MathHelper.SmoothStep(-2.4f, -.75f, progress);
                Vector2 bearing = Forward.RotatedBy(heading * Turn) * Scale;
                Vector2 crest = dial + bearing * 16;
                Streak(dial - bearing * 6, crest, Cyan, .75f, 9);
                Light(ModVfxAssets.StarFlare4Pt, crest, Gold, .34f + .4f * lift, 17, 17, heading * Turn);
                return;
            }

            Vector2 sun = Point(26, 25);
            Flare(sun, Gold, .26f + .36f * flash, 52);
            DrawGrip();
            // Sweep the exposure only across the film emulsion.
            float x = 8 + 32 * progress;
            Streak(Point(x + 4, 9), Point(x - 4, 40), Ink, lift * .65f, 12);
            Light(ModVfxAssets.StarFlare4Pt, sun, Gold, .17f + flash * .65f, 45, 29, held.rotation);
        }

        private void Summon(ModItem weapon)
        {
            float peak = MathF.Sin(MathHelper.Pi * progress);
            held.position += (Down - Forward) * ((6 - peak * 3) * Scale);
            (Vector2 focus, Color tint, int count) = weapon switch
            {
                TwinSpirits => (Point(25, 13), Cyan, 2),
                WarFactory => (Point(28, 12), Cyan, 3),
                AncientSwarm => (Point(23, 12), Gold, 5),
                _ => (Point(19, 26), Iron, 3)
            };
            Flare(focus, tint, .2f + peak * .19f, 32 + 12 * progress);
            DrawGrip();
            for (int i = 0; i < count; i++)
            {
                float side = i - (count - 1) * .5f;
                Vector2 offset = weapon switch
                {
                    ObsidianChandelier => Down * (19 * progress * progress) + Forward * (side * 8),
                    WarFactory => Forward * (6 + progress * 12) + Down * (side * 7),
                    _ => Forward * (12 * progress) + Down * (side * 11 * MathF.Cos(progress * 6 + i * .4f))
                };
                Streak(focus, focus + offset * Scale, i % 2 == 0 ? tint : Gold, .64f * peak, 8);
            }
            Flare(focus, tint, .19f + pulse * .18f + peak * peak * .32f, 18);
        }
    }
}
