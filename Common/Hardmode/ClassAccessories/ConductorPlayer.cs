using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

// Only the owner conducts and resolves friendly projectile hits. Teammates
// never need this player's timers or a shared debuff on the target.
public sealed class ConductorPlayer : ModPlayer
{
    internal const int Radius = 10 * 16;
    private const int Cooldown = 4 * 60, AutoDelay = 2 * 60;
    private int tier, wait, ready;
    private NPC focus;
    private int focusType;
    private bool encore;
    internal int Remaining { get; private set; }
    internal Vector2 Center { get; private set; }
    internal int Cue { get; private set; }
    internal int Accent { get; private set; }
    internal Vector2 AccentPosition { get; private set; }
    private bool Owner => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;

    public override void Load() => On_Player.MinionNPCTargetAim += Conduct;
    public override void Unload() => On_Player.MinionNPCTargetAim -= Conduct;

    // Observe the native targeting result. A second click that clears the
    // command is not a new order. Whip targeting is handled on hit instead.
    private static void Conduct(On_Player.orig_MinionNPCTargetAim orig, Player player, bool doNotDisable)
    {
        orig(player, doNotDisable);
        int id = player.MinionAttackTargetNPC;
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer ||
            player.altFunctionUse != 2 || (uint)id >= Main.maxNPCs || !Main.npc[id].CanBeChasedBy())
            return;
        player.GetModPlayer<ConductorPlayer>().Start(Main.npc[id]);
    }

    public override void OnEnterWorld()
    {
        tier = Remaining = ready = wait = Cue = Accent = 0;
        focus = null;
    }

    private void Cancel()
    {
        if (Remaining > 0)
            wait = Remaining + Cooldown;
        Remaining = ready = Cue = Accent = 0;
        focus = null;
    }

    public override void UpdateDead()
    {
        Cancel();
        tier = 0;
        if (wait > 0)
            wait--;
    }

    public override void PostUpdateEquips()
    {
        var gear = Player.GetModPlayer<ClassAccessoryPlayer>();
        if (gear.Wick || gear.Bell == 3)
            Player.whipRangeMultiplier += .12f;
        if (gear.Bell >= 2)
        {
            Player.maxTurrets++;
            Player.GetDamage(DamageClass.Summon) += gear.Bell == 3 ? .16f : .15f;
        }
        if (Owner)
            Tick(gear.Bell);
    }

    private void Tick(int bell)
    {
        if (Cue > 0) Cue--;
        if (Accent > 0) Accent--;
        bool changed = tier != bell;
        if (changed)
        {
            Cancel();
            tier = bell;
        }
        if (wait > 0)
        {
            wait--;
            return;
        }
        if (tier < 2 || changed)
            return;
        if (Remaining == 0)
        {
            if (ready < AutoDelay) ready++;
            return;
        }

        Follow();
        if (--Remaining == 0)
        {
            focus = null;
            wait = Cooldown;
        }
    }

    private void Start(NPC target)
    {
        if (tier < 2 || wait > 0 || Remaining > 0 || Player.dead || Player.ghost)
            return;
        ready = 0;
        Remaining = tier == 3 ? 240 : 180;
        encore = tier == 3;
        ConductAt(target);
    }

    private void ConductAt(NPC target)
    {
        focus = target;
        focusType = target.type;
        Center = target.Center;
        Cue = 30;
        SoundEngine.PlaySound(SoundID.Item35 with { Volume = .55f, Pitch = .15f }, Center);
    }

    private void Follow()
    {
        if (focus == null)
            return;
        if (focus.type != focusType || Main.npc[focus.whoAmI] != focus)
        {
            focus = null;
            return;
        }
        if (focus.active && focus.life > 0)
        {
            Center = focus.Center;
            return;
        }

        // On despawn, or when there is no successor, the score finishes at
        // the last position. Only a death with a successful transfer extends it.
        bool killed = focus.life <= 0;
        focus = null;
        if (!killed || !encore)
            return;
        NPC next = null;
        float limit = 24 * 16 * 24 * 16;
        foreach (NPC other in Main.ActiveNPCs)
        {
            float d = other.DistanceSQ(Center);
            if (d > limit || other.life <= 0 || !other.CanBeChasedBy())
                continue;
            next = other;
            limit = d;
        }
        if (next != null)
        {
            encore = false;
            Remaining += 60;
            ConductAt(next);
        }
    }

    // Called only in Projectile.Damage's original minion/sentry tag branch.
    internal static int CritBonus(Projectile shot, NPC target)
    {
        if (Main.netMode == NetmodeID.Server || shot.owner != Main.myPlayer || shot.owner >= Main.maxPlayers)
            return 0;
        var bell = Main.LocalPlayer.GetModPlayer<ConductorPlayer>();
        if (bell.Remaining <= 0 || !target.WithinRange(bell.Center, Radius))
            return 0;
        return bell.tier == 3 ? 20 : 12;
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Owner || proj.owner != Player.whoAmI || tier < 2 || wait > 0 || damageDone <= 0 ||
            proj.npcProj || proj.trap || target.friendly)
            return;
        if (ProjectileID.Sets.IsAWhip[proj.type])
        {
            Start(target);
            return;
        }
        if (!proj.minion && !proj.sentry && !ProjectileID.Sets.MinionShot[proj.type] &&
            !ProjectileID.Sets.SentryShot[proj.type])
            return;

        if (ready >= AutoDelay)
            Start(target);
        else if (hit.Crit && Accent <= 10 && CritBonus(proj, target) > 0)
        {
            Accent = 20;
            AccentPosition = target.Top;
            SoundEngine.PlaySound(SoundID.Item35 with { Volume = .22f, Pitch = .55f }, AccentPosition);
        }
    }
}
