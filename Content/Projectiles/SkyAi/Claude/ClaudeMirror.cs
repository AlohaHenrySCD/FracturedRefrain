using System;
using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Claude;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.SkyAi.Claude;

public sealed class ClaudeMirror : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.Claude;
    private readonly byte[] hit = new byte[32];
    private int visualSourceId, fallbackItemType;
    private const byte Armed = 1, Reflected = 2;
    private byte bounce;
    private bool playedBounce;

    public override void SetStaticDefaults() => Main.projFrames[Type] = ClaudeArsenal.Count;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.aiStyle = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
    }

    protected override void OnSpawned(IEntitySource source, SkyAiSession session)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (SkyAiEncounterSystem.IsMember(Target, Kind, session.Id))
            (visualSourceId, fallbackItemType) = ClaudeArsenal.VisualSource(Main.player[Target]);
        if (session.Attack == 2)
            bounce = Armed;
        ApplyForm();
        Projectile.Center = Origin;
        Projectile.netUpdate = true;
    }

    protected override void WriteExtraProjectileAI(BinaryWriter writer)
    {
        writer.Write(visualSourceId);
        writer.Write(fallbackItemType);
        writer.Write(bounce);
    }

    protected override void ReadExtraProjectileAI(BinaryReader reader)
    {
        visualSourceId = reader.ReadInt32();
        fallbackItemType = reader.ReadInt32();
        bounce = reader.ReadByte();
        // SyncProjectile sends the already resized top left. Preserve it even on a late join.
        ApplyForm();
    }

    private int Lifetime => bounce == 0 ? ClaudeArsenal.Stats(Variant).Lifetime : 320;

    private void ApplyForm()
    {
        if ((uint)Variant >= ClaudeArsenal.Count || Projectile.ai[2] != Variant || bounce > Reflected ||
            visualSourceId <= -ItemLoader.ItemCount || visualSourceId >= ProjectileLoader.ProjectileCount ||
            (uint)fallbackItemType >= ItemLoader.ItemCount)
        {
            Projectile.active = false;
            return;
        }
        Point size = ClaudeArsenal.VisualSize(visualSourceId, ClaudeArsenal.Stats(Variant).Size);
        Projectile.width = size.X;
        Projectile.height = size.Y;
        Projectile.timeLeft = Math.Max(1, Lifetime - Age);
    }

    public override void AI()
    {
        if ((uint)Variant >= ClaudeArsenal.Count || (uint)Age >= Lifetime)
        {
            Projectile.Kill();
            return;
        }
        Age++;
        Vector2? target = null;
        if (Variant == ClaudeArsenal.Seed && Age == ClaudeArsenal.SeedLock && Main.netMode != NetmodeID.MultiplayerClient)
        {
            target = SkyAiEncounterSystem.IsMember(Target, Kind, EncounterId) ? Main.player[Target].Center :
                Projectile.Center + LockedVector;
            if (bounce == Armed)
                target = ClaudeArsenal.MirrorAim(Session, Origin, target.Value);
        }
        if (bounce != Reflected)
            LockedVector = ClaudeArsenal.Advance(this, target);
        else if (Variant == ClaudeArsenal.Disc)
            Projectile.rotation = Age * .38f;
        if (bounce == Armed)
            TryReflect();
        if (bounce == Reflected && !playedBounce && Main.netMode != NetmodeID.Server)
        {
            playedBounce = true;
            SoundEngine.PlaySound(SoundID.Item10 with { Pitch = .65f, Volume = .55f }, Projectile.Center);
            for (int i = 0; i < 8; i++)
                Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted,
                    (i * MathHelper.PiOver4).ToRotationVector2() * 3f, 30, Color.Gold, 1.2f).noGravity = true;
        }
    }

    // Test the next step before the shared PreAI can cull the projectile outside A.
    // After impact the reflected tangent is ballistic, including for origin-relative forms.
    private void TryReflect()
    {
        Rectangle arena = SkyAiLayout.Arena(Session.Center);
        Vector2 next = Projectile.position + Projectile.velocity;
        bool x = next.X <= arena.Left * 16 || next.X + Projectile.width >= arena.Right * 16;
        bool y = next.Y <= arena.Top * 16 || next.Y + Projectile.height >= arena.Bottom * 16;
        if (!x && !y)
            return;
        if (x)
            Projectile.velocity.X *= -1;
        if (y)
            Projectile.velocity.Y *= -1;
        LockedVector = Projectile.velocity;
        if (Variant != ClaudeArsenal.Disc)
            Projectile.rotation = LockedVector.ToRotation();
        bounce = Reflected;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.netUpdate = true;
    }

    public override bool? CanDamage() => Variant == ClaudeArsenal.Lance && Age <= ClaudeArsenal.LanceCharge ? false : null;

    // The hostile lance's tail is only light. Its damaging body uses the borrowed hitbox.
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Variant == ClaudeArsenal.Lance && Age <= ClaudeArsenal.LanceCharge ? false : null;

    protected override bool AllowsHit(Player player) => (hit[player.whoAmI >> 3] & (1 << (player.whoAmI & 7))) == 0;

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        hit[target.whoAmI >> 3] |= (byte)(1 << (target.whoAmI & 7));

    private (Texture2D Texture, Rectangle Frame, float Offset) Appearance()
    {
        // The vanilla loaders dereference the asset slot before requesting it.
        if (visualSourceId > 0 && visualSourceId < TextureAssets.Projectile?.Length &&
            TextureAssets.Projectile[visualSourceId] is { } asset && visualSourceId < Main.projFrames?.Length)
        {
            Main.instance.LoadProjectile(visualSourceId);
            Texture2D shot = asset.Value;
            int frames = Math.Max(1, Main.projFrames[visualSourceId]);
            if (shot != null && !shot.IsDisposed && shot.Width > 4 && shot.Height / frames > 4)
            {
                int index = Math.Max(0, Age - 1) / 5 % frames;
                Rectangle frame = shot.Frame(1, frames, 0, index);
                return (shot, frame, frame.Height > frame.Width ? MathHelper.PiOver2 : 0);
            }
        }

        int item = visualSourceId < 0 ? -visualSourceId : fallbackItemType;
        if (item > ItemID.None && item < TextureAssets.Item?.Length && TextureAssets.Item[item] is { } itemAsset)
        {
            Main.instance.LoadItem(item);
            Texture2D body = itemAsset.Value;
            if (body != null && !body.IsDisposed && body.Width > 4 && body.Height > 4)
            {
                var animation = item < Main.itemAnimations?.Length ? Main.itemAnimations[item] : null;
                return (body, animation?.GetFrame(body) ?? body.Bounds, MathHelper.PiOver4);
            }
        }

        Texture2D mirror = Type < TextureAssets.Projectile?.Length ? TextureAssets.Projectile[Type]?.Value : null;
        return mirror == null || mirror.IsDisposed ? default : (mirror, mirror.Frame(1, ClaudeArsenal.Count, 0, Variant), 0);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || (uint)Variant >= ClaudeArsenal.Count)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 center = Projectile.Center - Main.screenPosition;
        if (Variant == ClaudeArsenal.Lance)
        {
            Vector2 direction = LockedVector.SafeNormalize(Vector2.UnitX);
            bool charging = Age <= ClaudeArsenal.LanceCharge;
            Vector2 end = center + direction * (charging ? 280 : -ClaudeArsenal.LanceLength);
            ClaudeArsenal.Line(batch, center, end, 8, new Color(255, 90, 70) * .35f);
            ClaudeArsenal.Line(batch, center, end, 2, Color.LightGoldenrodYellow * (charging ? .55f : .9f));
        }
        var (texture, frame, offset) = Appearance();
        if (texture == null || frame.Width <= 0 || frame.Height <= 0)
            return false;
        float scale = Math.Max(Projectile.width, Projectile.height) / (float)Math.Max(frame.Width, frame.Height);
        float rotation = Projectile.rotation + offset;
        ClaudeArsenal.Outline(batch, texture, center, frame, rotation, scale, new Color(255, 90, 70) * .42f);
        batch.Draw(texture, center, frame, Color.White, rotation, frame.Size() / 2, scale, SpriteEffects.None, 0);
        return false;
    }
}
