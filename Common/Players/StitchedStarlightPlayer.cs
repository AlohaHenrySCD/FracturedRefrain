using System;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class StitchedStarlightPlayer : ModPlayer
{
    // Local input cooldown and stowed progress only. Active state travels on each Kalton.
    private ulong encoreReady;
    private readonly (float Progress, ulong Tick)[] stowed = new (float, ulong)[StitchedKalton.Count];

    internal void Stow(int slot, float progress) => stowed[slot] = (progress, Main.GameUpdateCount);

    internal float Restore(int slot, int useTime)
    {
        var (progress, tick) = stowed[slot];
        if (tick == 0)
            return 1f;

        // Stowing ends Encore. Elapsed time earns normal progress, capped at one hit.
        return Math.Min(1f, progress + (Main.GameUpdateCount - tick) / (3f * useTime));
    }

    // A separate input edge leaves both the left-click animation and mana checks untouched.
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            !PlayerInput.Triggers.JustPressed.MouseRight || Player.HeldItem.ModItem is not StitchedStarlightValise ||
            Main.GameUpdateCount < encoreReady || Player.dead || Player.CCed || Player.noItems || Player.silence ||
            Player.mouseInterface || Main.blockMouse || Main.mapFullscreen || Player.talkNPC >= 0)
            return;

        Vector2 point = Main.MouseWorld;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || Player.DistanceSQ(point) > 600f * 600f ||
            !WorldGen.InWorld((int)point.X / 16, (int)point.Y / 16, 1) ||
            Collision.SolidCollision(point, 1, 1) || !Collision.CanHitLine(Player.Center, 1, 1, point, 1, 1))
            return;

        StitchedKalton[] team = new StitchedKalton[StitchedKalton.Count];
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Player.whoAmI && p.ModProjectile is StitchedKalton kalton && (uint)kalton.Slot < team.Length)
                team[kalton.Slot] = kalton;

        if (Array.IndexOf(team, null) >= 0)
            return;

        foreach (StitchedKalton kalton in team)
            kalton.Redeploy(point);

        Player.controlUseTile = false;
        encoreReady = Main.GameUpdateCount + 720;
        SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.55f, Pitch = 0.2f }, point);
    }
}
