using System;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed partial class PierLantern
{
    private Vector2 Position(int mirror) =>
        NPC.Center + new Vector2((mirror % 3 - 1) * 144, mirror < 3 ? 70 : -130);

    private int Hover()
    {
        if (Main.LocalPlayer.HeldItem.ModItem is not MirrorHandle || Main.playerInventory) return -1;
        for (int i = 0; i < Mirrors; i++)
            if (Vector2.DistanceSquared(Position(i), Main.MouseWorld) <= 34 * 34) return i;
        return -1;
    }

    internal void RequestTurn(bool reverse)
    {
        int i = Hover();
        if (i < 0) return;
        if (!Main.LocalPlayer.WithinRange(Position(i), 24 * 16))
            PierLights.Say(Main.LocalPlayer, "Closer");
        else
            Expedition.Request(ExpeditionAction.Pier, (byte)((reverse ? 9 : 3) + i), Session, circuit.Revision[i]);
    }

    private static string Text(string key) => Language.GetTextValue(PierLights.Prefix + key);

    private static Asset<Texture2D> cached;
    public override void Load()
    {
        if (!Main.dedServ) cached = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Outings/Pier/PierIcons");
    }
    public override void Unload() => cached = null;

    public override void DrawBehind(int index)
    {
        if (Main.netMode != NetmodeID.Server) Main.instance.DrawCacheNPCsOverPlayers.Add(index);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !Near(Main.LocalPlayer)) return false;
        Vector2 center = NPC.Center - screenPos;
        int hover = Hover();
        int rays = circuit.Trace(Tier, out int reached);
        int mask = MirrorCircuit.Receivers(Tier, rays);
        var icons = cached.Value;
        void Icon(int frame, Vector2 at, int size) =>
            batch.Draw(icons, at, icons.Frame(5, 1, frame), Color.White, 0, new Vector2(16), size / 32f, SpriteEffects.None, 0);

        void Label(string text, Vector2 at, Color color, float width = 132f)
        {
            float w = FontAssets.MouseText.Value.MeasureString(text).X;
            Utils.DrawBorderString(batch, text, at, color, Math.Min(.84f, width / Math.Max(1, w)), .5f, .5f);
        }
        for (int i = 0; i < Mirrors; i++)
        {
            bool upper = i >= 3;
            Vector2 at = Position(i) - screenPos;
            Vector2 back = Vector2.UnitX * (upper ? 1 : -1);
            Color light = upper ? Color.Aqua : Color.Gold;
            bool powered = (reached & (1 << i)) != 0;
            if (i is 0 or 5)
            {
                Texture2D source = TextureAssets.Npc[Type].Value;
                batch.Draw(source, at + back * 68, null, Color.White, 0, source.Size() * .5f, 1f, SpriteEffects.None, 0);
            }
            if (powered)
                ShiftSigns.Dots(at + back * 20, at + back * (i is 0 or 5 ? 55 : 124), light);
            if ((rays & (1 << i)) != 0)
                ShiftSigns.Dots(at, at + Vector2.UnitY * (upper ? 82 : -82), light);
            bool fog = circuit.Clouded(i);
            ShiftSigns.Ring(at, 23, i == hover ? Color.White : fog ? Color.OrangeRed : powered ? light : Color.SlateGray);
            Icon(fog ? 1 : 0, at, i == hover ? 34 : 26);
            if (!fog)
            {
                void Arrow(int dir)
                {
                    Vector2 forward = (-Vector2.UnitY).RotatedBy(dir * MathHelper.PiOver2);
                    Vector2 tip = at + forward * 21;
                    void Stroke(Vector2 a, Vector2 b)
                    {
                        Vector2 d = b - a;
                        for (int width = 7; width >= 3; width -= 4)
                            batch.Draw(TextureAssets.MagicPixel.Value, a, null,
                                width == 7 ? light * .55f : Color.White, d.ToRotation(),
                                new Vector2(0, .5f), new Vector2(d.Length(), width), SpriteEffects.None, 0);
                    }
                    Stroke(at, tip);
                    Stroke(tip, tip - forward.RotatedBy(.65) * 10);
                    Stroke(tip, tip - forward.RotatedBy(-.65) * 10);
                }
                Arrow(circuit.Direction[i]);
                if (Tier == 1) Arrow(circuit.Direction[i] + 1);
            }
            string direction = Text((Tier == 1 ? "Split" : "Dir") + circuit.Direction[i]);
            Label(fog ? Text("Wipe") : direction, at + Vector2.UnitY * (upper ? -34 : 34),
                fog ? Color.OrangeRed : powered ? light : Color.Silver);
        }

        int count = 0;
        for (int i = 0; i < 3; i++)
        {
            Vector2 at = center + new Vector2((i - 1) * 144, -30);
            int charge = circuit.Charge[i];
            bool lit = charge == MirrorCircuit.Exposure;
            if (lit) count++;
            Color color = lit ? Color.LightGreen : (mask & (1 << i)) != 0 ? Color.Gold : Color.Silver;
            Icon(2 + i, at, 30);
            Label(Text("Lamp" + i), at - Vector2.UnitY * 27, color);
            Label(lit ? Text("Lit") : $"{charge * 100 / MirrorCircuit.Exposure}%", at + Vector2.UnitY * 25, color);
        }
        string time = Language.GetTextValue(PierLights.Prefix + "Status", (Duration - Age + 59) / 60, count);
        Label(Text("Mode" + Tier) + "    " + time, center - Vector2.UnitY * (Tier == 2 ? 198 : 120),
            Age >= Duration - 600 ? Color.OrangeRed : Color.Wheat, 440);
        string hint = circuit.Fog != 0 ? "Fog" : Tier == 1 && rays == 7 ? "TooMany" : "Rule" + Tier;
        Label(Text(hint), center + Vector2.UnitY * 132, Color.White, 440);
        string click = Main.LocalPlayer.HeldItem.ModItem is not MirrorHandle ? "Equip" :
            hover < 0 ? "Point" : circuit.Clouded(hover) ? "Wipe" : "Rotate";
        Label(Text(click), center + Vector2.UnitY * 156, Color.LightBlue, 440);
        return false;
    }
}
