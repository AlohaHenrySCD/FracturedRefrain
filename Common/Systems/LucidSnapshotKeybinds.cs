using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

/// <summary>
/// Registers client keybinds for Lucid Snapshot Case (Dream Drag and Reality Shutter).
/// </summary>
public sealed class LucidSnapshotKeybinds : ModSystem
{
    public static ModKeybind DreamDragKey { get; private set; }
    public static ModKeybind RealityShutterKey { get; private set; }

    public override void Load()
    {
        DreamDragKey = KeybindLoader.RegisterKeybind(Mod, "LucidDreamDrag", "V");
        RealityShutterKey = KeybindLoader.RegisterKeybind(Mod, "LucidRealityShutter", "C");
    }

    public override void Unload()
    {
        DreamDragKey = null;
        RealityShutterKey = null;
    }
}
