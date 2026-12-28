using System;
using System.Collections.Generic;
using FracturedRefrain.Common.UI;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.FerAirdrop;

// A receipt is already paid and delivered. The parcel never owns any items.
[Autoload(Side = ModSide.Client)]
public sealed class FerAirdropVisual : ModSystem
{
    private const string Prefix = "Mods.FracturedRefrain.FerAirdrop.";
    private const int Landing = 42;
    private static readonly List<Parcel> Parcels = new();
    private sealed class Parcel(Vector2 floor, byte tier, int item, bool rare, bool fish)
    {
        internal readonly Vector2 Floor = floor;
        internal readonly byte Tier = tier;
        internal readonly int Item = item;
        internal readonly bool Rare = rare, Fish = fish;
        internal readonly Color Silk = tier switch
        {
            0 => new Color(145, 173, 201),
            1 => new Color(249, 162, 58),
            _ => new Color(56, 213, 190)
        };
        internal readonly int Reveal = Landing + (tier == 2 ? 24 : 12);
        internal int Age;
    }

    internal static void Receive(int playerIndex, int npcIndex, byte tier, FerResult result,
        int itemType, int stack, bool rare, bool fish)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || (uint)playerIndex >= Main.maxPlayers)
            return;

        if (result == FerResult.Success && Main.player[playerIndex].active)
        {
            Player owner = Main.player[playerIndex];
            Vector2 at = FindFloor(owner, tier);
            Parcels.Add(new Parcel(at, tier, itemType, rare, fish));
            SoundEngine.PlaySound(SoundID.Coins, at);
        }

        if (playerIndex != Main.myPlayer)
            return;
        var panel = ModContent.GetInstance<FerDialoguePortraitSystem>();
        if (result != FerResult.Success)
        {
            panel.ShowReceipt(npcIndex, Language.GetTextValue(Prefix + result), Color.LightSalmon);
            return;
        }

        string key = itemType switch
        {
            ItemID.PoopBlock => "Fertilizer",
            ItemID.DirtBlock => "Mountain",
            ItemID.OldShoe => "Shoe",
            ItemID.TinCan => "Can",
            ItemID.StinkPotion => "Stink",
            ItemID.FishingSeaweed => "Salad",
            _ => tier == 2 ? "Bundle" : fish ? "Catch" : rare ? "Jackpot" : "Single"
        };
        string prize = Lang.GetItemNameValue(itemType);
        if (stack > 1)
            prize += " ×" + stack;
        panel.ShowReceipt(npcIndex, Language.GetTextValue(Prefix + key, prize),
            rare ? Color.Gold : Color.PaleTurquoise);
    }

    private static Vector2 FindFloor(Player owner, byte tier)
    {
        int size = 26 + 9 * tier;
        Point foot = owner.Bottom.ToTileCoordinates();
        for (int side = 1; side >= -1; side -= 2)
        {
            int x = foot.X + owner.direction * side * 3;
            for (int y = foot.Y - 1; y <= foot.Y + 2; ++y)
            {
                if (!WorldGen.InWorld(x, y, 5) || !WorldGen.SolidTile(x, y))
                    continue;
                Vector2 floor = new(x * 16 + 8, y * 16);
                if (!Collision.SolidCollision(floor - new Vector2(size * .5f, size), size, size))
                    return floor;
            }
        }
        return owner.Bottom;
    }

    public override void ClearWorld() => Parcels.Clear();
    public override void Unload() => Parcels.Clear();

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu)
            return;
        for (int i = Parcels.Count - 1; i >= 0; i--)
        {
            Parcel p = Parcels[i];
            if (++p.Age > p.Reveal + 50)
            {
                Parcels.RemoveAt(i);
                continue;
            }
            if (!Main.LocalPlayer.WithinRange(p.Floor, 1800f))
                continue;
            if (p.Age == Landing)
                SoundEngine.PlaySound(SoundID.Dig, p.Floor);
            if (p.Age != p.Reveal)
                continue;

            SoundEngine.PlaySound(p.Rare ? SoundID.Item4 : SoundID.Grab, p.Floor);
            for (int j = 0; j < 10 + 9 * p.Tier; j++)
            {
                int dust = p.Fish && j % 3 == 0 ? DustID.Water :
                    (j % 2 == 0 ? DustID.Confetti_Yellow : DustID.Confetti_Blue);
                Dust.NewDustPerfect(p.Floor - Vector2.UnitY * 12, dust,
                    new Vector2(Main.rand.NextFloat(-4, 4), Main.rand.NextFloat(-6, -1)));
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || Parcels.Count == 0 || Main.mapFullscreen || Main.gameMenu)
            return;
        // At 800×600 the dialogue covers most of the flight path. Keep parcels
        // in front of it, but let inventory tooltips and the cursor draw last.
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Fer Airdrop", Draw, InterfaceScaleType.Game));
    }

    private static bool Draw()
    {
        float? lane = ModContent.GetInstance<FerDialoguePortraitSystem>().DropLaneX;
        foreach (Parcel p in Parcels)
        {
            Vector2 floor = p.Floor - Main.screenPosition;
            if (floor.X < -120 || floor.X > Main.screenWidth + 120)
                continue;
            int age = p.Age;
            float size = 26 + 9 * p.Tier;
            if (age >= p.Reveal)
            {
                int t = age - p.Reveal;
                float opacity = Math.Min(1, (50 - t) / 16f);
                Vector2 center = floor - Vector2.UnitY * (22 + 34 * (1 - MathF.Exp(-t * .14f)));
                if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var glow))
                    Main.spriteBatch.Draw(glow, center, null, (p.Rare ? Color.Gold : p.Silk) * (.6f * opacity),
                        0f, glow.Size() * .5f, 94f / glow.Width, SpriteEffects.None, 0);
                DrawItem(p.Item, center, 34 + 7 * MathF.Sin(Math.Min(1, t / 13f) * MathF.PI), opacity, 0);
                continue;
            }

            float flight = Math.Max(0, 1 - age / (float)Landing);
            float sway = MathF.Sin(age * .18f) * flight;
            float bounce = age < Landing ? 0 : 16 * Math.Abs(MathF.Sin((age - Landing) * MathF.PI / 12)) *
                (age - Landing < 12 ? 1 : .45f);
            Vector2 box = floor + new Vector2(sway * 27, -size * .5f - flight * (240 + 165 * flight) - bounce);
            if (lane.HasValue && age < Landing)
                box.X = MathHelper.SmoothStep(box.X, Math.Min(lane.Value, floor.X) + sway * 14, Math.Min(1, flight * 4));
            if (age < Landing)
                DrawChute(box, size, sway, p.Silk);
            DrawItem(ItemID.Present, box, size, 1, sway * .22f);
            if (p.Fish)
            {
                Main.instance.LoadProjectile(ProjectileID.BobberWooden);
                var bobber = TextureAssets.Projectile[ProjectileID.BobberWooden].Value;
                Main.spriteBatch.Draw(bobber, box + new Vector2(size * .43f, 0), null, Color.White,
                    .35f + sway, bobber.Size() * .5f, 1f, SpriteEffects.None, 0);
                for (int i = 0; i < 3; i++)
                {
                    int fall = (age + i * 5) % 16;
                    Vector2 at = box + new Vector2((i - 1) * 8, size * .4f + fall * fall / 10f);
                    Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)at.X, (int)at.Y, 3, 5),
                        new Rectangle(0, 0, 1, 1), Color.LightSkyBlue * (1 - fall / 16f));
                }
            }
        }
        return true;
    }

    private static void DrawItem(int id, Vector2 center, float size, float opacity, float tilt)
    {
        Main.instance.LoadItem(id);
        Texture2D icon = TextureAssets.Item[id].Value;
        Main.spriteBatch.Draw(icon, center, null, Color.White * opacity, tilt, icon.Size() * .5f,
            size / Math.Max(icon.Width, icon.Height), SpriteEffects.None, 0f);
    }

    private static void DrawChute(Vector2 box, float size, float sway, Color color)
    {
        Vector2 rim = box + new Vector2(sway * 14, -size * 1.14f);
        int radius = (int)(size * .91f);
        var pixel = TextureAssets.MagicPixel.Value;
        Rectangle dot = new(0, 0, 1, 1);
        for (int i = -3; i <= 3; i += 2)
        {
            Vector2 anchor = box + new Vector2(Math.Sign(i) * size * .3f, -size * .26f);
            Vector2 cord = rim + Vector2.UnitX * (i * radius / 3f) - anchor;
            Main.spriteBatch.Draw(pixel, anchor, dot, Color.Wheat, cord.ToRotation(), Vector2.Zero,
                new Vector2(cord.Length(), 1.4f), SpriteEffects.None, 0f);
        }
        // Five striped fabric panels with scalloped edges.
        for (int x = -radius; x < radius; x += 2)
        {
            float u = (x + 1f) / radius;
            int height = (int)(radius * .62f * MathF.Sqrt(1 - u * u));
            float stripe = (u + 1) * 2.5f;
            int hem = (int)(Math.Abs(MathF.Sin(stripe * MathF.PI)) * 3);
            Color silk = ((int)stripe % 2 == 0 ? color : Color.Cornsilk) * (.91f - .09f * u);
            var strip = new Rectangle((int)rim.X + x, (int)rim.Y - height, 2, height + hem + 1);
            Main.spriteBatch.Draw(pixel, strip, dot, silk);
            Main.spriteBatch.Draw(pixel, new Rectangle(strip.X, strip.Bottom - 2, 2, 2), dot, Color.SaddleBrown);
        }
    }
}
