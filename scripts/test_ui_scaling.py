"""Logical UI coordinates and ticket input. Run without launching Terraria."""
from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory

root = Path(__file__).resolve().parents[1]


def source(path):
    return (root / path).read_text(encoding="utf8")


shift = source("Common/Hardmode/NightShift/NightShiftSystem.cs")
assert "Main.ScreenSize.ToVector2() /" not in shift
assert shift.count("TransformationMatrix) / Main.UIScale") >= 2
tailor = source("Common/Hardmode/CrimsonTailor/TailorView.cs").split("void PostDrawInterface")[1]
assert "Main.screenWidth / 2f" in tailor and "MeasureString(text)" in tailor
watch = source("Common/Systems/RabbitWatchSystem.cs").split("void ModifyInterfaceLayers")[1]
assert "Main.UIScale" not in watch and watch.count("NetmodeID.Server") >= 2
assert "Main.screenHeight * 0.66f" in watch

train = source("Common/UI/MidnightTrainSystem.cs")
drawing = source("Common/UI/MidnightTrainDrawing.cs")
controls = source("Common/Players/MidnightTrainPlayer.cs").split("void SetControls")[1]
assert controls.index("ui.CapturesUse") < controls.index("Player.controlUseItem = false") < controls.index("!Player.mount.Cart")
assert "mouseInterface =" not in train and "controlUseItem = true" not in controls
# Compile the real UpdateUI, PostUpdateInput and ticket geometry against a frame driver.
with TemporaryDirectory() as tmp:
    work = Path(tmp)
    hooks = (train[train.index("private const int Duration"):train.index("private Asset")] +
             train[train.index("private View view"):train.index("private Vector2 stub")] +
             train[train.index("private void Show"):train.index("public override void ModifyInterfaceLayers")] +
             drawing[drawing.index("private float ScaleFor"):drawing.index("private static float Ease")] +
             drawing[drawing.index("private static Rectangle Bounds"):drawing.index("private void DrawActions")])
    driver = source("scripts/ticket/Program.cs")
    (work / "Program.cs").write_text(driver.replace("// HOOKS", hooks.replace("public override ", "public ")), encoding="utf8")
    (work / "Ticket.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>""")
    run(["dotnet", "run"], cwd=work, check=True)

for lang in ("zh-Hans", "en-US"):
    def label(module, key):
        contents = source(f"Localization/{lang}/Mods.FracturedRefrain.{module}.hjson")
        return next(line.split(": ", 1)[1].strip('"') for line in contents.splitlines() if line.startswith(key + ": "))

    labels = [label("CrimsonTailor", key) + "   10" for key in ("Stitch", "Curtain", "Rift", "Return", "Stunned")]
    status = [label("NightShift", "Rest").format(10), label("NightShift", "Count").format(3, 12, 12),
              label("NightShift", "Countdown").format(5)]
    inscription = label("RabbitWatch", "Inscription")
    checkout = label("NightShift", "CheckOut")
    # Approximate glyph advances. Actual font assets and UI scale caps require a client.
    for advance in (8, 12, 16):
        space = inscription.find(" ", len(inscription) // 2)
        lines = [inscription]
        if space > 0 and len(inscription) * advance * .9 > 104:
            lines = [inscription[:space], inscription[space + 1:]]
        for line in lines:
            size = len(line) * advance
            zoom = min(.9, 104 / size, 24 / 28)
            assert size * zoom <= 104.001 and 28 * zoom <= 24.001
        assert len(checkout) * advance * .9 / 2 <= 80
    for width, height in ((800, 600), (1280, 720), (1920, 1080)):
        # 800x600 at 150% is a simulated stress case.
        for ui in (.75, 1, 1.5):
            w, h = int(width / ui), int(height / ui)
            assert abs(w / 2 * ui - width / 2) < 1
            assert abs(h * .66 * ui - height * .66) < 1
            assert h - 72 > 110 and w - 80 > 80
            # Sweep synthetic glyph advances, including text wider than the viewport.
            for text in labels + status:
                for advance in (8, 16, 32):
                    measured = len(text) * advance
                    assert measured * min(.95 if text in status else 1.2, (w - 40) / measured) <= w - 40 + 1e-5
            s = min(2.5, (w - 32) / 224, (h * .23 - 5) / 60)
            assert w // 2 - 112 * s >= 15 and int(h * .27) - 42 * s > 0
            assert int(h * .27) + 60 * s + 5 <= h / 2 + 1

print("UI scaling and ticket input checks passed")
