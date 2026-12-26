using System;
using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public abstract class ForestResident : ModNPC
{
    protected abstract bool Present { get; }
    protected virtual bool TurnAway => false;
    public override string LocalizationCategory => "ForestStory.NPCs";
    public override string Texture => "FracturedRefrain/Common/CursedForest/Story/" + Name;
    protected static string Line(string key) => Language.GetTextValue("Mods.FracturedRefrain.ForestStory." + key);

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = this is ForestMaskedMan or ForestBranch or ForestHeart ? 1 : 2;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = 22;
        NPC.height = 40;
        NPC.lifeMax = 250;
        NPC.friendly = NPC.dontTakeDamage = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        NPC.npcSlots = NPC.knockBackResist = 0;
        DrawOffsetY = -4;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.npcFrameCount[Type] > 1)
            NPC.frame.Y = (Main.GameUpdateCount + (uint)NPC.whoAmI * 37) % 194 < 8 ? frameHeight : 0;
    }

    public override bool CheckActive() => false;
    public override bool CanChat() => Present;

    public override void AI()
    {
        if (!Present)
        {
            ForestStory.Remove(NPC);
            return;
        }

        NPC.TargetClosest();
        if (Main.netMode != NetmodeID.Server && this is ForestEcho or ForestKeeper or ForestSeer)
            Lighting.AddLight(NPC.Center, .38f, .55f, .48f);
        NPC.spriteDirection = TurnAway ? -NPC.direction : NPC.direction;
    }
}

public sealed class ForestMaskedMan : ForestResident
{
    protected override bool Present => FirmamentPort.Active || ForestStory.Exploring && !ForestWorld.Slain;
    private static bool Reflection => ForestWorld.Rescued && ForestJourney.Reached(ForestBeat.Departed);
    private bool askedForAxe;

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = 36;
        NPC.height = 54;
    }

    public override void ModifyTypeName(ref string typeName)
    {
        if (Reflection)
            typeName = Line("Reflection");
        else if (ForestWorld.Cursed && !ForestWorld.Resolved)
            typeName = Line("Warning");
    }

    public override void AI()
    {
        base.AI();
        if (Main.netMode == NetmodeID.Server || !Present)
            return;
        if (Reflection)
        {
            Lighting.AddLight(NPC.Center, .18f, .62f, .44f);
            if (NPC.WithinRange(Main.LocalPlayer.Center, 580) && Main.rand.NextBool(6))
                ForestGuide.Spark(NPC.Center + Main.rand.NextVector2Circular(18, 26), -Vector2.UnitY, Color.Aquamarine);
        }
        else if (ForestWorld.Cursed)
        {
            Lighting.AddLight(NPC.Center, .42f, .12f, .68f);
            if (NPC.WithinRange(Main.LocalPlayer.Center, 220) && Main.rand.NextBool(5))
                Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Shadowflame, 0, -2).noGravity = true;
        }
        else
            Lighting.AddLight(NPC.Center, .56f, .34f, .16f);
    }

    public override string GetChat()
    {
        askedForAxe = false;
        if (FirmamentPort.Active)
            return Line("FirstWind");
        if (ForestWorld.Rescued)
        {
            string reply = Line(Reflection ? "Footprint" : "Thanks");
            ForestWorld.Talk(NPC);
            return reply;
        }
        if (!ForestWorld.Cursed)
            return Line("Plea");

        ForestWorld.Talk(NPC);
        // In single player the open chat window can pause NPC updates.
        if (ForestWorld.Fighting)
        {
            Main.LocalPlayer.SetTalkNPC(-1);
            return "";
        }
        return Line("Tension");
    }

    // Opening the clean dialogue is read-only. Only the borrow button sends a request.
    public override void SetChatButtons(ref string button, ref string button2)
    {
        if (!askedForAxe && ForestStory.CanBorrowAxe(Main.LocalPlayer))
            button = Line("BorrowAxe");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (!firstButton || askedForAxe || !ForestStory.CanBorrowAxe(Main.LocalPlayer))
            return;
        askedForAxe = true;
        ForestWorld.Talk(NPC);
        Main.npcChatText = Line("LendAxe");
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !Present)
            return false;
        if (ForestWorld.Rescued && ForestRelease.Draw(spriteBatch, screenPos, NPC))
            return false;
        Vector2 center = NPC.Bottom - screenPos - Vector2.UnitY * 26;
        float t = Main.GlobalTimeWrappedHourly;
        float near = Math.Clamp((320 - NPC.Distance(Main.LocalPlayer.Center)) / 220, 0, 1);
        if (ForestWorld.Cursed)
        {
            // The same strands which lift him in battle go taut as you approach.
            Vector2 neck = center - Vector2.UnitY * 10;
            for (int i = -2; i <= 2; i++)
            {
                Vector2 tip = neck + new Vector2(82 * i - 47, -400 + i * i * 23);
                Vector2 elbow = Vector2.Lerp(neck, tip, .46f);
                elbow.X += (1 - near) * (29 * MathF.Sin(t * 1.4f + i * 5) - i * 12);
                elbow.Y += (1 - near) * 76;
                Color tint = Color.Lerp(new Color(124, 88, 161), Color.White, near);
                ForestPuppet.Cable(spriteBatch, neck, elbow, .52f, tint);
                ForestPuppet.Cable(spriteBatch, elbow, tip, .40f, tint);
                float p = (t * .66f + i * .2f + 1) % 1;
                Vector2 sap = p < .5f ? Vector2.Lerp(tip, elbow, p * 2) : Vector2.Lerp(elbow, neck, p * 2 - 1);
                ForestPuppet.Piece(spriteBatch, 12, sap, 0, new Vector2(.29f), new Color(223, 98, 255, 0));
            }
        }
        ForestPuppet.Draw(spriteBatch, center, NPC.spriteDirection, .45f, 0,
            ForestWorld.Resolved ? 0 : .25f, 0, near * (ForestWorld.Cursed ? .1f : .54f),
            0, 0, ForestWorld.Cursed ? .23f + near * .36f : 0,
            opacity: Reflection ? .48f + .10f * MathF.Sin(t * 2) : 1);
        return false;
    }
}

