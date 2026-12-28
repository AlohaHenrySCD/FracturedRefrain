using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

var system = new DreamRemnantShimmerSystem();
system.PostSetupContent();
var targets = ItemID.Sets.ShimmerTransformToItem;
for (int flags = 15; flags >= 0; flags--)
{
    ShatteredFirmamentSystem.InMainWorld = (flags & 1) != 0;
    NPC.downedMoonlord = (flags & 2) != 0;
    InvestigationWorldSystem.CanReachTrueEnding = (flags & 4) != 0;
    Terraria.Main.dayTime = (flags & 8) != 0;
    system.PreUpdateItems();
    bool ready = (flags & 7) == 7;
    Check(targets[1] == (ready ? 3 : -1) && targets[2] == (ready ? 4 : -1), $"gate {flags}");
}
targets[1] = targets[2] = 1;
system.ClearWorld();
Check(targets[1] == -1 && targets[2] == -1, "world cleanup");

Check(NightWatchRules.OpeningDamage(NightWatchRules.KaltonDamage) == 43, "base opening waltz");
Check(NightWatchRules.OpeningDamage(NightWatchRules.KaltonDamage * 1.5f) == 65, "summon +50%");
Check(NightWatchRules.OpeningDamage(NightWatchRules.KaltonDamage * 1.1f) == 48, "round after encore");

foreach (float free in new[] { -1f, 0, .5f, 1, 2.5f, 3, 3.5f, 4, 5, 8 })
foreach (bool encore in new[] { false, true })
{
    float available = NightWatchRules.SlotBudget(free, encore);
    for (int i = 0; i < 5; i++)
        Check(NightWatchRules.AssignSlot(ref available, encore) == (free >= i + 1 && (encore || i < 3) ? 1 : encore ? 0 : -1),
            $"slot {i}, free {free}, encore {encore}");
}
foreach (uint start in new uint[] { 0, 100, uint.MaxValue - 10 })
    for (uint age = 0; age <= 20; age++)
        Check(NightWatchRules.Remaining(start + 18, start + age) == Math.Max(0, 18 - (int)age), "protection");

int revived = 0;
for (int i = 0; i < 100000; i++)
    if (NightWatchRules.Revives(723, i % 5, i % 1000, (ushort)(1 + i / 1000))) revived++;
Check(revived is > 69000 and < 71000, "revival distribution");
Console.WriteLine($"PASS shimmer, opening waltz, slots, 18 tick lockout and revivals ({revived}/100000)");

namespace Terraria
{
    static class Main { public static bool dayTime; }
    static class NPC { public static bool downedMoonlord; }
}
namespace Terraria.ID
{
    static class ItemID { public static class Sets { public static int[] ShimmerTransformToItem = new int[5]; } }
}
namespace Terraria.ModLoader
{
    class ModContent
    {
        public static int ItemType<T>() => typeof(T).Name switch
        {
            "DreamRemnant" => 1, "CrimsonThreadShard" => 2,
            "StitchedStarlightValise" => 3, "DawnweaversShears" => 4,
            _ => throw new InvalidOperationException()
        };
    }
    public class ModSystem
    {
        public virtual void PostSetupContent() { }
        public virtual void PreUpdateItems() { }
        public virtual void OnWorldUnload() { }
        public virtual void ClearWorld() { }
        public virtual void Unload() { }
    }
}
namespace FracturedRefrain.Common.Systems
{
    static class InvestigationWorldSystem { public static bool CanReachTrueEnding; }
    static class ShatteredFirmamentSystem { public static bool InMainWorld; }
}
namespace FracturedRefrain.Common.Hardmode.CrimsonTailor { class CrimsonThreadShard { } }
namespace FracturedRefrain.Content.Items.Materials { class DreamRemnant { } }
namespace FracturedRefrain.Content.Items.Weapons { class DawnweaversShears { } class StitchedStarlightValise { } }
