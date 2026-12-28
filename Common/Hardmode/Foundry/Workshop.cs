using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.Hardmode.Expedition;

namespace FracturedRefrain.Common.Hardmode.Foundry;

[Flags]
internal enum Jobs : ushort
{
    Powered = 1, Bar = 2, Blade = 4, Gun = 8, Stores = 32,
    Restored = 128, FirstValve = 256, SecondValve = 512, Hiring = 1024
}

public sealed partial class Workshop : ModSystem
{
    private static readonly HashSet<string> receipts = new(StringComparer.OrdinalIgnoreCase);
    private static Jobs jobs;
    internal static bool Powered => Done(Jobs.Powered);
    internal static bool Recruiting => WorkshopRules.Recruiting(Restored, Done(Jobs.Hiring));
    private static byte air, stock;
    private static int production;
    private static int stroke;
    private static StationKind press;
    internal static bool Restored => Done(Jobs.Restored);
    private static bool Done(Jobs flags) => (jobs & flags) == flags;
    private const int Interval = 90 * 60;
    private const int Capacity = 6;
    private const int PressTime = 150;

    public override void ClearWorld()
    {
        receipts.Clear();
        jobs = 0;
        stock = air = 0;
        stroke = production = 0;
        press = default;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (receipts.Count > 0) tag["ForgeClaims"] = new List<string>(receipts);
        if (jobs == 0) return;
        tag["ForgeJobs"] = (int)jobs;
        tag["ForgeAir"] = air;
        tag["ForgeStock"] = stock;
        tag["ForgeProduction"] = production;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        receipts.UnionWith(tag.GetList<string>("ForgeClaims"));
        jobs = (Jobs)tag.GetInt("ForgeJobs");
        air = (byte)(tag.GetByte("ForgeAir") % 3);
        stock = (byte)Math.Min((int)tag.GetByte("ForgeStock"), Capacity);
        production = Math.Clamp(tag.GetInt("ForgeProduction"), 0, Interval - 1);
        // A partially stamped blank remains on the line for a retry.
        stroke = 0;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((ushort)jobs);
        writer.Write(air);
        writer.Write(stock);
        writer.Write((byte)press);
        writer.Write((byte)stroke);
    }

    public override void NetReceive(BinaryReader reader)
    {
        jobs = (Jobs)reader.ReadUInt16();
        air = reader.ReadByte();
        stock = reader.ReadByte();
        press = (StationKind)reader.ReadByte();
        stroke = reader.ReadByte();
    }

