using System;
using System.Buffers.Binary;
using System.IO;
using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using FracturedRefrain.Common.Hardmode.Engineer;
using static FracturedRefrain.Common.Visuals.BattleSkyRules;

static void Check(bool condition, string reason)
{
    if (!condition)
        throw new InvalidOperationException(reason);
}

var opening = Drapery(Act.Hunt, 1200, -1);
var crossing = Drapery(Act.Cross, 0, -1);
var falling = Drapery(Act.Cage, 30, -1);
Check(opening.Opening == 1 && crossing.Crossing == 1 && falling.Falling == 1, "Three distinct acts");
Check(Drapery(Act.Cross, -TailorRules.Turn, -1) == opening, "Enter Cross without flashing");
Check(Drapery(Act.Cross, 840, -1) == crossing && Drapery(Act.Cage, 840, 58) == falling,
    "Joining mid-fight must skip earlier turns");
Check(Drapery(Act.Stitch, 0, -1) == crossing && Drapery(Act.Curtain, 0, -1) == falling,
    "Winding up keeps the current act");
Check(Drapery(Act.Stitch, TailorRules.Weave, -1) == Drapery(Act.Sever, 0, -1) &&
    Drapery(Act.Sever, 15, -1) == Drapery(Act.Cage, 0, -1), "Unbroken knot and release");
foreach (int broken in new[] { 1, 124, TailorRules.Weave - 1 })
{
    int end = Math.Min(TailorRules.Weave, broken + TailorRules.Recoil);
    Check(Drapery(Act.Stitch, end, broken) == Drapery(Act.Stunned, 0, broken), "Keep recoil across stun");
    Check(Drapery(Act.Stunned, 22, broken) == Drapery(Act.Stunned, TailorRules.Reattach, broken),
        "Skipping the spent stun must not jump the hanging stars");
    Check(Drapery(Act.Stunned, TailorRules.StunDuration, broken) == Drapery(Act.Cage, 0, broken),
        "Reattach before falling");
}
Check(Drapery(Act.Curtain, TailorRules.Weave, -1) == Drapery(Act.Shatter, 0, -1) &&
    Drapery(Act.Shatter, 36, -1).Part == 1, "Final parting starts taut and finishes offscreen");
foreach (Act act in Enum.GetValues<Act>())
for (int tick = -TailorRules.Turn; tick < 400; tick++)
{
    var cue = Drapery(act, tick, 120);
    Check(cue.Opening + cue.Crossing + cue.Falling == 1f &&
        cue.Tension is >= 0 and <= 1 && cue.Slack is >= 0 and <= 1 && cue.Part is >= 0 and <= 1,
        "Keep blend weights bounded");
}
for (int i = 0; i < 40; i++)
for (int step = 0; step <= 100; step++)
{
    float seed = i * .618034f % 1f;
    var up = ThreadPath(crossing, false, i, step / 100f, seed);
    var down = ThreadPath(falling, true, i, step / 100f, seed);
    Check(up.Edge < .18f && down.Edge < .18f && up.Dy < 0 && down.Dy > 0,
        "The two currents must stay at the edges and travel in opposite directions");
}
for (int phase = 1; phase <= 3; phase++)
{
    Check(Heat(phase, 1200) == (phase - 1) * .5f, "Late join at stable temperature");
    if (phase > 1) Check(Heat(phase, 0) == Heat(phase - 1, 1200), "Smooth temperature change");
    for (int port = 0; port < 3; port++)
    for (int clock = 0; clock <= FoundrySalvo.Period * 2; clock++)
    {
        int age = FoundrySalvo.VentAge(phase, clock, port);
        float pressure = Vent(phase, clock, port).Pressure;
        Check(pressure is >= 0 and <= 1 && (pressure > 0) == (age is > 0 and < 30),
            "Vent only during the corresponding hull release and its short wake");
    }
}
Check(!CameraCut(18, -12, 800, 600) && CameraCut(-401, 0, 800, 600) && CameraCut(0, 301, 800, 600),
    "Rebase parallax on cuts, not ordinary motion");
Check(Advance(0, null, null, 1, true) == default, "No ready image must leave the original sky intact");
foreach (bool velvet in new[] { true, false })
{
    float alpha = 0;
    for (int i = 0; i < 48; i++)
    {
        var enter = Advance(alpha, i == 0 ? null : velvet, velvet, 1, false);
        Check(enter.TakeNext && enter.Activate == (i == 0) && enter.Opacity > alpha, "Activate only on entry");
        alpha = enter.Opacity;
    }
    Check(Math.Abs(alpha - 1) < .000001f, "Fade in over 48 ticks");
    Check(Advance(alpha, velvet, velvet, 1, true).Activate, "Move in front of a newly active firmament");
    Check(Advance(alpha, velvet, velvet, 0, false) == default, "Immediate priority loss");
    Check(Advance(alpha, velvet, velvet, .25f, false).Opacity == .25f, "Surface cap");
    var leave = Advance(alpha, velvet, null, 1, false);
    var resume = Advance(leave.Opacity, velvet, velvet, 1, false);
    Check(!resume.Activate && resume.TakeNext && resume.Opacity > leave.Opacity, "Resume without registration");
    for (int i = 0; i < 36; i++)
    {
        var exit = Advance(alpha, velvet, !velvet, 1, false);
        Check(!exit.Activate && !exit.TakeNext && exit.Opacity < alpha, "No overlap while changing scenes");
        alpha = exit.Opacity;
    }
    Check(alpha == 0 && Advance(0, null, !velvet, 1, false).Activate, "Fresh activation after exit");

    string image = velvet ? "Velvet.png" : "Foundry.png";
    using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, image));
    byte[] header = new byte[24];
    stream.ReadExactly(header);
    int w = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16));
    int h = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20));
    foreach (var (width, height) in new[] { (640, 480), (800, 600), (1366, 768), (1920, 1080), (3440, 1440), (5120, 1440) })
    foreach (int x in new[] { -1, 0, 1 })
    foreach (int y in new[] { -1, 0, 1 })
    {
        var rect = Cover(width, height, w, h, velvet, x, y);
        Check(rect.X <= 0 && rect.Y <= 0 && rect.X + rect.Width >= width && rect.Y + rect.Height >= height,
            $"{image} exposes an edge at {width}x{height} ({x}, {y})");
        Check(Math.Abs(rect.Width * h - rect.Height * w) <= Math.Max(w, h), "Preserve the original aspect ratio");
        if (velvet && width > height * 3)
            Check(rect.Y >= -.105f * rect.Height && rect.Y < -.15f * height, "Frame the hem above the action");
        else if (velvet)
            Check(rect.Y >= -.05f * height, "Keep the embroidered hem visible");
        else
        {
            for (int port = 0; port < 3; port++)
            foreach (bool left in new[] { true, false })
            {
                var mouth = Mouth(port, left);
                float u = (rect.X + mouth.X * rect.Width / (float)w) / width;
                float v = (rect.Y + mouth.Y * rect.Height / (float)h) / height;
                Check(u is > 0 and < 1 && (left ? u < .25f : u > .75f) && v is > 0 and < 1,
                    $"Vent {port} cropped or over the fight at {width}x{height}");
            }
        }
    }
}
Console.WriteLine("Battle skies passed three acts, recoil, pressure, camera cuts, transitions and 108 crops.");
