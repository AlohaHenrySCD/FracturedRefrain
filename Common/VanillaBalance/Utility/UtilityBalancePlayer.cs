using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Utility;

public sealed class UtilityBalancePlayer : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void Load()
    {
        On_Player.ItemCheck_UseTeleportRod += UseRod;
        On_Player.CanNPCBeHitByPlayerOrPlayerProjectile += CheckContact;
    }

    public override void Unload()
    {
        On_Player.CanNPCBeHitByPlayerOrPlayerProjectile -= CheckContact;
        On_Player.ItemCheck_UseTeleportRod -= UseRod;
    }

    private static void UseRod(On_Player.orig_ItemCheck_UseTeleportRod orig, Player player, Item item)
    {
        if (item.type != ItemID.RodofDiscord || player.whoAmI != Main.myPlayer)
        {
            orig(player, item);
            return;
        }

        if (!UtilityBalanceItem.CanUseRod(player))
            return;

        // Vanilla checks the temple, solids and the library's teleport guard before adding Chaos State.
        orig(player, item);
        int slot = player.FindBuffIndex(BuffID.ChaosState);
        if (slot >= 0 && player.buffTime[slot] < 900 && VanillaBalanceSystem.BossAlive())
            player.buffTime[slot] = 900;
    }

    public override void PostUpdateMiscEffects()
    {
        if (!Player.mount.Active)
            return;
        if (Player.mount.Type == MountID.Slime)
            Player.velocity.X *= 0.91f;
        else if (Player.mount.Type == MountID.QueenSlime)
            Player.velocity.X *= 0.95f;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!Player.powerrun || Player.sticky || Player.mount.Active)
            return;
        Player.maxRunSpeed *= 2.25f / 3.5f;
        Player.runSlowdown *= 0.5f;
    }

    // Shield dashes and slime bounces grant immunity before/independently of damage.
    // Reject the collision too, without toggling another mod's dontTakeDamage flag.
    private static bool CheckContact(On_Player.orig_CanNPCBeHitByPlayerOrPlayerProjectile orig,
        Player player, NPC npc, Projectile projectile) =>
        (projectile != null || !DummyProtection.Blocked(npc)) && orig(player, npc, projectile);

    public override bool CanHitNPC(NPC target) => !DummyProtection.Blocked(target);
}

public sealed class DummyProtection : GlobalNPC
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.type == NPCID.TargetDummy;

    internal static bool Blocked(NPC npc) => npc.type == NPCID.TargetDummy && VanillaBalanceSystem.BossAlive();

    // Player-owned projectiles already pass through ModPlayer.CanHitNPC.
    public override bool? CanBeHitByProjectile(NPC npc, Projectile projectile) =>
        !projectile.TryGetOwner(out _) && Blocked(npc) ? false : null;

    public override bool CanBeHitByNPC(NPC npc, NPC attacker) => !Blocked(npc);
}
