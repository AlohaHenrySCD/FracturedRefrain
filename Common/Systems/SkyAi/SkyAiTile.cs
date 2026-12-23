using System;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using FracturedRefrain.Content.Walls.SkyAi.Arcade;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Common.Systems.SkyAi;

public abstract class SkyAiStructureTile : ModTile
{
    private static readonly ushort[,] Types = new ushort[Kinds.Length, Enum.GetValues<Part>().Length];
    internal abstract Part Piece { get; }
    protected abstract Color Tint { get; }
    protected virtual float Brightness => 0f;
    internal static ushort TypeFor(SkyAiKind kind, Part part) => Types[(int)kind, (int)part];

    public override void SetStaticDefaults()
    {
        foreach (SkyAiKind k in Kinds)
            if (this is not GlitchStructureTile && (this is not SkyAiTile themed || themed.Kind == k))
                Types[(int)k, (int)Piece] = Type;
        Main.tileFrameImportant[Type] = true;
        bool solid = Piece is not (Part.Lamp or Part.Core or Part.Button or Part.Platform);
        Main.tileSolid[Type] = Main.tileBrick[Type] = Main.tileBlockLight[Type] = solid;
        Main.tileLighted[Type] = Brightness > 0;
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
        if (!t.HasTile || TileLoader.GetTile(t.TileType) is not SkyAiStructureTile tile)
            return false;
        if (GlitchAltarSystem.OwnsTile(x, y, t.TileType))
            return true;
        if (tile is GlitchStructureTile || !SkyAiWorldSystem.TryGetSite(x, y, out SkyAiKind kind, out Point offset))
            return false;
        if (tile is SkyAiTile themed && themed.Kind != kind)
            return false;
        return Plan(kind).TryGetValue(offset, out Cell cell) && cell.Part == tile.Piece ||
            LegacyPlan(kind).TryGetValue(offset, out cell) && cell.Part == tile.Piece;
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
        if (Piece == Part.Platform)
            return true;
        noBreak = true;
        return false;
    }
}

public abstract class GlitchStructureTile : SkyAiStructureTile
{
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server || Brightness == 0)
            return;
        Vector3 light = Tint.ToVector3() * Brightness;
        (r, g, b) = (light.X, light.Y, light.Z);
    }
}

public abstract class SkyAiTile : SkyAiStructureTile
{
    public abstract SkyAiKind Kind { get; }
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
        spriteBatch.Draw(texture, pos, frame, t.IsTileFullbright ? Color.White : Lighting.GetColor(i, j));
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
        if (!SkyAiWorldSystem.IsSiteOpen(Kind) || Main.netMode == NetmodeID.Server ||
            !SkyAiWorldSystem.TryGetCenter(Kind, out Point c) ||
            i - tile.TileFrameX / 18 != c.X - 1 || j - tile.TileFrameY / 18 != c.Y + 37 ||
            !SkyAiWorldSystem.IntactCore(Kind, c))
            return false;
        return SkyAiEncounterSystem.TryChallenge(Main.LocalPlayer, Kind, source: 1, SkyAiEncounterSystem.Get(Kind)?.Id ?? 0);
    }
}

public abstract class ArcadeTile : SkyAiStructureTile
{
    internal static Color Neon(SkyAiKind kind, float blend) => kind switch
    {
        SkyAiKind.Neon => blend < 0.5f
            ? Color.Lerp(new(255, 105, 210), new(166, 115, 255), blend * 2)
            : Color.Lerp(new(166, 115, 255), new(76, 235, 255), blend * 2 - 1),
        SkyAiKind.DeepSeek => Color.Lerp(new(57, 137, 255), new(93, 255, 202), blend),
        SkyAiKind.Claude => Color.Lerp(new(255, 130, 60), new(255, 227, 105), blend),
        _ => Color.Lerp(new(208, 200, 255), new(255, 136, 197), blend)
    };

    internal static Color LightAt(int i, int j)
    {
        if (GlitchAltarSystem.IsInProtection(i, j))
            return ((i / 7 + j / 3) & 1) == 0 ? new Color(68, 246, 255) : new Color(255, 78, 194);
        if (!SkyAiWorldSystem.TryGetSite(i, j, out SkyAiKind kind, out Point p))
            return Color.White;
        return Neon(kind, Math.Min(1f, Math.Abs(p.X) / 69f));
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server || Brightness == 0)
            return;
        Vector3 light = (Piece == Part.Button ? Tint : LightAt(i, j)).ToVector3() * Brightness;
        (r, g, b) = (light.X, light.Y, light.Z);
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Piece is not (Part.Marquee or Part.Trim or Part.Button))
            return true;
        Tile t = Main.tile[i, j];
        Texture2D texture = TextureAssets.Tile[Type].Value;
        if (t.TileFrameX < 0 || t.TileFrameY < 0 || t.TileFrameX + 16 > texture.Width || t.TileFrameY + 16 > texture.Height)
            return false;
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 pos = new Vector2(i * 16, j * 16) - Main.screenPosition + offset;
        Color tint = Piece switch
        {
            Part.Button => t.IsTileFullbright ? Color.White : Color.Lerp(Lighting.GetColor(i, j), Color.White, 0.78f),
            Part.Trim => LightAt(i, j),
            _ => LightAt(i, j) * 0.84f
        };
        spriteBatch.Draw(texture, pos, new Rectangle(t.TileFrameX, t.TileFrameY, 16, 16), tint);
        return false;
    }
}

public abstract class ArcadeWall : ModWall
{
    internal static ushort ScreenType => (ushort)ModContent.WallType<ArcadeScreenWall>();
    internal static ushort CasingType => (ushort)ModContent.WallType<ArcadeCasingWall>();
    internal static bool IsArcade(ushort type) => type == ScreenType || type == CasingType;

    internal static bool Protected(int x, int y, ushort type) =>
        IsArcade(type) && SkyAiWorldSystem.TryGetSite(x, y, out _, out _) ||
        GlitchAltarSystem.OwnsWall(x, y, type);

    public override bool CanExplode(int i, int j) => !IsArcade(Type) && !Protected(i, j, Type);

    public override void KillWall(int i, int j, ref bool fail)
    {
        if (Protected(i, j, Type))
            fail = true;
    }
}

public sealed class SkyAiWiringSystem : ModSystem
{
    public override void Load()
    {
        On_WorldGen.ReplaceWall += ReplaceWall;
        On_Wiring.DeActive += Deactivate;
        On_Wiring.ReActive += Reactivate;
    }

    public override void Unload()
    {
        On_WorldGen.ReplaceWall -= ReplaceWall;
        On_Wiring.DeActive -= Deactivate;
        On_Wiring.ReActive -= Reactivate;
    }

    // Vanilla wall swapping skips KillWall. Check the installed wall, not the replacement.
    private static bool ReplaceWall(On_WorldGen.orig_ReplaceWall orig, int x, int y, ushort type) =>
        (!WorldGen.InWorld(x, y) || !ArcadeWall.Protected(x, y, Main.tile[x, y].WallType)) && orig(x, y, type);

    private static void Deactivate(On_Wiring.orig_DeActive orig, int x, int y)
    {
        if (!SkyAiStructureTile.Protected(x, y))
            orig(x, y);
    }

    private static void Reactivate(On_Wiring.orig_ReActive orig, int x, int y)
    {
        if (!SkyAiStructureTile.Protected(x, y))
            orig(x, y);
    }
}
