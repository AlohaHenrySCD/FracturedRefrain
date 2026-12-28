using Microsoft.Xna.Framework;
using Terraria.GameContent.UI;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

// The whitebox emote uses a single frame from the existing map head.
public sealed class FerEmote : ModEmoteBubble
{
    public override string Texture => "FracturedRefrain/Content/NPCs/Fer_Head";
    public override void SetStaticDefaults() => AddToCategory(EmoteID.Category.Town);
    public override Rectangle? GetFrame() => new Rectangle(0, 0, 32, 30);
    public override Rectangle? GetFrameInEmoteMenu(int frame, int frameCounter) => GetFrame();
}
