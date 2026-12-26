using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Each bud owns exactly one wall. Weapons hit the small NPC from either side;
// only the contact attack uses the longer rectangle. Destroying it opens the wall immediately.
public sealed class ForestBud : ModNPC
{
    internal const int Lifetime = 156;
    private const int Close = 46, StartRadius = 350;
    private int Age => (int)NPC.ai[2];
    private bool Attached => HangingMan.Holds((int)NPC.ai[0], NPC.ai[1]);
    private Vector2 Outward => Direction((int)NPC.ai[3]);
    private Vector2 Tangent => new(-Outward.Y, Outward.X);
    private static Vector2 Direction(int side) => side switch
    {
        0 => Vector2.UnitX,
        1 => -Vector2.UnitX,
        2 => Vector2.UnitY,
        _ => -Vector2.UnitY
    };
    private static float Radius(int age) => StartRadius * (1 - Math.Clamp((age - Close - 12) / 95f, 0, 1));

    internal static void Enclose(NPC boss, Vector2 at)
    {
        const int inset = StartRadius + 36;
        at = Vector2.Clamp(at, new Vector2(ForestMap.West, ForestMap.Sky) * 16 + Vector2.One * inset,
            new Vector2(ForestMap.East, ForestMap.Floor) * 16 - Vector2.One * inset);
        for (int side = 0; side < 4; ++side)
        {
            Vector2 pos = at + Direction(side) * StartRadius;
            int slot = NPC.NewNPC(boss.GetSource_FromAI(), (int)pos.X, (int)pos.Y,
                ModContent.NPCType<ForestBud>(), ai0: boss.whoAmI, ai1: boss.ai[3], ai3: side);
            if ((uint)slot < Main.maxNPCs)
            {
                Main.npc[slot].Center = pos;
                Main.npc[slot].netUpdate = true;
            }
        }
    }

    public override string Texture => HangingMan.Art + nameof(ForestBud);
    public override string LocalizationCategory => "ForestBattle.NPCs";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.NoMultiplayerSmoothingByType[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 58;
        NPC.aiStyle = -1;
        NPC.netAlways = NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = true;
        NPC.knockBackResist = NPC.npcSlots = 0;
        NPC.lifeMax = 420;
        NPC.defense = 22;
        NPC.damage = 84;
        NPC.HitSound = SoundID.NPCHit7;
        NPC.DeathSound = SoundID.Grass;
    }

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Attached && Age is >= Close and < Lifetime;

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        int length = (int)Radius(Age) + 17;
        int x = Tangent.X == 0 ? 17 : length, y = Tangent.Y == 0 ? 17 : length;
        npcHitbox = new Rectangle((int)NPC.Center.X - x, (int)NPC.Center.Y - y, x * 2, y * 2);
        return false;
    }

    internal void Release()
    {
        NPC.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
    }

    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
        NPC.timeLeft = 300;
        NPC.ai[2]++;
        if (!Attached || Age >= Lifetime)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Release();
            return;
        }
        NPC.Center += Outward * (Radius(Age) - Radius(Age - 1));
        if (Main.netMode != NetmodeID.MultiplayerClient && Age == Close)
            NPC.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(NPC.Center, .3f, .85f, .54f);
        if (Age == Close)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .66f, Pitch = -.7f }, NPC.Center);
        if (Age % 5 == 0)
            Dust.NewDustPerfect(NPC.Center + Main.rand.NextVector2Circular(23, 23), DustID.GreenTorch,
                -Vector2.UnitY * 2).noGravity = true;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server || NPC.life > 0)
            return;
        for (int i = 0; i < 32; ++i)
            Dust.NewDustPerfect(NPC.Center + Tangent * Main.rand.NextFloat(-Radius(Age), Radius(Age)),
                i % 2 == 0 ? DustID.GreenTorch : DustID.WoodFurniture, Main.rand.NextVector2Circular(7, 7));
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !Attached || Age >= Lifetime)
            return false;
        Vector2 pos = NPC.Center - screenPos;
        float extent = Radius(Age) + 17, growth = Math.Min(1, Age / (float)Close);
        if (Age < Close)
            ForestInk.Line(batch, pos - Tangent * extent, pos + Tangent * extent, 3, new Color(255, 175, 117));
        Texture2D branch = ModContent.Request<Texture2D>(HangingMan.Art + nameof(ForestThorn)).Value;
        Color color = Color.White * (Age < Close ? .65f : 1);
        for (int i = -1; i <= 1; i += 2)
            ForestInk.Bough(batch, branch, pos + i * Tangent * extent, -i * Tangent, extent * growth, color);
        Texture2D bud = TextureAssets.Npc[Type].Value;
        batch.Draw(bud, pos, null, Color.White, Outward.ToRotation() - MathHelper.PiOver2,
            bud.Size() / 2, 1 + .08f * MathF.Sin(Age * .18f), SpriteEffects.None, 0);
        // Gate buds mark a safe gap. Only the four destructible ones have sights.
        float radius = 35 + 9 * (1 - growth) + 2 * MathF.Cos(Age * .16f);
        for (int i = 0; i < 4; i++)
        {
            Vector2 d = (MathHelper.PiOver4 + i * MathHelper.PiOver2).ToRotationVector2();
            Vector2 corner = pos + d * radius;
            Color ink = new(255, 218, 126);
            ForestInk.Line(batch, corner, corner - new Vector2(MathF.Sign(d.X) * 11, 0), 3, ink);
            ForestInk.Line(batch, corner, corner - new Vector2(0, MathF.Sign(d.Y) * 11), 3, ink);
        }
        return false;
    }
}
