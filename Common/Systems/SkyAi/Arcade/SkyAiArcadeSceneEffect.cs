using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.NPCs.Bosses.Orbit;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.Arcade;

[Autoload(Side = ModSide.Client)]
public sealed class SkyAiArcadeSceneEffect : ModSceneEffect
{
    private const string Key = "FracturedRefrain:SkyAiArcade";
    private readonly SkyAiArcadeSky sky = new();

    public override SceneEffectPriority Priority => SkyAiEncounterSystem.LocalSession is { Fighting: true }
        ? SceneEffectPriority.BossMedium : SceneEffectPriority.BiomeHigh;

    public override void Load()
    {
        if (Main.netMode != NetmodeID.Server)
            SkyManager.Instance[Key] = sky;
    }

    internal void ResetSky() => sky.Reset();
    public override void Unload() => ResetSky();

    internal static bool InRange(Player player) => !Main.gameMenu && SkyAiWorldSystem.InSky &&
        player.active && player.Center.Y > SkySatellite.EngagementY;

    internal static bool Nearby(Player player, out SkyAiKind kind, out Point center)
    {
        kind = default;
        center = default;
        float closest = float.MaxValue;
        foreach (SkyAiKind k in SkyAiLayout.Kinds)
        {
            if (!SkyAiWorldSystem.TryGetCenter(k, out Point c) ||
                !SkyAiLayout.Protection(c).Contains(player.Center.ToTileCoordinates()))
                continue;
            float distance = player.DistanceSQ(SkyAiLayout.World(c));
            if (distance < closest)
                (closest, kind, center) = (distance, k, c);
        }
        return closest < float.MaxValue;
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player != Main.LocalPlayer || !InRange(player) ||
            SkyManager.Instance[UndyingWyrmsSky.Key]?.IsActive() == true ||
            SkyManager.Instance[FerStarrySky.SkyKey]?.IsActive() == true)
            return false;

        if (SkyAiEncounterSystem.TryGetSession(player, out SkyAiSession session))
            sky.Theme = session.Kind;
        else if (Nearby(player, out SkyAiKind kind, out _))
            sky.Theme = kind;
        else
            return false;
        return true;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.netMode == NetmodeID.Server || player != Main.LocalPlayer || sky.Enabled == isActive)
            return;
        if (isActive)
            SkyManager.Instance.Activate(Key, player.Center);
        else
            SkyManager.Instance.Deactivate(Key);
    }
}