    private static void Sync()
    {
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld) return;
        if (stroke > 0 && --stroke % 50 == 0)
        {
            Vector2 center = FoundryWorld.Node(press).ToWorldCoordinates();
            Rectangle head = Utils.CenteredRectangle(center, new Vector2(56, 58));
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.ModNPC is FactoryEnemy && !npc.dontTakeDamage && head.Intersects(npc.Hitbox))
                    npc.SimpleStrikeNPC(90, npc.Center.X < center.X ? -1 : 1);
            if (stroke == 0)
            {
                bool blade = press == StationKind.BladePress;
                jobs &= ~Jobs.Bar;
                jobs |= blade ? Jobs.Blade : Jobs.Gun;
                int pattern = blade ? 0 : 1;
                if (FoundryAccess.Has(pattern)) Sync();
                else FoundryAccess.Learn(pattern);
            }
        }
        if (FoundryAccess.Has(FoundryAccess.Pump) && stock < Capacity && ++production >= Interval)
        {
            production = 0;
            stock++;
            Sync();
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && stroke > 0) stroke--;
    }

    private static Asset<Texture2D> chainArt, barArt, hammerArt, bucketArt;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server || Main.dedServ) return;
        const string path = "FracturedRefrain/Common/Hardmode/Foundry/";
        chainArt = ModContent.Request<Texture2D>(path + "FactoryChain");
        barArt = ModContent.Request<Texture2D>(path + "FactoryBar");
        hammerArt = ModContent.Request<Texture2D>(path + "FactoryHammer");
        bucketArt = ModContent.Request<Texture2D>(path + "FactoryBucket");
    }

    public override void Unload() => chainArt = barArt = hammerArt = bucketArt = null;

    internal static void DrawProcess(SpriteBatch batch, StationKind kind, Vector2 pos)
    {
        if (Main.netMode == NetmodeID.Server || !Done(Jobs.Powered)) return;
        // Leave room for the low row of torches in the smallest layout.
        const int MarkerY = -52;
        void Draw(Texture2D part, float x, float y) =>
            batch.Draw(part, pos + new Vector2(x, y), null, Color.White, 0f, part.Size() * .5f, 1f, SpriteEffects.None, 0f);

        if (kind == press && stroke > 0)
        {
            float lift = 36 * Math.Abs(MathF.Sin(stroke * MathHelper.Pi / 50));
            float feed = Math.Max(0, stroke - 110) * 1.2f;
            var chain = chainArt.Value;
            for (int i = 0; i < 4; i++)
                Draw(chain, 16 * i, 14);
            Draw(barArt.Value, feed, 2);
            Draw(hammerArt.Value, 0, -11 - lift);
        }
        else if (kind == StationKind.Stores && Done(Jobs.Bar))
            Draw(barArt.Value, 0, MarkerY);
        else if (kind == StationKind.Lamp && !FoundryAccess.Has(3))
            Draw(bucketArt.Value, 22 * (air - 1), MarkerY);
        else if (kind == StationKind.Pump && stock > 0)
            Draw(bucketArt.Value, 0, MarkerY);
    }

    internal static void Operate(Player player, byte code, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || code > (byte)StationKind.Vault || !InReach(player, x, y) ||
            !FoundryWorld.Bounds.Contains(x, y)) return;
        var kind = (StationKind)code;
        if (!FoundryStation.Resolve(kind, x, y, out int destination)) return;

        if (kind == StationKind.Desk || kind == StationKind.Secret)
        {
            InspectOffice(player, kind);
            return;
        }
        if (!Main.hardMode) { Tell(player, "Wall"); return; }
        if (kind == StationKind.Locker)
        {
            Offer(player, 1);
            return;
        }

        if (kind == StationKind.Switch)
        {
            if (!Done(Jobs.Powered))
            {
                jobs |= Jobs.Powered;
                Tell(player, "Startup");
                Sync();
            }
            else if (FoundryAccess.Has(4) && Done(Jobs.Blade | Jobs.Gun) && FoundryAccess.Has(3))
            {
                if (Restored)
                {
                    jobs ^= Jobs.Hiring;
                    Tell(player, Recruiting ? "Hiring" : "Quiet");
                }
                else
                {
                    jobs |= Jobs.Restored;
                    Tell(player, "Handover");
                }
                Sync();
            }
            else Tell(player, "Checklist", Done(Jobs.Blade) ? 1 : 0, Done(Jobs.Gun) ? 1 : 0,
                FoundryAccess.Has(3) ? 1 : 0, FoundryAccess.Has(4) ? 1 : 0);
            return;
        }
        if (!Done(Jobs.Powered)) { Tell(player, "Offline"); return; }
        switch (kind)
        {
            case StationKind.Stores:
                if (stroke > 0) { Tell(player, "Pressing"); return; }
                if (!Done(Jobs.Stores))
                {
                    jobs |= Jobs.Stores;
                    Give<EmberAsh>(player, 8);
                    Give<KilnGlass>(player, 4);
                }
                Tell(player, "Blank");
                if (Done(Jobs.Bar)) return;
                jobs |= Jobs.Bar;
                break;
            case StationKind.BladePress:
            case StationKind.GunPress:
                if (stroke > 0) { Tell(player, "Pressing"); return; }
                if (!Done(Jobs.Bar)) { Tell(player, "NoBlank"); return; }
                press = kind;
                stroke = PressTime;
                Tell(player, "Pressing");
                break;
            case StationKind.Blower:
                if (FoundryAccess.Has(3)) { Tell(player, "Learnt"); return; }
                air = (byte)((air + 1) % 3);
                Tell(player, "Valve", air + 1);
                break;
            case StationKind.Lamp:
                Pour(player);
                return;
            case StationKind.Pump:
                Pump(player);
                return;
            case StationKind.Vault:
                if (!Done(Jobs.Blade | Jobs.Gun) || !FoundryAccess.Has(3)) { Tell(player, "Locks"); return; }
                Offer(player, 6);
                return;
            case StationKind.Scrap:
                Salvage.Collect(player);
                return;
            case StationKind.Lift:
            case StationKind.Freight:
                Ride(player, destination);
                return;
            case StationKind.Furnace:
                if (player.HeldItem.createTile == TileID.Torches)
                    FurnaceTrial.Start(player, x, y);
                else Tell(player, "TrialHint");
                return;
        }
        Sync();
    }

    private static void Offer(Player player, int mask)
    {
        int due = WorkshopRules.Missing(receipts, player.name, mask);
        if (due == 0) Tell(player, mask == 1 ? "Bunk" : "Empty");
        else player.GetModPlayer<FoundryDelivery>().Offer((byte)due);
    }

    internal static void Confirm(Player player, int reward) =>
        receipts.Add(WorkshopRules.Key(player.name, reward));

    private static void Give<T>(Player p, int count = 1) where T : ModItem =>
        Item.NewItem(p.GetSource_Misc("Foundry07"), p.Hitbox, ModContent.ItemType<T>(), count);

    private static void Pour(Player p)
    {
        if (FoundryAccess.Has(3)) { Tell(p, "Learnt"); return; }
        int required = FoundryAccess.Has(2) ? 0 : 2;
        if (air != required) { Tell(p, "Tilt", required + 1, air + 1); return; }
        FoundryAccess.Learn(required == 2 ? 2 : 3);
        Tell(p, required == 2 ? "FirstPour" : "Learnt");
    }

    private static void Pump(Player p)
    {
        if (!NPC.downedMechBossAny) { Tell(p, "Mechanical"); return; }
        if (FoundryAccess.Has(4))
        {
            if (stock == 0) { Tell(p, "Dry"); return; }
            int quantity = stock;
            stock = 0;
            Give<LivingMagma>(p, quantity);
            Tell(p, "Collect", quantity);
            Sync();
            return;
        }
        // The player stands either side of the central regulator to pick an inlet.
        bool left = p.Center.X < FoundryWorld.Node(StationKind.Pump).X * 16 + 8;
        var flag = left ? Jobs.FirstValve : Jobs.SecondValve;
        bool changed = !Done(flag);
        jobs |= flag;
        if (Done(Jobs.FirstValve | Jobs.SecondValve))
        {
            stock = 2;
            FoundryAccess.Learn(4);
            Tell(p, "PumpReady");
        }
        else
        {
            Tell(p, left ? "Right" : "Left");
            if (changed) Sync();
        }
    }

    private static void Ride(Player p, int destination)
    {
        if (FurnaceTrial.Active || p.mount.Active || p.grapCount > 0) { Tell(p, "Jammed"); return; }
        Point dest = new FoundryPlan(FoundryWorld.Bounds).Landing(destination);
        Vector2 pos = dest.ToWorldCoordinates() - p.Size / 2;
        if (!FoundryWorld.Bounds.Contains(dest) || Collision.SolidCollision(pos, p.width, p.height) ||
            Collision.LavaCollision(pos, p.width, p.height)) { Tell(p, "Jammed"); return; }
        if (Main.netMode == NetmodeID.Server) RemoteClient.CheckSection(p.whoAmI, pos);
        p.velocity = Vector2.Zero;
        p.Teleport(pos, TeleportationStyleID.RodOfDiscord);
        p.fallStart = p.fallStart2 = dest.Y;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI,
                pos.X, pos.Y, TeleportationStyleID.RodOfDiscord);
    }
}
