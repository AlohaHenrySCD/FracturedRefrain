using System;
using FracturedRefrain.Common.Hardmode.Engineer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.NightShift;

public abstract class ShiftMachine : ModNPC
{
    protected static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected ref float Timer => ref NPC.ai[0];
    protected virtual bool FacingLeft => NPC.direction < 0;
    public override string LocalizationCategory => "NightShift.NPCs";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    protected void Machine(int hp, int damage, bool flying)
    {
        NPC.width = NPC.height = 32;
        NPC.lifeMax = hp;
        NPC.damage = damage;
        NPC.defense = 20;
        NPC.aiStyle = -1;
        NPC.knockBackResist = .25f;
        NPC.value = NPC.npcSlots = 0;
        NPC.noTileCollide = NPC.noGravity = flying;
        NPC.netAlways = NPC.lavaImmune = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override bool PreKill()
    {
        if (Authority && NPC.ai[3] < 0) NightShiftSystem.Credit(NPC);
        return false;
    }

    public override bool CheckActive() => false;

    public sealed override void AI()
    {
        NPC.timeLeft = 750;
        if (NPC.ai[3] > 0)
        {
            int slot = (int)NPC.ai[3] - 1;
            if ((uint)slot < Main.maxNPCs && Main.npc[slot] is { active: true, ModNPC: ChiefEngineer boss })
                Act(boss.NPC, boss);
            else if (Authority) ChiefEngineer.Despawn(NPC);
            return;
        }
        if (Authority)
        {
            if (!NightShiftSystem.InBounds(NPC))
            {
                ChiefEngineer.Despawn(NPC);
                return;
            }
            if (NPC.target >= Main.maxPlayers || !NightShiftSystem.Nearby(Main.player[NPC.target]))
            {
                NPC.target = Main.maxPlayers;
                float distance = float.MaxValue;
                foreach (Player p in Main.ActivePlayers)
                {
                    if (!NightShiftSystem.Nearby(p) || p.DistanceSQ(NPC.Center) >= distance) continue;
                    NPC.target = p.whoAmI;
                    distance = p.DistanceSQ(NPC.Center);
                }
                if (NPC.target < Main.maxPlayers) NPC.netUpdate = true;
            }
        }
        if (NPC.target < Main.maxPlayers) Act(Main.player[NPC.target], null);
        else NPC.velocity *= .85f;
    }

    protected abstract void Act(Entity focus, ChiefEngineer boss);
    protected virtual void Warning(Vector2 screen) { }

    protected void Fly(Vector2 goal)
    {
        Vector2 velocity = (goal - NPC.Center) * .06f;
        if (velocity.LengthSquared() > 121) velocity = Vector2.Normalize(velocity) * 11;
        NPC.velocity = Vector2.Lerp(NPC.velocity, velocity, .1f);
        NPC.rotation = NPC.velocity.X * .03f;
    }

    protected void Walk(Entity focus, float speed)
    {
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, Math.Sign(focus.Center.X - NPC.Center.X) * speed, .12f);
        if (NPC.collideY && (NPC.collideX || focus.Bottom.Y < NPC.Top.Y - 24)) NPC.velocity.Y = -7;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Warning(screenPos);
        var body = TextureAssets.Npc[Type].Value;
        Vector2 center = NPC.noGravity ? NPC.Center : NPC.Bottom - Vector2.UnitY * (body.Height / 2f);
        spriteBatch.Draw(body, center - screenPos, null, Color.Lerp(drawColor, Color.White, .8f),
            NPC.rotation, body.Size() / 2, 1f,
            FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        if (NPC.ai[3] < 0)
        {
            int badge = ModContent.ItemType<Foundry.EmployeeBadge>();
            Main.instance.LoadItem(badge);
            var tag = TextureAssets.Item[badge].Value;
            spriteBatch.Draw(tag, NPC.Top - screenPos - Vector2.UnitY * 14, null, Color.Gold,
                0, tag.Size() / 2, .65f, SpriteEffects.None, 0);
        }
        return false;
    }
}

public sealed class WelderDrone : ShiftMachine
{
    protected override bool FacingLeft => NPC.ai[1] > 0
        ? Main.npc[(int)NPC.ai[1] - 1].Center.X < NPC.Center.X
        : NPC.velocity.X < 0;
    public override void SetDefaults() => Machine(190, 0, true);

    private NPC FindReceiver(ChiefEngineer boss)
    {
        if (boss != null) return boss.RepairTarget();
        NPC selected = null;
        foreach (NPC other in Main.ActiveNPCs)
            if (other.ModNPC is ShiftMachine and not WelderDrone && other.life > 0 &&
                other.life < other.lifeMax && (selected == null || other.life < selected.life))
                selected = other;
        return selected;
    }

    protected override void Act(Entity focus, ChiefEngineer boss)
    {
        if (Authority && Timer >= 0)
        {
            NPC receiver = FindReceiver(boss);
            int next = receiver == null ? 0 : receiver.whoAmI + 1;
            if (NPC.ai[1] != next)
            {
                NPC.ai[1] = next;
                Timer = 0;
                NPC.netUpdate = true;
            }
        }
        if (Timer < 0 || NPC.ai[1] == 0)
        {
            if (Timer < 0) ++Timer;
            Fly(focus.Center + new Vector2(110, -120));
            return;
        }
        NPC target = Main.npc[(int)NPC.ai[1] - 1];
        Fly(target.Center - Vector2.UnitY * 80);
        if (!NPC.WithinRange(target.Center, 180)) return;
        if (++Timer < 90 || !Authority) return;
        target.life = Math.Min(target.lifeMax, target.life + target.lifeMax / 8);
        target.netUpdate = true;
        StopRepair(150);
    }

    private void StopRepair(int cooldown)
    {
        Timer = -cooldown;
        NPC.ai[1] = 0;
        NPC.netUpdate = true;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Authority && Timer > 0) StopRepair(90);
    }

    protected override void Warning(Vector2 screen)
    {
        if (Timer <= 0 || NPC.ai[1] <= 0) return;
        NPC target = Main.npc[(int)NPC.ai[1] - 1];
        if (!target.active) return;
        ShiftSigns.Dots(NPC.Center - screen, target.Center - screen, Color.SpringGreen);
        ShiftSigns.Ring(NPC.Center - screen, 18 + Math.Max(0, 90 - Timer) * .25f, Color.SpringGreen);
    }
}
