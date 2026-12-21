using System;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.Neon;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.Neon;

public sealed class NeonHitDetection : GlobalProjectile
{
    internal static bool Ready { get; private set; }

    public override void Load()
    {
        if (Main.dedServ)
            return;
        try
        {
            IL_Projectile.Damage += HookProjectile;
            IL_Player.ProcessHitAgainstNPC += HookSwing;
            Ready = true;
        }
        catch (Exception ex)
        {
            Mod.Logger.Error("Neon disabled because collision hooks could not be installed.", ex);
        }
    }

    public override void Unload()
    {
        Ready = false;
        if (Main.dedServ)
            return;
        IL_Player.ProcessHitAgainstNPC -= HookSwing;
        IL_Projectile.Damage -= HookProjectile;
    }

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        // NewProjectile reuses both the object and identity (= slot) even for identical ammo.
        if (projectile.owner == Main.myPlayer && SkyAiEncounterSystem.LocalSession?.Boss is NeonBoss neon)
            neon.ClearProjectileSlot(projectile.whoAmI);
    }

    private static void HookProjectile(ILContext il)
    {
        // Reuse the native collision-failed branch, including the netOffset cleanup.
        ILCursor c = new(il);
        ILLabel miss = null;
        int target = -1;
        c.GotoNext(MoveType.After,
            i => i.MatchCall<Projectile>(nameof(Projectile.Colliding)),
            i => i.MatchStloc(out int _),
            i => i.MatchLdloc(out int _),
            i => i.MatchBrfalse(out miss),
            i => i.MatchLdsfld<Main>(nameof(Main.npc)),
            i => i.MatchLdloc(out int _),
            i => i.MatchLdelemRef(),
            i => i.MatchStloc(out target));
        c.EmitLdloc(target);
        c.EmitLdarg(0);
        c.EmitDelegate<Func<NPC, Projectile, bool>>((npc, p) => npc.ModNPC is not NeonBoss neon || neon.AllowCollision(p));
        c.EmitBrfalse(miss);
    }

    private static void HookSwing(ILContext il)
    {
        // Both vanilla and modded melee hitboxes have passed. Stop before any hit effects.
        ILCursor c = new(il);
        int target = -1;
        c.GotoNext(MoveType.AfterLabel,
            i => i.MatchLdloc(out target) && i.Previous.MatchRet(),
            i => i.MatchLdarg(1),
            i => i.MatchCallvirt<Item>("get_DamageType"),
            i => i.MatchLdarg(0),
            i => i.MatchLdfld<Entity>(nameof(Entity.direction)),
            i => i.MatchLdcI4(0),
            i => i.MatchCallvirt<NPC>(nameof(NPC.GetIncomingStrikeModifiers)));
        var miss = c.Prev;
        c.EmitLdloc(target);
        c.EmitLdarg(0);
        c.EmitDelegate<Func<NPC, Player, bool>>((npc, player) => npc.ModNPC is not NeonBoss neon || neon.AllowCollision(player));
        c.EmitBrfalse(miss);
    }
}
