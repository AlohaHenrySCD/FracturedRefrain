using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    private static readonly Color Velvet = new(62, 6, 34);
    private static readonly Color Ice = new(168, 226, 255, 0);
    private static Asset<Texture2D> diamond, silkBeam;
    private static ulong restoreUntil;
    private const int RestoreFrames = 22;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server || Main.dedServ) return;
        const string path = "FracturedRefrain/Assets/VFX/";
        diamond = ModContent.Request<Texture2D>(path + "vfx_sparkle_diamond", AssetRequestMode.ImmediateLoad);
        silkBeam = ModContent.Request<Texture2D>(path + "vfx_energy_beam", AssetRequestMode.ImmediateLoad);
        const string shears = "FracturedRefrain/Content/Projectiles/DawnweaverHoldout";
        upperBlade = ModContent.Request<Texture2D>(shears, AssetRequestMode.ImmediateLoad);
        lowerBlade = ModContent.Request<Texture2D>(shears + "_Lower", AssetRequestMode.ImmediateLoad);
        legs = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/CrimsonTailor/CrimsonSeamTailor_Legs",
            AssetRequestMode.ImmediateLoad);
    }

    public override void ClearWorld() => restoreUntil = 0;
    public override void Unload()
    {
        diamond = silkBeam = upperBlade = lowerBlade = legs = null;
        if (costume != null) Main.QueueMainThreadAction(costume.Dispose);
        costume = null;
    }

    // This is called by the local restore itself. The NPC can already be gone
    // when the validated restore arrives, or disappear without a restore.
    internal static void ShowRestore() => restoreUntil = Main.GameUpdateCount + RestoreFrames;

    private static void Fleck(SpriteBatch batch, Vector2 p, float w, float h, Color tint, float angle = 0) =>
        batch.Draw(diamond.Value, p, null, tint, angle, new Vector2(64),
            new Vector2(w / 52f, h / 76f), SpriteEffects.None, 0);

    private static void Flare(SpriteBatch batch, Vector2 point, float size, Color tint, float tilt)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            batch.Draw(bloom, point, null, tint * .37f, 0, bloom.Size() / 2, size / bloom.Width, SpriteEffects.None, 0);
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
            batch.Draw(star, point, null, tint, tilt, star.Size() / 2, size / star.Width, SpriteEffects.None, 0);
    }

    private static void DrawBoundary(SpriteBatch batch, Vector2 center, int tick)
    {
        // Only the outside loose thread moves. The braid under it stays at
        // precisely ±800 and ±480, including the corners at high zoom.
        void Hem(Vector2 corner, Vector2 span, Vector2 outward)
        {
            float angle = span.ToRotation();
            Vector2 midpoint = corner + span * .5f;
            batch.Draw(silkBeam.Value, midpoint, new Rectangle(108, 0, 40, 64), Silk, angle,
                new Vector2(20, 32), new Vector2(span.Length() / 40, .38f), SpriteEffects.None, 0);
            Vector2 a = corner;
            int loops = (int)(span.Length() / 160);
            for (int i = 1; i <= loops; ++i)
            {
                float t = i / (float)loops;
                Vector2 b = corner + span * t;
                Vector2 fold = (a + b) * .5f + outward * (11 + 6 * MathF.Sin(tick * .08f - 9 * t));
                Yarn(batch, a, fold, 3, Silk * .58f);
                Yarn(batch, fold, b, 3, Silk * .58f);
                Fleck(batch, b, 5, 12, Silk, angle);
                a = b;
            }
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Hem(center - side * Box, new Vector2(side * Box.X * 2, 0), -side * Vector2.UnitY);
            Hem(center + side * new Vector2(Box.X, -Box.Y), new Vector2(0, side * Box.Y * 2), side * Vector2.UnitX);
        }
    }

    private static void Yarn(SpriteBatch batch, Vector2 a, Vector2 b, float width, Color tint)
    {
        Vector2 delta = b - a;
        batch.Draw(silkBeam.Value, (a + b) * .5f, null, tint, delta.ToRotation(),
            new Vector2(128, 32), new Vector2(delta.Length() / 256f, width / 16f), SpriteEffects.None, 0);
    }

    // Only the actual, bound StarKnot NPC draws the gold. Two folded loops
    // weave through a single bright clasp inside its 112 px hitbox.
    internal static void DrawKnot(SpriteBatch batch, Vector2 center)
    {
        float pulse = MathF.Sin(Main.GlobalTimeWrappedHourly * 7);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 top = center + new Vector2(side * 31, -34 + side * pulse * 4);
            Vector2 fold = center + new Vector2(side * (48 + pulse * 3), 4);
            Vector2 bottom = center + new Vector2(side * 24, 34 - side * pulse * 4);
            for (int pass = 0; pass < 2; pass++)
            {
                Color tint = pass == 0 ? Velvet : Dawn;
                float width = pass == 0 ? 15 : 7;
                Yarn(batch, center, top, width, tint);
                Yarn(batch, top, fold, width, tint);
                Yarn(batch, fold, bottom, width, tint);
                Yarn(batch, bottom, center, width, tint);
            }
            Fleck(batch, fold, 10, 16, Color.Gold);
        }
        Texture2D clasp = TextureAssets.Npc[ModContent.NPCType<StarKnot>()].Value;
        batch.Draw(clasp, center, null, Color.White, 0f, clasp.Size() / 2, 1f, SpriteEffects.None, 0);
    }

    private static void DrawLoom(SpriteBatch batch, CrimsonSeamTailor boss, Vector2 center)
    {
        Vector2 player = Main.LocalPlayer.Center - Main.screenPosition;
        bool opened = boss.Open && TailorWorld.Alive(Main.LocalPlayer);
        if (boss.Phase == Act.Stunned)
        {
            // A final-tick break may skip the open stitch on a client.
            if (opened && boss.Tick < 15) DrawRift(batch, player, boss.Tick / 15f);
            return;
        }
        bool finishing = boss.Phase is Act.Curtain or Act.Shatter;
        bool split = boss.Phase == Act.Shatter;
        float burst = split ? Math.Min(1, boss.Tick / 36f) : 0;
        if (burst >= 1) return;
        float woven = split || boss.Phase == Act.Sever ? 1 :
            Math.Min(1, boss.Tick / (float)TailorRules.Weave);
        if (boss.Phase == Act.Stitch && boss.Open)
            woven = MathHelper.Lerp(boss.BrokenAt / (float)TailorRules.Weave, 1,
                MathHelper.Clamp((boss.Tick - boss.BrokenAt) / (float)(boss.StitchEnd - boss.BrokenAt), 0, 1));

        if (SceneVisualArbitration.CanShow(SceneVisualPriority.Boss))
            DrawCloth(batch, center, woven, burst, opened ? player : null);
        if (boss.Phase == Act.Sever)
        {
            // Failed execution has no white star or safe gap.
            float fade = Math.Max(0, 1 - boss.Tick / 15f);
            Vector2 cut = new(220, -87);
            Yarn(batch, player - cut, player + cut, 22, Velvet * fade);
            Yarn(batch, player - cut, player + cut, 9, Silk * fade);
        }
        else if (boss.Phase == Act.Stitch && opened)
            DrawRift(batch, player, 0);
        else if (finishing && (split || boss.Tick >= TailorRules.Arrival))
            DrawIntercept(batch, boss, center, burst);
    }

    private static void DrawCloth(SpriteBatch batch, Vector2 center, float woven, float burst, Vector2? safe)
    {
        float drift = Main.GlobalTimeWrappedHourly * 1.8f;
        float pull = burst * (2 - burst);
        float tension = woven * woven * woven;
        float light = 1 - burst;
        // Reuse the same empty eye on both weaves. The two halves recoil
        // horizontally on shatter, with the cut ends peeling away first.
        for (int side = -1; side <= 1; side += 2)
        {
            float gap = 82 + 80 * (1 - woven) + 1390 * pull;
            for (int i = 0; i < 15; i++)
            {
                float x = gap + i * (274 - 86 * woven);
                float sway = MathF.Sin(drift + i * 2) * (21 - 14 * woven);
                Vector2 mid = center + new Vector2(side * (x + sway), 0);
                if (mid.X < -360 || mid.X > Main.screenWidth + 360) continue;
                Vector2 span = new(side * (160 + sway * 3), TailorRules.Radius);
                Strand(batch, mid - span, mid + span, 2.5f, (.25f + .15f * woven) * light, safe);
            }
            for (int i = -13; i <= 13; i++)
            {
                float y = i * (310 - 112 * tension);
                if (center.Y + y < -480 || center.Y + y > Main.screenHeight + 480) continue;
                float flutter = MathF.Sin(i * 3 + drift) * (32 - 21 * woven);
                Vector2 end = center + new Vector2(side * gap, y + flutter + burst * (i % 3) * 110);
                Vector2 outer = end + new Vector2(side * TailorRules.Radius, 110 + flutter * 5);
                Strand(batch, end, outer, 4, (.34f + .21f * tension) * light, safe);
                if (safe == null || Vector2.DistanceSquared(end, safe.Value) > 90 * 90)
                    Fleck(batch, end, 6, 15, Silk * (.8f * light), side * (.35f + pull));
            }
            // The same four loose ends frame the clasp at 30% and empty air
            // at 5%. Their highlights travel inward until the seam is cut.
            for (int fold = -1; fold <= 1; fold += 2)
            {
                Vector2 tip = center + new Vector2(side * (gap - 14), fold * (29 + pull * 93));
                Vector2 outer = tip + new Vector2(side * 216, fold * (95 + 37 * (1 - tension)));
                Strand(batch, tip, outer, 6, .76f * light, safe);
                float slide = drift * .83f + fold * .2f;
                Vector2 glint = Vector2.Lerp(outer, tip, slide - MathF.Floor(slide));
                if (safe == null || Vector2.DistanceSquared(glint, safe.Value) > 100 * 100)
                    Fleck(batch, glint, 5, 20, new Color(238, 57, 69, 0) * light,
                        (tip - outer).ToRotation() - MathHelper.PiOver2);
            }
        }
    }

    // Cut the actual yarn around the protected player, even when they
    // have moved away from the original knot. Never paint over the gap.
    private static void Strand(SpriteBatch batch, Vector2 a, Vector2 b, float width, float alpha, Vector2? safe)
    {
        if (safe.HasValue)
        {
            Vector2 axis = (b - a).SafeNormalize(Vector2.UnitX);
            float along = Vector2.Dot(safe.Value - a, axis);
            Vector2 foot = a + axis * along;
            float remaining = Vector2.Dot(b - foot, axis);
            if (along > -84 && remaining > -84 && Vector2.DistanceSquared(foot, safe.Value) < 84 * 84)
            {
                if (along > 84) Strand(batch, a, foot - axis * 84, width, alpha, null);
                if (remaining > 84) Strand(batch, foot + axis * 84, b, width, alpha, null);
                return;
            }
        }
        Yarn(batch, a, b, width + 3, Velvet * (alpha * .75f));
        Yarn(batch, a, b, width, Silk * alpha);
    }

    private static void DrawRift(SpriteBatch batch, Vector2 p, float release)
    {
        float fade = 1 - release;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = p + Vector2.UnitX * (side * (49 + release * 82));
            Vector2 tip = p + new Vector2(side * 14, 68);
            Fleck(batch, edge, 18, 39, new Color(19, 35, 68) * fade);
            Yarn(batch, tip, edge, 5, Ice * fade);
            Yarn(batch, edge, tip - Vector2.UnitY * 136, 5, Ice * fade);
            Fleck(batch, edge, 13, 31, Color.White * fade);
            Fleck(batch, edge, 5, 53, Ice * fade, MathHelper.PiOver2);
        }
    }

    private static void DrawIntercept(SpriteBatch batch, CrimsonSeamTailor boss, Vector2 center, float burst)
    {
        bool split = boss.Phase == Act.Shatter;
        float entry = split ? 1 : Math.Min(1, (boss.Tick - TailorRules.Arrival) /
            (float)(TailorRules.Weave - TailorRules.Arrival));
        float fade = 1 - burst;
        if (boss.Chain)
        {
            Vector2 fer = center + new Vector2(78, -25) + new Vector2(360, -385) * (1 - entry)
                + new Vector2(-186, 82) * burst;
            if (ModVfxAssets.TryGet(ModVfxAssets.FerCompanionStarry, out Texture2D texture))
            {
                int frame = split ? (boss.Tick / 9) % 4 : 4 + (boss.Tick - TailorRules.Arrival) / 6;
                Rectangle source = texture.Frame(1, 8, 0, Math.Min(7, frame));
                float tilt = (entry - 1) * .31f + burst * .19f;
                batch.Draw(texture, fer + new Vector2(4, -4), source, Ice * (.64f * fade), tilt,
                    source.Size() / 2, 1.15f, SpriteEffects.FlipHorizontally, 0);
                batch.Draw(texture, fer, source, Color.White * fade, tilt,
                    source.Size() / 2, 1.15f, SpriteEffects.FlipHorizontally, 0);
            }
            Vector2 hand = fer + new Vector2(-23, 14);
            float open = .42f * (1 - entry * entry);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 tip = hand + new Vector2(-103, 21).RotatedBy(side * open);
                Yarn(batch, hand, tip, 10, Velvet * fade);
                Yarn(batch, hand, tip, 5, Color.White * fade);
            }
        }
        if (!split && boss.Chain) return;

        // In a standalone rematch the star alone breaks the vacant seam.
        float size = split ? 46 + 125 * burst : 36 * entry;
        Flare(batch, center, split ? 162 + 120 * burst : 94 * entry, Ice * (fade * fade), -.2f);
        Fleck(batch, center, 10, size, Color.White * fade);
        Fleck(batch, center, 8, size * 1.8f, Ice * fade, MathHelper.PiOver2);
        if (!split) return;
        for (int i = -6; i <= 6; i++)
        {
            Vector2 spray = new((i % 2 == 0 ? 1 : -1) * (120 + Math.Abs(i) * 31), i * 39);
            Fleck(batch, center + spray * (burst * (2 - burst)), 6, 19, Ice * fade, i * .61f + burst);
        }
    }

    private static void DrawRestore(SpriteBatch batch, Vector2 p)
    {
        float fade = (restoreUntil - Main.GameUpdateCount) / (float)RestoreFrames;
        for (int i = 0; i < 8; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;
            Vector2 point = p + new Vector2(side * (18 + i * 4 + 22 * fade), 37 - (1 - fade) * (76 + i * 5));
            Fleck(batch, point, 7, 19, Ice * fade);
        }
    }
}
