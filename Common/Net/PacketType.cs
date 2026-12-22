namespace FracturedRefrain.Common.Net;

internal enum PacketType : byte
{
    // Reserve zero so a default value cannot trigger gameplay.
    Reserved = 0,
    AzureLoongFateChoice = 1,
    AzureLoongSparRequest = 2,
    NeutroniumDismantle = 3,
    GrandLibraryBookshelfToggle = 4,
    GrandLibraryBuildStructure = 5,
    BlankNotebookSummon = 6,
    BlankNotebookCounterHit = 7,
    FirmamentShatterRequest = 8,
    FirmamentTravelRequest = 9,
    FirmamentBurst = 10,
    FirmamentExit = 11,
    GrandLibraryClearStructure = 12,
    SkyAiChallenge = 13,
    SkyAiEvent = 14,
    SkyAiAck = 15,
    GlitchAltarPlace = 16,
    GlitchKingSync = 17,
    LucidDragUpdate = 20,
    LucidEraseProjectiles = 21,
    LucidRealityShutter = 22,
    LucidCustomDamagePop = 23,
    LucidBossBar = 24,
    LucidPage = 25,
    LucidMetaResult = 26,
    LucidRetake = 27,
}
