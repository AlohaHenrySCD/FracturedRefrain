using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class ModVfxAssets : ModSystem
{
    private const string AssetPrefix = "FracturedRefrain/Assets/VFX/";

    public static Asset<Texture2D> BloomCircle { get; private set; }
    public static Asset<Texture2D> StarFlare4Pt { get; private set; }
    public static Asset<Texture2D> StarFlare8Pt { get; private set; }
    public static Asset<Texture2D> ShockwaveRing { get; private set; }
    public static Asset<Texture2D> MagicVortex { get; private set; }
    public static Asset<Texture2D> MeteorStreak { get; private set; }
    public static Asset<Texture2D> EnergyBeam { get; private set; }
    public static Asset<Texture2D> SkyVanGoghBase { get; private set; }
    public static Asset<Texture2D> SkyVanGoghWind { get; private set; }
    public static Asset<Texture2D> FerCompanionStarry { get; private set; }

    public override void Load()
    {
        if (Main.dedServ)
        {
            return;
        }

        BloomCircle = ModContent.Request<Texture2D>(AssetPrefix + "vfx_bloom_circle");
        StarFlare4Pt = ModContent.Request<Texture2D>(AssetPrefix + "vfx_star_flare_4pt");
        StarFlare8Pt = ModContent.Request<Texture2D>(AssetPrefix + "vfx_star_flare_8pt");
        ShockwaveRing = ModContent.Request<Texture2D>(AssetPrefix + "vfx_shockwave_ring");
        MagicVortex = ModContent.Request<Texture2D>(AssetPrefix + "vfx_magic_vortex");
        MeteorStreak = ModContent.Request<Texture2D>(AssetPrefix + "vfx_meteor_streak");
        EnergyBeam = ModContent.Request<Texture2D>(AssetPrefix + "vfx_energy_beam");
        SkyVanGoghBase = ModContent.Request<Texture2D>(AssetPrefix + "vfx_sky_vangogh_base");
        SkyVanGoghWind = ModContent.Request<Texture2D>(AssetPrefix + "vfx_sky_vangogh_wind");
        FerCompanionStarry = ModContent.Request<Texture2D>("FracturedRefrain/Assets/UI/FerCompanionStarry");
    }

    public override void Unload()
    {
        BloomCircle = null;
        StarFlare4Pt = null;
        StarFlare8Pt = null;
        ShockwaveRing = null;
        MagicVortex = null;
        MeteorStreak = null;
        EnergyBeam = null;
        SkyVanGoghBase = null;
        SkyVanGoghWind = null;
        FerCompanionStarry = null;
    }

    public static bool TryGet(Asset<Texture2D> asset, out Texture2D texture)
    {
        if (asset is { IsLoaded: true } && asset.Value is not null)
        {
            texture = asset.Value;
            return true;
        }

        texture = null;
        return false;
    }
}
