using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

internal enum RuneMode { Burst, Seal, Gate }

public sealed class WeaveRuneSigil : WyrmHazard
{
    private RuneMode Mode => (RuneMode)(int)Projectile.ai[0];
    private int Delay => Mode == RuneMode.Burst ? 54 : (int)Projectile.ai[1];
    protected override int Duration => Delay + (Mode == RuneMode.Gate ? 4 : 13);
    protected override bool Stationary => true;
    protected override bool Dangerous => Mode != RuneMode.Gate && Age >= Delay;
    private float Radius => Mode switch
    {
        RuneMode.Seal => SealRadius + Math.Max(0, Delay - 30 - Age) * 3,
        RuneMode.Gate => 54,
        _ => 68
    };
    private float Exit => Projectile.ai[2] < 0 ? MathHelper.Pi : 0;
    internal const float SealRadius = 235;
    internal const float Gap = 1.04f;
    private const float Width = 20;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Dangerous)
            return false;
        if (Mode == RuneMode.Burst)
            return WyrmArt.Band(targetHitbox, Projectile.Center, 0, Radius * 2);
        return WyrmArt.Band(targetHitbox, Projectile.Center, Radius, Width, Exit, Gap);
    }

    private bool opened;

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (Age == 0 && Mode == RuneMode.Gate && !opened)
        {
            opened = true;
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -.42f, Volume = .7f }, Projectile.Center);
        }
        if (Age == Delay)
        {
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(2), 24);
            if (Mode == RuneMode.Burst)
                SoundEngine.PlaySound(SoundID.Item33 with { Pitch = .3f, Volume = .45f }, Projectile.Center);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color tint = WyrmArt.Soul(2);
        var tex = TextureAssets.Projectile[Type].Value;
        if (Mode != RuneMode.Seal)
            Main.spriteBatch.Draw(tex, Projectile.Center - Main.screenPosition, null,
                Dangerous ? Color.White : tint * .85f, Age * .055f, tex.Size() / 2, Radius * 2 / tex.Width, 0, 0);
        float gap = Mode == RuneMode.Seal ? Gap : 0;
        WyrmStripDrawer.DrawRing(Projectile.Center, Radius, Dangerous ? Width : 3, tint, Exit, gap);
        if (!Dangerous && Mode == RuneMode.Burst)
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Radius * Age / Delay, Color.Lavender, 2);
        if (Dangerous && Mode == RuneMode.Burst)
            WyrmArt.Light("SoftGlow", Projectile.Center, tint, 0, 2.4f);
        return false;
    }
}
