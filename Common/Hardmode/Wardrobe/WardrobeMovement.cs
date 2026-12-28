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
    private int dashInput, dashDelay, filmDelay, returnTicks, airSteps, brakeTicks, flywheel, wheelDelay;
    private bool jumpInput, downInput, nativeDash, falling;
    private float runningSpeed;
    private AccessoryRules.AirJumps airJumps;
    private Vector2 returnPoint;

    private bool CanMove => !Player.CCed && !Player.mount.Active && !Player.pulley &&
        !Player.shimmering && Player.grappling[0] < 0;

    private void ResetMovement()
    {
        dashInput = returnTicks = airSteps = brakeTicks = flywheel = heartRegen = trailTime = 0;
        falling = nativeDash = jumpInput = downInput = false;
        airJumps = default;
    }

    public override void SetControls()
    {
        if (!Owner)
            return;
        downInput = Player.controlDown && Player.releaseDown;
        jumpInput = Player.controlJump && Player.releaseJump;
        int[] taps = Player.doubleTapCardinalTimer;
        dashInput = Player.controlRight && Player.releaseRight && taps[2] < 15 && taps[3] == 0 ? 1 :
            Player.controlLeft && Player.releaseLeft && taps[3] < 15 && taps[2] == 0 ? -1 : 0;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!Owner)
            return;
        Tick(ref wheelDelay);
        Tick(ref flywheel);
        if (!CanMove)
            return;
        if (Has(Trinket.DevilDice) && Player.HasBuff<DiceFlight>() && Player.wingsLogic > 0)
            Player.accRunSpeed *= 1 + FoundryRules.Flight;
        if (Has(Trinket.LeadBookmark) && Player.controlDown)
        {
            Player.maxFallSpeed += 12f;
            Player.gravity *= 2.5f;
        }
        // JumpMovement can auto-jump before PreUpdateMovement sees the landing.
        bool landed = CheckLanding();
        if (Has(Trinket.SkyStroll) && !landed)
            Player.runAcceleration *= 1.12f;

        if (!Has(Trinket.IdleFlywheel))
        {
            brakeTicks = flywheel = 0;
            return;
        }
        Tick(ref brakeTicks);
        float speed = Player.velocity.X;
        if (wheelDelay == 0 && brakeTicks > 0 && AccessoryRules.Braked(runningSpeed, speed))
        {
            flywheel = 180;
            wheelDelay = 360;
            Terraria.Audio.SoundEngine.PlaySound(SoundID.MenuTick with { Volume = .25f }, Player.Center);
        }
        if (Math.Abs(speed) >= 3)
        {
            runningSpeed = speed;
            brakeTicks = 12;
        }
        if (flywheel > 0)
        {
            Player.runAcceleration *= 1.12f;
            Player.maxRunSpeed *= 1.12f;
            Player.accRunSpeed *= 1.12f;
            if (flywheel > 160 && flywheel % 4 == 0)
                Dust.NewDustPerfect(Player.Bottom, DustID.SilverCoin, -Player.velocity * .1f);
        }
    }

    private bool CheckLanding()
    {
        if (Player.velocity.Y * Player.gravDir < 0 || !HasSupport())
            return false;

        airJumps = default;
        airSteps = AccessoryRules.Steps;
        return true;
    }

    private bool HasSupport()
    {
        // Both vanilla collision probes write global flags. Read the contact tiles directly.
        bool inverted = Player.gravDir < 0;
        float edge = inverted ? Player.position.Y : Player.position.Y + Player.height;
        // SlopeCollision stops vertical movement. Returns and air steps keep nonzero Y.
        bool stopped = Player.velocity.Y == 0;
        int ContactRow(float point) => inverted ? (int)MathF.Ceiling(point / 16) - 1 : (int)(point / 16);
        int first = ContactRow(stopped ? MathF.BitDecrement(edge) : edge);
        int last = ContactRow(stopped ? MathF.BitIncrement(edge) : edge);
        float left = Player.position.X, right = left + Player.width;
        for (int y = first; y <= last; y++)
        for (int x = (int)(left / 16); x * 16 < right; x++)
        {
            if (!WorldGen.InWorld(x, y, 1))
                continue;
            Tile tile = Main.tile[x, y];
            bool platform = Main.tileSolidTop[tile.TileType];
            if (!tile.HasUnactuatedTile || (!Main.tileSolid[tile.TileType] && !(platform && tile.TileFrameY == 0)))
                continue;
            if (platform && (inverted || Player.controlDown || (tile.TopSlope && Player.stairFall)))
                continue;

            // SlopeCollision uses the uphill corner, mirrored vertically for ceiling slopes.
            float offset = !inverted && tile.IsHalfBlock ? 8 : 0;
            float tolerance = 0;
            if (inverted ? tile.BottomSlope : tile.TopSlope)
            {
                offset = tile.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeUpLeft
                    ? left - x * 16 : (x + 1) * 16 - right;
                if (stopped && offset >= 0)
                {
                    // Vanilla rounds the incoming feet before adding the slope correction.
                    // At a power-of-two seam the lower edge can have twice the spacing.
                    float bottom = (y + 1) * 16f;
                    tolerance = MathF.BitIncrement(bottom) - bottom;
                }
                offset = Math.Max(0, offset);
            }
            float surface = inverted ? (y + 1) * 16 - offset : y * 16 + offset;
            if (Math.Abs(edge - surface) <= tolerance)
                return true;
        }
        return false;
    }

    private void SettleReturn()
    {
        // A stale wall slide or zero Y would refill vanilla jumps and wings in midair.
        Player.sliding = false;
        Player.velocity = Vector2.UnitY * (.001f * Player.gravDir);
        if (CheckLanding())
            Player.velocity.Y = 0;
        falling = false;
    }

    public override void PreUpdateMovement()
    {
        if (!Owner || Player.dead || Player.ghost || !CanMove)
        {
            returnTicks = 0;
            nativeDash = Player.dashDelay < 0;
            return;
        }

        bool dashing = Player.dashDelay < 0;
        if (!Has(Trinket.FrameThirteen))
            returnTicks = 0;
        else if (returnTicks > 0)
        {
            returnTicks--;
            Lighting.AddLight(returnPoint + Player.Size / 2, .35f, .25f, .12f);
            if (downInput && ReturnTo(returnPoint))
            {
                returnTicks = 0;
                Player.immune = true;
                Player.immuneTime = Math.Max(Player.immuneTime, 15);
                for (int i = 0; i < Player.hurtCooldowns.Length; i++)
                    Player.hurtCooldowns[i] = Math.Max(Player.hurtCooldowns[i], 15);
                return;
            }
        }
        if (dashing && !nativeDash)
            RecordFilm();
        nativeDash = dashing;
        if (dashInput != 0 && dashDelay == 0)
            Dash();

        float gravity = Player.gravDir;
        if (CheckLanding())
        {
            if (falling && Has(Trinket.SpringShoes) && Player.controlJump)
                Player.velocity.Y = -12f * gravity;
        }
        else if (jumpInput && !Player.justJumped && Player.jump == 0 && airJumps.Spend(Has(Trinket.SpareLadder),
            Share(Trinket.SpareLadder, AccessoryRules.LadderRange)))
        {
            Player.velocity.Y = -9f * gravity;
            Player.fallStart = (int)(Player.position.Y / 16);
        }
        else if (Has(Trinket.SkyStroll) && airSteps > 0 && Player.controlUp && Player.velocity.Y * gravity > 0)
        {
            airSteps--;
            // Vanilla treats zero vertical speed as landing and refills wings.
            Player.velocity.Y = .001f * gravity;
        }
        falling = Player.velocity.Y * gravity > 1f;
    }

    private void RecordFilm()
    {
        if (!Has(Trinket.FrameThirteen) || filmDelay > 0)
            return;
        filmDelay = AccessoryRules.FilmCooldown;
        returnPoint = Player.position;
        returnTicks = AccessoryRules.FilmWindow;
    }

    private void Dash()
    {
        bool storm = Set == Suit.Scale && charge >= 90;
        bool water = Set == Suit.Diver;
        // Vanilla owns the movement when an accessory supplies a dash.
        if ((water || Has(Trinket.FrameThirteen)) && (Player.dashType != 0 || Player.dashDelay != 0)) return;
        bool film = Has(Trinket.FrameThirteen) && filmDelay == 0;
        bool molten = Has(Trinket.MagmaVentricle);
        if (!storm && !water && !film && !molten)
            return;
        dashDelay = water ? (Player.wet ? 38 : 72) : storm ? 60 : film ? AccessoryRules.FilmCooldown : 300;
        RecordFilm();
        if (molten)
            trailTime = 18;
        Player.velocity.X = dashInput * (storm ? 21 : 16);
        if (water)
        {
            surge = 121;
            Player.velocity.Y *= .2f;
            return;
        }
        if (storm)
        {
            charge = 0;
            NPC target = Nearest(Player.Center, 560);
            if (target != null)
                Volley(target, Shot.Arc, 110, 3);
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

    private bool ClearPath(Vector2 destination)
    {
        int steps = AccessoryRules.PathSteps(Vector2.Distance(Player.position, destination));
        for (int i = 1; i <= steps; i++)
        {
            Vector2 at = Vector2.Lerp(Player.position, destination, (float)i / steps);
            Point first = at.ToTileCoordinates();
            Point last = (at + Player.Size - Vector2.One).ToTileCoordinates();
            if (!WorldGen.InWorld(first.X, first.Y, 12) || !WorldGen.InWorld(last.X, last.Y, 12) ||
                Collision.SolidCollision(at, Player.width, Player.height) ||
                Collision.LavaCollision(at, Player.width, Player.height))
                return false;
            if (!NPC.downedPlantBoss)
                for (int x = first.X; x <= last.X; x++)
                    for (int y = first.Y; y <= last.Y; y++)
                        if (Main.tile[x, y].WallType == WallID.LihzahrdBrickUnsafe)
                            return false;
        }
        return true;
    }

    private bool ReturnTo(Vector2 position, bool checkPath = true)
    {
        Point tile = (position + Player.Size / 2).ToTileCoordinates();
        if (!CanMove || !Player.position.WithinRange(position, 1200) || !WorldGen.InWorld(tile.X, tile.Y, 12) ||
            (!NPC.downedPlantBoss && Main.tile[tile.X, tile.Y].WallType == WallID.LihzahrdBrickUnsafe) ||
            Collision.SolidCollision(position, Player.width, Player.height) ||
            Collision.LavaCollision(position, Player.width, Player.height) ||
            (checkPath && !ClearPath(position)) ||
            !CombinedHooks.CanBeTeleportedTo(Player, position, tile.X, tile.Y, "TeleportRod"))
            return false;

        Player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        SettleReturn();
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
        if (saved.Life <= 0 || !ReturnTo(saved.Position, checkPath: lethal))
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
