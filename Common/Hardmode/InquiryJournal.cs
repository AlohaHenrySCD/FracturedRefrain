using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.Foundry;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using static FracturedRefrain.Common.Hardmode.Expedition;

namespace FracturedRefrain.Common.Hardmode;

// Only the bookmark and layout belong to the reader. All entries follow WorldData.
[Autoload(Side = ModSide.Client)]
public sealed class InquiryJournal : ModSystem
{
    private const string Journal = Prefix + "Journal.";
    private readonly record struct Page(string Key, int Icon, string Text, string Hint);
    private readonly List<Page> pages = new();
    private (Record, bool, string, string, GameCulture, int) snapshot;
    private string progress;
    private int page;
    private bool open, leftDown, rightDown;
    private Rectangle panel, previous, next, close;

    internal static void Toggle()
    {
        if (Main.netMode == NetmodeID.Server) return;
        var journal = ModContent.GetInstance<InquiryJournal>();
        journal.open = !journal.open && CanRead();
        journal.leftDown = Main.mouseLeft;
        journal.rightDown = Main.mouseRight;
    }

    private static bool CanRead() =>
        !Main.gameMenu && !Main.hideUI && !Main.playerInventory && !Main.mapFullscreen && !Main.inFancyUI &&
        !Main.drawingPlayerChat && Main.hardMode && ShatteredFirmamentSystem.InMainWorld &&
        Main.LocalPlayer is { active: true, dead: false, ghost: false, talkNPC: < 0, HeldItem.ModItem: ReaderIndex };

    public override void OnWorldUnload() => ClearWorld();
    public override void ClearWorld()
    {
        open = leftDown = rightDown = false;
        page = 0;
        pages.Clear();
        snapshot = default;
        progress = null;
    }

    private static string Label(string key) => Language.GetTextValue(Journal + key);
    private static string Read(string key) => Language.GetTextValue(Prefix + key);

