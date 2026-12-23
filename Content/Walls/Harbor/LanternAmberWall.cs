using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria.ID;

namespace FracturedRefrain.Content.Walls.Harbor;

public sealed class LanternAmberWall() : HarborGlass(
    WallID.AmberGemspark, ItemID.AmberGemsparkWall, new Color(241, 158, 101), new Vector3(.6f, .35f, .19f));
