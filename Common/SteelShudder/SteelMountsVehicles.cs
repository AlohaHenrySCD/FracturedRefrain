using FracturedRefrain.Content.Buffs.SteelShudder;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Mounts.SteelShudder;

internal abstract class CityMount<T>(float speed, float acceleration, int boost, int jump) : ModMount where T : ModBuff
{
    protected override string GetExtraTexture(MountTextureType type) => type == MountTextureType.Back ? Texture : null;

    public override void SetStaticDefaults()
    {
        var m = MountData;
        m.buff = ModContent.BuffType<T>();
        m.runSpeed = m.dashSpeed = speed;
        m.acceleration = acceleration;
        m.jumpHeight = jump;
        m.jumpSpeed = 4;
        m.fallDamage = .7f;
        m.heightBoost = m.playerHeadOffset = boost;
        m.blockExtraJumps = true;
        m.flightTimeMax = m.fatigueMax = 0;
        m.totalFrames = m.runningFrameCount = 4;
        m.standingFrameCount = m.inAirFrameCount = m.swimFrameCount = m.flyingFrameCount = 1;
        m.standingFrameDelay = m.runningFrameDelay = m.inAirFrameDelay = m.swimFrameDelay = m.flyingFrameDelay = 10;
        m.playerYOffsets = [boost, boost, boost, boost];
        m.yOffset = 1 - boost / 2;
        m.bodyFrame = this is SharedBikeMount ? 3 : 0;
        m.textureWidth = 80;
        m.textureHeight = 44 * 4;
    }

    public override void SetMount(Player player, ref bool skipDust)
    {
        skipDust = true;
        if (this is SharedBikeMount && Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = .45f, Volume = .55f }, player.Center);
    }
    public override void Dismount(Player player, ref bool skipDust) => skipDust = true;
}
