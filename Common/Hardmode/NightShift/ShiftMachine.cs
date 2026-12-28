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
    internal int CrewId;
    private byte stun;
    public override void SendExtraAI(System.IO.BinaryWriter writer)
    {
        writer.Write(CrewId);
        writer.Write(stun);
    }

    public override void ReceiveExtraAI(System.IO.BinaryReader reader)
    {
        CrewId = reader.ReadInt32();
        stun = reader.ReadByte();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => stun == 0;

    protected void Overload(Vector2 origin, int radius, int damage, bool arc)
    {
        if (!Authority || !NightShiftSystem.InBounds(NPC)) return;
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other == NPC || other.life <= 0 || other.ModNPC is not ShiftMachine machine ||
                !NightShiftSystem.InBounds(other) || !other.WithinRange(origin, radius)) continue;
            if (arc) machine.stun = ShiftRules.ArcTicks;
            other.netUpdate = true;
            other.SimpleStrikeNPC(damage, ShiftRules.OverloadDirection(other.Center.X - origin.X));
        }
    }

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
        NPC.damage = ShiftRules.Contact(damage);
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
        if (stun > 0)
        {
            --stun;
            NPC.velocity = Vector2.Zero;
            return;
        }
        if (NPC.target < Main.maxPlayers) Act(Main.player[NPC.target]);
        else NPC.velocity *= .85f;
    }

    protected abstract void Act(Entity focus);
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
        if (stun > 0) ShiftSigns.Ring(NPC.Center - screenPos, 27, Color.Cyan);
        else Warning(screenPos);
        if (!TextureAssets.Npc[Type].IsLoaded) return false;
        var body = TextureAssets.Npc[Type].Value;
        Vector2 center = NPC.noGravity ? NPC.Center : NPC.Bottom - Vector2.UnitY * (body.Height / 2f);
        spriteBatch.Draw(body, center - screenPos, null, Color.Lerp(drawColor, Color.White, .8f),
            NPC.rotation, body.Size() / 2, 1f,
            FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        if (stun == 0 && this is LadderCart cart)
            cart.DrawBattery(screenPos);
        if (this is YellowForeman)
            ShiftSigns.Ring(NPC.Center - screenPos, 34, Color.Gold);
        if (NPC.ai[3] < 0)
        {
            if (NightShiftSystem.Badge?.IsLoaded != true) return false;
            var tag = NightShiftSystem.Badge.Value;
            spriteBatch.Draw(tag, NPC.Top - screenPos - Vector2.UnitY * 14, null, Color.Gold,
                0, tag.Size() / 2, this is YellowForeman ? 1.2f : .65f, SpriteEffects.None, 0);
        }
        return false;
    }
}

public sealed class WelderDrone : ShiftMachine
{
    private NPC boundReceiver; // Authority only. The synced slot alone can be reused mid-weld.

    private bool Valid(NPC npc) => npc is { active: true, life: > 0, ModNPC: ShiftMachine machine }
        && machine is not WelderDrone && machine.CrewId == CrewId && CrewId > 0 && npc.ai[3] == NPC.ai[3]
        && NPC.ai[3] < 0;

    private NPC Receiver
    {
        get
        {
            int slot = (int)NPC.ai[1] - 1;
            if ((uint)slot >= Main.maxNPCs) return null;
            NPC current = Main.npc[slot];
            return (!Authority || ShiftRules.SameReceiver(boundReceiver, current)) && Valid(current) ? current : null;
        }
    }

    protected override bool FacingLeft => Receiver is NPC receiver ? receiver.Center.X < NPC.Center.X : NPC.velocity.X < 0;
    public override void SetDefaults() => Machine(190, 0, true);

    private NPC FindReceiver()
    {
        NPC selected = null;
        foreach (NPC other in Main.ActiveNPCs)
            if (Valid(other) &&
                other.life < other.lifeMax && (selected == null || other.life < selected.life))
                selected = other;
        return selected;
    }

    private void Bind(NPC receiver)
    {
        if (!ShiftRules.ChangeReceiver(ref boundReceiver, receiver, ref Timer)) return;
        NPC.ai[1] = receiver == null ? 0 : receiver.whoAmI + 1;
        NPC.netUpdate = true;
    }

    // Validate even while stunned or when there is no player to pursue.
    public override bool PreAI()
    {
        if (Authority && boundReceiver != null && Receiver == null) Bind(null);
        return true;
    }

    protected override void Act(Entity focus)
    {
        if (Authority && Timer == 0) Bind(FindReceiver());
        if (Timer < 0 || Receiver is not NPC target)
        {
            if (Timer < 0) ++Timer;
            Fly(focus.Center + new Vector2(110, -120));
            return;
        }
        Fly(target.Center - Vector2.UnitY * 80);
        if (!NPC.WithinRange(target.Center, 200))
        {
            if (Timer > 0 && Authority) StopRepair(45);
            return;
        }
        if (Timer == 0 && Authority) NPC.netUpdate = true;
        if (++Timer < 90 || !Authority) return;
        target.life = Math.Min(target.lifeMax, target.life + target.lifeMax / 8);
        target.netUpdate = true;
        StopRepair(150);
    }

    private void StopRepair(int cooldown)
    {
        boundReceiver = null;
        Timer = -cooldown;
        NPC.ai[1] = NPC.ai[2] = 0;
        NPC.netUpdate = true;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (!Authority) return;
        NPC receiver = Receiver;
        if (!ShiftRules.Welding(Timer, receiver != null)) return;
        Vector2 origin = receiver.Center;
        StopRepair(120); // Break the link before resolving any chained hit.
        NPC.ai[1] = -origin.X;
        NPC.ai[2] = origin.Y;
        Overload(origin, 210, 180, false);
    }

    protected override void Warning(Vector2 screen)
    {
        if (Timer is >= -120 and < -100 && NPC.ai[2] > 0)
            ShiftSigns.Ring(new Vector2(-NPC.ai[1], NPC.ai[2]) - screen, (Timer + 121) * 10, Color.OrangeRed);
        if (Timer <= 0 || Receiver is not NPC target) return;
        ShiftSigns.Line(NPC.Center - screen, target.Center - screen, Color.SpringGreen, 3);
        ShiftSigns.Ring(NPC.Center - screen, 18 + Math.Max(0, 90 - Timer) * .25f, Color.SpringGreen);
    }
}
