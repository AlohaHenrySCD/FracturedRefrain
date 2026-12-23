using System;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

public sealed partial class HarborView
{
    // Parapet shapes depend on street coordinates, which changed in v5.
    private readonly Texture2D[] elevations = new Texture2D[HarborMap.Count * 3];
    private readonly Texture2D[] quay = new Texture2D[HarborFacade.Quay.Length];
    private readonly Texture2D[] arcades = new Texture2D[2];
    private readonly Texture2D[] beacon = new Texture2D[2];
    private Texture2D stairWall;
    private RenderTarget2D street;
    private Point streetOrigin;
    private int requested = -1, current = -1, captured = -1;
    private int closing, wait, streetFade;
    private float progress;
    private float Reveal => MathHelper.SmoothStep(0, 1, progress);
    internal float InteriorLight(int id) => current == id ? Reveal : 0;

    public override void Load()
    {
        On_Main.DoDraw_WallsAndBlacks += Street;
        On_Main.DrawPlayers_BehindNPCs += Opening;
        Main.OnPreDraw += Capture;
    }

    public override void Unload()
    {
        Main.OnPreDraw -= Capture;
        On_Main.DrawPlayers_BehindNPCs -= Opening;
        On_Main.DoDraw_WallsAndBlacks -= Street;
        RenderTarget2D oldStreet = street;
        Main.QueueMainThreadAction(() =>
        {
            oldStreet?.Dispose();
            foreach (Texture2D arch in arcades)
                arch?.Dispose();
            foreach (Texture2D part in quay)
                part?.Dispose();
            foreach (Texture2D panel in beacon)
                panel?.Dispose();
            stairWall?.Dispose();
            foreach (Texture2D face in elevations)
                face?.Dispose();
        });
    }

    public override void ClearWorld()
    {
        requested = current = captured = -1;
        closing = wait = streetFade = 0;
        progress = 0;
    }

    internal void UseDoor(HarborAction action, int id)
    {
        if (HarborSystem.LegacyRooms || action == HarborAction.Restore ||
            action == HarborAction.LeaveRoom && HarborSystem.Broken(id))
        {
            HarborSystem.Request(action, (byte)id);
            return;
        }
        if (closing > 0 || wait > 0 || requested >= 0)
            return;
        if (action == HarborAction.Door)
        {
            requested = id;
            captured = -1;
        }
        else
            closing = 1;
    }

    public override void PostUpdateEverything()
    {
        if (!HarborMap.Active || Main.gameMenu || HarborSystem.LegacyRooms || Main.LocalPlayer.dead ||
            Main.LocalPlayer.GetModPlayer<HarborPlayer>().InAnyArcade)
        {
            ClearWorld();
            return;
        }
        Player player = Main.LocalPlayer;
        int room = player.GetModPlayer<HarborPlayer>().Room;
        if (streetFade > 0)
            streetFade--;
        if (room != current)
        {
            if (room >= 0)
                SoundEngine.PlaySound(SoundID.DoorOpen, player.Center);
            else
            {
                SoundEngine.PlaySound(SoundID.DoorClosed, player.Center);
                if (captured == current && HarborSystem.Near(player, HarborRooms.Door(current)))
                    streetFade = 6;
            }
            current = room;
            progress = 0;
            closing = wait = 0;
            requested = -1;
        }
        if (wait > 0)
            wait--;
        if (room < 0)
        {
            if (requested >= 0 && captured == requested)
            {
                int id = requested;
                requested = -1;
                wait = 16;
                HarborSystem.Request(HarborAction.Door, (byte)id);
            }
            return;
        }
        if (closing > 0)
        {
            if (closing == 1 && !HarborSystem.Near(player, HarborRooms.Entry(room)))
                closing = 0;
            else if (closing == 1 && progress <= 0)
            {
                closing = 2;
                wait = 90;
                HarborSystem.Request(HarborAction.LeaveRoom, (byte)room);
            }
            else if (closing == 2 && wait == 0)
                closing = 0;
        }
        progress = Math.Clamp(progress + (closing == 0 ? 1f / 27 : -1f / 14), 0, 1);
    }

