using FracturedRefrain.Common.ShamanGrove;

namespace FracturedRefrain.Content.NPCs.ShamanGrove;

internal sealed class GroveHerbalist() : GroveResident(0);
internal sealed class GroveChief() : GroveResident(GroveResident.Chief);
internal sealed class GroveCarver() : GroveResident(2);
internal sealed class GroveWeaver() : GroveResident(3);
internal sealed class GroveShaman() : GroveResident(4);
internal sealed class GroveKeeper() : GroveResident(5);
internal sealed class GroveCourier() : GroveResident(6);
internal sealed class GroveLookout() : GroveResident(7);
