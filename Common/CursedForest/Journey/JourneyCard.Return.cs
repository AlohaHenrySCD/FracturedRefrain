using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class JourneyCard
{
    // A double-click in one spot can only open and cancel the prompt.
    private static readonly Rectangle ReturnTab = new(248, 18, 94, 30);
    private static readonly Rectangle Depart = new(630, 188, 122, 34);
    private static bool confirming, leftDown;

    private static Rectangle ButtonAt(Rectangle rect, Vector2 origin, float scale) =>
        new((int)(origin.X + rect.X * scale), (int)(origin.Y + rect.Y * scale),
            (int)(rect.Width * scale), (int)(rect.Height * scale));

    // Item use can see a newer click than UpdateUI. If the mouse just moved
    // onto a button, let the next UI tick handle it instead of folding the map.
    private static bool OverReturnButton()
    {
        float ui = 1f / Main.UIScale;
        var (scale, _, origin) = ChartLayout((int)(PlayerInput.RealScreenWidth * ui),
            (int)(PlayerInput.RealScreenHeight * ui));
        Point cursor = new((int)(PlayerInput.MouseX * ui), (int)(PlayerInput.MouseY * ui));
        return ButtonAt(ReturnTab, origin, scale).Contains(cursor) ||
            confirming && ButtonAt(Depart, origin, scale).Contains(cursor);
    }

    public override void UpdateUI(GameTime gameTime)
    {
        // Both UpdateUI and the ticket layer use UI coordinates.
        if (chartTicks == 0 || Main.gameMenu || !Main.hasFocus || Main.drawingPlayerChat ||
            Main.ingameOptionsWindow || !ForestStory.Exploring || !Readable ||
            !route.IsLoaded || !pins.IsLoaded || Main.LocalPlayer.dead || Main.LocalPlayer.ghost)
        {
            confirming = false;
            leftDown = true;
            return;
        }

        bool pressed = Main.mouseLeft && !leftDown;
        leftDown = Main.mouseLeft;
        var (scale, fade, origin) = ChartLayout(Main.screenWidth, Main.screenHeight);
        bool tab = ButtonAt(ReturnTab, origin, scale).Contains(Main.mouseX, Main.mouseY);
        if (!tab && !(confirming && ButtonAt(Depart, origin, scale).Contains(Main.mouseX, Main.mouseY)))
            return;

        Main.LocalPlayer.mouseInterface = true;
        if (!pressed || fade < .9f)
            return;
        Main.mouseLeftRelease = false;
        SoundEngine.PlaySound(SoundID.MenuTick);
        if (tab)
        {
            confirming = !confirming;
            chartTicks = ChartLife - 10;
            direction = null;
            return;
        }

        confirming = false;
        chartTicks = 0;
        if (ForestCommand.PassageError == null)
            ForestWorld.Passage.Cross();
    }
}