    private static Texture2D Upload(HarborFacade art)
    {
        var texture = new Texture2D(Main.instance.GraphicsDevice, art.Width, art.Height);
        texture.SetData(art.Pixels);
        return texture;
    }

    private Texture2D Elevation(int id)
    {
        int layout = HarborSystem.CompactQuay ? 2 : HarborSystem.Terraced ? 1 : 0;
        int slot = layout * HarborMap.Count + id;
        if (elevations[slot] is not { IsDisposed: false })
            elevations[slot] = Upload(new(id));
        return elevations[slot];
    }

    private static Rectangle Screen(Rectangle area, Point camera) =>
        new(area.X * 16 - camera.X, area.Y * 16 - camera.Y, area.Width * 16, area.Height * 16);

    private static Rectangle Bounds(int id, Point camera)
    {
        if (SteelRooms.Contains(id))
            return SteelScene.Bounds(id, camera);
        if (id == Grove.Secret)
        {
            Point p = Grove.Door(id);
            return Screen(new(p.X - 19, p.Y - 30, 39, 30), camera);
        }
        HarborCity.House h = HarborCity.Building(id);
        int top = h.Eave - h.Crown - 4;
        return Screen(new(h.X - h.Radius, top, h.Radius * 2 + 1, HarborCity.Door(id).Y - top), camera);
    }

    private void Street(On_Main.orig_DoDraw_WallsAndBlacks orig, Main main)
    {
        orig(main);
        if (StarTideSystem.Outdoors && !HarborSystem.LegacyRooms)
            DrawStreet(Main.spriteBatch);
        else if (HarborSystem.Terraced && !Main.gameMenu && HarborMap.Active)
        {
            int id = Main.LocalPlayer.GetModPlayer<HarborPlayer>().Room;
            if (SteelRooms.Contains(id))
                SteelView.Wall(id, StreetCamera(id));
            else if (Grove.Treehouse(id))
                GroveView.Wall(id, StreetCamera(id));
            else if ((uint)id < HarborMap.Count && Overlays.Scene[StarTideSystem.Key] is StarTideBackdrop sea)
                sea.DrawWindows(Main.spriteBatch, HarborCity.Interior(id));
        }
    }

    private void DrawStreet(SpriteBatch batch)
    {
        int region = Main.LocalPlayer.GetModPlayer<HarborPlayer>().Region;
        if (region == SteelMap.Region)
        {
            SteelView.Street();
            return;
        }
        if (region == Grove.Region)
        {
            GroveView.Street();
            return;
        }
        // Above the real wall, below stairs, lamps, characters and dropped items.
        Point camera = Main.screenPosition.ToPoint();
        Rectangle view = new(0, 0, Main.screenWidth, Main.screenHeight);
        float time = Main.GlobalTimeWrappedHourly;
        if (HarborSystem.Terraced)
            DrawCourts(batch, camera, view);
        Vector2 threshold = HarborArcade.Door.ToWorldCoordinates(8, 0);
        float reveal = 0;
        if (HarborSystem.HasArcade && HarborSystem.Near(Main.LocalPlayer, HarborArcade.Door, 12) &&
            Main.LocalPlayer.HasItem(HarborArcade.FlameType))
        {
            float distance = Vector2.Distance(Main.LocalPlayer.Bottom, threshold) / 16;
            reveal = MathHelper.SmoothStep(1, 0, (distance - 6) / 6);
        }
        if (HarborSystem.CompactQuay)
        {
            for (int i = 0; i < quay.Length; i++)
            {
                var scene = HarborFacade.Quay[i];
                Rectangle target = scene.Bounds;
                target.Offset(-camera.X, -camera.Y);
                if (!target.Intersects(view))
                    continue;
                if (quay[i] is not { IsDisposed: false })
                    quay[i] = Upload(scene.Paint());
                bool stall = scene.Bounds.Contains(threshold.ToPoint() - new Point(0, 1));
                batch.Draw(quay[i], target, Color.White * (stall ? 1 - reveal : 1));
            }
        }
        for (int id = 0; id < HarborMap.Count; id++)
        {
            Rectangle bounds = Bounds(id, camera);
            if (!bounds.Intersects(view) || HarborSystem.Broken(id))
                continue;
            Color light = HarborAurora.Light(bounds.Center.X + camera.X, time);
            batch.Draw(Elevation(id), bounds, Color.Lerp(Color.White, light, .15f));
            int eave = HarborCity.Building(id).Eave * 16 - camera.Y;
            light.A = 0;
            if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            {
                batch.Draw(bloom, new Rectangle(bounds.Left - 30, eave - 128, bounds.Width + 60, 254), light * .21f);
                // Terrace glass already contains local lamplight and reflected sky.
                if (!HarborSystem.Terraced)
                    for (int y = eave + 96; y < bounds.Bottom; y += 192)
                        batch.Draw(bloom, new Rectangle(bounds.Left, y - 120, bounds.Width, 240), new Color(255, 162, 68, 0) * .13f);
            }
            if (!HarborSystem.Terraced)
                Block(bounds.Left, eave, bounds.Width, 3, light * .52f);
            Shutters(id, bounds.Center.X, bounds.Bottom, 0, 1);
        }
        if (reveal > 0)
            DrawBeacon(batch, camera, HarborArcade.Door, Main.LocalPlayer.GetModPlayer<HarborPlayer>().Lit, reveal);
    }

