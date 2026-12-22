using System;
using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Claude;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.SkyAi.Claude;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.SkyAi.Claude;

[AutoloadBossHead]
public sealed class ClaudeBoss : SkyAiBoss
{
    public override SkyAiKind Kind => SkyAiKind.Claude;
    protected override int DropItemType => ModContent.ItemType<FireOrb>();
    protected override int BaseLife => 4500;
    protected override int BaseDefense => 720;
    protected override Point BossHitbox => new(40, 46);

    protected override string AfterChat()
    {
        Item item = Main.LocalPlayer.HeldItem;
        return ClaudeArsenal.Weapon(item) ? Dialogue("AfterWeapon", item.Name) : base.AfterChat();
    }

    protected override bool AcceptItem(Player player, Item item) => ClaudeArsenal.PureSwing(item);

    protected override bool AcceptProjectile(Projectile projectile) =>
        projectile.ModProjectile is ClaudeExchange shot && shot.MatchesForm &&
        shot.EncounterId == Session.Id && shot.BossSlot == NPC.whoAmI;

    private byte[] deck = new byte[ClaudeArsenal.DeckSize];
    internal bool DeckReady { get; private set; }
    internal byte Card(int cursor) => deck[cursor];

    protected override void OnEncounterStart(SkyAiSession session) => Shuffle();

