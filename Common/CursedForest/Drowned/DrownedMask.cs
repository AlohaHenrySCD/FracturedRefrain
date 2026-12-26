using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest.Drowned;

public sealed class DrownedMask() : ForestFixture(25, 13, true)
{
    public override string LocalizationCategory => "ForestDrowned.Tiles";

    // Below the gate's actuation range. Put the carved face to sleep and
    // leave a dark silhouette behind the arena even at full brightness.
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        int frame = ForestWorld.Fighting ? 15 : ForestWorld.Resolved ? 14 : DrownedGaze.Frame(i);
        tileFrameX += (short)(frame % 4 * Width * 18);
        tileFrameY += (short)(frame / 4 * Height * 18);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting || ForestWorld.Resolved)
            return;

        float glow = DrownedGaze.Glow(i);
        switch (Math.Abs(i - East), j - DrownedGaze.EyeY)
        {
            case (0 or 3, 0):
                (r, g, b) = (.66f + .58f * glow, .54f + .68f * glow, .76f + .39f * glow);
                break;
            case (4, -3) or (7, 4) or (9, -1):
                (r, g, b) = (.55f + .74f * glow, .44f + .52f * glow, .42f);
                break;
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class DrownedGaze : ModSystem
{
    internal const int EyeY = PoolBottom - 7;
    private static readonly Vector2 Eye = Feet(East, EyeY) + new Vector2(0, 8);
    private static int age;
    private static float look;
    private int linger;

    public override void ClearWorld()
    {
        age = linger = 0;
        look = 0;
    }

    // The entire eye moves as one. Only the roots outside it wake in sequence.
    private static int Phase(int x) => age - 3 * Math.Max(0, Math.Abs(x - East) - 4);
    internal static float Glow(int x) => Math.Clamp(Phase(x) / 18f, 0, 1);
    internal static int Frame(int x) => Phase(x) switch
    {
        < 4 => 0,
        < 10 => 1,
        < 16 => 3 + (int)MathF.Round(look / 3),
        _ => 9 + (int)MathF.Round(look)
    };

    public override void PostUpdateEverything()
    {
        if (!ForestStory.Exploring || ForestWorld.Resolved || Main.gameMenu ||
            !Main.LocalPlayer.WithinRange(Eye, 1250) ||
            Main.tile[East, EyeY] is not { HasTile: true } part || part.TileType != ModContent.TileType<DrownedMask>())
        {
            age = linger = 0;
            return;
        }

        // Both observers follow the same swimmer using existing player slots
        // and the mark confirmed by the server. Linger as they reach the bank.
        foreach (Player player in Main.ActivePlayers)
        {
            if (!ForestWorld.Online(player) || !ForestWorld.Marked(player) ||
                player.Center.X < TunnelLeft * 16 || player.Center.X >= TunnelRight * 16 ||
                player.Bottom.Y <= WaterLine * 16 || player.Center.Y >= PoolBottom * 16)
                continue;

            float aim = Math.Clamp((player.Center.X - Eye.X) / 56f, -4, 4);
            look = age == 0 ? aim : MathHelper.Lerp(look, aim, .23f);
            linger = 42;
            break;
        }

        // Even a dash through the roots completes the opening before it fades.
        if (linger == 0)
        {
            age = Math.Max(0, age - 1);
            return;
        }
        linger--;
        age = Math.Min(age + 1, 42);
        if (age == 10)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -.74f, Volume = .42f }, Eye);
        if (age is >= 16 and <= 40 && age % 4 == 0)
        {
            Vector2 gap = new(27 + (age - 16) * 6, 0);
            ForestGuide.Spark(Eye - gap, -Vector2.UnitY, Color.PaleTurquoise);
            ForestGuide.Spark(Eye + gap, -Vector2.UnitY, Color.PaleTurquoise);
        }
    }
}
