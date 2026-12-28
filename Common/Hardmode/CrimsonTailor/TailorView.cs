using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView : ModSystem
{
    private const string Prefix = "Mods.FracturedRefrain.CrimsonTailor.";
    private static readonly Color Silk = new(255, 39, 79);
    private static readonly Color Dawn = new(255, 211, 100);
    private static readonly Vector2 Box = new(TailorRules.HalfWidth, TailorRules.HalfHeight);

    private static CrimsonSeamTailor Nearby()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !Main.LocalPlayer.active)
            return null;
        int slot = NPC.FindFirstNPC(ModContent.NPCType<CrimsonSeamTailor>());
        if (slot < 0 || Main.npc[slot].ModNPC is not CrimsonSeamTailor boss ||
            Main.LocalPlayer.Distance(boss.InPursuit ? boss.NPC.Center : boss.Focus) > TailorRules.Radius)
            return null;
        return boss;
    }

    internal static void Protect(Player p, int time)
    {
        p.immune = true;
        p.immuneTime = Math.Max(p.immuneTime, time);
        for (int i = 0; i < p.hurtCooldowns.Length; i++)
            p.hurtCooldowns[i] = Math.Max(p.hurtCooldowns[i], time);
    }

    internal static void Update(CrimsonSeamTailor boss)
    {
        Player p = Main.LocalPlayer;
        if (!TailorWorld.Alive(p) || p.Distance(boss.InPursuit ? boss.NPC.Center : boss.Focus) > TailorRules.Radius)
            return;
        // Play one-shots on their cue, even when joining midway through a scene.
        if (boss.Chain && boss.Phase == Act.Hunt && boss.Tick == 12 - TailorRules.Intro && boss.NPC.localAI[3] == 0)
        {
            boss.NPC.localAI[3] = 1;
            Main.NewText(Language.GetTextValue(Prefix + "Entrance"), Silk);
            SoundEngine.PlaySound(SoundID.Roar, boss.NPC.Center);
        }
        if (boss.Phase == Act.Stunned && boss.Tick == 1 && boss.NPC.localAI[2] == 0)
        {
            boss.NPC.localAI[2] = 1;
            SoundEngine.PlaySound(SoundID.Shatter, p.Center);
        }
        if (boss.Phase == Act.Stitch && boss.Open)
            Protect(p, 12);
        if (boss.Phase == Act.Curtain && boss.Tick == TailorRules.Arrival && boss.NPC.localAI[0] == 0)
        {
            boss.NPC.localAI[0] = 1;
            if (boss.Chain)
                Main.NewText(Language.GetTextValue(Prefix + "Intercept"), Dawn);
            SoundEngine.PlaySound(SoundID.Item29, p.Center);
        }
        if (boss.Phase == Act.Shatter && boss.Tick == 1 && boss.NPC.localAI[1] == 0)
        {
            boss.NPC.localAI[1] = 1;
            SoundEngine.PlaySound(SoundID.Shatter, p.Center);
        }
    }

    internal static void Star(SpriteBatch batch, Vector2 center, float size, Color color)
    {
        Fleck(batch, center, size * 1.24f, size * 1.7f, Velvet);
        Fleck(batch, center, size, size * 1.46f, color);
        Flare(batch, center, size * 3, new Color(color.R, color.G, color.B, (byte)0), 0);
    }

    internal static void DrawBoss(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 screen)
    {
        NPC npc = boss.NPC;
        Vector2 center = npc.Center - screen;
        Texture2D mask = TextureAssets.Npc[npc.type].Value;
        if (npc.IsABestiaryIconDummy)
        {
            DrawHover(batch, center - Vector2.UnitY * 5, mask, Color.White, .32f);
            return;
        }
        float fade = boss.Phase == Act.Shatter ? 1 - Ramp(boss.Tick, 19, 36) : 1;
        if (boss.EchoTime > 0)
        {
            Vector2 echo = boss.Echo - screen;
            float left = boss.EchoTime / 25f;
            Vector2 drift = (center - echo).SafeNormalize(Vector2.UnitX);
            Vector2 normal = new(-drift.Y, drift.X);
            // The mask unravels towards the new position. Never draw a
            // straight line between the two, which would read as a live cut.
            DrawHover(batch, echo, mask, Silk * (.8f * left), 1);
            for (int i = -3; i <= 3; i++)
            {
                float travel = 1 - left;
                Vector2 origin = echo + normal * (i * 17);
                Vector2 end = origin + drift * ((182 - 9 * i * i) * travel)
                    + normal * (MathF.Sin(i * 2.7f + 5 * travel) * 28 * travel);
                Yarn(batch, Vector2.Lerp(origin, end, travel), end, 4 * left, Silk * left);
                Fleck(batch, end, 7 * left, 25 * left, Ice * (left * travel), drift.ToRotation() + MathHelper.PiOver2);
            }
        }
        DrawCostume(boss, batch, center, mask, fade);
        if (boss.SealTime >= TailorRules.Seal)
        {
            Vector2 sigil = center - Vector2.UnitY * 136;
            Star(batch, sigil, 23, Silk);
            Fleck(batch, sigil, 9, 17, Color.White);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu)
            return;
        CrimsonSeamTailor boss = Nearby();
        bool restoring = Main.GameUpdateCount < restoreUntil && TailorWorld.Alive(Main.LocalPlayer);
        // Keep the guide visible at high zoom even if the NPC leaves the viewport.
        int dash = boss is { HasAim: true } ? boss.Pattern.DashFrame : -1;
        bool guide = dash is >= TailorRules.Telegraph and < TailorRules.Dash;
        if ((boss == null || boss.InPursuit) && !guide && !restoring)
            return;
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        Vector2 center = (boss?.Focus ?? Vector2.Zero) - Main.screenPosition;
        if (boss?.Phase == Act.Cage)
            DrawBoundary(batch, center, boss.Tick);
        else if (boss != null && !boss.InPursuit)
            DrawLoom(batch, boss, center);
        if (guide)
            DrawNeedleGuide(batch, boss.NPC.Center - Main.screenPosition, boss.CueDirection, dash);
        if (restoring)
            DrawRestore(batch, Main.LocalPlayer.Center - Main.screenPosition);
        batch.End();
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (Nearby() is not { } boss)
            return;
        string key = boss.Phase switch
        {
            Act.Stitch => boss.Open ? "Rift" : "Stitch",
            Act.Curtain => "Curtain",
            Act.Stunned => "Stunned",
            Act.Cage when Main.LocalPlayer.GetModPlayer<TailorBoundary>().Outside > 0 => "Return",
            _ => null
        };
        if (key == null)
            return;
        string text = Language.GetTextValue(Prefix + key);
        if (!boss.Open && boss.Phase is (Act.Stitch or Act.Curtain))
            text += "   " + Math.Max(1, (TailorRules.Weave - boss.Tick + 59) / 60);
        float scale = Math.Min(1.2f, (Main.screenWidth - 40f) / Math.Max(1, FontAssets.MouseText.Value.MeasureString(text).X));
        Utils.DrawBorderString(spriteBatch, text, new Vector2(Main.screenWidth / 2f, 110),
            boss.Open ? Color.White : Dawn, scale, 0.5f);
    }
}

public sealed class TailorBoundary : ModPlayer
{
    internal int Outside;
    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;
        int index = NPC.FindFirstNPC(ModContent.NPCType<CrimsonSeamTailor>());
        if (index < 0 || Main.npc[index].ModNPC is not CrimsonSeamTailor { Phase: Act.Cage } boss ||
            !TailorWorld.Alive(Player) || Player.Distance(boss.Focus) > TailorRules.Radius)
        {
            Outside = 0;
            return;
        }
        Vector2 offset = Player.Center - boss.Focus;
        if (Math.Abs(offset.X) <= TailorRules.HalfWidth && Math.Abs(offset.Y) <= TailorRules.HalfHeight)
        {
            Outside = 0;
            return;
        }
        if (++Outside >= 45)
        {
            Player.Hurt(PlayerDeathReason.ByNPC(index), TailorRules.Boundary * 2 * (int)Main.GameModeInfo.EnemyDamageMultiplier,
                Math.Sign(-offset.X));
            Outside = 0;
        }
    }
}