    private void DrawBeacon(SpriteBatch batch, Point camera, Point door, bool lit, float reveal = 1)
    {
        int index = lit ? 1 : 0;
        if (beacon[index] is not { IsDisposed: false })
            beacon[index] = Upload(HarborFacade.BeaconDoor(lit));
        Texture2D panel = beacon[index];
        int x = door.X * 16 + 8 - camera.X, y = door.Y * 16 - camera.Y;
        batch.Draw(panel, new Rectangle(x - panel.Width, y - panel.Height * 2, panel.Width * 2, panel.Height * 2), Color.White * reveal);
        if (!lit)
            return;
        int socket = y - 85;
        float pulse = MathF.Sin(Main.GlobalTimeWrappedHourly * 4);
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            batch.Draw(bloom, new Rectangle(x - 55, socket - 55, 110, 110), new Color(255, 73, 63, 0) * (.56f + .1f * pulse));
        batch.Draw(TextureAssets.Item[HarborArcade.FlameType].Value, new Vector2(x - 16, socket - 16 + (int)(2 * pulse)), Color.White);
    }

    private void DrawCourts(SpriteBatch batch, Point camera, Rectangle view)
    {
        // Share the generator's exact platform extents. Behind each open bay
        // the stalls, their torches and the distant houses remain visible.
        foreach (var (left, right, floor, bays) in HarborCity.Galleries)
        for (int i = 0; i < bays; i++)
        {
            int a = left + (right - left) * i / bays;
            int b = left + (right - left) * (i + 1) / bays;
            if (i == bays - 1)
                b++;
            Rectangle dest = Screen(new(a, floor, b - a, HarborCity.Tier), camera);
            if (!dest.Intersects(view))
                continue;
            int style = (i + bays) % 2;
            if (arcades[style] is not { IsDisposed: false })
                arcades[style] = Upload(HarborFacade.Arcade(style == 0));
            batch.Draw(arcades[style], dest, null, Color.White, 0, Vector2.Zero,
                i % 3 == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }
        foreach (var (x, floor, sign) in HarborCity.Flights)
        {
            const int h = HarborCity.Tier;
            Rectangle dest = Screen(new(x + (sign > 0 ? 1 : -h), floor - h, h, h), camera);
            if (!dest.Intersects(view))
                continue;
            if (stairWall is not { IsDisposed: false })
                stairWall = Upload(HarborFacade.StairWall());
            batch.Draw(stairWall, dest, null, Color.White, 0, Vector2.Zero,
                sign > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
        }
    }

    private static void Shutters(int id, int center, int bottom, float open, float alpha)
    {
        int width = (int)(36 * (1 - open));
        if (width < 2)
            return;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            int x = center + (sign == 1 ? 36 - width : -36);
            Color wood = id < HarborMap.Count && HarborSystem.Terraced ? HarborFacade.Joinery(id) : new Color(103, 58, 54);
            Block(x, bottom - 83, width, 83, wood * alpha);
            for (int j = 0; j < 4; j++)
                Block(x + j * width / 4, bottom - 82, 2, 82, Rope * alpha);
            for (int j = 0; j < 3; j++)
                Block(x, bottom - 78 + j * 34, width, 4, Dark * alpha);
            Block(x + (sign == 1 ? 3 : width - 7), bottom - 36, 5, 8, Gold * alpha);
        }
    }

    // Cache only the scenery, never a backbuffer with a second copy of the player or UI.
    // OnPreDraw runs before the old tile targets are reused for the hidden room.
    private void Capture(GameTime _)
    {
        if (street != null && current < 0 && requested < 0 && wait == 0 && streetFade == 0)
        {
            street.Dispose();
            street = null;
            captured = -1;
        }
        if (requested < 0 || captured == requested || Main.gameMenu || !HarborMap.Active)
            return;
        captured = requested;
        // Treehouses and city blocks can reconstruct their neighbours
        // as the camera moves. Never bake the active wall into the street.
        if (Grove.Treehouse(requested) || SteelRooms.Contains(requested))
        {
            street?.Dispose();
            street = null;
            return;
        }
        streetOrigin = Main.screenPosition.ToPoint();
        Main game = Main.instance;
        GraphicsDevice device = game.GraphicsDevice;
        street?.Dispose();
        street = null;
        if (device.GetRenderTargets().Length != 0 || Main.screenWidth > 4096 || Main.screenHeight > 4096)
            return;
        bool tiles = !Main.drawToScreen && game.wallTarget is { IsDisposed: false } &&
            game.tile2Target is { IsDisposed: false } && game.tileTarget is { IsDisposed: false };
        street = new RenderTarget2D(device, Main.screenWidth, Main.screenHeight);
        device.SetRenderTarget(street);
        try
        {
            device.Clear(Dark);
            SpriteBatch batch = Main.spriteBatch;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
            try
            {
                Overlays.Scene[StarTideSystem.Key].Draw(batch);
                if (tiles)
                    batch.Draw(game.wallTarget, Main.sceneWallPos - Main.screenPosition, Color.White);
                DrawStreet(batch);
                if (tiles)
                {
                    batch.Draw(game.tile2Target, Main.sceneTile2Pos - Main.screenPosition, Color.White);
                    batch.Draw(game.tileTarget, Main.sceneTilePos - Main.screenPosition, Color.White);
                }
            }
            finally { batch.End(); }
        }
        finally { device.SetRenderTarget(null); }
    }

    // The room is real terrain. The two coordinate systems differ only by translation.
    private static Point StreetCamera(int id) =>
        Main.screenPosition.ToPoint() + (HarborRooms.Door(id) - HarborRooms.Entry(id)) * new Point(16, 16);

    private void Opening(On_Main.orig_DrawPlayers_BehindNPCs orig, Main main)
    {
        if (!Main.gameMenu && HarborMap.Active && !HarborSystem.LegacyRooms &&
            !Main.LocalPlayer.GetModPlayer<HarborPlayer>().InAnyArcade)
        {
            int id = Main.LocalPlayer.GetModPlayer<HarborPlayer>().Room;
            // Keep the street visible while Terraria rebuilds the destination light map.
            if (id < 0 && street is { IsDisposed: false } && (current >= 0 || streetFade > 0))
            {
                SpriteBatch batch = Main.spriteBatch;
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                try
                {
                    batch.Draw(street, streetOrigin.ToVector2() - Main.screenPosition,
                        Color.White * (current >= 0 ? 1 : streetFade / 6f));
                }
                finally { batch.End(); }
            }
            if (id >= 0 && !HarborSystem.Broken(id) && (id != current || progress < 1))
            {
                Point camera = StreetCamera(id);
                float t = id == current ? Reveal : 0;
                SpriteBatch batch = Main.spriteBatch;
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                try
                {
                    if (SteelRooms.Contains(id))
                        SteelView.Opening(id, camera, t);
                    else if (Grove.Treehouse(id))
                    {
                        GroveView.Opening(id, camera, t);
                    }
                    else
                    {
                        Rectangle bounds = Bounds(id, camera);
                        // The cutaway can extend well beyond the frontage. Dissolve
                        // the *whole* street there, not just the narrow door building.
                        if (HarborSystem.Terraced && id == captured && street is { IsDisposed: false })
                        {
                            batch.Draw(street, (streetOrigin - camera).ToVector2(), Color.White * (1 - t));
                            Block(bounds.Center.X - 36, bounds.Bottom - 83, 72, 83, Dark * (1 - t));
                        }
                        else if (id < HarborMap.Count)
                            batch.Draw(Elevation(id), bounds, Color.White * (1 - t));
                        float swing = Math.Min(1, t * 4);
                        Block(bounds.Center.X - 36, bounds.Bottom - 83, 72, 83, new Color(255, 192, 98) * (swing * (1 - t)));
                        Shutters(id, bounds.Center.X, bounds.Bottom, swing, 1 - t);
                    }
                }
                finally { batch.End(); }
            }
        }
        orig(main);
    }

    // Executed in the final world pass. Cover all four margins even at wide zoom,
    // so nothing in the other hidden rooms can leak into the street silhouette.
    internal void DrawSurround(SpriteBatch batch, int id)
    {
        Point camera = StreetCamera(id);
        if (SteelRooms.Contains(id))
        {
            SteelView.Surround(id, camera, InteriorLight(id));
            return;
        }
        if (Grove.Treehouse(id))
        {
            GroveView.Surround(batch, id, camera, InteriorLight(id));
            return;
        }
        Rectangle visible = HarborCity.VisibleInterior(id, Main.LocalPlayer.Hitbox);
        Rectangle hall = Screen(visible, Main.screenPosition.ToPoint());
        Rectangle frame = Bounds(id, camera);
        Rectangle view = new(0, 0, Main.screenWidth, Main.screenHeight);
        float t = id == current ? Reveal : 0;
        void Margin(Rectangle region)
        {
            if (region.Width <= 0 || region.Height <= 0)
                return;
            Rectangle clip = Rectangle.Intersect(view, region);
            if (clip.IsEmpty)
                return;
            batch.Draw(TextureAssets.MagicPixel.Value, clip, new Color(13, 18, 39));
            Rectangle piece = Rectangle.Intersect(clip, frame);
            // The old gables framed a narrower opening. The stepped terraces
            // belong entirely to the street and must vanish with the capture.
            if (id < HarborMap.Count && !HarborSystem.Terraced && !piece.IsEmpty && !HarborSystem.Broken(id))
            {
                Rectangle sample = new((piece.X - frame.X) / 2, (piece.Y - frame.Y) / 2,
                    (piece.Width + 1) / 2, (piece.Height + 1) / 2);
                batch.Draw(Elevation(id), piece, sample, Color.Lerp(Color.White, new Color(105, 125, 163), t));
            }
            if (street is not { IsDisposed: false } || id != captured || t >= 1)
                return;
            Rectangle photo = new(streetOrigin.X - camera.X, streetOrigin.Y - camera.Y, street.Width, street.Height);
            Rectangle part = Rectangle.Intersect(clip, photo);
            if (!part.IsEmpty)
                batch.Draw(street, part, new Rectangle(part.X - photo.X, part.Y - photo.Y, part.Width, part.Height),
                    Color.White * (1 - t));
        }
        Margin(new(0, 0, view.Width, hall.Top));
        Margin(new(0, hall.Bottom, view.Width, view.Height - hall.Bottom));
        Margin(new(0, hall.Top, hall.Left, hall.Height));
        Margin(new(hall.Right, hall.Top, view.Width - hall.Right, hall.Height));
        if (HarborSystem.Terraced)
        {
            Color edge = new Color(125, 80, 66) * t;
            Block(hall.Left - 6, hall.Top - 6, hall.Width + 12, 6, edge);
            Block(hall.Left - 6, hall.Top, 6, hall.Height, edge);
            Block(hall.Right, hall.Top, 6, hall.Height, edge);
        }
        Block(hall.X - 5, hall.Bottom, hall.Width + 10, 10, Rope);
        Block(hall.X - 5, hall.Bottom, hall.Width + 10, 2, Gold);
    }
}
