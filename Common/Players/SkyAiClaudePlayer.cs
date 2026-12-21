using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Claude;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.Claude;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiClaudePlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.Claude;
    private int cursor;

    public bool OnPrepare(SkyAiSession session) => session.Boss is ClaudeBoss { DeckReady: true };

    public bool OnBegin(SkyAiSession session)
    {
        cursor = Player.whoAmI % ClaudeArsenal.DeckSize;
        return OnPrepare(session);
    }

    public void OnEvent(SkyAiSession session, byte op, int a, int b) { }
    public void OnEnd(SkyAiSession session, bool victory) => cursor = 0;
    public void OnForceAbort(SkyAiSession session) => cursor = 0;

    private static ClaudeBoss ActiveBoss(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer ||
            SkyAiEncounterSystem.LocalSession is not { Fighting: true, Boss: ClaudeBoss boss } s ||
            !boss.DeckReady || !SkyAiEncounterSystem.IsMember(player.whoAmI, SkyAiKind.Claude, s.Id) ||
            !s.Inside(player.Center))
            return null;
        return boss;
    }

    public override void Load() => On_Player.FreeUpPetsAndMinions += PreserveMinions;
    public override void Unload() => On_Player.FreeUpPetsAndMinions -= PreserveMinions;

    // ItemCheck frees occupied slots before Shoot, even when the new minion will never spawn.
    private static void PreserveMinions(On_Player.orig_FreeUpPetsAndMinions orig, Player player, Item item)
    {
        if (ActiveBoss(player) == null || !ClaudeArsenal.Exchangeable(item, item.shoot))
            orig(player, item);
    }

    public override bool Shoot(Item item, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        ClaudeBoss boss = ActiveBoss(Player);
        if (boss == null || !ClaudeArsenal.Exchangeable(item, type))
            return true;

        if (item.channel)
            Player.channel = false;
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !float.IsFinite(velocity.LengthSquared()) || !float.IsFinite(knockback))
            return false;

        // ItemCheck_Shoot only previews ammo for held guns and then resets their stats.
        if (item.useAmmo > 0 && ItemID.Sets.gunProj[item.type])
        {
            if (!Player.PickAmmo(item, out _, out _, out damage, out knockback, out int ammoItemId, dontConsume: false))
                return false;
            source = new EntitySource_ItemUse_WithAmmo(Player, item, ammoItemId, source.Context);
        }
        // ItemCheck_PayMana leaves these payments to the original projectile.
        if (item.type is (ItemID.LaserMachinegun or ItemID.SoulDrain or ItemID.MedusaHead) &&
            !Player.CheckMana(item, pay: true))
            return false;

        byte form = boss.Card(cursor);
        Vector2 direction = velocity.SafeNormalize(Player.direction < 0 ? -Vector2.UnitX : Vector2.UnitX);
        int slot = Projectile.NewProjectile(source, position, ClaudeArsenal.Launch(form, direction),
            ClaudeArsenal.FriendlyType(form), damage, knockback, Player.whoAmI, boss.NPC.whoAmI, 0, form);
        if ((uint)slot < Main.maxProjectiles && Main.projectile[slot].active)
            cursor = (cursor + 1) % ClaudeArsenal.DeckSize;
        return false;
    }

    public override bool? CanHitNPCWithItem(Item item, NPC target) =>
        target.ModNPC is ClaudeBoss boss && ActiveBoss(Player) == boss && !ClaudeArsenal.PureSwing(item) ? false : null;
}
