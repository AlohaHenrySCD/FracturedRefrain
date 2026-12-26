using System;
using System.IO;
using FracturedRefrain.Common.Net;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.CursedForest;

// The three side paths of the forest each preserve a different witness's
// account. The fourth bracket in the village holds an empty nest.
public sealed class ForestChimes : ModTile
{
    internal const string Key = "Mods.FracturedRefrain.ForestChimes.";
    private static readonly Point[] Sites = [new(1061, 430), new(671, 434), new(735, 304), new(338, 438)];
    private static readonly Color[] Colors = [new(91, 250, 220), new(255, 150, 81), new(222, 167, 255), new(255, 225, 133)];
    internal static byte Ringing;
    private const int Nest = 3, Complete = 7;

    public override string LocalizationCategory => "ForestChimes.Tiles";
    public override string Texture => "FracturedRefrain/Common/CursedForest/Story/ForestChimes";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileLighted[Type] = Main.tileNoAttach[Type] = true;
        TileID.Sets.HasOutlines[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(243, 177, 93), CreateMapEntryName());
        DustType = DustID.Gold;
    }

    internal static void PlaceAll()
    {
        ushort type = (ushort)ModContent.TileType<ForestChimes>();
        for (int k = 0; k < Sites.Length; k++)
            for (int x = 0; x < 3; x++)
                for (int y = 0; y < 4; y++)
                {
                    Tile part = Main.tile[Sites[k].X - 1 + x, Sites[k].Y - 4 + y];
                    part.ClearTile();
                    part.HasTile = true;
                    part.TileType = type;
                    part.TileFrameX = (short)(54 * k + x * 18);
                    part.TileFrameY = (short)(y * 18);
                }
    }

    private static int Index(int i, int j) => Main.tile[i, j].TileFrameX / 54;
    private static bool Lit(int index) => index == Nest ? Ringing == Complete : (Ringing & 1 << index) != 0;
    private static Vector2 Center(int index) => Sites[index].ToVector2() * 16 + new Vector2(8, -32);

    // A short rising spiral can be seen from the trail below each side path.
    internal static void Beckon(Vector2 observer)
    {
        for (int k = 0; k <= Nest; k++)
        {
            if (k == Nest ? !ForestWorld.Resolved || !Lit(k) : Lit(k))
                continue;
            Vector2 at = Center(k);
            if (!observer.WithinRange(at, 650))
                continue;
            for (int n = 0; n < 3; n++)
            {
                float t = (Main.GameUpdateCount + (uint)(n * 48)) % 144 / 144f;
                float arc = MathHelper.TwoPi * t;
                Vector2 mote = at + new Vector2(47 * MathF.Sin(arc), (1 - t) * 214);
                ForestGuide.Spark(mote, new Vector2(2 * MathF.Cos(arc), -1.5f), Colors[k]);
            }
        }
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => ForestStory.Exploring;

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (Lit(Index(i, j)))
            tileFrameY += 72;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile part = Main.tile[i, j];
        if (part.TileFrameY != 36 || part.TileFrameX % 54 != 18 || part.IsActuated)
            return;
        int index = Index(i, j);
        Vector3 light = Colors[index].ToVector3() * (Lit(index) ? 1.55f : .64f);
        (r, g, b) = (light.X, light.Y, light.Z);
    }

    public override void MouseOver(int i, int j)
    {
        if (!ForestStory.Exploring)
            return;
        int index = Index(i, j);
        var p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = -1;
        p.cursorItemIconText = Language.GetTextValue(Key + (index == Nest ? "Nest" : Lit(index) ? "Listen" : "Ring"));
    }

    public override bool RightClick(int i, int j)
    {
        if (!ForestStory.Exploring || Main.netMode == NetmodeID.Server)
            return false;
        int index = Index(i, j);
        if (index == Nest && !Lit(index))
        {
            for (int n = 0; n < Nest; n++)
                if (!Lit(n))
                    Main.NewText(Language.GetTextValue(Key + "Hint" + n), Colors[n]);
            return true;
        }
        if (index != Nest && Lit(index))
        {
            Echo(index);
            return true;
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
            Strike(Main.LocalPlayer, index);
        else
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)PacketType.ForestChime);
            packet.Write((byte)index);
            packet.Send();
        }
        return true;
    }

    internal static void Receive(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode == NetmodeID.Server && size == 2 && (uint)sender < Main.maxPlayers)
            Strike(Main.player[sender], reader.ReadByte());
    }

    private static void Strike(Player player, int index)
    {
        if ((uint)index >= Sites.Length || !ForestStory.Exploring || !ForestWorld.Online(player) ||
            player.noItems || player.CCed || !player.WithinRange(Center(index), 160))
            return;
        Point site = Sites[index];
        Tile part = Main.tile[site.X, site.Y - 2];
        if (!part.HasUnactuatedTile || part.TileType != ModContent.TileType<ForestChimes>() || Index(site.X, site.Y - 2) != index)
            return;
        if (index == Nest)
        {
            if (ForestWorld.Resolved && Lit(index))
                ForestStory.Give(player, ModContent.ItemType<OrchardWhistle>());
            return;
        }
        if (Lit(index))
            return;
        Apply((byte)(Ringing | 1 << index));
        ForestWorld.Sync();
    }

    internal static void Apply(byte mask)
    {
        int fresh = (mask & 7) & ~Ringing;
        Ringing = (byte)(mask & 7);
        if (fresh == 0 || Main.netMode == NetmodeID.Server || Main.gameMenu || !ForestWorld.Active)
            return;
        for (int k = 0; k < Nest; k++)
            if ((fresh & 1 << k) != 0)
                Echo(k);
        if (Ringing == Complete)
            Main.NewText(Language.GetTextValue(Key + "Return"), Colors[Nest]);
    }

    private static void Echo(int k)
    {
        Main.NewText(Language.GetTextValue(Key + (ForestWorld.Cursed ? "Shadow" : "Light") + k), Colors[k]);
        Vector2 origin = Center(k);
        if (!Main.LocalPlayer.WithinRange(origin, 1200))
            return;
        SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -.36f + k * .28f }, origin);
        for (int i = 0; i < 26; i++)
        {
            Vector2 ray = (MathHelper.TwoPi * i / 26).ToRotationVector2();
            Dust.NewDustPerfect(origin + ray * 16, DustID.TintableDustLighted, ray * 3, 45, Colors[k], 1.45f).noGravity = true;
        }
    }
}
