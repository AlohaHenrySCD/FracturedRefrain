using FracturedRefrain.Common.ShamanGrove;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class CursedOrb : ArmAttack
{
    protected override int WardRadius => 12;
    internal const int RawDamage = 18;
    public override void SetDefaults() => Configure(18, 110);

    protected override void Trail()
    {
        Projectile.rotation += .14f;
        base.Trail();
    }
}
