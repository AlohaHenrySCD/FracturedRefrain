using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

[Autoload(Side = ModSide.Client)]
public sealed class SeaReflections : ModSystem
{
    private const int Size = 160, Sole = 120;
    private const int Deck = SeaVisit.Deck * 16;

    private sealed class Pose
    {
        internal readonly List<DrawData> Layers = new();
        internal RenderTarget2D Image;
        internal int HeadDye;
        internal bool Ready;
    }

    private readonly Dictionary<int, Pose> poses = new();

    public override void Load()
    {
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += Remember;
        Main.OnPreDraw += Prepare;
    }

    public override void Unload()
    {
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= Remember;
        Main.OnPreDraw -= Prepare;
        OnWorldUnload();
    }

    public override void OnWorldUnload()
    {
        foreach (var pose in poses.Values)
            if (pose.Image != null) Main.QueueMainThreadAction(pose.Image.Dispose);
        poses.Clear();
    }

    // Copy only the completed world pose. Rendering a second player would
    // also run the accessory draw hooks and their particles a second time.
    private void Remember(On_PlayerDrawLayers.orig_DrawPlayer_RenderAllLayers orig, ref PlayerDrawSet info)
    {
        var player = info.drawPlayer;
        if (SeaScape.Atlas != null && SeaCamera.Active && !info.headOnlyRender && info.shadow == 0 &&
            player.active && !player.dead && (uint)player.whoAmI < Main.maxPlayers &&
            Main.player[player.whoAmI] == player)
        {
            if (!poses.TryGetValue(player.whoAmI, out var pose))
                poses.Add(player.whoAmI, pose = new Pose());
            pose.Layers.Clear();
            pose.HeadDye = info.cHead;
            var offset = new Vector2(Size / 2, Sole) - (player.Bottom - Main.screenPosition);
            foreach (DrawData layer in info.DrawDataCache)
            {
                if (layer.texture == null || layer.useDestinationRectangle) continue;
                var local = layer;
                local.position += offset;
                pose.Layers.Add(local);
            }

            // Match the painted station when magnified. Never change the
            // inventory portrait, dyes or the sampler used by the next draw.
            if (Main.GameViewMatrix.Zoom.Y > 1)
            {
                var samplers = Main.instance.GraphicsDevice.SamplerStates;
                var previous = samplers[0];
                try
                {
                    samplers[0] = SamplerState.LinearClamp;
                    orig(ref info);
                }
                finally { samplers[0] = previous; }
                return;
            }
        }
        orig(ref info);
    }

    // Build a small transparent image before the world pass, using the last
    // rendered pose. The reflection is anchored to this frame's feet.
    private void Prepare(GameTime time)
    {
        if (!SeaCamera.Active || SeaScape.Atlas == null || poses.Count == 0) return;
        var device = Main.instance.GraphicsDevice;
        var batch = Main.spriteBatch;
        var targets = device.GetRenderTargets();
        try
        {
            foreach (var (slot, pose) in poses)
            {
                Player player = Main.player[slot];
                pose.Ready = false;
                if (pose.Layers.Count == 0) continue;
                if (!player.active || player.dead)
                {
                    pose.Layers.Clear();
                    continue;
                }
                if (pose.Image == null || pose.Image.IsDisposed)
                    pose.Image = new RenderTarget2D(device, Size, Size);
                device.SetRenderTarget(pose.Image);
                device.Clear(Color.Transparent);
                batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                try
                {
                    foreach (var layer in pose.Layers)
                    {
                        if (layer.texture.IsDisposed) continue;
                        var data = layer;
                        data.sourceRect ??= data.texture.Bounds;
                        PlayerDrawHelper.SetShaderForData(player, pose.HeadDye, ref data);
                        data.Draw(batch);
                    }
                }
                finally
                {
                    batch.End();
                    pose.Layers.Clear();
                }
                pose.Ready = true;
            }
        }
        finally
        {
            device.SetRenderTargets(targets);
        }
    }

    internal void Draw(SpriteBatch batch)
    {
        float t = SeaVisit.WaveTime * MathHelper.TwoPi / 18;
        foreach (var (slot, pose) in poses)
        {
            Player player = Main.player[slot];
            if (!pose.Ready || !player.active || player.dead) continue;
            Vector2 foot = player.Bottom;
            float rise = Deck - foot.Y;
            float opacity = foot.X >= SeaRoom.Door * 16 && foot.X <= (SeaRoom.Door + 9) * 16
                ? 1 - .25f * SeaCamera.Opening : 1;
            float x = (foot.X - SeaVisit.Center * 16) * (1672f / 3584) + 836;
            // The quay casts a short shadow between the feet and the water.
            // Use the same phase and two short ripples as the station reflection.
            for (int h = -Sole + Size; h > -Sole; h -= 2)
            {
                float below = rise - h;
                if (below < -2) continue;
                float d = below * (941f / 2016);
                float a = MathF.Sin(.71f * d + .067f * x - 5 * t)
                    + .56f * MathF.Sin(1.21f * d - .074f * x - 7 * t);
                float fade = 1 - SeaLight.Smooth(10, 138, below) * .53f;
                float sway = MathF.Sin(.17f * d - 2 * t + .024f * x);
                float drift = (1.48f * a + 1.1f * sway) * SeaLight.Smooth(0, 12, below);
                float alpha = (.65f + .08f * a) * fade * opacity;
                var tint = new Color(.56f, .67f, .84f, 1) * alpha;
                var src = new Rectangle(0, Sole + h - 2, Size, 2);
                var at = new Vector2(foot.X - Size / 2 - drift, Deck + 23 + below) - Main.screenPosition;
                batch.Draw(pose.Image, at, src, tint, 0, Vector2.Zero, 1, SpriteEffects.FlipVertically, 0);
            }
        }
    }
}
