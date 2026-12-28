using System;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Players;
using static FracturedRefrain.Common.LibraryBalance;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
}

for (int id = 0; id <= byte.MaxValue; id++)
{
    var type = (PacketType)id;
    bool guarded = id is 1 or 2 or 3 or 4 or 5 or 7 or 12;
    Check(LegacyRequestGate.Allows(type, 10, false), $"admitted {id}");
    Check(LegacyRequestGate.Allows(type, 9, false) == !guarded &&
          LegacyRequestGate.Allows(type, 10, true) == !guarded, $"joining or disconnecting {id}");
}

Check(BlocksSummon(true, 2, 3) && BlocksSummon(false, 3, 3) &&
      !BlocksSummon(false, 2, 3), "other boss, duplicate book, ordinary enemy");
Check(Connected(10, false) && !Connected(9, false) && !Connected(10, true), "connection");
Check(AllowedTarget(true, false) && AllowedTarget(true, true) &&
      !AllowedTarget(false, false) && AllowedTarget(false, true), "boundary");
Check(SkyMotion.Flying(60, 60, true, 0) && !SkyMotion.Flying(60, 60, true, 5) &&
      !SkyMotion.Flying(60, 60, false, 0) && SkyMotion.Flying(30, 60, false, 0), "flight");
Check(Outline(1, false, false) == 2800 && Outline(1, true, false) == 3400 &&
      Outline(1, true, true) == 4000 && Outline(2, true, true) == 6400, "outline");
Check(Life(180, false) == 180 && Life(180, true) == 360 &&
      Damage(30, false) == 30 && Damage(30, true) == 38 && Damage(14, true) == 18, "vault");
Check(CanUseShelf(false, true, true, 6400) && !CanUseShelf(true, true, true, 0) &&
      !CanUseShelf(false, false, true, 0) && !CanUseShelf(false, true, false, 0) &&
      !CanUseShelf(false, true, true, 6401), "summon");
Check(SafeShelf(92, 57, 4200, 1200) && !SafeShelf(91, 57, 4200, 1200) &&
      !SafeShelf(4109, 100, 4200, 1200) && !SafeShelf(500, 1144, 4200, 1200), "shelf");
Check(SkyMotion.Badge(.5f, false, false, -1) == .08f && SkyMotion.Badge(-1, false, false, -1) == .14f &&
      SkyMotion.Badge(1, false, false, -1) == .14f && SkyMotion.Badge(1, true, false, -1) == .08f &&
      SkyMotion.Badge(1, false, true, -1) == .08f && SkyMotion.Badge(1, false, false, 0) == .08f, "badge");
Console.WriteLine("Library and sky checks passed");
