using System;
using System.IO;
using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

internal static class PacketTests
{
    // GroveTests installs the headless mod registry and the two client slots.
    internal static void Run()
    {
        const PacketType probe = (PacketType)147;
        int receivedSize = 0;
        void Receive(BinaryReader reader, int sender, int size)
        {
            if (sender != 256 || size is not (4 or 32) || reader.ReadByte() != 42)
                throw new InvalidOperationException("Module packet frame");
            receivedSize = size;
        }

        static long Read(PacketType type, int size, int available)
        {
            // One-byte mod ID, with optional unrelated bytes after the declared frame.
            using var frame = new MemoryStream([(byte)(4 + size), 0, 250, 0, (byte)type, 42, .. new byte[available - 2]]);
            frame.Position = 4;
            PacketHandler.Handle(new BinaryReader(frame), Main.netMode == NetmodeID.Server ? 1 : 256);
            return frame.Position - 4;
        }

        Main.netMode = NetmodeID.MultiplayerClient;
        PacketHandler.Register(probe, Receive);
        foreach (PacketType type in new[] { PacketType.Reserved, PacketType.SkyAiEvent, PacketType.SilverJugResult, probe })
        {
            try
            {
                PacketHandler.Register(type, Receive);
                throw new InvalidOperationException($"Packet ID collision: {type}");
            }
            catch (ArgumentException) { }
        }

        Read(probe, 4, 32);
        if (receivedSize != 4)
            throw new InvalidOperationException("Module packet size includes unrelated data");
        Read(probe, 32, 32);
        if (receivedSize != 32)
            throw new InvalidOperationException("TrailState intercepted a module packet");

        receivedSize = 0;
        Read(probe, 0, 32);
        Read(probe, 32, 31);
        ModContent.GetInstance<FracturedRefrain.FracturedRefrain>().Unload();
        Read(probe, 4, 4);
        if (receivedSize != 0 || Read(PacketType.TrailState, 32, 32) != 32)
            throw new InvalidOperationException("Frame bounds, module cleanup or TrailState length");

        // Lengths that the old global filter rejected must not reach any legacy payload reader.
        foreach (int mode in new[] { NetmodeID.MultiplayerClient, NetmodeID.Server })
        {
            Main.netMode = mode;
            foreach (PacketType type in Enum.GetValues<PacketType>())
            {
                if ((byte)type >= (byte)probe)
                    continue;
                foreach (int size in new[] { 4, 12, 15, 16, 17, 18, 20, 31, 32, 33 })
                {
                    if (mode == NetmodeID.MultiplayerClient && type == PacketType.TrailState && size == 32)
                        continue;
                    if (Read(type, size, 33) != 1)
                        throw new InvalidOperationException($"Unexpected payload read: {type}, {size} B, mode {mode}");
                }
            }
        }
        Main.netMode = NetmodeID.SinglePlayer;
        Console.WriteLine("PASS  Module registration, frame bounds, unload, legacy sizes and TrailState");
    }
}
