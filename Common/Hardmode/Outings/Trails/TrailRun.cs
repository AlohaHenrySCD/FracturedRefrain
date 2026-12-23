using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.Outings;

internal sealed class TrailRun(byte route)
{
    internal readonly byte Route = route;
    internal readonly Point[] Points = new Point[6];
    internal readonly byte[] Readings = new byte[3];
    internal int Count => Route == 2 ? 3 : 6;
    internal short Revision;
    internal byte Progress;
    internal Point Origin; // Host-only center for rechecking local terrain.
    internal int Sign; // Hidden until measured, never sent as a solution.
    internal int Away;
    internal bool Active => Progress > 0;
    internal int Left => (Progress - 1) % 5;
    internal int Right => (Progress - 1) / 5;
    internal bool Measured(int i) => ((Progress - 1) & (1 << i)) != 0;

    internal Vector2 Position(int index)
    {
        Vector2 center = Points[index].ToWorldCoordinates(16, 8);
        if (Route == 2 && index == 2) center.Y -= (Left + Right) * 4;
        return center;
    }

    internal byte Range(int station, int target) =>
        (byte)Math.Round(Vector2.Distance(Points[station].ToVector2(), Points[target].ToVector2()));

    internal bool UniqueReadings()
    {
        for (int i = 3; i < 6; i++)
        for (int j = 3; j < i; j++)
            if (Range(0, i) == Range(0, j) && Range(1, i) == Range(1, j) && Range(2, i) == Range(2, j))
                return false;
        return true;
    }

    internal const int ShortPull = 40;

    // Only the host calls Act. No state changes on a mistake or a stale request.
    internal string Act(int index, float pixels)
    {
        if (!Active || (uint)index >= Count || !float.IsFinite(pixels) || pixels < 0 ||
            pixels > (Route == 1 ? 40 : 96)) return "Closer";
        if (Route == 0)
        {
            if (index >= 3)
                return Progress != 8 ? "Measure" : index == Sign ? "Done" : "WrongSand";
            if (Measured(index)) return "Already";
            Readings[index] = Range(index, Sign);
            Progress += (byte)(1 << index);
        }
        else if (Route == 1)
        {
            if (index != Progress - 1) return "WrongIce";
            if (Progress == 6) return "Done";
            Progress++;
        }
        else
        {
            if (index == 2) return Progress == 25 ? "Done" : "Lift";
            int amount = pixels <= ShortPull ? 1 : 2;
            int next = (index == 0 ? Left : Right) + amount;
            if (next > 4) return "TooHigh";
            if (Math.Abs(next - (index == 0 ? Right : Left)) > 1) return "Tilt";
            Progress += (byte)(amount * (index == 0 ? 1 : 5));
        }
        return null;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Route);
        writer.Write(Revision);
        writer.Write(Progress);
        foreach (Point p in Points)
        {
            writer.Write((short)p.X);
            writer.Write((short)p.Y);
        }
        writer.Write(Readings);
    }

    internal static TrailRun Read(BinaryReader reader)
    {
        var run = new TrailRun(reader.ReadByte()) { Revision = reader.ReadInt16(), Progress = reader.ReadByte() };
        for (int i = 0; i < 6; i++) run.Points[i] = new Point(reader.ReadInt16(), reader.ReadInt16());
        for (int i = 0; i < 3; i++) run.Readings[i] = reader.ReadByte();
        return run;
    }

    internal bool Valid()
    {
        if (Route > 2 || Revision <= 0 || Route == 0 && Progress > 8 || Route == 1 && Progress > 6 ||
            Route == 2 && (Progress > 25 || Active && Math.Abs(Left - Right) > 1))
            return false;
        for (int i = 0; i < Points.Length; i++)
        {
            Point p = Points[i];
            if (!Active || i >= Count)
            {
                if (p != Point.Zero) return false;
                continue;
            }
            if (!WorldGen.InWorld(p.X, p.Y, 5) || Math.Abs(p.X - Points[0].X) > 36 ||
                Math.Abs(p.Y - Points[0].Y) > 24) return false;
            for (int j = 0; j < i; j++)
                if (p == Points[j]) return false;
        }
        for (int i = 0; i < 3; i++)
            if (Active && Route == 0 && Measured(i) ? Readings[i] is 0 or > 44 : Readings[i] != 0)
                return false;
        return true;
    }
}
