using System.Collections.Generic;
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
    private readonly Dictionary<int, int> volleySizes = new();

    public bool OnBegin(SkyAiSession session)
    {
        volleySizes.Clear();
        return true;
    }

    public void OnEvent(SkyAiSession session, byte op, int a, int b) { }
    public void OnEnd(SkyAiSession session, bool victory) => volleySizes.Clear();
    public void OnForceAbort(SkyAiSession session) => volleySizes.Clear();

    internal static ClaudeBoss ActiveBoss(int owner)
    {
        if (Main.netMode == NetmodeID.Server || owner != Main.myPlayer ||
            SkyAiEncounterSystem.LocalSession is not { Fighting: true, Boss: ClaudeBoss boss } s ||
            !SkyAiEncounterSystem.IsMember(owner, SkyAiKind.Claude, s.Id) || !s.Inside(Main.player[owner].Center))
            return null;
        return boss;
    }

    // ClaudeSealGlobalProjectile still references this ModPlayer.
    public override void Load()
    {
        if (SkyAiWorldSystem.ChallengeEnabled(Kind))
            On_Player.FreeUpPetsAndMinions += PreserveMinions;
    }

    public override void Unload()
    {
        if (SkyAiWorldSystem.ChallengeEnabled(Kind))
            On_Player.FreeUpPetsAndMinions -= PreserveMinions;
    }

    // ItemCheck frees occupied slots before Shoot, even when the new minion will never spawn.
    private static void PreserveMinions(On_Player.orig_FreeUpPetsAndMinions orig, Player player, Item item)
    {
        if (ActiveBoss(player.whoAmI) == null || !item.CountsAsClass(DamageClass.Summon) || ClaudeArsenal.Whip(item))
            orig(player, item);
    }

    internal static bool TripleMana(Item item) => item.shoot <= ProjectileID.None || item.channel ||
        item.type is ItemID.LastPrism or ItemID.ChargedBlasterCannon or ItemID.LaserMachinegun or
            ItemID.SoulDrain or ItemID.MedusaHead or ItemID.RainbowGun or ItemID.MagnetSphere or
            ItemID.CrimsonRod or ItemID.NimbusRod or ItemID.ClingerStaff;

    public override void ModifyManaCost(Item item, ref float reduce, ref float mult)
    {
        if (ActiveBoss(Player.whoAmI) != null && item.CountsAsClass(DamageClass.Magic) && TripleMana(item))
            mult *= 3f;
    }

    public override bool Shoot(Item item, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        if (ActiveBoss(Player.whoAmI) == null || ClaudeArsenal.Whip(item))
            return true;

        if (item.CountsAsClass(DamageClass.Melee) || item.CountsAsClass(DamageClass.Summon))
        {
            // Vanilla emits both a held arc and a second moving projectile for these swords.
            // Keep the original ItemCheck_Shoot parameters for just the held arc.
            int arc = item.type switch
            {
                ItemID.TerraBlade => ProjectileID.TerraBlade2,
                ItemID.NightsEdge or ItemID.TrueNightsEdge => ProjectileID.NightsEdge,
                _ => ProjectileID.None
            };
            if (arc != ProjectileID.None)
            {
                Projectile.NewProjectile(source, Player.MountedCenter, new Vector2(Player.direction, 0),
                    arc, damage, knockback, Player.whoAmI, Player.direction * Player.gravDir,
                    Player.itemAnimationMax, Player.GetAdjustedItemScale(item));
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, Player.whoAmI);
                return false;
            }
            if (item.type is ItemID.Excalibur or ItemID.TrueExcalibur or ItemID.TheHorsemansBlade)
                return true;
            if (item.channel)
                Player.channel = false;
            return false;
        }

        if (item.CountsAsClass(DamageClass.Ranged))
        {
            FireAmmo(item, source, position, velocity, type, damage, knockback);
            return false;
        }

        if (!item.CountsAsClass(DamageClass.Magic) || TripleMana(item) || ClaudeSealGlobalProjectile.Guided(type))
            return true;

        // Observe the actual volley instead of assuming every autoReuse weapon is single-shot.
        // One projectile last time means skip this shot. Larger volleys are thinned only in OnSpawn.
        bool skip = volleySizes.GetValueOrDefault(item.type) == 1;
        volleySizes[item.type] = 0;
        return !skip;
    }

    internal bool DiscardFromVolley(Item item)
    {
        if (!volleySizes.TryGetValue(item.type, out int count))
            return false;
        volleySizes[item.type] = count + 1;
        return (count & 1) != 0;
    }

    private void FireAmmo(Item item, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int pickedType, int damage, float knockback)
    {
        if (item.channel)
            Player.channel = false;
        float speed = velocity.Length();
        int ammoId = source.AmmoItemIdUsed;
        // ItemCheck_Shoot only previews ammo for held guns and resets their stats.
        if (item.useAmmo > 0 && ItemID.Sets.gunProj[item.type])
        {
            if (!Player.PickAmmo(item, out pickedType, out speed, out damage, out knockback, out ammoId, dontConsume: false))
                return;
            source = new EntitySource_ItemUse_WithAmmo(Player, item, ammoId, source.Context);
        }
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(speed) ||
            !float.IsFinite(knockback) || speed <= 0)
            return;

        // Rocket and solution ammo use shoot as an offset, not a projectile ID.
        int ammoShoot = item.useAmmo == AmmoID.Arrow ? ProjectileID.WoodenArrowFriendly : ProjectileID.Bullet;
        if (item.useAmmo != AmmoID.Rocket && item.useAmmo != AmmoID.Solution &&
            ContentSamples.ItemsByType.TryGetValue(ammoId, out Item ammo) &&
            ammo.shoot == pickedType && ammo.shoot > ProjectileID.None && ammo.shoot < ProjectileLoader.ProjectileCount)
            ammoShoot = ammo.shoot;

        Vector2 aim = (Main.MouseWorld - position).SafeNormalize(Vector2.UnitX * Player.direction);
        Projectile.NewProjectile(source, position, aim * speed, ammoShoot, damage, knockback, Player.whoAmI);
    }
}
