using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

[Autoload(Side = ModSide.Client)]
public sealed class ForestGuide : ModSystem
{
    private bool cursed, fighting, watchingRoots;
    private bool? shownChoice;
    private const string Key = ForestWorld.Key;
    private static readonly Color Mist = new(204, 135, 255), Spring = new(117, 255, 226);

    public override void ClearWorld()
    {
        cursed = fighting = watchingRoots = false;
        ForestRelease.Reset();
        shownChoice = null;
    }

    public override void PostUpdateEverything()
    {
        if (!ForestWorld.Active || Main.gameMenu || Main.LocalPlayer.dead)
        {
            watchingRoots = false;
            if (ForestWorld.Rescued)
                ForestRelease.Reset();
            return;
        }

        Player player = Main.LocalPlayer;
        // Play only for witnesses of the last cut. Loading a resolved forest
        // and late joins do not replay the moment of release.
        if (watchingRoots && ForestWorld.Rescued)
            ForestRelease.Begin();
        watchingRoots = ForestStory.RootVisible && ForestJourney.InChamber(player);
        if (ForestWorld.Rescued)
            ForestRelease.Tick();
        if (ForestWorld.Fighting)
        {
            if (!fighting)
                Main.NewText(Language.GetTextValue(Key + "Rise"), Color.Gold);
            shownChoice = null;
            fighting = true;
            if (Main.GameUpdateCount % 3 == 0)
                WarnAtEdges(player.Center);
            return;
        }
        fighting = false;
        if (Main.GameUpdateCount % 6 == 0)
        {
            ForestChimes.Beckon(player.Center);
            DriftingMaple.Scatter();
        }
        if (ForestWorld.Resolved)
            return;
        if (cursed != ForestWorld.Cursed)
        {
            cursed = ForestWorld.Cursed;
            Main.NewText(Language.GetTextValue(Key + (cursed ? "Twilight" : "Dawn")), cursed ? Mist : Spring);
        }
        if (Main.GameUpdateCount % 6 != 0)
            return;

        Vector2 pos = player.Center;
        if (!player.WithinRange(Feet(Mask, Floor - 2), 900))
            shownChoice = null;
        if (shownChoice != cursed && ForestJourney.Reached(ForestBeat.Stag) &&
            (cursed || ForestStory.RootVisible) && ForestJourney.InChamber(player))
        {
            shownChoice = cursed;
            JourneyCard.Show(Language.GetTextValue(Key + (cursed ? "Chamber" : "Knot")),
                Language.GetTextValue(Key + (cursed ? "Answer" : "LastCut")), cursed ? Mist : Spring, choice: cursed);
        }
        if (cursed)
        {
            foreach (Player p in Main.ActivePlayers)
                if (ForestWorld.Marked(p) && !p.dead)
                    Spark(p.Top + new Vector2(Main.rand.Next(-12, 13), -3), -Vector2.UnitY, Mist);
        }

        if (pos.X > TunnelLeft * 16)
        {
            // Underwater lights trace the submerged route even before the curse sets in.
            Trail(pos, Feet(TunnelRight - 3, WaterLine - 1), Feet(East + 9, WaterLine + 9), Spring);
            Trail(pos, Feet(East + 9, WaterLine + 9), Feet(East - 9, WaterLine + 9), Spring);
            Trail(pos, Feet(East - 9, WaterLine + 9), Feet(TunnelLeft, WaterLine - 1), Mist);
            if (pos.X > East * 16)
                return;
        }
        if (!ForestJourney.Reached(ForestBeat.Ferry))
        {
            if (pos.X > 1151 * 16)
                Trail(pos, Feet(TunnelLeft, Floor - 5), Feet(1148, Floor - 5), Mist);
            return;
        }
        if (!ForestJourney.Reached(ForestBeat.Stag))
        {
            if (pos.X > 1010 * 16)
                Trail(pos, Feet(1092, Floor - 5), Feet(1012, Floor - 5), Spring);
            return;
        }
        if (cursed && ForestWorld.Marked(player))
        {
            Trail(pos, Feet(TunnelLeft, Floor - 5), Feet(Hollow, Floor - 5), Mist);
            Trail(pos, Feet(Hollow, Floor - 5), Feet(Hollow, 419), Mist);
            ForestCrown.Guide(pos);
        }
        else if (!cursed)
        {
            Trail(pos, Feet(Altar, Canopy - 3), Feet(Altar + 20, Canopy - 3), Spring);
            Trail(pos, Feet(Altar + 20, Canopy - 3), Feet(Altar + 20, Floor - 4), Spring);
            Trail(pos, Feet(Altar + 20, Floor - 4), Feet(Mask, Floor - 4), Spring);
        }
    }

    private static void Trail(Vector2 observer, Vector2 start, Vector2 end, Color color)
    {
        Vector2 dir = Vector2.Normalize(end - start);
        float length = Vector2.Distance(start, end);
        float closest = Math.Clamp(Vector2.Dot(observer - start, dir), 0, length);
        if (!observer.WithinRange(start + dir * closest, 780))
            return;
        float offset = Main.GameUpdateCount % 60 * 3;
        for (float d = Math.Max(0, MathF.Floor((closest - 640) / 180)) * 180 + offset; d < length && d < closest + 640; d += 180)
        {
            Vector2 p = start + dir * d + new Vector2(-dir.Y, dir.X) * (9 * MathF.Sin(d / 29));
            Spark(p, dir * 2.7f, color);
        }
    }

    private static void WarnAtEdges(Vector2 p)
    {
        int edge = p.X < (West + East) * 8 ? West : East;
        for (int i = 0; i < 6; i++)
        {
            Vector2 at = p + new Vector2(Main.rand.Next(-720, 720), Main.rand.Next(-520, 520));
            if (Math.Abs(p.X - edge * 16) < 900)
                Spark(new Vector2(edge * 16, at.Y), -Vector2.UnitY * 2, Color.OrangeRed);
            if (p.Y < Sky * 16 + 650)
                Spark(new Vector2(at.X, Sky * 16), Vector2.UnitY, Color.OrangeRed);
        }
    }

    internal static void Spark(Vector2 pos, Vector2 velocity, Color color)
    {
        Dust d = Dust.NewDustPerfect(pos, DustID.TintableDustLighted, velocity, 40, color, 1.35f);
        d.noGravity = true;
        Lighting.AddLight(pos, color.ToVector3() * .45f);
    }
}

public sealed class ForestMark : ModBuff
{
    public override string LocalizationCategory => "CursedForest.Buffs";
    public override string Texture => "FracturedRefrain/Common/CursedForest/ForestMark";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = Main.buffNoTimeDisplay[Type] = Main.debuff[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        List<string> names = new();
        foreach (Player p in Main.ActivePlayers)
            if (ForestWorld.Marked(p))
                names.Add(p.name);
        if (names.Count > 0)
            tip += "\n" + Language.GetTextValue(ForestWorld.Key + "Carriers", string.Join(", ", names));
    }
}