public sealed class ForestSeer : ForestResident
{
    protected override bool Present => FirmamentPort.Active || ForestWorld.Active && ForestWorld.Resolved;
    protected override bool TurnAway => ForestWorld.Active && ForestWorld.Rescued;

    public override string GetChat()
    {
        if (!ForestWorld.Active)
            return Line("Harbor");
        if (!ForestWorld.Slain)
            return Line("Silence");

        string reply = Line(ForestWorld.Invited ? "Return" : "Invite");
        if (!ForestJourney.Reached(ForestBeat.Crown))
            reply += "\n" + Line("Windmill");
        ForestWorld.Talk(NPC);
        return reply;
    }
}

public sealed class ForestVillager : ForestResident
{
    protected override bool Present => ForestWorld.Active && ForestWorld.Resolved;
    protected override bool TurnAway => ForestWorld.Rescued;
    public override string GetChat() => Line(TurnAway ? "Scent" : "Welcome");
}

public sealed class ForestEcho : ForestResident
{
    protected override bool Present => ForestStory.Exploring && !ForestWorld.Resolved && ForestWorld.Cursed;
    public override string GetChat() => Line(NPC.ai[0] == 0 ? "EchoBelow" : "EchoAbove");
    public override Color? GetAlpha(Color drawColor) => new Color(180, 150, 255, 140);
}

public sealed class ForestKeeper : ForestResident
{
    protected override bool Present => ForestStory.RootVisible;
    public override string GetChat() => Line(NPC.ai[0] == 0 ? "KeeperBelow" : "KeeperAbove");
}

public sealed class ForestWeaver : ForestResident
{
    protected override bool Present => ForestWorld.Active && ForestWorld.Resolved;
    protected override bool TurnAway => ForestWorld.Rescued;
    private bool mentionedStag;

    public override string GetChat()
    {
        if (mentionedStag || (ForestJourney.Progress & ForestBeat.Stag) == 0)
            return Line(TurnAway ? "WeaverSilent" :
                ForestJourney.Reached(ForestBeat.Crown) ? "Weaver" : "Repair");
        mentionedStag = true;
        bool saved = ForestJourney.Reached(ForestBeat.StagSaved);
        string line = Line(TurnAway ? saved ? "StagScent" : "WeaverSilent" : saved ? "StagHome" : "StagLost");
        return !TurnAway && !ForestJourney.Reached(ForestBeat.Crown) ? line + "\n" + Line("Repair") : line;
    }
}

public sealed class ForestBoatman : ForestResident
{
    protected override bool Present => ForestWorld.Active && ForestWorld.Resolved;
    protected override bool TurnAway => ForestWorld.Rescued;
    public override string GetChat() => Line(TurnAway ? "BoatmanSilent" : "Boatman");
}
