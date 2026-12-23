using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal sealed class MangoPomelo() : CityFood(true);
internal sealed class DoubleSkinMilk() : CityFood;
internal sealed class LemonTea() : CityFood(true);
internal sealed class SoyMilk() : CityFood(true);
internal sealed class ShrimpRoll() : CityFood;
internal sealed class CurryFishBalls() : CityFood;
internal sealed class RoastGooseRice() : CityFood;
internal sealed class MidnightChowFun() : CityFood;

[AutoloadEquip(EquipType.Head)]
internal sealed class StreetCap : StreetWear;
[AutoloadEquip(EquipType.Body)]
internal sealed class StreetJacket : StreetWear;
[AutoloadEquip(EquipType.Legs)]
internal sealed class StreetJeans : StreetWear;
