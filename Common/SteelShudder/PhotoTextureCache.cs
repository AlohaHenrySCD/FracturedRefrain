using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.SteelShudder;

internal static class PhotoTextureCache
{
    private const int Limit = 32;
    private const int SlotsPerTexture = PhotoFrameEntity.Limit / Limit;
    private static readonly Texture2D[] Textures = new Texture2D[Limit];
    private static readonly Dictionary<ulong, (int Slot, ulong Used)> Entries = new();
    private static ulong nextRequest, stamp, beforeDraw;

    internal static void BeginDraw() => beforeDraw = stamp;

    internal static Texture2D Upload(byte[] pixels)
    {
        var texture = new Texture2D(Main.instance.GraphicsDevice, PhotoCodec.Width, PhotoCodec.Height);
        try
        {
            texture.SetData(PhotoCodec.Decode(pixels));
            return texture;
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    // Each texture has room for three more prints when a deferred batch needs
    // more than 32 at once. Never replace pixels already referenced by that batch.
    internal static int Reserve(ulong id)
    {
        int slot = Entries.Count;
        if (slot >= Limit)
        {
            var oldest = Entries.MinBy(pair => pair.Value.Used);
            if (oldest.Value.Used <= beforeDraw)
            {
                slot = oldest.Value.Slot;
                Entries.Remove(oldest.Key);
            }
            else if (slot >= PhotoFrameEntity.Limit) return -1;
        }
        Entries[id] = (slot, ++stamp);
        return slot;
    }

    internal static Texture2D Get(PhotoFrameEntity frame, out Rectangle source)
    {
        source = default;
        ulong id = frame.Picture.PhotoId;
        if (id == 0) return null;
        bool found = Entries.TryGetValue(id, out var entry);
        if (!found && !frame.Picture.Valid)
        {
            ulong now = Main.GameUpdateCount;
            if (Main.netMode == NetmodeID.MultiplayerClient && now >= nextRequest && now >= frame.RequestedUntil)
            {
                nextRequest = now + 5;
                frame.RequestedUntil = now + 180;
                SteelNetwork.RequestPhoto(frame);
            }
            return null;
        }
        int slot = found ? entry.Slot : Reserve(id);
        if (slot < 0) return null;
        source = new(0, slot / Limit * PhotoCodec.Height, PhotoCodec.Width, PhotoCodec.Height);
        int index = slot % Limit;
        if (found)
        {
            Entries[id] = (slot, ++stamp);
            return Textures[index];
        }
        var texture = Textures[index] ??= new Texture2D(Main.instance.GraphicsDevice,
            PhotoCodec.Width, PhotoCodec.Height * SlotsPerTexture);
        Color[] colors = PhotoCodec.Decode(frame.Picture.Pixels);
        texture.SetData(0, source, colors, 0, colors.Length);
        return texture;
    }

    internal static void Clear()
    {
        for (int i = 0; i < Textures.Length; i++)
        {
            Textures[i]?.Dispose();
            Textures[i] = null;
        }
        Entries.Clear();
        nextRequest = beforeDraw = stamp = 0;
    }
}