    private void Refresh()
    {
        string repair = RepairHint(Main.LocalPlayer);
        string reader = ReaderHint(Main.LocalPlayer);
        var state = (Records, NPC.downedMoonlord, repair, reader, Language.ActiveCulture, panel.Width);
        if (snapshot == state) return;
        snapshot = state;
        string bookmark = pages.Count > 0 ? pages[page].Key : null;
        pages.Clear();

        string Wrap(string value) => FontAssets.MouseText.Value.CreateWrappedText(value.Trim(),
            (panel.Width - 60) / .9f, Language.ActiveCulture.CultureInfo);
        void Add<T>(string key, string text, string hint = "") where T : ModItem =>
            pages.Add(new Page(key, ModContent.ItemType<T>(), Wrap(text), Wrap(hint)));

        bool ticket = Has(Record.Ticket) || Has(Record.Message);
        int easy = Convert.ToInt32(Has(Record.Watch)) + Convert.ToInt32(Has(Record.Engineer));
        int medium = Convert.ToInt32(ticket) + Convert.ToInt32(Has(Record.Archive));
        int hard = Convert.ToInt32(Has(Record.Seam)) + Convert.ToInt32(Has(Record.Reader));
        progress = Language.GetTextValue(Journal + "Progress", easy + medium + hard, easy, medium, hard);

        if (Has(Record.Watch))
            Add<ReaderIndex>("Watch", Language.GetTextValue(WatchLine));
        else
            Add<ReaderIndex>("Unknown", "", Label("AskFer"));
        if (Has(Record.Engineer))
            Add<WorkOrder>("Engineer", Language.GetTextValue("Mods.FracturedRefrain.Items.OverloadCore.Tooltip")
                + "\n" + Read("Blueprint"), Label("AskGuide"));
        else
            Add<ReaderIndex>("Unknown", "", Label("Night"));

        if (ticket)
            Add<OldAdmission>("Ticket", Read("Ticket"));
        else if (Has(Record.Captain))
            Add<SignedBall>("Souvenir", "", Label("Inspect"));
        else
            Add<ReaderIndex>("Unknown", "", Label("Sea"));
        if (Has(Record.Archive))
            Add<ReaderIndex>("Archive", Read("Archive"));
        else
            Add<ReaderIndex>("Unknown", "", Read(reader));

        string survey = "";
        if (Has(Record.West)) survey += Language.GetTextValue(Prefix + "West", SiteX) + "\n";
        if (Has(Record.East)) survey += Language.GetTextValue(Prefix + "East", SiteY) + "\n";
        if (Has(Record.Seam)) survey += Read("Seam");
        // A viewer in the inventory does not prove the reader has seen the loose cloth.
        string surveyHint = Has(Record.Seam | Record.Reader) ? Label("Revisit") : "";
        if (!Has(Record.Seam) || repair == "CopyOptic") surveyHint = Read(repair);
        if (Has(Record.Engineer) || survey.Length > 0)
            Add<SurveyLens>("Survey", survey, PatchEndingUnlocked ? "" : surveyHint);
        else
            Add<ReaderIndex>("Unknown", "", Read("NeedOrder"));
        string message = Has(Record.Message) ? Read("Message") : "";
        if (Has(Record.Reader))
            Add<BarnabyCard>("Reader", message + "\n" + Read("Borrower"), Read(reader));
        else if (Has(Record.Message))
            Add<UnfinishedPortrait>("Message", message, Read(reader));
        else
            Add<ReaderIndex>("Unknown", "", Has(Record.Archive) ? Read(reader) : Label("Trace"));

        if (PatchEndingUnlocked) Add<SkyOptic>("Patch", Read("Patch"));
        if (Has(Record.Doll)) Add<EmployeeBadge>("Doll", Read("DollNote"));
        if (Has(Record.Patrol)) Add<PatrolReport>("Patrol", Read("GuardNote"));
        if (Has(Record.Order)) Add<BrokenNeedle>("Order", Read("SeventhOrder"), Has(Record.Needle) ? "" : Read("Thread"));
        if (Has(Record.Needle)) Add<OldNeedle>("Needle", Read("MendNeedle"));
        if (NPC.downedMoonlord && PatchEndingUnlocked) Add<ReaderIndex>("Encore", Read("Encore"));
        if (NPC.downedMoonlord && FoundryEpilogueUnlocked) Add<OldNeedle>("Mended", Read("Mended"));

        // Keep an open appendix in view if another player discovers an earlier one.
        if (page >= 6) page = Math.Max(0, pages.FindIndex(p => p.Key == bookmark));
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (!open) return;
        if (!CanRead())
        {
            open = false;
            return;
        }

        // UpdateUI and InterfaceScaleType.UI already supply scaled screen and mouse coordinates.
        int width = Math.Min(600, Main.screenWidth - 24);
        int height = Math.Min(372, Main.screenHeight - 24);
        panel = new Rectangle((Main.screenWidth - width) / 2, (Main.screenHeight - height) / 2, width, height);
        int button = Math.Min(118, width / 4);
        previous = new Rectangle(panel.Left + 14, panel.Bottom - 50, button, 36);
        next = new Rectangle(panel.Right - button - 14, previous.Y, button, 36);
        close = new Rectangle(panel.Center.X - button / 2, previous.Y, button, 36);
        Refresh();

        bool left = Main.hasFocus && Main.mouseLeft && !leftDown;
        bool right = Main.hasFocus && Main.mouseRight && !rightDown;
        leftDown = Main.mouseLeft || !Main.hasFocus;
        rightDown = Main.mouseRight || !Main.hasFocus;
        Point mouse = new(Main.mouseX, Main.mouseY);
        if (!panel.Contains(mouse)) return;
        Main.LocalPlayer.mouseInterface = true;
        PlayerInput.LockVanillaMouseScroll(nameof(InquiryJournal));
        if (left) Main.mouseLeftRelease = false;
        if (right) Main.mouseRightRelease = false;
        if (right || left && close.Contains(mouse))
            open = false;
        else if (left && previous.Contains(mouse))
            page = (page + pages.Count - 1) % pages.Count;
        else if (left && next.Contains(mouse))
            page = (page + 1) % pages.Count;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!open || pages.Count == 0 || !CanRead()) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index,
            new LegacyGameInterfaceLayer("FracturedRefrain: Inquiry journal", Draw, InterfaceScaleType.UI));
    }

    private bool Draw()
    {
        var batch = Main.spriteBatch;
        var font = FontAssets.MouseText.Value;
        Point mouse = new(Main.mouseX, Main.mouseY);
        if (panel.Contains(mouse)) Main.LocalPlayer.mouseInterface = true;
        Page entry = pages[page];
        Utils.DrawInvBG(batch, panel, new Color(19, 37, 59, 245));
        var paper = new Rectangle(panel.X + 14, panel.Y + 52, panel.Width - 28, panel.Height - 110);
        Utils.DrawInvBG(batch, paper, new Color(47, 66, 93));
        Center(progress, panel.Center.X, panel.Top + 28, panel.Width - 42, Color.LightBlue);

        Texture2D icon = TextureAssets.Item[entry.Icon].Value;
        batch.Draw(icon, new Vector2(paper.Left + 30, paper.Top + 28), null, Color.White, 0,
            icon.Size() / 2, 34f / Math.Max(icon.Width, icon.Height), SpriteEffects.None, 0);
        string section = Label(page < 2 ? "Easy" : page < 4 ? "Medium" : page < 6 ? "Hard" : "Extra");
        Center(section + " · " + Label(entry.Key), paper.Center.X, paper.Top + 29, paper.Width - 162, Color.Wheat);
        Center($"{page + 1}/{pages.Count}", paper.Right - 44, paper.Top + 29, 62, Color.LightBlue);

        Vector2 body = font.MeasureString(entry.Text);
        Vector2 hint = font.MeasureString(entry.Hint);
        float scale = Math.Min(.9f, Math.Min((paper.Width - 32) / Math.Max(1, Math.Max(body.X, hint.X)),
            (paper.Height - 80) / Math.Max(1, body.Y + hint.Y)));
        var at = new Vector2(paper.Left + 16, paper.Top + 56);
        if (entry.Text.Length > 0) Utils.DrawBorderString(batch, entry.Text, at, Color.White, scale);
        if (entry.Hint.Length > 0)
            Utils.DrawBorderString(batch, entry.Hint, at + Vector2.UnitY * (body.Y * scale + 10), Color.LightGreen, scale);

        Button(previous, "Previous");
        Button(close, "Close");
        Button(next, "Next");
        return true;

        void Center(string text, int x, int y, int width, Color color) =>
            Utils.DrawBorderString(batch, text, new Vector2(x, y + 6), color,
                Math.Min(1, width / Math.Max(1, font.MeasureString(text).X)), .5f, .5f);

        void Button(Rectangle box, string key)
        {
            bool hover = box.Contains(mouse);
            Utils.DrawInvBG(batch, box, hover ? new Color(55, 127, 150) : new Color(47, 66, 93));
            Center(Label(key), box.Center.X, box.Center.Y, box.Width - 14, hover ? Color.Gold : Color.White);
        }
    }
}
