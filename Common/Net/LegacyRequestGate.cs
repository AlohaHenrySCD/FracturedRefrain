namespace FracturedRefrain.Common.Net;

internal static class LegacyRequestGate
{
    internal static bool Allows(PacketType type, int state, bool pendingTermination) => type switch
    {
        PacketType.AzureLoongFateChoice or PacketType.AzureLoongSparRequest or
        PacketType.NeutroniumDismantle or PacketType.GrandLibraryBookshelfToggle or
        PacketType.GrandLibraryBuildStructure or PacketType.GrandLibraryClearStructure or
        PacketType.BlankNotebookCounterHit => state == 10 && !pendingTermination,
        _ => true
    };
}
