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
    private (Record, int, bool, string, string, string, GameCulture, int) snapshot;
    private string progress, suggestion;
    private int page;
    private bool open, leftDown, rightDown;
    private Rectangle panel, previous, next, close;

    internal static bool IsOpen => ModContent.GetInstance<InquiryJournal>().open;
    private readonly Rectangle[] tabs = new Rectangle[3];
    private static readonly string[] Sections = ["Main", "Extra", "Travel"];
    private static readonly int[] Starts = [0, 7, 12];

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
        Main.LocalPlayer is { active: true, dead: false, ghost: false, talkNPC: < 0 };

    public override void OnWorldUnload() => ClearWorld();
    public override void ClearWorld()
    {
        open = leftDown = rightDown = false;
        page = 0;
        pages.Clear();
        snapshot = default;
        progress = suggestion = null;
    }

    private static string Label(string key) => Language.GetTextValue(Journal + key);
    private static string Read(string key) => Language.GetTextValue(Prefix + key);

    private void Refresh()
    {
        string repair = RepairHint(Main.LocalPlayer);
        string reader = ReaderHint(Main.LocalPlayer);
        int mask = 0;
        for (int id = 1; id <= 18; id++)
            if (InvestigationWorldSystem.HasClue((InvestigationClue)id)) mask |= 1 << (id - 1);
        var clues = new InvestigationProgress(mask);
        string lead = JournalGuidance.Next(clues, Records,
            NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3,
            !FoundryWorld.Bounds.IsEmpty, NPC.downedGolemBoss, AzureLoongWorldSystem.Fate == AzureLoongFate.Spared, reader);
        var state = (Records, mask, NPC.downedMoonlord, repair, reader, lead, Language.ActiveCulture, panel.Width);
        if (snapshot == state) return;
        snapshot = state;
        pages.Clear();

        string Wrap(string value) => FontAssets.MouseText.Value.CreateWrappedText(value.Trim(),
            (panel.Width - 60) / .9f, Language.ActiveCulture.CultureInfo);
        void Add<T>(string key, string text, string hint = "") where T : ModItem =>
            pages.Add(new Page(key, ModContent.ItemType<T>(), Wrap(text), Wrap(hint)));

        int Count(int bits) => System.Numerics.BitOperations.PopCount((uint)(mask & bits));
        const int past = 0b001_001_001_001_001_001;
        progress = Language.GetTextValue(Journal + "Progress", clues.Total, Count(past), Count(past << 1), Count(past << 2));
        suggestion = lead == null ? null : Language.GetTextValue(Journal + "FollowUp",
            Label(lead.StartsWith("Travel", StringComparison.Ordinal) ? lead : "Tip." + lead));
        void Lead(string hint) => Add<ReaderIndex>("Unknown", "", hint);

        if (Has(Record.Archive)) Add<ReaderIndex>("Archive", Read("Archive"));
        else Lead(Read(reader));
        if (Has(Record.Watch)) Add<ReaderIndex>("Watch", Language.GetTextValue(WatchLine));
        else Lead(Label("AskFer"));

        if (Has(Record.Engineer))
        {
            string survey = Language.GetTextValue("Mods.FracturedRefrain.Items.OverloadCore.Tooltip") + "\n" + Read("Blueprint");
            if (Has(Record.West)) survey += "\n" + Language.GetTextValue(Prefix + "West", SiteX);
            if (Has(Record.East)) survey += "\n" + Language.GetTextValue(Prefix + "East", SiteY);
            Add<WorkOrder>(Has(Record.West | Record.East) ? "Survey" : "Engineer", survey, Read(repair));
        }
        else Lead(Label("Night"));

        if (Has(Record.Ticket)) Add<OldAdmission>("Ticket", Read("Ticket"));
        else Lead(Label(Has(Record.Captain) ? "Inspect" : "Sea"));
        if (Has(Record.Reader)) Add<BarnabyCard>("Reader", Read("Borrower"), Read(reader));
        else Lead(Read(reader));
        if (Has(Record.Seam)) Add<SurveyLens>("Survey", Read("Seam"), Read(repair));
        else Lead(Read(repair));
        if (Has(Record.Message)) Add<UnfinishedPortrait>("Message", Read("Message"), Read(reader));
        else Lead(Has(Record.Archive) ? Read(reader) : Label("Trace"));

        if (Has(Record.Doll)) Add<EmployeeBadge>("Doll", Read("DollNote"));
        else Lead(Label("OfficeLead"));
        if (Has(Record.Patrol)) Add<PatrolReport>("Patrol", Read("GuardNote"));
        else Lead(Label("PatrolLead"));
        if (Has(Record.Needle)) Add<OldNeedle>("Needle", Read("MendNeedle"));
        else Lead(Has(Record.Order) ? Read("Thread") : Label("ThreadLead"));
        if (PatchEndingUnlocked) Add<SkyOptic>("Patch", Read("Patch"));
        else Lead(Has(Record.Reader | Record.Seam) ? Label("Revisit") : Label("SkyLead"));
        if (Has(Record.Order)) Add<BrokenNeedle>("Order", Read("SeventhOrder"), Has(Record.Needle) ? "" : Read("Thread"));
        else Lead(Label("OrderLead"));

        for (int id = 1; id <= 6; id++)
        {
            bool found = (mask & (1 << (id - 1))) != 0;
            Add<ReaderIndex>(found ? "Filed" : "Unknown", Label("Travel" + id), id == 6 ? Label("Fate") : "");
        }
        if (NPC.downedMoonlord && PatchEndingUnlocked) Add<ReaderIndex>("Encore", Read("Encore"));
        if (NPC.downedMoonlord && FoundryEpilogueUnlocked) Add<OldNeedle>("Mended", Read("Mended"));
        page = Math.Min(page, pages.Count - 1);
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
        int height = Math.Min(420, Main.screenHeight - 24);
        panel = new Rectangle((Main.screenWidth - width) / 2, (Main.screenHeight - height) / 2, width, height);
        int button = Math.Min(118, width / 4);
        previous = new Rectangle(panel.Left + 14, panel.Bottom - 50, button, 36);
        next = new Rectangle(panel.Right - button - 14, previous.Y, button, 36);
        close = new Rectangle(panel.Center.X - button / 2, previous.Y, button, 36);
        for (int i = 0; i < tabs.Length; i++)
            tabs[i] = new Rectangle(panel.Left + 14 + i * (width - 28) / 3, panel.Top + 44, (width - 28) / 3, 36);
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
        for (int i = 0; i < tabs.Length; i++)
            if (left && tabs[i].Contains(mouse))
            {
                page = Starts[i];
                return;
            }
        int wheel = Main.hasFocus ? PlayerInput.ScrollWheelDeltaForUI : 0;
        if (right || left && close.Contains(mouse))
            open = false;
        else if (wheel > 0 || left && previous.Contains(mouse))
            page = (page + pages.Count - 1) % pages.Count;
        else if (wheel < 0 || left && next.Contains(mouse))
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
        Page entry = pages[page];
        Utils.DrawInvBG(batch, panel, new Color(19, 37, 59, 245));
        var paper = new Rectangle(panel.X + 14, panel.Y + 84, panel.Width - 28, panel.Height - 142);
        Utils.DrawInvBG(batch, paper, new Color(47, 66, 93));
        Center(progress, panel.Center.X, panel.Top + 28, panel.Width - 42, Color.LightBlue);

        Texture2D icon = TextureAssets.Item[entry.Icon].Value;
        batch.Draw(icon, new Vector2(paper.Left + 30, paper.Top + 28), null, Color.White, 0,
            icon.Size() / 2, 34f / Math.Max(icon.Width, icon.Height), SpriteEffects.None, 0);
        int active = page < 7 ? 0 : page < 12 ? 1 : 2;
        for (int i = 0; i < tabs.Length; i++) Button(tabs[i], Sections[i], active == i);
        string section = page < 18 ? ((page + 6) % 18 + 1).ToString("00") : Label("Afterword");
        Center(section + " · " + Label(entry.Key), paper.Center.X, paper.Top + 29, paper.Width - 162, Color.Wheat);
        Center($"{page + 1}/{pages.Count}", paper.Right - 44, paper.Top + 29, 62, Color.LightBlue);

        Vector2 body = font.MeasureString(entry.Text);
        Vector2 hint = font.MeasureString(entry.Hint);
        // Reserve a separate line inside the paper. Leave both story epilogues untouched.
        Vector2 tip = page < 18 && suggestion != null ? font.MeasureString(suggestion) : Vector2.Zero;
        var (scale, zoom) = JournalLayout.Fit(paper.Width, paper.Height,
            Math.Max(body.X, hint.X), body.Y + hint.Y, tip.X, tip.Y);
        var at = new Vector2(paper.Left + 16, paper.Top + 56);
        if (entry.Text.Length > 0) Utils.DrawBorderString(batch, entry.Text, at, Color.White, scale);
        if (entry.Hint.Length > 0)
            Utils.DrawBorderString(batch, entry.Hint, at + Vector2.UnitY * (body.Y * scale + 10), Color.LightGreen, scale);
        if (zoom > 0)
            Utils.DrawBorderString(batch, suggestion, new Vector2(paper.Center.X, paper.Bottom - 21),
                Color.Gold, zoom, .5f, .5f);

        Button(previous, "Previous");
        Button(close, "Close");
        Button(next, "Next");
        return true;

        void Center(string text, int x, int y, int width, Color color) =>
            Utils.DrawBorderString(batch, text, new Vector2(x, y + 6), color,
                Math.Min(1, width / Math.Max(1, font.MeasureString(text).X)), .5f, .5f);

        void Button(Rectangle box, string key, bool selected = false)
        {
            bool hover = selected || box.Contains(mouse);
            Utils.DrawInvBG(batch, box, hover ? new Color(55, 127, 150) : new Color(47, 66, 93));
            Center(Label(key), box.Center.X, box.Center.Y, box.Width - 14, hover ? Color.Gold : Color.White);
        }
    }
}
