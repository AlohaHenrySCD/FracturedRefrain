using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.GlitchKing;

public sealed class GlitchCurseSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => GlitchAltarSystem.EncounterEnabled;

    internal static readonly HashSet<int> SummonBuffTypes = new();
    internal static bool Ready { get; private set; }

    internal static string Text(string key, string english, string chinese)
    {
        string path = "Mods.FracturedRefrain.Common.SkyAi.GlitchKing." + key;
        return Language.Exists(path) ? Language.GetTextValue(path) :
            GameCulture.FromCultureName(GameCulture.CultureName.Chinese).IsActive ? chinese : english;
    }

    internal static bool IsSummonWeapon(Item item) => item.sentry ||
        item.shoot > ProjectileID.None && ContentSamples.ProjectilesByType.TryGetValue(item.shoot, out Projectile sample) &&
        !ProjectileID.Sets.IsAWhip[item.shoot] && (sample.minion || sample.sentry ||
            item.CountsAsClass(DamageClass.Summon) && (item.buffType > 0 || ProjectileID.Sets.MinionSacrificable[item.shoot]));

    public override void PostSetupContent()
    {
        SummonBuffTypes.Clear();
        foreach (Item item in ContentSamples.ItemsByType.Values)
            if (item.buffType > 0 && item.buffType < Main.debuff.Length && !Main.debuff[item.buffType] &&
                IsSummonWeapon(item))
                SummonBuffTypes.Add(item.buffType);
        SummonBuffTypes.Add(BuffID.StardustGuardianMinion);
    }

    public override void Load()
    {
        GlitchAltarSystem.OnBossSpawned += OnSpawned;
        if (Main.dedServ)
            return;
        try
        {
            IL_Projectile.Damage += HookProjectile;
            IL_Player.ProcessHitAgainstNPC += HookSwing;
            Ready = true;
        }
        catch (Exception e)
        {
            Mod.Logger.Error("Glitch King collision hooks unavailable. Local attacks disabled.", e);
        }
    }

    public override void Unload()
    {
        ClearWorld();
        GlitchAltarSystem.OnBossSpawned -= OnSpawned;
        SummonBuffTypes.Clear();
        Ready = false;
        if (Main.dedServ)
            return;
        IL_Player.ProcessHitAgainstNPC -= HookSwing;
        IL_Projectile.Damage -= HookProjectile;
    }

    private static void OnSpawned(int slot, Point center) => CurseArena();

    internal static void CurseArena()
    {
        if (Main.netMode != NetmodeID.Server && SkyAiEncounterSystem.Alive(Main.LocalPlayer) &&
            GlitchAltarSystem.IsInArena(Main.LocalPlayer.Center))
            Main.LocalPlayer.GetModPlayer<SkyAiGlitchPlayer>().Activate();
    }

    public override void ClearWorld() => SkyAiGlitchPlayer.Current?.ResetCurse();
    public override void PreSaveAndQuit() => ClearWorld();
    public override void OnWorldUnload() => ClearWorld();

    public override void PostUpdateEverything()
    {
        if (SkyAiGlitchPlayer.Current is not { } player)
            return;
        if (!SkyAiWorldSystem.InSky)
            player.ResetCurse();
        else
            player.FinishTick();
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu ||
            SkyAiGlitchPlayer.Current is not { HasEjectedWeapons: true } player)
            return;
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        player.DrawEjected(batch);
        batch.End();
    }

    private static void HookProjectile(ILContext il)
    {
        // Branch to vanilla's collision failure so netOffset is restored even on MISS.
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
        c.EmitDelegate<Func<NPC, Projectile, bool>>((npc, p) =>
            npc.ModNPC is not GlitchKingBoss boss || boss.AllowCollision(p));
        c.EmitBrfalse(miss);
    }

    private static void HookSwing(ILContext il)
    {
        // Insert after the modifiers store, leaving Neon's ret/ldloc anchor intact in either load order.
        // All collision and line-of-sight checks have passed; StatusToNPC has not run yet.
        ILCursor c = new(il);
        int target = -1, modifiers = -1;
        c.GotoNext(MoveType.After,
            i => i.MatchLdloc(out target),
            i => i.MatchLdarg(1),
            i => i.MatchCallvirt<Item>("get_DamageType"),
            i => i.MatchLdarg(0),
            i => i.MatchLdfld<Entity>(nameof(Entity.direction)),
            i => i.MatchLdcI4(0),
            i => i.MatchCallvirt<NPC>(nameof(NPC.GetIncomingStrikeModifiers)),
            i => i.MatchStloc(out modifiers));
        ILLabel proceed = c.DefineLabel();
        c.EmitLdloc(target);
        c.EmitLdarg(0);
        c.EmitLdarg(1);
        c.EmitLdarg(3);
        c.EmitLdloc(modifiers);
        c.EmitDelegate<Func<NPC, Player, Item, int, NPC.HitModifiers, bool>>((npc, player, item, damage, mods) =>
            npc.ModNPC is not GlitchKingBoss boss || boss.AllowCollision(player, item, damage, mods));
        c.EmitBrtrue(proceed);
        c.EmitRet();
        // Bind after emitting the return so the branch cannot target itself.
        c.MarkLabel(proceed);
    }
}
