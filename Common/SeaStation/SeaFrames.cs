using System;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.Common.SeaStation.SeaContext;

namespace FracturedRefrain.Common.SeaStation;

// The game thread owns the FNA texture. A worker owns the offscreen context.
// A single outstanding request keeps slow devices from queuing stale frames.
internal sealed class SeaFrames : IDisposable
{
    private readonly AutoResetEvent wake = new(false);
    private readonly byte[] rgba = new byte[Width * Full * 4];
    private readonly Thread worker;
    private volatile bool finished, closing;
    private bool busy, ready;
    private int rows;
    internal bool CloseUp { get; private set; }
    private float hour, wave, opening, detail;
    private Exception failure;
    private int last = -1;
    private readonly Texture2D frame;

    internal static SeaFrames Create(Mod mod, GraphicsDevice device)
    {
        if (!OperatingSystem.IsWindows()) return null;
        string directory = Path.Combine(Main.SavePath, "SeaStation");
        string[] names = ["Station", "Day", "Dusk", "First", "Blue", "Reflection"];
        string PathOf(string name) => Path.Combine(directory, name + ".png");
        if (!Array.TrueForAll(names, name => File.Exists(PathOf(name)))) return null;
        Image Read(string name)
        {
            using var stream = File.OpenRead(PathOf(name));
            using var texture = Texture2D.FromStream(device, stream);
            var pixels = new byte[texture.Width * texture.Height * 4];
            texture.GetData(pixels);
            return new Image(texture.Width, texture.Height, pixels);
        }
        var inputs = new System.Collections.Generic.List<Image>(9);
        foreach (string name in names) inputs.Add(Read(name));
        var room = SeaRoom.Art;
        var rgba = new byte[room.Width * room.Height * 4];
        room.GetData(rgba);
        inputs.Add(new Image(room.Width, room.Height, rgba));
        if (File.Exists(PathOf("CanopyDetail")) && File.Exists(PathOf("CabinDetail")))
        {
            try
            {
                var canopy = Read("CanopyDetail");
                var cabin = Read("CabinDetail");
                inputs.Add(canopy);
                inputs.Add(cabin);
            }
            catch (Exception ex)
            {
                mod.Logger.Warn("Cannot read close-ups, keeping the original station artwork", ex);
            }
        }
        string code = Encoding.UTF8.GetString(mod.GetFileBytes("Assets/Effects/SeaStation.glsl"));
        return new SeaFrames(device, code, inputs.ToArray());
    }

    private SeaFrames(GraphicsDevice device, string code, Image[] inputs)
    {
        frame = new Texture2D(device, Width, Full);
        worker = new Thread(() => Render(code, inputs)) { IsBackground = true, Name = "SeaStation" };
        worker.Start();
    }

    private void Render(string code, Image[] inputs)
    {
        try
        {
            using var context = new SeaContext();
            context.Start(code, inputs);
            Array.Clear(inputs);
            while (true)
            {
                wake.WaitOne();
                if (closing) return;
                context.Render(hour, wave, opening, detail, rows, rgba);
                finished = true;
            }
        }
        catch (Exception ex)
        {
            failure = ex;
            finished = true;
        }
    }

    internal Texture2D Update()
    {
        if (finished)
        {
            if (failure != null) throw new InvalidOperationException("Could not render sea", failure);
            frame.SetData(0, new Microsoft.Xna.Framework.Rectangle(0, 0, Width, rows), rgba, 0, Width * rows * 4);
            CloseUp = rows == Full;
            ready = true;
            busy = finished = false;
        }
        int tick = SeaVisit.Ticks;
        if (!busy && (last < 0 || Math.Abs(tick - last) >= 2))
        {
            last = tick;
            // Ship the extra strip only while zoomed in. Switch tile UVs
            // after the corresponding worker frame actually arrives.
            detail = SeaCamera.Detail;
            rows = detail > 0 ? Full : DetailStart;
            hour = SeaVisit.Hour;
            wave = SeaVisit.WaveTime;
            opening = SeaCamera.Opening;
            busy = true;
            wake.Set();
        }
        return ready ? frame : null;
    }

    public void Dispose()
    {
        closing = true;
        wake.Set();
        worker.Join();
        wake.Dispose();
        Main.QueueMainThreadAction(frame.Dispose);
    }
}
