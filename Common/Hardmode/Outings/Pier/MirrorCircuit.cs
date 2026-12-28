using System.IO;

namespace FracturedRefrain.Common.Hardmode.Outings;

// Each row has a single inlet at its outer end. Returning light exits through
// that inlet, so only the forward ray can power the next mirror.
internal sealed class MirrorCircuit
{
    internal const int Exposure = 4 * 60;
    internal readonly byte[] Direction = new byte[6];
    internal readonly ushort[] Revision = new ushort[6];
    internal readonly byte[] Charge = new byte[3];
    internal byte Fog { get; private set; }
    internal bool Finished => Charge[0] == Exposure && Charge[1] == Exposure && Charge[2] == Exposure;
    internal bool Clouded(int mirror) => (Fog & (1 << mirror)) != 0;

    private int decay;

    internal void Click(int mirror, bool reverse = false)
    {
        if (Clouded(mirror))
            Fog &= (byte)~(1 << mirror);
        else
            Direction[mirror] = (byte)((Direction[mirror] + (reverse ? 3 : 1)) % 4);
        Revision[mirror]++;
    }

    // Directions clockwise from north. A splitter also emits 90 degrees clockwise.
    internal int Trace(int tier, out int reached)
    {
        reached = 0;
        int lower = 0, upper = 0;
        for (int row = 0; row <= (tier == 2 ? 1 : 0); row++)
        for (int step = 0; step < 3; step++)
        {
            int mirror = row == 0 ? step : 5 - step;
            reached |= 1 << mirror;
            if (Clouded(mirror)) break;
            int dir = Direction[mirror];
            if (row == 0)
            {
                if (dir == 0 || (tier == 1 && dir == 3)) lower |= 1 << step;
                if (dir != 1 && !(tier == 1 && dir == 0)) break;
            }
            else
            {
                if (dir == 2) upper |= 1 << (2 - step);
                if (dir != 3) break;
            }
        }
        return lower | upper << 3;
    }

    internal static int Receivers(int tier, int rays) => tier switch
    {
        1 => rays is 3 or 5 or 6 ? rays : 0,
        2 => rays & (rays >> 3),
        _ => rays
    };

    // Fog pauses the whole exposure. Turning away from a clear path loses
    // unfinished progress. A lit lamp can still be the splitter's second target.
    internal bool Expose(int tier)
    {
        if (Fog != 0) return false;
        decay = (decay + 1) % 6;
        int mask = Receivers(tier, Trace(tier, out _));
        bool changed = false;
        for (int lamp = 0; lamp < 3; lamp++)
        {
            if (Charge[lamp] == Exposure) continue;
            if ((mask & (1 << lamp)) == 0)
            {
                if (decay == 0 && Charge[lamp] > 0)
                    changed |= --Charge[lamp] == 0;
                continue;
            }
            if (++Charge[lamp] == Exposure / 2)
            {
                int mirror = tier == 2 && lamp == 1 ? 4 : lamp;
                Fog |= (byte)(1 << mirror);
                Revision[mirror]++;
                changed = true;
            }
            changed |= Charge[lamp] == Exposure;
        }
        return changed;
    }

    internal void Send(BinaryWriter writer)
    {
        writer.Write(Fog);
        writer.Write(Direction);
        foreach (ushort revision in Revision) writer.Write(revision);
        writer.Write(Charge);
    }

    internal void Receive(BinaryReader reader)
    {
        Fog = reader.ReadByte();
        for (int i = 0; i < Direction.Length; i++) Direction[i] = reader.ReadByte();
        for (int i = 0; i < Revision.Length; i++) Revision[i] = reader.ReadUInt16();
        for (int i = 0; i < Charge.Length; i++) Charge[i] = reader.ReadByte();
    }
}
