using System;
using System.Buffers.Binary;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.SteelShudder;

internal static class PhotoCodec
{
    internal const byte Version = 1;
    internal const int Width = 96, Height = 54, Bytes = Width * Height * 2;

    internal static byte[] Encode(ReadOnlySpan<Color> source, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height != source.Length)
            throw new ArgumentException("Invalid photo dimensions");
        double scale = Math.Min((double)Width / width, (double)Height / height);
        int w = Math.Max(1, (int)Math.Round(width * scale, MidpointRounding.AwayFromZero));
        int h = Math.Max(1, (int)Math.Round(height * scale, MidpointRounding.AwayFromZero));
        byte[] data = new byte[Bytes];
        // Average each source rectangle before quantizing. Empty margins stay black.
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int left = (int)((long)x * width / w), top = (int)((long)y * height / h);
            int right = Math.Max(left + 1, (int)((long)(x + 1) * width / w));
            int bottom = Math.Max(top + 1, (int)((long)(y + 1) * height / h));
            long r = 0, g = 0, b = 0;
            for (int row = top; row < bottom; row++)
            for (int col = left; col < right; col++)
            {
                Color pixel = source[row * width + col];
                r += pixel.R;
                g += pixel.G;
                b += pixel.B;
            }
            int count = (right - left) * (bottom - top);
            ushort rgb = (ushort)(((r / count >> 3) << 11) | ((g / count >> 2) << 5) | (b / count >> 3));
            int index = (y + (Height - h) / 2) * Width + x + (Width - w) / 2;
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(index * 2), rgb);
        }
        return data;
    }

    internal static Color[] Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length != Bytes) throw new InvalidDataException("Invalid RGB565 photo size");
        Color[] pixels = new Color[Width * Height];
        for (int i = 0; i < pixels.Length; i++)
        {
            int rgb = BinaryPrimitives.ReadUInt16LittleEndian(data[(i * 2)..]);
            int r = rgb >> 11, g = (rgb >> 5) & 63, b = rgb & 31;
            pixels[i] = new Color((r << 3) | (r >> 2), (g << 2) | (g >> 4), (b << 3) | (b >> 2));
        }
        return pixels;
    }
}

internal readonly record struct Photo(byte Version, ulong PhotoId, byte[] Pixels)
{
    internal bool Valid => Version == PhotoCodec.Version && PhotoId != 0 && Pixels?.Length == PhotoCodec.Bytes;
    internal Photo Copy() => Valid ? this with { Pixels = (byte[])Pixels.Clone() } : default;

    internal void Save(TagCompound tag)
    {
        if (!Valid) return;
        tag["Version"] = Version;
        tag["PhotoId"] = unchecked((long)PhotoId);
        tag["Pixels"] = (byte[])Pixels.Clone();
    }

    internal static Photo Load(TagCompound tag) =>
        tag.TryGet("Version", out object v) && v is byte version &&
        tag.TryGet("PhotoId", out object key) && key is long id &&
        tag.TryGet("Pixels", out object data) && data is byte[] pixels
            ? new Photo(version, unchecked((ulong)id), pixels).Copy() : default;

    internal void Write(BinaryWriter writer, bool includePixels)
    {
        writer.Write(Version);
        writer.Write(PhotoId);
        if (includePixels) writer.Write(Valid ? Pixels : new byte[PhotoCodec.Bytes]);
    }

    internal static Photo Read(BinaryReader reader, bool includePixels)
    {
        // ItemIO.SafeRead supplies a bounded item payload. Tile entities share the
        // surrounding section stream, so only require enough bytes for their header.
        Stream stream = reader.BaseStream;
        if (stream.CanSeek && (includePixels ? stream.Length - stream.Position != 9 + PhotoCodec.Bytes
            : stream.Length - stream.Position < 9)) return default;
        byte version = reader.ReadByte();
        ulong id = reader.ReadUInt64();
        byte[] pixels = includePixels ? reader.ReadBytes(PhotoCodec.Bytes) : null;
        if (version != PhotoCodec.Version || id == 0 || includePixels && pixels.Length != PhotoCodec.Bytes)
            return default;
        return new(version, id, pixels);
    }
}
