using System;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiChatGPTPlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.ChatGPT;
    private ChatGPTBoss pendingHit;
    private int preHitLife;
    private long recoilRemainder;
    private bool syncLife;
    private int soundCooldown;
    internal int FlashAge { get; private set; } = ChatGPTLink.FlashTicks;

    public bool OnBegin(SkyAiSession s)
    {
        pendingHit = null;
        recoilRemainder = 0;
        soundCooldown = 0;
        FlashAge = ChatGPTLink.FlashTicks;
        return true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            target.ModNPC is not ChatGPTBoss boss || boss.SoloScaledLifeMax <= 0 ||
            boss.Session != SkyAiEncounterSystem.LocalSession || !boss.Allows(Player.whoAmI))
            return;
        pendingHit = boss;
        preHitLife = target.life;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        // A lethal strike can finish the encounter before this hook runs in single player.
        if (pendingHit == null || pendingHit.NPC != target || Player.dead ||
            Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;
        int solo = pendingHit.SoloScaledLifeMax;
        pendingHit = null;
        int effectiveDamage = Math.Clamp(damageDone, 0, Math.Max(0, preHitLife));
        // Keep fractional HP in units of 1/solo, including across rapid one-damage hits.
        recoilRemainder += 3L * effectiveDamage * Player.statLifeMax2;
        int deduct = (int)Math.Min(recoilRemainder / solo, int.MaxValue);
        recoilRemainder %= solo;
        if (deduct <= 0)
            return;
        Player.statLife -= deduct;
        CombatText.NewText(Player.Hitbox, new Color(255, 76, 96), $"-{deduct}");
        if (FlashAge > 0)
            ChatGPTLink.Pulse(Player, soundCooldown == 0);
        if (soundCooldown == 0)
            soundCooldown = 6;
        FlashAge = 0;
        if (Player.statLife <= 0)
        {
            syncLife = false;
            Player.statLife = 0;
            Player.KillMe(PlayerDeathReason.ByCustomReason(
                NetworkText.FromKey("Mods.FracturedRefrain.Common.SkyAi.Death.ChatGPT", Player.name)), deduct, 0);
            if (!Player.dead)
            {
                Player.statLife = Math.Max(1, Player.statLife);
                SkyAiEncounterSystem.AbortLocal();
            }
            return;
        }
        syncLife = Main.netMode == NetmodeID.MultiplayerClient;
    }

    internal void FlushRecoil()
    {
        if (soundCooldown > 0)
            soundCooldown--;
        if (FlashAge < ChatGPTLink.FlashTicks)
            FlashAge++;
        if (syncLife && !Player.dead && Player.statLife > 0 && Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
        syncLife = false;
    }

    public void OnEvent(SkyAiSession s, byte op, int a, int b) { }
    public void OnEnd(SkyAiSession s, bool victory) => FlashAge = ChatGPTLink.FlashTicks;
    public void OnForceAbort(SkyAiSession s) => OnEnd(s, false);
}
