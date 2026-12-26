using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestHeart : ForestResident
{
    protected override bool Present => ForestStory.RootVisible;
    public override bool CanChat() => false;

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = NPC.height = 52;
        NPC.scale = .85f;
    }

    public override void AI()
    {
        base.AI();
        if (Main.netMode != NetmodeID.Server && Present)
        {
            float beat = .5f + .5f * System.MathF.Cos(Main.GlobalTimeWrappedHourly * 5);
            NPC.scale = .82f + .07f * beat;
            Lighting.AddLight(NPC.Center, .79f + beat * .4f, .27f, .32f);
        }
    }
}

// The three knots keep their native NPC slots until the visit ends. This preserves a
// partial cut through a curse change and allows a late joiner to see the same roots.
public sealed class ForestBranch : ForestResident
{
    internal const int Count = 3;
    private bool wasIntact;
    protected override bool Present => ForestWorld.Active && !ForestWorld.Resolved;
    private bool Visible => ForestStory.RootVisible && NPC.ai[1] == 0;
    public override bool CanChat() => false;

    private int CutCount()
    {
        int cuts = 0;
        foreach (NPC part in Main.ActiveNPCs)
            if (part.type == Type && part.ai[1] == 1)
                cuts++;
        return cuts;
    }

    public override void ModifyTypeName(ref string typeName)
    {
        if (Visible && CutCount() == Count - 1)
            typeName = Line("FinalKnot");
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        NPC.width = NPC.height = 40;
        NPC.immortal = NPC.dontTakeDamageFromHostiles = NPC.HideStrikeDamage = true;
        NPC.HitSound = SoundID.Dig;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server && wasIntact && (NPC.ai[1] == 1 || ForestWorld.Rescued))
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -.55f + .32f * NPC.ai[0] }, NPC.Center);
            for (int i = 0; i < 23; i++)
                ForestGuide.Spark(NPC.Center, Main.rand.NextVector2Circular(5, 4) - Vector2.UnitY * 3, Color.PaleGreen);
        }
        wasIntact = Visible;
        if (!Present)
        {
            ForestStory.Remove(NPC);
            return;
        }
        NPC.ShowNameOnHover = Visible;
        NPC.dontTakeDamage = !Visible;
        if (Visible && Main.netMode != NetmodeID.Server)
            Lighting.AddLight(NPC.Center, .44f, .85f, .26f);
    }

    public override bool? CanBeHitByItem(Player player, Item item) => Visible && item.axe > 0;
    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) => ForestWorld.Talk(NPC);

    // Chainsaws deliver their hit through the held projectile.
    public override bool? CanBeHitByProjectile(Projectile projectile) =>
        Visible && projectile.owner == Main.myPlayer && Main.netMode != NetmodeID.Server &&
        Main.LocalPlayer.HeldItem.axe > 0 && Main.LocalPlayer.HeldItem.shoot == projectile.type;

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (projectile.owner == Main.myPlayer && Main.netMode != NetmodeID.Server)
            ForestWorld.Talk(NPC);
    }

    internal void Cut()
    {
        if (!Visible)
            return;
        NPC.ai[1] = 1;
        NPC.netUpdate = true;
        int cuts = CutCount();
        if (cuts == Count - 1)
        {
            const string key = ForestWorld.Key + "OneLeft";
            if (Main.netMode == NetmodeID.Server)
                ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), Color.Gold);
            else
                Main.NewText(Language.GetTextValue(key), Color.Gold);
        }
        else if (cuts == Count && !ForestWorld.Rescue())
            NPC.ai[1] = 0;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < 14; i++)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.WoodFurniture, 0, -3);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !Visible)
            return false;

        Vector2 stem = Feet(Root, Floor - 5) - NPC.Center - Vector2.UnitY * 18;
        Vector2 basePoint = NPC.Center - screenPos;
        Vector2 bend = basePoint + stem * .55f + (stem.X == 0 ? Vector2.UnitX * 11 : Vector2.UnitY * 16);
        Color bark = Color.Lerp(drawColor, Color.White, .58f);
        ForestPuppet.Cable(spriteBatch, basePoint, bend, .94f, bark);
        ForestPuppet.Cable(spriteBatch, bend, basePoint + stem, .72f, bark);

        int side = (int)NPC.ai[0] - 1;
        Vector2 anchor = basePoint + new Vector2(143 * side, side == 0 ? -88 : -41);
        Vector2 knee = basePoint + new Vector2(46 * side, -13);
        ForestPuppet.Cable(spriteBatch, basePoint, knee, 1.12f, bark);
        ForestPuppet.Cable(spriteBatch, knee, anchor, .87f, bark);
        float beat = .5f + .5f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 4 - side * 2);
        ForestPuppet.Piece(spriteBatch, 12, basePoint, 0, new Vector2(.73f + beat * .38f),
            (Main.LocalPlayer.HeldItem.axe > 0 ? new Color(255, 196, 56, 0) : new Color(69, 230, 125, 0)) * .7f);

        Texture2D knot = TextureAssets.Npc[Type].Value;
        spriteBatch.Draw(knot, NPC.Center - screenPos, NPC.frame, Color.White, 0,
            NPC.frame.Size() / 2, 1f, SpriteEffects.None, 0);
        return false;
    }
}
