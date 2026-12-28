using System;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class InertiaStarKnotPlayer : ModPlayer
{
    internal bool Equipped, Hidden;
    private int moving;
    private const int StepTicks = 9;
    private const int SparkTicks = 2 * StepTicks;
    private int starFrame;
    private float assistedSpeed, naturalSpeed;
    private float extraRun, extraSprint;
    private uint boostTick;
    private bool Walking => !Player.dead && !Player.ghost && !Player.CCed && !Player.mount.Active &&
        !Player.pulley && Player.grappling[0] < 0 && Player.dashDelay >= 0 && !Player.tongued;

    public override void ResetEffects() => Equipped = Hidden = false;
    public override void UpdateDead() => Sleep();
    public override void OnEnterWorld() => Sleep();

    internal void Sleep()
    {
        // If the boss spawned after movement this tick, undo only our own modifiers.
        if (boostTick == Main.GameUpdateCount)
        {
            Player.maxRunSpeed -= extraRun;
            Player.accRunSpeed -= extraSprint;
        }
        extraRun = extraSprint = 0;
        // Keep only the speed the player could have built up unaided.
        if (assistedSpeed > 0 && Math.Abs(Player.velocity.X) <= assistedSpeed + 0.01f && Player.dashDelay >= 0)
            Player.velocity.X = Math.Clamp(Player.velocity.X, -Math.Abs(naturalSpeed), Math.Abs(naturalSpeed));
        assistedSpeed = 0;
        moving = 0;
        starFrame = 0;
    }

    // Vanilla resolves falls before ResetEffects. Check the world at impact,
    // never write fallStart or leave noFallDmg set for the following tick.
    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) =>
        damageSource.SourceOtherIndex == 0 && Equipped && moving >= 60 && Walking && !StarKnotBossSystem.Blocked;

    public override void PostUpdateRunSpeeds()
    {
        if (!Equipped || !Walking || StarKnotBossSystem.Blocked)
        {
            Sleep();
            return;
        }

        int direction = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);
        if (direction == 0)
        {
            Sleep();
            return;
        }

        moving = Math.Abs(Player.velocity.X) < 0.1f ? 1 : Math.Min(60, moving + 1);
        float normalCap = Math.Max(Player.maxRunSpeed, Player.accRunSpeed);
        if (assistedSpeed == 0 || Math.Abs(Player.velocity.X) < 0.1f)
            naturalSpeed = Player.velocity.X;
        if (Math.Sign(naturalSpeed) != direction)
            naturalSpeed = 0;
        naturalSpeed = direction * Math.Min(normalCap, Math.Abs(naturalSpeed) + Player.runAcceleration);
        if (moving >= 60)
        {
            boostTick = Main.GameUpdateCount;
            extraRun = Player.maxRunSpeed * 0.12f;
            extraSprint = Player.accRunSpeed * 0.12f;
            Player.maxRunSpeed += extraRun;
            Player.accRunSpeed += extraSprint;
        }

        float cap = Math.Max(Player.maxRunSpeed, Player.accRunSpeed);
        if (Math.Abs(Player.velocity.X) <= cap + 0.01f)
        {
            Player.velocity.X = direction * cap;
            assistedSpeed = cap;
        }
    }

    public override void PreUpdateMovement()
    {
        if (moving > 0 && StarKnotBossSystem.Blocked)
            Sleep();
        if (!Equipped || moving < 60 || !Walking || Player.controlDown || Player.gravDir != 1f ||
            Player.velocity.Y < 0 || Player.velocity.Y > Player.gravity)
            return;

        // Include platform tops in the engine's normal headroom and slope checks.
        Collision.StepUp(ref Player.position, ref Player.velocity, Player.width, Player.height,
            ref Player.stepSpeed, ref Player.gfxOffY, 1, true);
    }

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        // Count the entry beat once, even if the accessory is hidden. Loop only the quiet steps.
        starFrame = moving < 60 ? 0 : starFrame + 1;
        if (starFrame > 2 * SparkTicks)
            starFrame -= SparkTicks;
    }

    internal readonly record struct Glint(Vector2 Position, float Size, Color Tint);

    internal bool TryGetGlints(in PlayerDrawSet draw, out Glint first, out Glint second)
    {
        first = second = default;
        if (Main.netMode == NetmodeID.Server || starFrame == 0 || !Equipped || Hidden ||
            Main.gameMenu || draw.headOnlyRender || draw.shadow != 0f || !Player.active || Player.invis ||
            !Walking || Math.Abs(Player.velocity.X) < 0.1f || StarKnotBossSystem.Blocked)
            return false;

        // Work in the player's draw space so steps, gravity flips and instant turns leave no old trail.
        float behind = -Math.Sign(Player.velocity.X);
        float up = -Player.gravDir;
        Vector2 foot = draw.Position + new Vector2(Player.width * 0.5f, Player.gravDir > 0 ? Player.height : 0);
        float flash = Math.Max(0f, 1f - (starFrame - 1) / 12f);
        Glint Spark(int age)
        {
            float t = age / (float)SparkTicks;
            float lift = 5f + 5f * t + 3f * flash;
            Vector2 at = foot + new Vector2(behind * (10f + 19f * t), up * lift);
            Color gold = Color.Lerp(new Color(255, 214, 110, 0), new Color(255, 151, 61, 0), t);
            float size = (24f + 20f * flash) * (1f - 0.5f * t);
            return new Glint(at, size, gold * ((0.78f + 0.22f * flash) * (1f - t)));
        }

        first = Spark((starFrame - 1) % SparkTicks);
        second = Spark((starFrame - 1 + StepTicks) % SparkTicks);
        return true;
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        // Queue behind the player, without spawning independent dust that outlives Sleep().
        if (!TryGetGlints(drawInfo, out Glint first, out Glint second) ||
            !ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
            return;

        DrawData DrawStar(Glint spark) => new(star, spark.Position - Main.screenPosition, null,
            spark.Tint, 0f, star.Size() / 2, spark.Size / star.Width, SpriteEffects.None);
        drawInfo.DrawDataCache.Add(DrawStar(first));
        drawInfo.DrawDataCache.Add(DrawStar(second));
    }
}
