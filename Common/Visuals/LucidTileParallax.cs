using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.SeaStation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// Resample the two native tile passes, before players, walls and UI can get mixed in.
[Autoload(Side = ModSide.Client)]
public sealed class LucidTileParallax : ModSystem
{
    private Texture2D _materials;
    private Color[] _cells;
    private Effect _effect;

    private static bool Active()
    {
        if (Main.gameMenu || SeaVisit.Inside || Main.LocalPlayer is not { active: true, dead: false } player)
            return false;
        return player.GetModPlayer<LucidSnapshotPlayer>() is { Equipped: true, HideSkyVisual: false };
    }

    public override void Load()
    {
        IL_Main.DoDraw_Tiles_Solid += PatchBlit;
        IL_Main.DoDraw_Tiles_NonSolid += PatchBlit;
        IL_Main.DoDraw += UseTileTargets;
    }

    public override void Unload()
    {
        Texture2D grid = _materials;
        if (grid != null)
            Main.QueueMainThreadAction(grid.Dispose);
    }

    private void UseTileTargets(ILContext il)
    {
        // Retro lighting can bypass the cached passes. Leave Terraria in charge of
        // allocating/releasing all targets and leave the user's lighting setting alone.
        var c = new ILCursor(il);
        if (c.TryGotoNext(MoveType.After, i => i.Operand is MethodReference m && m.DeclaringType.FullName == "Terraria.Lighting" && m.Name == "get_UpdateEveryFrame"))
            c.EmitDelegate<Func<bool, bool>>(direct => direct && !Active());
        else
            Mod.Logger.Warn("Lucid parallax unavailable in direct drawing mode.");
    }

    private void PatchBlit(ILContext il)
    {
        var c = new ILCursor(il);
        if (!c.TryGotoNext(i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference m
            && m.DeclaringType.FullName == typeof(SpriteBatch).FullName && m.Name == "Draw"
            && m.Parameters.Count == 3 && m.Parameters[1].ParameterType.FullName == typeof(Vector2).FullName))
        {
            Mod.Logger.Warn($"Lucid parallax could not find the tile pass in {il.Method.Name}.");
            return;
        }
        c.Remove();
        c.EmitDelegate<Action<SpriteBatch, Texture2D, Vector2, Color>>(Blit);
    }

    private void Blit(SpriteBatch batch, Texture2D tiles, Vector2 position, Color color)
    {
        if (!Active())
        {
            batch.Draw(tiles, position, color);
            return;
        }

        _effect ??= ModContent.Request<Effect>("FracturedRefrain/Assets/Effects/LucidTileDepth",
            AssetRequestMode.ImmediateLoad).Value;
        Vector2 origin = position + Main.screenPosition;
        int x = (int)MathF.Round(origin.X), y = (int)MathF.Round(origin.Y);
        UpdateMaterials(tiles, x >> 4, y >> 4);
        Vector2 center = Main.LocalPlayer.Center;
        _effect.Parameters["frame"].SetValue(new Vector4(tiles.Width, tiles.Height, x & 15, y & 15));
        _effect.Parameters["grid"].SetValue(new Vector4(_materials.Width, _materials.Height, x & 48, y & 48));
        _effect.Parameters["motion"].SetValue(new Vector4(Phase(center.X, 7), Phase(center.Y, 7),
            Phase(center.X, 9), Phase(center.Y, 9)));

        GraphicsDevice device = tiles.GraphicsDevice;
        batch.End();
        Texture saved = device.Textures[1];
        SamplerState sampler = device.SamplerStates[1];
        try
        {
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, _effect, Main.Transform);
            device.Textures[1] = _materials;
            device.SamplerStates[1] = SamplerState.PointClamp;
            batch.Draw(tiles, position, color);
        }
        finally
        {
            batch.End();
            device.Textures[1] = saved;
            device.SamplerStates[1] = sampler;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        }
    }

    private static int Phase(float coordinate, int rate) => (int)MathF.Round(coordinate * rate / 16f) & 63;

    private void UpdateMaterials(Texture2D tiles, int left, int top)
    {
        // Round up with room for an initial partial tile at either origin.
        int width = (tiles.Width + 15 + 15) / 16, height = (tiles.Height + 15 + 15) / 16;
        if (_materials == null || _materials.IsDisposed || _materials.Width != width || _materials.Height != height)
        {
            _materials?.Dispose();
            _materials = new Texture2D(tiles.GraphicsDevice, width, height);
            _cells = new Color[width * height];
        }
        int index = 0;
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++, index++)
        {
            int x = left + i, y = top + j;
            if ((uint)x >= Main.maxTilesX || (uint)y >= Main.maxTilesY || !Main.tile[x, y].HasTile)
            {
                _cells[index] = default;
                continue;
            }
            Tile tile = Main.tile[x, y];
            int type = tile.TileType;
            int paint = tile.TileColor | (tile.IsTileFullbright ? 64 : 0) | (tile.IsActuated ? 128 : 0);
            _cells[index] = new Color(type & 255, type >> 8, paint, Main.tileStone[type] ? 128 : 255);
        }
        _materials.SetData(_cells);
    }
}
