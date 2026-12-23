using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

public sealed partial class ClassAccessoryPlayer : ModPlayer
{
    internal int Watch, Scope, Bottle, Bell;
    internal bool Bracer, Lens, Pendant, Wick;
    private int warmth, brace, previousWatch;
    private bool Owner => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;

    public override void ResetEffects()
    {
        Watch = Scope = Bottle = Bell = 0;
        Bracer = Lens = Pendant = Wick = false;
    }

    public override void UpdateDead()
    {
        ResetEffects();
        warmth = brace = previousWatch = 0;
        ClearBottle();
    }

    public override void OnEnterWorld() => UpdateDead();

    private static float Damage(int tier) => tier switch { 1 => .13f, 2 => .15f, 3 => .16f, _ => 0f };

    public override void PostUpdateEquips()
    {
        if (Player.dead || Player.ghost)
            return;
        if (Watch > 0)
            Player.GetDamage(DamageClass.Melee) += Damage(Watch);
        if (Scope > 0)
            Player.GetDamage(DamageClass.Ranged) += Damage(Scope);
        if (Bottle > 0)
            Player.GetDamage(DamageClass.Magic) += Damage(Bottle);
        if (Pendant || Bottle == 3)
            Player.manaMagnet = true;

        if (!Owner)
            return;
        CheckBottle();
        if (Watch != previousWatch)
            warmth = 0;
        previousWatch = Watch;
        if (!Bracer && Watch != 3)
            brace = 0;
        if (brace > 0)
        {
            Player.noKnockback = true;
            brace--;
        }
        if (warmth > 0)
        {
            Player.GetCritChance(DamageClass.Melee) += 4 + 2 * Watch;
            Player.endurance += Watch switch { 1 => .07f, 2 => .11f, _ => .15f };
            if (Watch == 3)
                Player.noKnockback = true;
            warmth--;
        }
    }

    public override void ModifyShootStats(Item item, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        if ((Lens || Scope == 3) && item.CountsAsClass(DamageClass.Ranged))
            velocity *= 1.15f;
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Owner || !ValidHit(target, damageDone))
            return;
        if (item.CountsAsClass(DamageClass.Melee))
            Warm(target);
        if (item.CountsAsClass(DamageClass.Magic))
            Credit(FindCast(item));
    }

    internal static bool ValidHit(NPC npc, int damage) =>
        damage > 0 && !npc.friendly && npc.lifeMax > 5 && npc.type != NPCID.TargetDummy;

    internal void Warm(NPC target)
    {
        if (Bracer || Watch == 3)
            brace = 60;
        if (Watch == 0 || !Player.WithinRange(target.Hitbox.ClosestPointInRect(Player.Center), 16 * 16))
            return;
        if (warmth <= 0 && Main.netMode != NetmodeID.Server)
        {
            for (int i = 0; i < 8; i++)
                Dust.NewDustPerfect(Player.Center, DustID.Torch, Vector2.UnitX.RotatedBy(i * MathHelper.PiOver4) * 2f)
                    .noGravity = true;
        }
        warmth = 120 + 30 * Watch;
    }
}
