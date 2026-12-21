namespace FracturedRefrain.Common.Net;

internal enum PacketType : byte
{
    // Reserve zero so a default value cannot trigger gameplay.
    Reserved = 0,
    AzureLoongFateChoice = 1,
    AzureLoongSparRequest = 2,
    NeutroniumDismantle = 3,
}
