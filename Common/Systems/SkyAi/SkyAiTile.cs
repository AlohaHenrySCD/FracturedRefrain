using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Common.Systems.SkyAi;

public abstract class SkyAiTile : ModTile
{
    private static readonly ushort[,] Types = new ushort[4, 3];
    public abstract SkyAiKind Kind { get; }
    protected abstract Color Tint { get; }
    protected abstract float Brightness { get; }
    internal abstract Part Piece { get; }

    internal static ushort TypeFor(SkyAiKind kind, Part part) =>
        part == Part.Platform ? TileID.Platforms : Types[(int)kind, (int)part];

    public sealed override void SetStaticDefaults()
    {
        Types[(int)Kind, (int)Piece] = Type;
        Main.tileFrameImportant[Type] = true;
        Main.tileSolid[Type] = Main.tileBrick[Type] = Main.tileBlockLight[Type] = Piece == Part.Brick;
        Main.tileLighted[Type] = true;
        Main.tileLavaDeath[Type] = false;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        TileID.Sets.CanBeClearedDuringOreRunner[Type] = false;
        TileID.Sets.AvoidedByMeteorLanding[Type] = true;
        AddMapEntry(Tint, CreateMapEntryName());
    }

    internal static bool Protected(int x, int y)
    {
        if (!WorldGen.InWorld(x, y))
            return false;
        Tile t = Main.tile[x, y];
        return t.HasTile && TileLoader.GetTile(t.TileType) is SkyAiTile tile &&
            SkyAiWorldSystem.TryGetCenter(tile.Kind, out Point c) &&
            Plan(tile.Kind).TryGetValue(new Point(x, y) - c, out Cell cell) && cell.Part == tile.Piece;
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged)
    {
        if (!Protected(i, j))
            return true;
        blockDamaged = false;
        return false;
    }

    public override void KillTile(int i, int j, ref bool fail, ref bool effectOnly, ref bool noItem)
    {
        if (Protected(i, j))
            fail = noItem = true;
    }

    public override bool CanExplode(int i, int j) => !Protected(i, j);
    public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => !Protected(i, j);
    public override bool Slope(int i, int j) => !Protected(i, j);

    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
    {
        noBreak = true;
        return false;
    }

    private Color LightColor => Piece == Part.Brick ? Tint : SkyAiEncounterSystem.Get(Kind) switch
    {
        { Recruiting: true } => Color.Gold,
        { Fighting: true } => Color.OrangeRed,
        _ => SkyAiWorldSystem.IsDowned(Kind) ? Color.PaleGreen : Tint
    };

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector3 light = LightColor.ToVector3() * Brightness;
        (r, g, b) = (light.X, light.Y, light.Z);
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Tile t = Main.tile[i, j];
        Texture2D texture = TextureAssets.Tile[Type].Value;
        int x = t.TileFrameX, y = t.TileFrameY;
        if (x < 0 || y < 0 || x + 16 > texture.Width || y + 16 > texture.Height)
            return false;
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 pos = new Vector2(i * 16, j * 16) - Main.screenPosition + offset;
        Rectangle frame = new(x, y, 16, 16);
        spriteBatch.Draw(texture, pos, frame, Lighting.GetColor(i, j));
        if (Piece != Part.Brick)
            spriteBatch.Draw(texture, pos, frame, LightColor * Brightness);
        return false;
    }
}

public abstract class SkyAiBrickTile : SkyAiTile
{
    internal sealed override Part Piece => Part.Brick;
}

public abstract class SkyAiLampTile : SkyAiTile
{
    internal sealed override Part Piece => Part.Lamp;
}

public abstract class SkyAiCoreTile : SkyAiTile
{
    internal sealed override Part Piece => Part.Core;
    public override bool RightClick(int i, int j)
    {
        Tile tile = Main.tile[i, j];
        if (Main.netMode == NetmodeID.Server || !SkyAiWorldSystem.TryGetCenter(Kind, out Point c) ||
            i - tile.TileFrameX / 18 != c.X - 1 || j - tile.TileFrameY / 18 != c.Y + 37 ||
            !SkyAiWorldSystem.IntactCore(Kind, c))
            return false;
        return SkyAiEncounterSystem.TryChallenge(Main.LocalPlayer, Kind, source: 1, SkyAiEncounterSystem.Get(Kind)?.Id ?? 0);
    }
}

public sealed class SkyAiWiringSystem : ModSystem
{
    public override void Load()
    {
        On_Wiring.DeActive += Deactivate;
        On_Wiring.ReActive += Reactivate;
    }

    public override void Unload()
    {
        On_Wiring.DeActive -= Deactivate;
        On_Wiring.ReActive -= Reactivate;
    }

    private static void Deactivate(On_Wiring.orig_DeActive orig, int x, int y)
    {
        if (!SkyAiTile.Protected(x, y))
            orig(x, y);
    }

    private static void Reactivate(On_Wiring.orig_ReActive orig, int x, int y)
    {
        if (!SkyAiTile.Protected(x, y))
            orig(x, y);
    }
}
