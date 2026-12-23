using System;
using System.IO;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Puff;

public sealed class GuestWhistle : ModItem
{
    public override string LocalizationCategory => "Puff.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.LightRed;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.UseSound = SoundID.Dolphin;
    }

    public override bool CanUseItem(Player player) => PuffCaptain.CanSummon(player);

    public override bool? UseItem(Player player)
    {
        if (Main.myPlayer == player.whoAmI && Main.netMode != NetmodeID.Server)
            Expedition.Request(ExpeditionAction.Puff);
        return true;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Seashell, 2)
        .AddRecipeGroup(RecipeGroupID.IronBar, 3).AddTile(TileID.Anvils).Register();
}

[AutoloadBossHead]
public sealed partial class PuffCaptain : ModNPC
{
    public override string LocalizationCategory => "Puff.NPCs";

    internal const int HalfWidth = 35 * 16;
    private const int SecondDelay = 84;
    private const int BowTime = 72;
    internal Vector2 Court => new(NPC.ai[0], NPC.ai[1]);
    private int Tick { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    private int Belly { get => (int)NPC.ai[3]; set => NPC.ai[3] = value; }
    internal bool Playing => Tick >= 0;
    internal int Match { get; private set; }
    private int round;
    private bool pendingSecond;
    private bool missed;
    private int caught;
    private Ball first, second;
    private bool Perfect => !missed && caught > 0;
    private bool settling;

    internal static bool CanSummon(Player player)
    {
        Point at = player.Center.ToTileCoordinates();
        return ShatteredFirmamentSystem.InMainWorld && Main.hardMode && Main.dayTime && !Outings.PierLights.Active &&
            player.active && !player.dead && !player.ghost && !player.noItems && !player.CCed &&
            WorldGen.InWorld(at.X, at.Y, 10) && WorldGen.oceanDepths(at.X, at.Y) &&
            !NPC.AnyNPCs(ModContent.NPCType<PuffCaptain>());
    }

    internal static void Summon(Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || player.HeldItem.ModItem is not GuestWhistle ||
            !CanSummon(player))
            return;
        const int margin = HalfWidth + 38 * 16;
        float x = MathHelper.Clamp(player.Center.X, margin, Main.maxTilesX * 16 - margin);
        float y = player.Bottom.Y;
        int index = NPC.NewNPC(player.GetSource_ItemUse(player.HeldItem), (int)x - 260, (int)y - 130,
            ModContent.NPCType<PuffCaptain>(), ai0: x, ai1: y, Target: player.whoAmI);
        if (index < Main.maxNPCs)
            Main.npc[index].netUpdate = true;
    }

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        Main.npcFrameCount[Type] = 4;
    }

    public override void SetDefaults()
    {
        NPC.width = 126;
        NPC.height = 68;
        NPC.lifeMax = 9800;
        NPC.defense = 18;
        NPC.value = Item.buyPrice(gold: 6);
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        Music = MusicID.Boss1;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Match = (int)(Main.GameUpdateCount % 8_000_000) + 1;
    }

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Belly > 0)
            modifiers.FinalDamage *= 1.35f;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Match);
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(round);
        writer.Write(pendingSecond);
        writer.Write(missed);
        writer.Write(caught);
        first.Write(writer);
        second.Write(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Match = reader.ReadInt32();
        NPC.lifeMax = reader.ReadInt32();
        NPC.life = reader.ReadInt32();
        round = reader.ReadInt32();
        pendingSecond = reader.ReadBoolean();
        missed = reader.ReadBoolean();
        caught = reader.ReadInt32();
        first.Read(reader);
        second.Read(reader);
        NPC.immortal = NPC.dontTakeDamage = !Playing;
    }

    internal bool OnCourt(Player p) => p.active && !p.dead && !p.ghost &&
        MathF.Abs(p.Center.X - Court.X) <= HalfWidth && MathF.Abs(p.Center.Y - Court.Y) <= 540;

    // Rotate between live players without assigning a new landing point to a ball in flight.
    private Player NextPlayer(int after, bool allowSame)
    {
        for (int i = 1; i <= Main.maxPlayers; i++)
        {
            int index = (after + i) % Main.maxPlayers;
            if ((allowSame || index != after) && OnCourt(Main.player[index]))
                return Main.player[index];
        }
        return null;
    }

    public override void AI()
    {
        NPC.timeLeft = 750;
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!Playing)
        {
            NPC.velocity *= .9f;
            if (Tick < -1)
                Tick++;
            else if (authority && !settling)
            {
                settling = true;
                NPC.immortal = NPC.dontTakeDamage = false;
                NPC.life = 0;
                NPC.checkDead();
                NPC.netUpdate = true;
            }
            return;
        }

        if (authority && (NPC.target >= Main.maxPlayers || !OnCourt(Main.player[NPC.target])))
        {
            Player next = NextPlayer(-1, true);
            if (next == null)
            {
                ClearCourt();
                NPC.active = false;
                NPC.netUpdate = true;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
                return;
            }
            NPC.target = next.whoAmI;
            NPC.netUpdate = true;
        }

        Tick++;
        if (Belly > 0 && --Belly == 0 && authority)
            NPC.netUpdate = true;

        if (authority)
        {
            Advance(ref first);
            if (!Playing)
                return;
            Advance(ref second);
            if (!Playing)
                return;
            if (pendingSecond && Tick >= SecondDelay)
            {
                pendingSecond = false;
                Player partner = NextPlayer(NPC.target, false);
                Serve(ref second, partner ?? Main.player[NPC.target], partner == null);
            }
            if (!pendingSecond && first.Idle && second.Idle && Belly == 0 && Tick >= 36)
            {
                if (round > 0)
                    NPC.target = NextPlayer(NPC.target, true).whoAmI;
                round++;
                Tick = 0;
                pendingSecond = NPC.life <= NPC.lifeMax / 2;
                Serve(ref first, Main.player[NPC.target], false);
            }
        }
        else
        {
            first.Predict();
            second.Predict();
        }

        int side = (round % 2 == 0) ? -1 : 1;
        Vector2 destination = Court + new Vector2(side * 260, Belly > 0 ? -65 : -158);
        Vector2 delta = destination - NPC.Center;
        NPC.velocity = delta.SafeNormalize(Vector2.Zero) * Math.Min(8, delta.Length() * .09f);
        NPC.spriteDirection = NPC.Center.X < Court.X ? 1 : -1;

        if (Main.netMode != NetmodeID.Server)
            Signals();
    }

    private void ClearCourt()
    {
        first = second = default;
        pendingSecond = false;
        Belly = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is Breaker && p.ai[0] == NPC.whoAmI && p.ai[1] == Match)
                p.Kill();
    }

    public override bool CheckDead()
    {
        if (settling)
            return true;
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        if (Main.netMode != NetmodeID.MultiplayerClient && Playing)
        {
            ClearCourt();
            Tick = Perfect ? -BowTime : -1;
            NPC.immortal = true;
            NPC.netUpdate = true;
        }
        return false;
    }

    public override void BossLoot(ref int potionType) => potionType = ItemID.GreaterHealingPotion;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        WorkshopLoot.Personal<DeepPearl>(npcLoot);
        WorkshopLoot.Personal<TideSilk>(npcLoot, 12);
    }
}
