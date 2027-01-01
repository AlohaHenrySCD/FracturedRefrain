using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class LucidSnapshotKeybinds : ModSystem
{
    public static ModKeybind DreamDragKey { get; private set; }

    public override void Load()
    {
        DreamDragKey = KeybindLoader.RegisterKeybind(Mod, "LucidDreamDrag", "V");
    }

    public override void Unload()
    {
        DreamDragKey = null;
    }
}