    private void Shuffle()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        for (int offset = 0; offset < deck.Length; offset += ClaudeArsenal.Count)
        {
            for (byte i = 0; i < ClaudeArsenal.Count; i++)
                deck[offset + i] = i;
            for (int i = ClaudeArsenal.Count - 1; i > 0; i--)
            {
                int other = offset + Main.rand.Next(i + 1);
                (deck[offset + i], deck[other]) = (deck[other], deck[offset + i]);
            }
        }
        DeckReady = true;
    }

    protected override void WriteExtraBossAI(BinaryWriter writer) => writer.Write(deck);

    protected override void ReadExtraBossAI(BinaryReader reader)
    {
        byte[] incoming = reader.ReadBytes(ClaudeArsenal.DeckSize);
        if (Main.netMode != NetmodeID.MultiplayerClient || incoming.Length != ClaudeArsenal.DeckSize)
            return;
        for (int offset = 0; offset < incoming.Length; offset += ClaudeArsenal.Count)
        {
            int seen = 0;
            for (int i = 0; i < ClaudeArsenal.Count; i++)
            {
                int form = incoming[offset + i];
                if (form >= ClaudeArsenal.Count || (seen & (1 << form)) != 0)
                    return;
                seen |= 1 << form;
            }
        }
        deck = incoming;
        DeckReady = true;
    }

    private static Vector2 Destination(SkyAiSession s) => s.Attack switch
    {
        0 => s.At(-34, -16),
        1 => s.At(34, -12),
        _ => s.At(0, -8)
    };

    private static int Speed(SkyAiSession s) => s.Attack == 1 ? 20 : 18;

    private static void Mark(SkyAiSession s)
    {
        if (SkyAiEncounterSystem.IsMember(s.Target, s.Kind, s.Id))
        {
            Player player = Main.player[s.Target];
            s.Aim = player.Center + (s.Attack == 0 ? player.velocity * 14 : Vector2.Zero);
        }
        s.Sync();
    }

    protected override void RunAttack(SkyAiSession s)
    {
        int t = s.Tick;
        if (t == 0)
        {
            // The first round uses the deck already acknowledged during recruitment.
            if (s.Attack == 0 && s.AttackSeq > 1)
                Shuffle();
            s.Pattern = SkyAiEncounterSystem.IsMember(s.Target, Kind, s.Id)
                ? ClaudeArsenal.Classify(Main.player[s.Target].HeldItem) : ClaudeArsenal.Needle;
            Mark(s);
        }

        MoveTo(Destination(s), Speed(s));
        NPC.spriteDirection = s.Aim.X > NPC.Center.X ? 1 : -1;
        switch (s.Attack)
        {
            case 0:
                if (t is 30 or 60 or 90)
                {
                    Fire(s);
                    if (t != 90)
                        Mark(s);
                }
                break;
            case 1:
                if (t == 60)
                    Mark(s);
                if (t is 24 or 84)
                    Fire(s);
                break;
            case 2:
                if (t is 30 or 60)
                    Mark(s);
                if (t is 18 or 48 or 78)
                    Fire(s);
                break;
        }

        if (t == (s.Attack == 2 ? 89 : 119))
            s.NextAttack((s.Attack + 1) % 3);
    }

    // Each warning and its volley use identical muzzles and angles, including during travel.
    private static int ShotCount(SkyAiSession s) => s.Attack switch
    {
        0 => s.SecondPhase ? 5 : 4,
        1 => s.SecondPhase ? 10 : 6,
        _ => s.SecondPhase ? 4 : 2
    };

    private static (Vector2 Origin, Vector2 Direction) Shot(SkyAiSession s, Vector2 center, int index)
    {
        Vector2 forward = (s.Aim - center).SafeNormalize(Vector2.UnitY);
        if (s.Attack == 0)
        {
            // A diamond with a slightly divergent left and right point.
            Vector2 offset = index == 4 ? Vector2.Zero : (index * MathHelper.PiOver2).ToRotationVector2();
            return (center + offset.RotatedBy(forward.ToRotation()) * 38,
                forward.RotatedBy(MathHelper.ToRadians(5 * offset.Y)));
        }

        int perSide = ShotCount(s) / 2;
        int side = index < perSide ? -1 : 1;
        float rank = index % perSide - (perSide - 1) * .5f;
        if (s.Attack == 1)
        {
            bool open = s.Tick >= 60;
            Vector2 origin = center + new Vector2(side * (open ? 208 : 104), -52);
            float degrees = side * ((open ? 14 : -8) + rank * (s.SecondPhase ? 12 : 16));
            return (origin, forward.RotatedBy(MathHelper.ToRadians(degrees)));
        }

        // Two banks aim at the target's reflection across opposite sides of A.
        float inset = SkyAiLayout.Arena(s.Center).Width * 8 - 192;
        Vector2 bank = new(s.At(0, 0).X + side * inset, center.Y);
        Vector2 reflected = ClaudeArsenal.MirrorAim(s, bank, s.Aim);
        return (bank, (reflected - bank).SafeNormalize(Vector2.UnitX * side)
            .RotatedBy(MathHelper.ToRadians(rank * 10)));
    }

    private void Fire(SkyAiSession s)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || NPC.life <= 0)
            return;
        for (int i = 0; i < ShotCount(s); i++)
        {
            var (origin, direction) = Shot(s, NPC.Center, i);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, ClaudeArsenal.Launch(s.Pattern, direction),
                ModContent.ProjectileType<ClaudeMirror>(), ClaudeArsenal.Stats(s.Pattern).MirrorDamage,
                0f, Main.myPlayer, s.BossSlot, 0, s.Pattern);
        }
    }

    private static int WarningTicks(SkyAiSession s) => s.Attack switch
    {
        0 when s.Tick < 90 => 30 - s.Tick % 30,
        1 when s.Tick < 120 => 24 - s.Tick % 60,
        2 when s.Tick < 90 => 18 - s.Tick % 30,
        _ => 0
    };

    protected override int AttackFrame(SkyAiSession s)
    {
        bool firing = s.Attack switch
        {
            0 => s.Tick >= 30 && s.Tick % 30 < 7,
            1 => s.Tick % 60 is >= 24 and < 31,
            _ => s.Tick % 30 is >= 18 and < 25
        };
        return firing ? 5 : s.Attack == 2 ? 6 : WarningTicks(s) > 0 ? 4 : 1;
    }

    protected override void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Session is not { Fighting: true } s || s.Pattern >= ClaudeArsenal.Count || WarningTicks(s) <= 0)
            return;
        Vector2 center = NPC.Center + TravelStep(Destination(s), Speed(s) * WarningTicks(s));
        Vector2 mark = s.Aim - screenPos;
        Color warning = new(255, 75, 62);
        for (int i = 0; i < ShotCount(s); i++)
        {
            var (origin, direction) = Shot(s, center, i);
            Vector2 start = origin - screenPos;
            if (s.Attack != 2)
            {
                ClaudeArsenal.DrawWarning(batch, s.Pattern, start, direction, Vector2.Distance(start, mark), warning);
                continue;
            }

            // Indicate the side and bank angle even when the emitter is off screen.
            float run = 192 / Math.Max(.01f, Math.Abs(direction.X));
            Vector2 wall = start + direction * run;
            Vector2 outgoing = new(-direction.X, direction.Y);
            float length = Vector2.Distance(wall, mark);
            ClaudeArsenal.Line(batch, start, wall, 3, warning * .85f);
            ClaudeArsenal.Line(batch, wall, wall + outgoing * length, 3, warning * .65f);
            ClaudeArsenal.Line(batch, wall - Vector2.UnitY * 14, wall + Vector2.UnitY * 14, 8, Color.Gold);
        }
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = Vector2.UnitX.RotatedBy(i * MathHelper.PiOver2) * 14;
            ClaudeArsenal.Line(batch, mark + a, mark + new Vector2(-a.Y, a.X), 3, warning);
        }
    }
}
