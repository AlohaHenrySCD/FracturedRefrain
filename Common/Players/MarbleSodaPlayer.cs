using System;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class MarbleSodaPlayer : ModPlayer
{
    internal const int ShakeTicks = 54;
    private const int VentTicks = 60;
    private Item bottle;
    private int slot, charge, damage, vent;
    private float knockback, speed;
    private int wave;
    private readonly byte[] hits = new byte[Main.maxNPCs];

    internal bool CanUse => bottle == null && vent == 0;
    internal bool Shaking => bottle != null;

    internal void Begin(Item item, int damage, float knockback, float speed)
    {
        bottle = item;
        slot = Player.selectedItem;
        this.damage = damage;
        this.knockback = knockback;
        this.speed = speed;
        charge = 0;
        Projectile.NewProjectile(Player.GetSource_ItemUse(item), Player.MountedCenter, Vector2.Zero,
            ModContent.ProjectileType<ShakingSoda>(), 0, 0f, Player.whoAmI);
    }

    public override void OnEnterWorld()
    {
        bottle = null;
        vent = wave = 0;
    }

    public override void UpdateDead() => bottle = null;

    public override void PreUpdate()
    {
        if (vent > 0)
            vent--;
    }

    public override void PostUpdate()
    {
        if (bottle == null || Player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return;

        // Use the physical trigger. Terraria can reset altFunctionUse once the use animation ends.
        var input = PlayerInput.Triggers.Current;
        if (!Player.active || Player.dead || Player.ghost || Player.CCed || Player.noItems ||
            Player.selectedItem != slot || Player.HeldItem != bottle || bottle.IsAir ||
            !Main.hasFocus || Player.mouseInterface || input.MouseLeft)
        {
            bottle = null;
            return;
        }

        if (input.MouseRight)
        {
            if (charge < ShakeTicks && ++charge == ShakeTicks)
                SoundEngine.PlaySound(SoundID.Item4, Player.Center);
            return;
        }

        if (charge == ShakeTicks)
            Release();
        bottle = null;
    }

    private void Release()
    {
        vent = VentTicks;
        wave = wave % 65535 + 1;
        Array.Clear(hits);
        SoundEngine.PlaySound(SoundID.Item112, Player.Center);
        Vector2 origin = Player.MountedCenter;
        Vector2 aim = (Main.MouseWorld - origin).SafeNormalize(Vector2.UnitX * Player.direction) * speed;
        for (int i = -2; i <= 2; i++)
            Projectile.NewProjectile(Player.GetSource_ItemUse(bottle), origin,
                aim.RotatedBy(MathHelper.ToRadians(i * 6f)), ModContent.ProjectileType<SodaMarble>(),
                damage, knockback, Player.whoAmI, wave);
    }

    // Scatter expires before this player can fire the next wave. A stale ID never reopens a budget.
    internal bool CanHit(int id, int pool) => wave == id && hits[pool] < 2;

    internal void RecordHit(int id, int pool)
    {
        if (CanHit(id, pool))
            hits[pool]++;
    }
}
