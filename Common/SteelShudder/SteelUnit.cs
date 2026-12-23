using System;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.Projectiles.SteelShudder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

internal abstract class SteelUnit(int kind) : ModNPC
{
    internal static readonly int[] Types = new int[5];
    internal int Kind { get; } = kind;
    private bool Air => Kind is 2 or 4;
    internal static readonly int[] Rounds = [25, 34, 34, 65, 42];
    internal static readonly int[] Health = [1500, 3800, 6500, 12500, 10500];
    internal static readonly int[] Contact = [32, 48, 52, 92, 75];
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults()
    {
        Types[Kind] = Type;
        Main.npcFrameCount[Type] = 4;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new() { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = Air ? 110 : Kind == 3 ? 118 : 26;
        NPC.height = Air ? 48 : Kind == 3 ? 52 : 44;
        NPC.damage = Contact[Kind];
        NPC.lifeMax = Health[Kind];
        NPC.defense = 12 + Kind * 10;
        NPC.aiStyle = -1;
        NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.chaseable = false;
        NPC.npcSlots = NPC.value = NPC.knockBackResist = 0;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        int scale = Main.masterMode ? 3 : Main.expertMode ? 2 : 1;
        NPC.lifeMax = Health[Kind] * scale;
        NPC.damage = Contact[Kind] * scale;
    }

    internal bool Targets(Player p) => SteelLawSystem.Targets(p, (int)NPC.ai[0], (int)NPC.ai[1]);
    public override bool CheckActive() => false;
    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers) =>
        modifiers.DamageSource.SourceOtherIndex = SteelPlayer.Enforcement;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Targets(target);
    public override bool CanHitNPC(NPC target) => false;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override bool? CanBeHitByItem(Player player, Item item) => Targets(player) ? null : false;
    public override bool? CanBeHitByProjectile(Projectile p) =>
        (uint)p.owner < Main.maxPlayers && Targets(Main.player[p.owner]) ? null : false;
    public override bool CheckDead()
    {
        // Retire before vanilla death/kill credit, coins, banners and global loot hooks.
        if (Main.netMode != NetmodeID.MultiplayerClient)
            HarborResidentSystem.Remove(NPC);
        return false;
    }

    public override void AI()
    {
        int owner = (int)NPC.ai[0];
        if ((uint)owner >= Main.maxPlayers || !Targets(Main.player[owner]))
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) HarborResidentSystem.Remove(NPC);
            return;
        }
        Player p = Main.player[owner];
        NPC.spriteDirection = NPC.direction = p.Center.X >= NPC.Center.X ? 1 : -1;
        Vector2 goal = p.Center + new Vector2(NPC.ai[3] * (Air ? 270 : Kind == 3 ? 215 : 105), Air ? -265 : 0);
        if (Air)
            goal.Y = Math.Max(goal.Y, (HarborMap.Ceiling + 2) * 16);
        else
        {
            NPC.Bottom = new Vector2(NPC.Bottom.X, HarborMap.Ground * 16);
            goal.Y = NPC.Center.Y;
        }
        goal.X = Math.Clamp(goal.X, 1580 * 16, 2132 * 16);
        Vector2 offset = goal - NPC.Center;
        float speed = Air ? 26 : Kind == 3 ? 5 : 6;
        NPC.velocity = Vector2.Lerp(NPC.velocity, offset.SafeNormalize(Vector2.Zero) *
            Math.Min(speed, offset.Length() / 12), .16f);
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int delay = Kind switch { 0 => 78, 1 => 46, 2 => 39, 3 => 112, _ => 21 };
        if (++NPC.ai[2] < delay || !NPC.WithinRange(p.Center, 1350)) return;
        NPC.ai[2] = 0;
        Vector2 velocity = NPC.DirectionTo(p.Center + p.velocity * 8) * (Kind == 3 ? 13 : 18);
        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
            Kind == 3 ? ModContent.ProjectileType<SteelShell>() : ModContent.ProjectileType<SteelTracer>(),
            Rounds[Kind], 0, Main.myPlayer, NPC.ai[0], NPC.ai[1]);
        NPC.netUpdate = true;
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode != NetmodeID.Server)
            NPC.frame.Y = (int)(++NPC.frameCounter / (Air ? 3 : 7) % 4) * frameHeight;
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.LocalPlayer.GetModPlayer<HarborPlayer>() is not { Region: SteelMap.Region, Room: -1 }) return false;
        if (Air && (uint)NPC.ai[0] < Main.maxPlayers)
        {
            Vector2 ray = Main.player[(int)NPC.ai[0]].Center - NPC.Center;
            for (int i = 1; i <= 36; i++)
                batch.Draw(TextureAssets.MagicPixel.Value, NPC.Center - screenPos + ray * (i / 36f), new Rectangle(0, 0, 1, 1),
                    new Color(255, 243, 179) * .17f, ray.ToRotation(), new Vector2(.5f),
                    new Vector2(ray.Length() / 36 + 1, 6 + i * 2), SpriteEffects.None, 0);
        }
        return true;
    }
}
