using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public sealed partial class WardrobePlayer
{
    private int dashInput, dashDelay, filmDelay, returnTicks, airSteps, stillTicks, flywheel;
    private bool jumpInput, borrowed, falling;
    private Vector2 returnPoint;

    private bool CanMove => !Player.CCed && !Player.mount.Active && !Player.pulley &&
        !Player.shimmering && Player.grappling[0] < 0;

    private void ResetMovement()
    {
        dashInput = returnTicks = airSteps = stillTicks = flywheel = shieldTime = 0;
        falling = borrowed = jumpInput = false;
    }

    public override void SetControls()
    {
        if (!Owner)
            return;
        jumpInput = Player.controlJump && Player.releaseJump;
        int[] taps = Player.doubleTapCardinalTimer;
        dashInput = Player.controlRight && Player.releaseRight && taps[2] < 15 && taps[3] == 0 ? 1 :
            Player.controlLeft && Player.releaseLeft && taps[3] < 15 && taps[2] == 0 ? -1 : 0;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!Owner || !CanMove)
            return;
        if (Has(Trinket.LeadBookmark) && Player.controlDown)
        {
            Player.maxFallSpeed += 12f;
            Player.gravity *= 2.5f;
        }
        if (!Has(Trinket.IdleFlywheel))
        {
            stillTicks = flywheel = 0;
            return;
        }
        Tick(ref flywheel);
        if (!Player.controlLeft && !Player.controlRight && Player.velocity.LengthSquared() < .04f)
            stillTicks = Math.Min(60, stillTicks + 1);
        else
        {
            if (stillTicks >= 60)
                flywheel = 180;
            stillTicks = 0;
        }
        if (flywheel > 0)
        {
            Player.runAcceleration *= 2;
            Player.maxRunSpeed *= 1.45f;
            Player.accRunSpeed *= 1.45f;
        }
    }

    public override void PreUpdateMovement()
    {
        if (!Owner || Player.dead || !CanMove)
        {
            returnTicks = 0;
            return;
        }

        if (returnTicks > 0 && --returnTicks == 0 && Player.controlDown && Has(Trinket.FrameThirteen))
            ReturnTo(returnPoint);
        if (dashInput != 0 && dashDelay == 0)
            Dash();

        float gravity = Player.gravDir;
        bool landed = Collision.SolidCollision(Player.position + new Vector2(0, 2 * gravity),
            Player.width, Player.height, acceptTopSurfaces: gravity > 0) && !Player.controlDown;
        if (landed)
        {
            if (falling && Has(Trinket.SpringShoes) && Player.controlJump)
                Player.velocity.Y = -12f * gravity;
            borrowed = false;
            airSteps = 90;
        }
        else if (!borrowed && jumpInput && !Player.justJumped && Share(Trinket.SpareLadder, 192))
        {
            borrowed = true;
            Player.velocity.Y = -9f * gravity;
            Player.fallStart = (int)(Player.position.Y / 16);
        }
        else if (Has(Trinket.SkyStroll) && airSteps > 0 && Player.controlUp && Player.velocity.Y * gravity > 0)
        {
            airSteps--;
            Player.velocity.Y = 0;
        }
        falling = Player.velocity.Y * gravity > 1f;
    }

    private void Dash()
    {
        bool storm = Set == Suit.Scale && charge >= 90;
        bool water = Set == Suit.Diver;
        bool film = Has(Trinket.FrameThirteen) && filmDelay == 0;
        bool molten = Has(Trinket.MagmaVentricle) && shieldDelay == 0;
        if (!storm && !water && !film && !molten)
            return;
        dashDelay = water ? (Player.wet ? 38 : 72) : storm ? 60 : film ? 180 : 300;
        if (film)
        {
            filmDelay = 180;
            returnPoint = Player.position;
            returnTicks = 13;
        }
        if (molten)
        {
            shieldDelay = 300;
            shieldTime = 45;
        }
        Player.velocity.X = dashInput * (storm ? 21 : 16);
        if (water)
            Player.velocity.Y *= .2f;
        if (storm || water)
        {
            if (storm)
                charge = 0;
            NPC target = Nearest(Player.Center, 560);
            if (target != null)
                Volley(target, storm ? Shot.Arc : Shot.Pressure, storm ? 110 : 58, storm ? 3 : 2);
        }
    }

    // One sample every six ticks. Invalid samples still advance the ring, so stale
    // positions cannot become a permanent checkpoint while fighting over lava.
    private readonly record struct Snapshot(Vector2 Position, int Life);
    private Snapshot[] history;
    private int next, sampleTicks, proofDelay, pageDelay;

    private void ForgetHistory()
    {
        history = null;
        next = sampleTicks = 0;
    }

    public override void PostUpdate()
    {
        if (!Owner)
            return;
        Tick(ref pageDelay);
        if (Player.dead || Player.ghost || (Set != Suit.Proof && !Has(Trinket.LastPage)))
        {
            ForgetHistory();
            return;
        }

        if (++sampleTicks < 6)
            return;
        sampleTicks = 0;
        history ??= new Snapshot[30];
        history[next] = CanMove && Player.statLife > 0 && !Player.lavaWet
            ? new Snapshot(Player.position, Player.statLife) : default;
        next = (next + 1) % history.Length;
    }

    private bool ReturnTo(Vector2 position)
    {
        Point tile = (position + Player.Size / 2).ToTileCoordinates();
        if (!CanMove || !Player.position.WithinRange(position, 1200) || !WorldGen.InWorld(tile.X, tile.Y, 12) ||
            (!NPC.downedPlantBoss && Main.tile[tile.X, tile.Y].WallType == WallID.LihzahrdBrickUnsafe) ||
            Collision.SolidCollision(position, Player.width, Player.height) ||
            Collision.LavaCollision(position, Player.width, Player.height) ||
            !CombinedHooks.CanBeTeleportedTo(Player, position, tile.X, tile.Y, "TeleportRod"))
            return false;

        Player.velocity = Vector2.Zero;
        Player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        Player.fallStart = Player.fallStart2 = (int)(position.Y / 16);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI,
                position.X, position.Y, TeleportationStyleID.RodOfDiscord);
        return true;
    }

    private bool TryRewind(bool lethal)
    {
        if (history == null || Player.GetModPlayer<LucidSnapshotPlayer>().ScriptedLife ||
            Player.GetModPlayer<SkyAiChatGPTPlayer>().ResolvingLethalRecoil)
            return false;
        Snapshot saved = history[next];
        if (saved.Life <= 0 || !ReturnTo(saved.Position))
            return false;
        int previousLife = Player.statLife;
        int restored = lethal ? Math.Min(100, saved.Life) :
            Math.Max(previousLife, Math.Min(previousLife + 80, saved.Life));
        Player.statLife = Math.Min(Player.statLifeMax2, restored);
        if (Player.statLife > previousLife)
            Player.HealEffect(Player.statLife - Math.Max(0, previousLife));
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
        returnTicks = 0;
        ForgetHistory();
        return true;
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound,
        ref bool genDust, ref PlayerDeathReason damageSource)
    {
        if (!Owner || pvp || Player.statLife > 0 || !Has(Trinket.LastPage) || pageDelay > 0 ||
            Player.HasBuff<SpentPage>() || !TryRewind(true))
            return true;
        pageDelay = 7200;
        Player.AddBuff(ModContent.BuffType<SpentPage>(), pageDelay);
        Player.immune = true;
        Player.SetImmuneTimeForAllTypes(90);
        playSound = genDust = false;
        return false;
    }
}

public sealed class SpentPage : ModBuff
{
    public override string LocalizationCategory => "Wardrobe.Buffs";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = false;
        Main.persistentBuff[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}
