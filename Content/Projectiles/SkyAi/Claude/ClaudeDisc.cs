using FracturedRefrain.Common.Systems.SkyAi.Claude;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.SkyAi.Claude;

public sealed class ClaudeDisc : ClaudeExchange
{
    protected override byte Form => ClaudeArsenal.Disc;

    // Damage is evaluated by the shooter. Local immunity also spans the turn.
    private int lastHitLeg;
    private int Leg => Age <= ClaudeArsenal.DiscTurn ? 1 : 2;

    public override bool? CanDamage() => lastHitLeg == Leg ? false : null;
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => lastHitLeg = Leg;
}
