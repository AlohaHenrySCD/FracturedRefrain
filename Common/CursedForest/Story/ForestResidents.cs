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
    protected override bool Present => ForestStory.Exploring && !ForestWorld.Slain;

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = 36;
        NPC.height = 54;
    }

    public override void ModifyTypeName(ref string typeName)
    {
        if (ForestWorld.Cursed && !ForestWorld.Resolved)
            typeName = Line("Warning");
    }

    public override void AI()
    {
        base.AI();
        if (Main.netMode == NetmodeID.Server || !Present)
            return;
        if (ForestWorld.Cursed)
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
        if (ForestWorld.Rescued)
        {
            ForestWorld.Talk(NPC);
            return Line("Thanks");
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

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode != NetmodeID.Server && Present)
            ForestPuppet.DrawStanding(spriteBatch, NPC.Bottom - screenPos, NPC.spriteDirection);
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
    public override string GetChat() => Line(TurnAway ? "WeaverSilent" : "Weaver");
}

public sealed class ForestBoatman : ForestResident
{
    protected override bool Present => ForestWorld.Active && ForestWorld.Resolved;
    protected override bool TurnAway => ForestWorld.Rescued;
    public override string GetChat() => Line(TurnAway ? "BoatmanSilent" : "Boatman");
}
