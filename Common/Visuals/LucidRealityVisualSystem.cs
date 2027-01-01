using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.SeaStation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class LucidRealityVisualSystem : ModSystem
{
    private struct Companion
    {
        internal Vector2 Position, Velocity;
        internal bool Present;
    }

    private readonly Companion[] companions = new Companion[Main.maxPlayers];
    private readonly (Vector2 Position, uint Tick)[] clicks = new (Vector2, uint)[6];
    private int next;
    private bool pressed;

    public override void OnWorldUnload()
    {
        Array.Clear(companions);
        Array.Clear(clicks);
        pressed = false;
    }

    private static bool Pointing => !Main.gameMenu && Main.instance.IsActive && !Main.mapFullscreen &&
        !Main.drawingPlayerChat && !Main.LocalPlayer.mouseInterface && !Main.LocalPlayer.dead;

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || SeaVisit.Inside) return;
        bool down = Main.mouseLeft || Main.mouseRight;
        if (down && !pressed && Pointing && LucidSnapshotPlayer.HasLucidCaseEquipped(Main.LocalPlayer))
        {
            clicks[next] = (Main.MouseWorld, Main.GameUpdateCount);
            next = (next + 1) % clicks.Length;
        }
        pressed = down;

        for (int i = 0; i < companions.Length; i++)
        {
            ref var fer = ref companions[i];
            var p = Main.player[i];
            if (!p.active || p.dead || !p.GetModPlayer<LucidSnapshotPlayer>().ShowCompanion)
            {
                fer = default;
                continue;
            }
            float bob = MathF.Sin(Main.GameUpdateCount * .048f + i * 1.3f) * 7;
            Vector2 goal = p.Center + new Vector2(-p.direction * 66, -48 + bob);
            if (!fer.Present || Vector2.DistanceSquared(fer.Position, goal) > 900 * 900)
                fer = new Companion { Position = goal, Present = true };
            fer.Velocity = fer.Velocity * .8f + (goal - fer.Position) * .12f;
            fer.Position += fer.Velocity;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Sea photograph", Draw, InterfaceScaleType.Game));
    }

    private bool Draw()
    {
        if (Main.gameMenu || Main.mapFullscreen) return true;
        var batch = Main.spriteBatch;
        var player = Main.LocalPlayer;
        int hold = player.GetModPlayer<SeaWalker>().Hold;
        Vector2 cursor = Main.MouseWorld - Main.screenPosition;
        var pixel = TextureAssets.MagicPixel.Value;
        if (hold > 0)
        {
            // A small arc completes once. Releasing early never fires an action.
            for (int i = 0; i < hold; i++)
            {
                Vector2 offset = (-Vector2.UnitY).RotatedBy(i * MathHelper.TwoPi / SeaWalker.HoldTime) * 21;
                batch.Draw(pixel, cursor + offset, new Rectangle(0, 0, 1, 1),
                    Color.Lerp(new Color(177, 210, 255), new Color(255, 213, 141), i / (float)SeaWalker.HoldTime),
                    0, Vector2.Zero, 2f, SpriteEffects.None, 0);
            }
        }
        if (SeaVisit.Inside) return true;
        if (ModVfxAssets.TryGet(ModVfxAssets.FerCompanionStarry, out var sprite))
        {
            int height = sprite.Height / 8;
            foreach (Player p in Main.ActivePlayers)
            {
                ref var fer = ref companions[p.whoAmI];
                if (!fer.Present || p.dead) continue;
                bool local = p.whoAmI == Main.myPlayer;
                int frame = local && hold > 0 ? 4 + hold / 6 % 4 : (int)(Main.GameUpdateCount / 9 + p.whoAmI) % 4;
                int facing = local && Pointing ? (Main.MouseWorld.X < fer.Position.X ? -1 : 1) : p.direction;
                batch.Draw(sprite, fer.Position - Main.screenPosition, new Rectangle(0, height * frame, sprite.Width, height),
                    Color.White, Math.Clamp(fer.Velocity.X * .024f, -.28f, .28f),
                    new Vector2(sprite.Width, height) * .5f, 1, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
            }
        }
        if (!Pointing || !LucidSnapshotPlayer.HasLucidCaseEquipped(player)) return true;
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            batch.Draw(star, cursor, null, new Color(174, 211, 255, 0) * .72f, Main.GameUpdateCount * .021f,
                star.Size() / 2, (38 + 4 * MathF.Sin(Main.GameUpdateCount * .09f)) / star.Width, SpriteEffects.None, 0);
        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out var ring))
            foreach (var click in clicks)
            {
                float t = (Main.GameUpdateCount - click.Tick) / 31f;
                if (t >= 1 || click.Tick == 0) continue;
                batch.Draw(ring, click.Position - Main.screenPosition, null, new Color(163, 207, 255, 0) * ((1 - t) * .86f),
                    0, ring.Size() / 2, new Vector2(12 + MathF.Sqrt(t) * 86, 8 + t * 45) / ring.Width, SpriteEffects.None, 0);
            }
        return true;
    }
}
