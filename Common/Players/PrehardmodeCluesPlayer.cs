using System;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.Systems.PrehardmodeClueSites;

namespace FracturedRefrain.Common.Players;

public sealed class PrehardmodeCluesPlayer : ModPlayer
{
    private const string SeenKey = "PrehardmodeScenes";
    private TagCompound seen = new();
    private string world;
    private bool bellPending;
    private bool checkedBook, sawFer, heardBell;
    private int page, entranceTicks;
    private uint? lastRead;

    public override void SaveData(TagCompound tag)
    {
        if (seen.Count > 0)
            tag[SeenKey] = seen;
    }

    public override void LoadData(TagCompound tag) => seen = tag.GetCompound(SeenKey);

    public override void OnEnterWorld()
    {
        ResetSession();
        world = Main.ActiveWorldFileData.UniqueId.ToString("N");
    }

    public override void PlayerDisconnect() => ResetSession();

    // Dead players skip PostUpdate even when they respawn at the same entrance.
    public override void UpdateDead() => entranceTicks = 0;

    private void ResetSession()
    {
        checkedBook = sawFer = heardBell = bellPending = false;
        page = entranceTicks = 0;
        lastRead = null;
        world = null;
    }

    private bool CanWitness => Main.netMode != NetmodeID.MultiplayerClient &&
        Player.active && !Player.dead && !Player.ghost && ShatteredFirmamentSystem.InMainWorld &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[Player.whoAmI].State == 10);

    internal void Browse(int x, int y)
    {
        // Keep the nine ordinary entries readable immediately, even on an unregistered old shelf.
        GrandLibraryWorldSystem.Tell(Player, "Lore" + page);
        page = (page + 1) % 9;
        if (page != 1 || !ShatteredFirmamentSystem.InMainWorld)
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            PacketHandler.RequestLibrary(PacketType.LibraryReadShelf, x, y);
        else
            ReadShelf(x, y);
    }

    internal void ReadShelf(int x, int y)
    {
        if (!CanWitness || Player.CCed || Player.noItems ||
            lastRead is uint last && unchecked(Main.GameUpdateCount - last) < 30 || !CanRead(Player, x, y))
            return;
        lastRead = Main.GameUpdateCount;
        Witness(InvestigationClue.OldBookLoan);
    }

    internal static bool Danger(Player player)
    {
        if (player.immune || player.itemAnimation > 0)
            return true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (!npc.friendly && (npc.boss || npc.damage > 0) &&
                player.WithinRange(npc.Center, npc.boss ? 2400 : 460))
                return true;
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.hostile && shot.damage > 0 && player.WithinRange(shot.Center, 560))
                return true;
        return false;
    }

    public override void PostUpdate()
    {
        if (bellPending && Player.whoAmI == Main.myPlayer && Main.netMode != NetmodeID.Server &&
            ShatteredFirmamentSystem.InMainWorld && !Player.dead && !Player.ghost && !Danger(Player))
        {
            bellPending = false;
            ReceiveScene(InvestigationClue.DungeonBell);
        }
        if (!CanWitness)
        {
            entranceTicks = 0;
            return;
        }

        // Vanilla already synchronizes talkNPC. Never replace the Guide's chat or buttons.
        if (Player.HeldItem.type != ItemID.Book)
            checkedBook = false;
        else if (!checkedBook && !Player.CCed && !Player.noItems && WithGuide(Player))
        {
            checkedBook = true;
            if (!HasShelf())
                Witness(InvestigationClue.OldBookLoan);
        }

        if (!sawFer && Main.GameUpdateCount % 6 == 0 && ShimmerFer() is NPC fer &&
            Player.WithinRange(fer.Center, 128f) && Collision.CanHitLine(Player.Center, 1, 1, fer.Center, 1, 1))
        {
            sawFer = true;
            Witness(InvestigationClue.FerShimmer);
        }

        if (heardBell || !NPC.downedBoss3)
            return;
        if (!AtEntrance(Player.Center.ToTileCoordinates()))
            entranceTicks = 0;
        else
            entranceTicks++;
        if (Main.GameUpdateCount % 6 == 0 && InDungeon(Player) ||
            entranceTicks == 120 && EntranceDismantled())
        {
            heardBell = true;
            Witness(InvestigationClue.DungeonBell);
        }
    }

    private void Witness(InvestigationClue clue)
    {
        InvestigationWorldSystem.TryRecord(clue);
        if (Main.netMode == NetmodeID.SinglePlayer)
            ReceiveScene(clue);
        else
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)PacketType.PersonalClueScene);
            packet.Write((byte)clue);
            packet.Send(Player.whoAmI);
        }
    }

    internal void ReceiveScene(InvestigationClue clue)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            world == null || !ShatteredFirmamentSystem.InMainWorld)
            return;
        const string prefix = "Mods.FracturedRefrain.PrehardmodeClues.";
        switch (clue)
        {
            case InvestigationClue.OldBookLoan:
                Main.NewText(Language.GetTextValue(prefix + "Date"), Color.BurlyWood);
                Main.NewText(Language.GetTextValue(prefix + "Renewal"), Color.Wheat);
                break;
            case InvestigationClue.FerShimmer when FirstTime(1):
                if (ShimmerFer() is NPC fer)
                    Dust.NewDustPerfect(fer.Center, DustID.ShimmerSpark, Vector2.UnitY * 1.5f);
                Main.NewText(Language.GetTextValue(prefix + "Drip"), Color.Thistle);
                break;
            case InvestigationClue.DungeonBell when Danger(Player) || Player.dead || Player.ghost:
                bellPending = true;
                break;
            case InvestigationClue.DungeonBell when FirstTime(2):
                SoundEngine.PlaySound(new SoundStyle("FracturedRefrain/Assets/Sounds/LightsOut") { Volume = 0.55f });
                for (int i = 0; i < 4; i++)
                {
                    Vector2 position = Player.Center + new Vector2(Player.direction * (36 + i * 12), -22);
                    Dust.NewDustPerfect(position, DustID.Torch, -Vector2.UnitY * 0.5f, Scale: 0.8f + i * 0.1f).noLight = true;
                }
                Main.NewText(Language.GetTextValue(prefix + "LightsOut"), Color.LightSteelBlue);
                break;
        }
    }

    private bool FirstTime(byte bit)
    {
        byte previous = seen.GetByte(world);
        if ((previous & bit) != 0)
            return false;
        seen[world] = (byte)(previous | bit);
        return true;
    }
}
