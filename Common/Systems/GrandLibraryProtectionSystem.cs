using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.Systems;

public sealed class GrandLibraryProtectionSystem : ModSystem
{
    public override void Load()
    {
        On_WorldGen.ReplaceWall += ReplaceWall;
        On_Wiring.DeActive += ProtectGate;
        On_Wiring.ReActive += ProtectOpenGate;
    }

    public override void Unload()
    {
        On_WorldGen.ReplaceWall -= ReplaceWall;
        On_Wiring.DeActive -= ProtectGate;
        On_Wiring.ReActive -= ProtectOpenGate;
    }

    // Vanilla wall swapping bypasses ModWall.KillWall.
    private static bool ReplaceWall(On_WorldGen.orig_ReplaceWall orig, int x, int y, ushort type) =>
        !HallWall(x, y) && (!WorldGen.InWorld(x, y) || DownedBlankNotebook || !IsVaultWall(Main.tile[x, y].WallType)) && orig(x, y, type);

    private static bool ProtectedFromWiring(int x, int y)
    {
        if (!WorldGen.InWorld(x, y))
            return false;
        Tile tile = Main.tile[x, y];
        return tile.HasTile && (HallTile(x, y, tile.TileType) || tile.TileType == ModContent.TileType<SlidingBookshelfTile>() ||
            !DownedBlankNotebook && TileLoader.GetTile(tile.TileType) is NotebookTile && InVault(new Point(x, y)));
    }

    private static void ProtectGate(On_Wiring.orig_DeActive orig, int x, int y)
    {
        if (!ProtectedFromWiring(x, y))
            orig(x, y);
    }

    private static void ProtectOpenGate(On_Wiring.orig_ReActive orig, int x, int y)
    {
        if (!ProtectedFromWiring(x, y))
            orig(x, y);
    }

    internal static bool CanBlink(Player player, Point target)
    {
        if (DownedBlankNotebook)
            return true;
        bool inside = InVault(player.Center.ToTileCoordinates());
        return inside == InVault(target) && (!inside || BookshelfOpen);
    }
}

public sealed class LibraryRodGuard : GlobalItem
{
    public override bool CanUseItem(Item item, Player player) =>
        item.type is not (ItemID.RodofDiscord or ItemID.RodOfHarmony) || player.whoAmI != Main.myPlayer ||
        GrandLibraryProtectionSystem.CanBlink(player, new Point(Player.tileTargetX, Player.tileTargetY));
}

public sealed class LibraryTeleportGuard : ModPlayer
{
    public override bool CanBeTeleportedTo(Vector2 teleportPosition, string context)
    {
        Point target = (teleportPosition + Player.Size / 2).ToTileCoordinates();
        if (context == "CheckForGoodTeleportationSpot")
            return DownedBlankNotebook || !InVault(target);
        return context != "TeleportRod" || GrandLibraryProtectionSystem.CanBlink(Player, target);
    }
}

public sealed class LibraryGraveGuard : GlobalProjectile
{
    public override bool PreAI(Projectile projectile)
    {
        if (projectile.aiStyle != ProjAIStyleID.GraveMarker || !InVault(projectile.Center.ToTileCoordinates()))
            return true;
        projectile.Kill();
        return false;
    }
}

public sealed class LibraryWallGuard : GlobalWall
{
    public override void KillWall(int i, int j, int type, ref bool fail) => fail |= HallWall(i, j);
    public override bool CanExplode(int i, int j, int type) => !HallWall(i, j);
}

public sealed class LibraryTileGuard : GlobalTile
{
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged)
    {
        if (!HallTile(i, j, type))
            return true;
        blockDamaged = false;
        return false;
    }

    public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
    {
        if (HallTile(i, j, type))
            fail = noItem = true;
    }

    public override bool TileFrame(int i, int j, int type, ref bool resetFrame, ref bool noBreak)
    {
        if (Main.tileFrameImportant[type] && !TileID.Sets.Platforms[type] && HallTile(i, j, type))
            noBreak = true;
        return true;
    }

    public override bool CanExplode(int i, int j, int type) => !HallTile(i, j, type);
    public override bool CanReplace(int i, int j, int type, int targetType) => !HallTile(i, j, type);
    public override bool Slope(int i, int j, int type) => !HallTile(i, j, type);

    public override bool CanPlace(int i, int j, int type) =>
        type != TileID.Tombstones || !InVault(new Point(i, j));
}

// The same materials are ordinary building supplies outside the archive.
public abstract class NotebookTile : ModTile
{
    public override void SetStaticDefaults()
    {
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        TileID.Sets.CanBeClearedDuringOreRunner[Type] = false;
        TileID.Sets.AvoidedByMeteorLanding[Type] = true;
    }

    protected void SolidBlock(Color color)
    {
        Main.tileBrick[Type] = true;
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        AddMapEntry(color, CreateMapEntryName());
    }

    private bool Protected(int i, int j) => !DownedBlankNotebook && (this is SketchSignpostTile || InVault(new Point(i, j)));

    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
    {
        // A TileSquare can contain half an object. CheckModTile would repeatedly try
        // to break it while KillTile refuses. Platforms still need their joining frames.
        if (Main.tileFrameImportant[Type] && !TileID.Sets.Platforms[Type] && Protected(i, j))
            noBreak = true;
        return true;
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
        if (!Protected(i, j))
            return;
        fail = true;
        noItem = true;
    }

    public override bool CanExplode(int i, int j) => !Protected(i, j);
    public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => !Protected(i, j);
    public override bool Slope(int i, int j) => !Protected(i, j);
}
