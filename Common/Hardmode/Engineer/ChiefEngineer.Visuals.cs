using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public sealed partial class ChiefEngineer
{
    internal static Texture2D PartTexture(string name) =>
        ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Engineer/" + name,
            AssetRequestMode.ImmediateLoad).Value;

    internal float WheelAngle => Main.GlobalTimeWrappedHourly * (Running ? Phase * .72f : .18f);

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 center = NPC.Center - screenPos;
        bool open = Clock < 0;
        if (Phase >= 2 || open)
        {
            var steam = PartTexture("Exhaust");
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vent(steam, center + new Vector2(sign * 46, -70), sign, 0f);
                if (Phase == 3 || open)
                    Vent(steam, center + new Vector2(sign * 66, -56), sign, .5f);
            }
        }

        var wheel = PartTexture("Flywheel");
        spriteBatch.Draw(wheel, center - new Vector2(0, 22), null, Color.White, WheelAngle,
            wheel.Size() / 2, 1f, 0, 0);
        var texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = texture.Frame(1, Main.npcFrameCount[Type], 0, open ? 1 : 0);
        spriteBatch.Draw(texture, center, frame, Color.White, 0, frame.Size() / 2, 1f, 0, 0);
        if (!open && Phase >= 2)
        {
            float pulse = .12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4 * Phase);
            float heat = (Phase == 3 ? .86f : .54f) + pulse;
            spriteBatch.Draw(PartTexture("FurnaceSeams"), center, null, Color.White * heat, 0,
                frame.Size() / 2, 1f, 0, 0);
        }
        return false;

        void Vent(Texture2D puff, Vector2 stack, int side, float offset)
        {
            for (int i = 0; i < 4; i++)
            {
                float age = (Main.GlobalTimeWrappedHourly * 1.5f + (i + offset) * .25f) % 1f;
                Vector2 drift = new(side * (age * age * 28 + MathF.Sin(age * 9) * 3), -age * 65);
                Color color = Phase == 3 && !open
                    ? Color.Lerp(Color.OrangeRed, Color.Gray, age) : Color.White;
                spriteBatch.Draw(puff, stack + drift, null, color * (.8f * (1 - age)), side * age,
                    puff.Size() / 2, .34f + age, 0, 0);
            }
        }
    }
}
