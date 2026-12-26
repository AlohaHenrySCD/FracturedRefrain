using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestTide : ForestHazard
{
    private const int Pop = 110;
    protected override int Finish => Pop + 9;
    protected override bool Dangerous => false;
    private Vector2 Point => Projectile.Center + new Vector2(
        32 * Projectile.velocity.X * MathF.Sin(Math.Max(0, Age) * .075f), Math.Max(0, Age) * Projectile.velocity.Y);

    protected override void UpdateAttack()
    {
        if (Age is < 0 or >= Pop || Main.netMode == NetmodeID.Server)
            return;
        Player p = Main.LocalPlayer;
        if (ForestWorld.Online(p) && p.Hitbox.ClosestPointInRect(Point).WithinRange(Point, 65))
            p.GetModPlayer<ForestTidePlayer>().Touch(Projectile);
    }

    protected override void Effects()
    {
        Lighting.AddLight(Point, .31f, .08f, .64f);
        if (Age == 0)
            SoundEngine.PlaySound(SoundID.Splash with { Volume = .45f, Pitch = -.5f }, Point);
        if (Age == Pop)
            for (int i = 0; i < 8; ++i)
                Dust.NewDustPerfect(Point, DustID.PurpleTorch, Main.rand.NextVector2Circular(9, 8)).noGravity = true;
        if (Age > 0 && Age % 4 == 0)
            Dust.NewDustPerfect(Point + Main.rand.NextVector2Circular(56, 56), DustID.PurpleTorch,
                Vector2.UnitY * 2).noGravity = true;
    }

    protected override void Draw(SpriteBatch batch, Texture2D texture, Vector2 center)
    {
        if (Age < 0)
            ForestInk.Guide(batch, center, center - Vector2.UnitY * 648,
                new Color(188, 126, 255) * .7f, Ease(1 + Age / 22f));
        Vector2 pos = Point - Main.screenPosition;
        float scale = .3f + .7f * Ease(1 + Age / 22f);
        batch.Draw(texture, pos, null, Color.White * (1 - Ease((Age - Pop) / 9f)), MathF.Sin(Age * .085f) * .16f,
            texture.Size() / 2, scale, SpriteEffects.None, 0);
    }
}

// Like hostile projectile hits and normal breathing, this runs on the affected client only.
// The resulting movement is handled by vanilla PlayerControls. Overlap never doubles the drain.
public sealed class ForestTidePlayer : ModPlayer
{
    private bool wet;
    private float encounter;
    private int boss, recovery;
    private bool InFight => HangingMan.Holds(boss, encounter) && !Player.dead;

    internal void Touch(Projectile tide)
    {
        boss = (int)tide.ai[0];
        encounter = tide.ai[1];
        wet = true;
    }

    public override void UpdateDead()
    {
        wet = false;
        recovery = 0;
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || !wet && recovery == 0)
            return;
        bool touched = wet;
        wet = false;
        if (!InFight)
        {
            recovery = 0;
            return;
        }
        if (recovery > 0)
        {
            --recovery;
            return;
        }
        if (!touched)
            return;
        Player.breath = Math.Max(0, Player.breath - (Player.breathMax + 11) / 12 - 3);
        Player.breathCD = 0;
        if (Player.breath > 0)
            return;
        recovery = 85;
        CombatText.NewText(Player.Hitbox, new Color(218, 154, 255),
            Language.GetTextValue("Mods.FracturedRefrain.ForestBattle.Sinking"));
        SoundEngine.PlaySound(SoundID.Splash, Player.Center);
    }

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer || recovery <= 69 || !InFight)
            return;
        Player.velocity.Y = Math.Max(3, Player.velocity.Y);
    }
}
