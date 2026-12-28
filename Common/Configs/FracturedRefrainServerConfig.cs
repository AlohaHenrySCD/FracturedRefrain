using System.ComponentModel;
using Terraria.Localization;
using Terraria.ModLoader.Config;

namespace FracturedRefrain.Common.Configs;

public sealed class FracturedRefrainServerConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ServerSide;

    private const float Minimum = 0.5f;
    private const float Maximum = 2f;

    [DefaultValue(1f)]
    [Range(Minimum, Maximum)]
    [Increment(0.05f)]
    public float RefrainBladeDamageScale = 1f;

    // Rebuild NPC defaults and clear all active encounters together.
    [DefaultValue(true)]
    [ReloadRequired]
    public bool EnableVanillaBossRework = true;

    public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
    {
        if (pendingConfig is FracturedRefrainServerConfig { RefrainBladeDamageScale: >= Minimum and <= Maximum })
            return true;

        message = NetworkText.FromKey("Mods.FracturedRefrain.Common.InvalidScale");
        return false;
    }
}
