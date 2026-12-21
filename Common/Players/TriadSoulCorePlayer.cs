using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class TriadSoulCorePlayer : ModPlayer
{
    internal bool Equipped;
    internal int Fangs, Combo, LungeCooldown, ContactGrace, AnchorCooldown, ReliquaryCooldown;
    internal int BowVolley, CollapseCooldown;
    internal int Soul, Charge, Empowered, Shield;
    private int chargeDelay;

    public override void ResetEffects() => Equipped = false;

    public override void PreUpdate()
    {
        if (LungeCooldown > 0) LungeCooldown--;
        if (AnchorCooldown > 0) AnchorCooldown--;
        if (ReliquaryCooldown > 0) ReliquaryCooldown--;
        if (CollapseCooldown > 0) CollapseCooldown--;
        if (chargeDelay > 0) chargeDelay--;
        if (Empowered > 0 && --Empowered == 0)
        {
            Soul = (Soul + 1) % 3;
            Shield = 0;
        }
    }

    // NPC contact runs before movement and item use. Count fourteen actual collision passes.
    public override void PreUpdateMovement()
    {
        if (ContactGrace > 0) ContactGrace--;
    }

    public override void UpdateDead()
    {
        Fangs = Combo = BowVolley = ContactGrace = 0;
        ClearCore();
    }

    private void ClearCore()
    {
        Charge = Empowered = Shield = chargeDelay = 0;
    }

    public override void PostUpdateEquips()
    {
        if (!Equipped)
        {
            ClearCore();
            return;
        }
        Player.wingTimeMax = (int)(Player.wingTimeMax * 1.20f);
        if (Empowered <= 0 || Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;
        int interval = Soul switch { 0 => 15, 1 => 24, _ => 30 };
        if ((300 - Empowered) % interval != 0)
            return;
        NPC target = null;
        float distance = 1300;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || !n.WithinRange(Player.Center, distance))
                continue;
            target = n;
            distance = n.Distance(Player.Center);
        }
        if (target != null)
            Resonate(target);
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!Equipped)
            return;
        Player.runAcceleration *= 1.20f;
        if (Soul == 1 && Empowered > 0)
        {
            Player.maxRunSpeed *= 1.18f;
            Player.accRunSpeed *= 1.18f;
            Player.runAcceleration *= 1.18f;
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot) =>
        Player.whoAmI != Main.myPlayer || ContactGrace <= 0;

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (Player.whoAmI == Main.myPlayer && Equipped && Shield > 0)
            modifiers.ModifyHurtInfo += Absorb;
    }

    private void Absorb(ref Player.HurtInfo hit)
    {
        if (hit.Cancelled)
            return;
        int amount = Math.Min(Shield, hit.Damage);
        Shield -= amount;
        if (amount == hit.Damage)
        {
            hit.Cancelled = true;
            // Cancellation skips Player.Hurt's cooldown switch. Preserve its slot isolation.
            int frames = (hit.Damage == 1 ? 20 : 40) * (Player.longInvince ? 2 : 1);
            if (hit.CooldownCounter == ImmunityCooldownID.General)
            {
                Player.immune = true;
                Player.immuneTime = hit.PvP ? 8 : frames;
            }
            else if (hit.CooldownCounter is ImmunityCooldownID.TileContactDamage or ImmunityCooldownID.Bosses
                or ImmunityCooldownID.WrongBugNet or ImmunityCooldownID.Lava)
                Player.hurtCooldowns[hit.CooldownCounter] = frames;
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item29, Player.Center);
        }
        else
            hit.Damage -= amount;
        if (Main.netMode != NetmodeID.Server)
            CombatText.NewText(Player.Hitbox, WyrmArt.Soul(2), amount);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) =>
        Record(target, hit, damageDone, null);

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.owner == Player.whoAmI && proj.friendly && !proj.hostile)
            Record(target, hit, damageDone, proj);
    }

    private void Record(NPC target, NPC.HitInfo hit, int damageDone, Projectile proj)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || Player.dead ||
            target.friendly || target.lifeMax <= 5 || hit.InstantKill || damageDone <= 0)
            return;

        var shot = proj?.ModProjectile as WyrmPlayerShot;
        bool primary = shot?.Derived != true;
        int mark = shot?.MarkSoul ?? -1;
        if (proj != null && proj.TryGetGlobalProjectile(out TriadAttackSource source))
        {
            primary &= !source.Derived;
            if (source.BlightArrow)
                mark = 1;
        }
        if (target.active && target.life > 0)
        {
            bool anchor = primary && BlightAnchorScythe.TryRequest(Player, target);
            if (mark >= 0 || anchor)
                TriadResonanceBolt.Impact(Player, target, hit.DamageType, mark, anchor);
        }

        if (!primary || !Equipped)
            return;
        if (Empowered > 0 || chargeDelay > 0)
            return;
        chargeDelay = 15;
        if (++Charge < 3)
            return;

        Charge = 0;
        Empowered = 300;
        SoundEngine.PlaySound(SoundID.Item29, Player.Center);
        CombatText.NewText(Player.Hitbox, WyrmArt.Soul(Soul),
            Language.GetTextValue($"Mods.FracturedRefrain.Common.UndyingWyrms.Resonance{Soul}"));
        if (Soul == 2)
            Shield = 120;
        Resonate(target);
    }

    private void Resonate(NPC target)
    {
        Vector2 direction = (target.Center - Player.Center).SafeNormalize(Vector2.UnitY);
        Projectile.NewProjectile(Player.GetSource_OnHit(target), Player.Center, direction * (Soul == 2 ? 38 : 30),
            ModContent.ProjectileType<TriadResonanceBolt>(),
            (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(Soul == 0 ? 320 : 360),
            4, Player.whoAmI, Soul, target.whoAmI);
    }
}

public sealed class TriadOrbitLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        if (Main.netMode == NetmodeID.Server || drawInfo.shadow != 0 || player.dead || player.whoAmI != Main.myPlayer)
            return;
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        Vector2 center = drawInfo.Position + player.Size * .5f - Main.screenPosition;
        for (int i = 0; i < state.Fangs; i++)
        {
            float a = Main.GlobalTimeWrappedHourly * 3 + MathHelper.TwoPi * i / 3;
            Texture2D tooth = WyrmArt.Texture("CinderWyrmClaw");
            Vector2 at = center + a.ToRotationVector2() * 42;
            drawInfo.DrawDataCache.Add(new DrawData(tooth, at, null, Color.White, a, tooth.Size() / 2,
                18f / tooth.Width, SpriteEffects.None));
            AddLight(ref drawInfo, at, WyrmArt.Soul(0), .26f);
        }
        if (!state.Equipped)
            return;
        int count = state.Empowered > 0 ? 3 : state.Charge;
        for (int i = 0; i < count; i++)
        {
            float a = -Main.GlobalTimeWrappedHourly * 4 + MathHelper.TwoPi * i / 3;
            AddLight(ref drawInfo, center + a.ToRotationVector2() * 29, WyrmArt.Soul(state.Soul),
                state.Empowered > 0 ? .52f : .26f);
        }
        if (state.Shield > 0)
            AddLight(ref drawInfo, center, WyrmArt.Soul(2) * .55f, 1.6f, "FlareRing");
    }

    private static void AddLight(ref PlayerDrawSet drawInfo, Vector2 at, Color color, float size, string name = "SoulStar")
    {
        Texture2D tex = WyrmArt.Texture(name);
        color.A = 0;
        drawInfo.DrawDataCache.Add(new DrawData(tex, at, null, color, 0, tex.Size() / 2, size, SpriteEffects.None));
    }
}
