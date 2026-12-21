using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Projectiles.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;

public sealed class SketchPapalotlNPC : ChargingSketch
{
    protected override int Interval => 52;
    protected override int Warning => 29;
    protected override int Count => 3;
    protected override bool Dashing => Book?.Current == Move.Lunge;
    private bool Guarding => Book?.Current == Move.Guard && Book.AttackSeq == Sequence && Time < 66 && NPC.ai[2] == 0;
    protected override float Rotation => Guarding ? -.65f * NPC.spriteDirection : 0;
    private int reported;
    private readonly int[] witnesses = new int[Main.maxPlayers];
    private readonly int[] reports = new int[Main.maxPlayers];

    protected override void Attack(BlankNotebookBoss book, Player player)
    {
        if (Dashing)
            Lock(player, 0);
        if (book.Current != Move.Spears)
            return;
        int count = book.Bold ? 3 : 2;
        Vector2 aim = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        for (int i = -count; i <= count; i++)
            book.Fire<PapalotlSpearProj>(NPC.Center, aim.RotatedBy(i * .24), 37, (count + i) * (book.Bold ? 3 : 5));
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        if (item.CountsAsClass(DamageClass.Melee))
            Notify(player);
    }

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (projectile.owner >= Main.maxPlayers || projectile.minion || projectile.sentry ||
            ProjectileID.Sets.MinionShot[projectile.type] || ProjectileID.Sets.SentryShot[projectile.type] ||
            projectile.CountsAsClass(DamageClass.Summon) || ProjectileID.Sets.IsAWhip[projectile.type])
            return;
        Notify(Main.player[projectile.owner]);
    }

    private void Notify(Player player)
    {
        if (!Guarding || player.whoAmI != Main.myPlayer || reported == Sequence)
            return;
        reported = Sequence;
        if (Main.netMode == NetmodeID.SinglePlayer)
            Report(player, EncounterId, Sequence);
        else
            PacketHandler.ReportCounterHit(NPC.whoAmI, EncounterId, Sequence);
    }

    // Item hooks precede vanilla StrikeNPC packets, projectile hooks follow them.
    // Match either order by player and beat. Never accept client damage or aim.
    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Guarding || hit.Damage <= 0 ||
            hit.DamageType?.CountsAsClass(DamageClass.Summon) == true)
            return;
        int index = Book.NPC.lastInteraction;
        if ((uint)index < Main.maxPlayers)
        {
            witnesses[index] = Sequence;
            TryCounter(Main.player[index]);
        }
    }

    internal void Report(Player player, int encounterId, int sequence)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Guarding ||
            encounterId != EncounterId || sequence != Sequence || !BlankNotebookBoss.Present(player))
            return;
        reports[player.whoAmI] = sequence;
        TryCounter(player);
    }

    private void TryCounter(Player player)
    {
        if (reports[player.whoAmI] != Sequence || Main.netMode == NetmodeID.Server && witnesses[player.whoAmI] != Sequence ||
            !BlankNotebookBoss.Present(player))
            return;
        NPC.ai[2] = 1;
        NPC.netUpdate = true;
        Book.Fire<PapalotlCounterStabProj>(NPC.Center, (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX), 49, parameter: 24);
    }

    protected override void Details(BlankNotebookBoss book)
    {
        base.Details(book);
        if (!Guarding)
            return;
        Vector2 edge = NPC.Center - new Vector2(110, 100);
        Vector2 x = new(220, 0), y = new(0, 200);
        float progress = Pencil.EaseOutCubic(Time / 12f);
        Pencil.SketchLine(edge, edge + x, progress, 1, Pencil.Red, 5);
        Pencil.SketchLine(edge, edge + y, progress, 1, Pencil.Red, 5);
        Pencil.SketchLine(edge + y, edge + x + y, progress, 1, Pencil.Red, 5);
        Pencil.SketchLine(edge + x, edge + x + y, progress, 1, Pencil.Red, 5);
        Pencil.SketchLine(edge, edge + x * (1 - Time / 66f), progress, 1, Pencil.Paper);
    }
}
