using System.Numerics;

foreach (float scale in new[] { .75f, 1f, 1.5f })
{
    Main.UIScale = scale;
    new Ticket().Run();
}
Console.WriteLine("PASS ticket frame order, no-draw updates, buttons, focus and other UI");

class Ticket
{
    // HOOKS
    const string Path = "";
    bool CanView(Player p) => Main.hasFocus;

    // No DoDraw between updates. Only vanilla CopyInto releases blockMouse.
    bool Frame(Point sample, bool down, bool focus = true)
    {
        UpdateUI(null); // Previous cursor and button state.
        Main.hasFocus = focus;
        Main.mouseX = sample.X;
        Main.mouseY = sample.Y;
        Main.mouseLeft = down;
        PostUpdateInput();
        bool use = focus && down && !Main.blockMouse && !Main.LocalPlayer.mouseInterface;
        if (focus && !down) Main.blockMouse = false;
        return use && !CapturesUse;
    }

    public void Run()
    {
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }
        Point Button(Action action)
        {
            int width = (int)(Main.screenWidth / Main.UIScale), height = (int)(Main.screenHeight / Main.UIScale);
            var r = Bounds(action, CentreFor(width, height), ScaleFor(width, height));
            return new((int)((r.X + r.Width / 2) * Main.UIScale), (int)((r.Y + r.Height / 2) * Main.UIScale));
        }

        Point paper = new(400, 162), outside = new(10, 570);
        Main.gameMenu = false;
        overStub = false;
        Show(View.Front);
        Frame(paper, false);
        Check(!showStub && !overStub, "no cart stub during ticket");
        Check(Frame(outside, true), "move out and click immediately");
        Frame(outside, false);
        Check(!Frame(paper, true) && Main.blockMouse && view == View.Front, "move in and click paper");
        Check(!Frame(outside, true), "hold outside");
        Frame(outside, false);
        Check(Frame(outside, true), "release then click outside without drawing");
        Frame(outside, false);
        Main.LocalPlayer.mouseInterface = true;
        Check(!Frame(Button(Action.Turn), true) && view == View.Front && Main.LocalPlayer.mouseInterface, "other UI");
        Frame(outside, false);
        Main.LocalPlayer.mouseInterface = false; // Simulated DoDraw.
        Check(!Frame(Button(Action.Turn), true) && view == View.Back, "turn");
        Check(!Frame(Button(Action.Turn), true) && view == View.Back, "no repeat");
        Frame(outside, false);
        Check(!Frame(Button(Action.Unfold), true) && view == View.Unfolded, "unfold");
        Frame(outside, false);
        Check(!Frame(Button(Action.Replay), true) && view == View.Ride, "replay");
        Frame(outside, false);
        Check(!Frame(Button(Action.Skip), true) && view == View.Front, "skip");
        Frame(outside, false);
        Check(!Frame(Button(Action.Close), true) && view == View.Hidden, "close");
        Check(!Frame(outside, true), "retain capture through close");
        Frame(outside, false);
        Show(View.Front);
        Check(!Frame(Button(Action.Turn), true, false) && view == View.Front, "focus lost");
        Check(!Frame(outside, false) && view == View.Hidden, "hide after losing focus");
    }
}

record struct Point(int X, int Y)
{
    public Vector2 ToVector2() => new(X, Y);
}
record struct Rectangle(int X, int Y, int Width, int Height)
{
    public bool Contains(Point p) => p.X >= X && p.X < X + Width && p.Y >= Y && p.Y < Y + Height;
}
static class Main
{
    public static bool gameMenu, mouseLeft, blockMouse, mouseLeftRelease, hardMode = true, hasFocus = true;
    public static int mouseX, mouseY, screenWidth = 800, screenHeight = 600;
    public static float UIScale;
    public static Player LocalPlayer = new();
}
class Player
{
    public bool mouseInterface;
    public MidnightTrainPlayer GetModPlayer<T>() => new();
}
class MidnightTrainPlayer
{
    public bool Unread => false;
    public bool HasTicket => true;
    public void MarkRead() { }
}
static class PrehardmodeCluesPlayer { public static bool Danger(Player player) => false; }
class GameTime { }
class SoundStyle { public SoundStyle(string path) { } public float Volume; }
static class SoundEngine { public static void PlaySound(object sound) { } }
enum SoundID { MenuTick }
