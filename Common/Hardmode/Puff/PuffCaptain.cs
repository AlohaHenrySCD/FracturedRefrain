using System;
using System.IO;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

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
    private const int BowTime = 72;
    internal Vector2 Court => new(NPC.ai[0], NPC.ai[1]);
    private int Tick { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    private enum Act { Entrance, Rings, Jets, Wave, Serve, Stunned, Finale }
    private Act Move { get => (Act)(int)NPC.ai[3]; set => NPC.ai[3] = (int)value; }
    internal bool Playing => Tick >= 0;
    internal int Match { get; private set; }
    private int phase = 1, side = 1, stunTime;
    private Vector2 anchor, aim;
    private float routeY;
    private Ball first, second;
    private bool settling;
    private const int HalfHeight = 540;
    private int emptyTicks;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private int Rings => phase + 2;
    private const int Windup = 54, Leg = PuffRules.RingTicks;
    private bool Charging => Playing && (Move == Act.Rings && Tick > Windup && Tick <= Windup + Rings * Leg ||
        Move == Act.Jets && Tick > 66 && Tick <= 66 + PuffRules.JetTicks);

    internal static bool CanSummon(Player player)
    {
        Point at = player.Center.ToTileCoordinates();
        return ShatteredFirmamentSystem.InMainWorld && Main.hardMode && !Outings.PierLights.Active &&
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
        Main.npcFrameCount[Type] = 5;
    }

    public override void SetDefaults()
    {
        NPC.width = 126;
        NPC.height = 68;
        NPC.lifeMax = PuffRules.Life;
        NPC.damage = PuffRules.Contact;
        NPC.defense = 22;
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
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Charging && OnCourt(target);
    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.FinalDamage *= Move == Act.Stunned ? 1.35f : .68f;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Match);
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(phase);
        writer.Write(side);
        writer.Write(stunTime);
        writer.WriteVector2(anchor);
        writer.WriteVector2(aim);
        writer.Write(routeY);
        first.Write(writer);
        second.Write(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Match = reader.ReadInt32();
        NPC.lifeMax = reader.ReadInt32();
        NPC.life = reader.ReadInt32();
        phase = reader.ReadInt32();
        side = reader.ReadInt32();
        stunTime = reader.ReadInt32();
        anchor = reader.ReadVector2();
        aim = reader.ReadVector2();
        routeY = reader.ReadSingle();
        first.Read(reader);
        second.Read(reader);
        NPC.immortal = NPC.dontTakeDamage = !Playing;
    }

    internal bool OnCourt(Player p) => p.active && !p.dead && !p.ghost &&
        MathF.Abs(p.Center.X - Court.X) <= HalfWidth && MathF.Abs(p.Center.Y - Court.Y) <= HalfHeight;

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
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
            }
            return;
        }

        if (authority && (!NPC.HasValidTarget || !OnCourt(Main.player[NPC.target])))
        {
            Player next = NextPlayer(-1, true);
            if (next == null)
            {
                NPC.velocity = Vector2.Zero;
                if (emptyTicks == 0)
                {
                    NPC.target = Main.maxPlayers;
                    NPC.netUpdate = true;
                }
                if (PuffRules.Retreat(false, ref emptyTicks)) Despawn();
                return;
            }
            NPC.target = next.whoAmI;
            NPC.netUpdate = true;
        }

        if (!NPC.HasValidTarget) return;
        if (authority) PuffRules.Retreat(true, ref emptyTicks);
        Tick++;
        Perform(Main.player[NPC.target]);
        NPC.spriteDirection = NPC.velocity.X == 0 ? -side : Math.Sign(NPC.velocity.X);
        if (Main.netMode != NetmodeID.Server)
            Signals();
    }

    private void Begin(Act act, Player player)
    {
        if (!Authority) return;
        if (act != Act.Stunned) phase = Math.Max(phase, PuffRules.Phase(NPC.life, NPC.lifeMax));
        Move = act;
        Tick = 0;
        NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;
        if (act == Act.Rings)
        {
            side = NPC.Center.X < Court.X ? -1 : 1;
            anchor = NPC.Center;
            aim = ClampAim(player.Center);
            routeY = MathHelper.Clamp(aim.Y, Court.Y - 204, Court.Y + 390);
        }
        if (act == Act.Wave || act == Act.Finale)
        {
            side = player.Center.X < Court.X ? 1 : -1;
            Wall(side, act == Act.Finale);
        }
        if (act == Act.Serve)
        {
            Serve(ref first, player, false);
            if (PuffRules.Fake(phase)) Serve(ref second, player, true);
        }
    }

    private Vector2 ClampAim(Vector2 p) => Court + Vector2.Clamp(p - Court, new(-440, -460), new(440, 440));

    private Vector2 Node(int i)
    {
        if (i == 0) return anchor;
        if (i == Rings) return new(aim.X, Math.Max(aim.Y, Court.Y - 320));
        float x = Court.X + side * (1 - 2f * i / (Rings - 1)) * 430;
        return new(x, routeY + (i % 2 == 0 ? 68 : -116));
    }

    private void Perform(Player player)
    {
        if (Authority && phase < 3 && PuffRules.Phase(NPC.life, NPC.lifeMax) == 3 &&
            Move is not (Act.Serve or Act.Stunned))
        {
            ClearCourt();
            Begin(Act.Finale, player);
            return;
        }
        NPC.velocity = Vector2.Zero;
        switch (Move)
        {
            case Act.Entrance:
                if (Tick >= 45) Begin(Act.Rings, player);
                break;
            case Act.Rings:
                if (Authority && phase >= 2 && Tick == Windup + (Rings - 2) * Leg)
                {
                    aim = ClampAim(player.Center + player.velocity * 24);
                    NPC.netUpdate = true;
                }
                if (Charging)
                {
                    int i = (Tick - Windup - 1) / Leg + 1;
                    int step = (Tick - Windup - 1) % Leg + 1;
                    NPC.velocity = (Node(i) - NPC.Center) / (Leg + 1 - step);
                    if (Authority && step == Leg) Burst(Node(i), 6, false);
                }
                if (Tick >= Windup + Rings * Leg + 20) Begin(Act.Jets, player);
                break;
            case Act.Jets:
                if (Tick <= 36)
                {
                    if (Authority)
                    {
                        aim = ClampAim(player.Center);
                        if (Tick % 6 == 0) NPC.netUpdate = true;
                    }
                    NPC.velocity = (Court + new Vector2(-side * 490, aim.Y - Court.Y) - NPC.Center) / (37 - Tick);
                }
                if (Tick == 36 && Authority)
                    for (int i = -2; i <= 2; i++)
                    {
                        float x = aim.X + i * 208;
                        if (Math.Abs(x - Court.X) < HalfWidth)
                            Fire(new(x, Court.Y), Vector2.Zero, Hazard.Jet, phase == 3);
                    }
                if (Charging) NPC.velocity = new(side * 980f / PuffRules.JetTicks, 0);
                if (Tick >= 125) Begin(phase == 3 ? Act.Finale : Act.Wave, player);
                break;
            case Act.Wave:
            case Act.Finale:
                NPC.velocity = (Court + new Vector2(side * 380, -240) - NPC.Center) * .09775f;
                if (Move == Act.Finale && Authority && Tick == 65) Wall(-side, true);
                if (Tick >= (Move == Act.Finale ? 160 : 105)) Begin(Act.Serve, player);
                break;
            case Act.Serve:
                if (Authority) Rally();
                else { first.Predict(); second.Predict(); }
                break;
            case Act.Stunned:
                if (Tick >= stunTime && Authority) Resume();
                break;
        }
    }

    private void Resume()
    {
        Player next = NextPlayer(NPC.target, true);
        if (next == null)
        {
            Despawn();
            return;
        }
        NPC.target = next.whoAmI;
        Begin(phase < 3 && PuffRules.Phase(NPC.life, NPC.lifeMax) == 3 ? Act.Finale : Act.Rings, next);
    }

    private void Despawn()
    {
        ClearCourt();
        NPC.active = false;
        NPC.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
    }

    private void ClearCourt()
    {
        first = second = default;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is Breaker && PuffRules.Bound(true, NPC.whoAmI, Match, p.ai[0], p.ai[1]))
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
            Tick = -BowTime;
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
