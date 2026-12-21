using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class UndyingWyrmsSceneEffect : ModSceneEffect
{
    public override bool IsSceneEffectActive(Player player) =>
        Main.netMode != NetmodeID.Server && NPC.AnyNPCs(ModContent.NPCType<CinderWyrm>());

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.netMode == NetmodeID.Server || SkyManager.Instance[UndyingWyrmsSky.Key] is not UndyingWyrmsSky sky ||
            isActive == sky.Enabled)
            return;
        if (isActive)
            SkyManager.Instance.Activate(UndyingWyrmsSky.Key, player.Center);
        else
            SkyManager.Instance.Deactivate(UndyingWyrmsSky.Key);
    }
}

internal sealed class UndyingWyrmsSky : CustomSky
{
    internal const string Key = "FracturedRefrain:UndyingWyrms";
    internal bool Enabled { get; private set; }

    private struct Ember
    {
        public Vector2 Position;
        public float Depth, Phase;
    }

    private readonly Ember[] embers = new Ember[48];
    private float opacity, pulse, beat;
    private Color sky = new(32, 23, 62);
    private Vector2 camera;

    public override void Activate(Vector2 position, params object[] args)
    {
        Enabled = true;
        camera = Main.screenPosition;
        int width = Math.Max(1, Main.screenWidth), height = Math.Max(1, Main.screenHeight);
        for (int i = 0; i < embers.Length; i++)
        {
            embers[i].Position = new Vector2(Main.rand.Next(width), Main.rand.Next(height));
            embers[i].Depth = Main.rand.NextFloat(.18f, .8f);
            embers[i].Phase = Main.rand.NextFloat(MathHelper.TwoPi);
        }
    }

    public override void Deactivate(params object[] args) => Enabled = false;
    public override bool IsActive() => Enabled || opacity > 0;
    public override void Reset()
    {
        Enabled = false;
        opacity = pulse = beat = 0;
    }

    public override void Update(GameTime gameTime)
    {
        opacity = Math.Clamp(opacity + (Enabled ? .018f : -.025f), 0, 1);
        int index = NPC.FindFirstNPC(ModContent.NPCType<CinderWyrm>());
        if (index >= 0 && Main.npc[index].ModNPC is CinderWyrm d)
        {
            Color target = d.DownMask switch
            {
                6 => new Color(97, 19, 26),
                5 => new Color(12, 69, 51),
                3 => new Color(69, 19, 91),
                1 => new Color(31, 46, 68),
                2 => new Color(72, 23, 59),
                4 => new Color(63, 44, 39),
                7 => new Color(12, 7, 22),
                _ => new Color(32, 23, 62)
            };
            sky = Color.Lerp(sky, target, .065f);
            if (d.OverloadActive)
                beat += MathHelper.TwoPi / (12 + d.Remaining() / 12);
            else
                beat = 0;
            pulse = MathHelper.Lerp(pulse, d.OverloadActive ? .45f + .35f * MathF.Cos(beat) : 0, .22f);
        }
        Vector2 scroll = Main.screenPosition - camera;
        camera = Main.screenPosition;
        int width = Math.Max(1, Main.screenWidth), height = Math.Max(1, Main.screenHeight);
        for (int i = 0; i < embers.Length; i++)
        {
            ref Ember ember = ref embers[i];
            ember.Phase += .027f;
            ember.Position += (new Vector2(MathF.Sin(ember.Phase) * .8f, -1.3f) - scroll) * ember.Depth;
            ember.Position.X = Wrap(ember.Position.X, width);
            ember.Position.Y = Wrap(ember.Position.Y, height);
        }
    }

    private static float Wrap(float n, int size) =>
        size <= 0 || !float.IsFinite(n) ? 0 : n - MathF.Floor(n / size) * size;

    public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
    {
        if (minDepth >= 1 || maxDepth < 1 || opacity <= 0)
            return;
        Rectangle screen = new(0, 0, Main.screenWidth, Main.screenHeight);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, screen, sky * (.73f * opacity));
        var glow = WyrmArt.Texture("SoftGlow");
        for (int i = 0; i < embers.Length; i++)
        {
            ref Ember ember = ref embers[i];
            Color color = WyrmArt.Soul(i % 3) * (opacity * (.58f + .3f * MathF.Sin(ember.Phase)));
            color.A = 0;
            spriteBatch.Draw(glow, ember.Position, null, color, ember.Phase, new Vector2(32), ember.Depth * .23f, 0, 0);
        }
        if (pulse > .01f)
            spriteBatch.Draw(WyrmArt.Texture("VignetteEdge"), screen, new Color(29, 0, 28) * (opacity * pulse));
    }
}
