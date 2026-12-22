using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.GlitchKing;

public abstract class GlitchKingProjectile : ModProjectile
{
    public sealed override bool IsLoadingEnabled(Mod mod) => GlitchAltarSystem.EncounterEnabled;

    protected abstract int Frames { get; }
    protected abstract int RawDamage { get; }
    protected abstract int Lifetime { get; }
    protected abstract Point Hitbox { get; }
    protected virtual float Scale => 1.35f;
    protected virtual int DrawRange => 480;
    protected virtual bool Armed => true;
    protected virtual Color Tint => Color.White;
    protected virtual void DrawBehind() { }
    protected abstract void Step();

    private int encounter;
    protected bool Fast { get; private set; }
    protected Vector2 Origin { get; private set; }
    protected Vector2 Aim { get; private set; }
    protected int Age => (int)Projectile.ai[1];
    protected int Variant => (int)Projectile.ai[2];
    protected static Vector2 Center => SkyAiLayout.World(GlitchAltarSystem.AltarCenter);
    protected static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected GlitchKingBoss Boss => (uint)Projectile.ai[0] < Main.maxNPCs &&
        Main.npc[(int)Projectile.ai[0]] is { active: true, ModNPC: GlitchKingBoss boss } ? boss : null;

    // Hostile raw damage is doubled before the master x3 multiplier.
    internal static void Spawn<T>(GlitchKingBoss boss, Vector2 position, Vector2 velocity, int variant = 0)
        where T : GlitchKingProjectile
    {
        if (Authority && boss.NPC.active && GlitchAltarSystem.IsInArena(position))
            Projectile.NewProjectile(boss.NPC.GetSource_FromAI(), position, velocity, ModContent.ProjectileType<T>(),
                ModContent.GetInstance<T>().RawDamage, 0, Main.myPlayer, boss.NPC.whoAmI, 0, variant);
    }

    public sealed override void SetStaticDefaults()
    {
        Main.projFrames[Type] = Frames;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = DrawRange;
    }

    public sealed override void SetDefaults()
    {
        Projectile.aiStyle = -1;
        Projectile.width = Hitbox.X;
        Projectile.height = Hitbox.Y;
        Projectile.scale = Scale;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime + 1;
    }

    public sealed override void OnSpawn(IEntitySource source)
    {
        if (!Authority || Boss is not { } boss)
            return;
        encounter = boss.Encounter;
        Fast = boss.Fast;
        Origin = Projectile.Center;
        Aim = TargetCenter;
    }

    protected Vector2 TargetCenter => Boss?.NPC.target is int i && (uint)i < Main.maxPlayers &&
        SkyAiEncounterSystem.Alive(Main.player[i]) && GlitchAltarSystem.IsInArena(Main.player[i].Center)
        ? Main.player[i].Center : Center;

    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(encounter);
        writer.Write(Fast);
        writer.WriteVector2(Origin);
        writer.WriteVector2(Aim);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        encounter = reader.ReadInt32();
        Fast = reader.ReadBoolean();
        Origin = reader.ReadVector2();
        Aim = reader.ReadVector2();
        if (!GlitchAltarSystem.IsInArena(Origin) || !GlitchAltarSystem.IsInArena(Aim))
            encounter = 0;
    }

    private bool Valid => encounter > 0 && Boss?.Encounter == encounter && GlitchAltarSystem.IsInArena(Projectile.Center);

    public sealed override void AI()
    {
        if (!Valid || ++Projectile.ai[1] > Lifetime)
        {
            Projectile.Kill();
            return;
        }
        Projectile.frame = Age / 5 % Frames;
        Step();
    }

    public sealed override bool? CanDamage() => Valid && Armed ? null : false;
    public sealed override bool? CanHitNPC(NPC target) => false;
    public sealed override bool CanHitPvp(Player target) => false;
    public sealed override bool CanHitPlayer(Player target) => Valid && Armed && GlitchAltarSystem.IsInArena(target.Center);

    protected static void Line(Vector2 from, Vector2 to, float width, Color tint)
    {
        Vector2 delta = to - from;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, from - Main.screenPosition, new Rectangle(0, 0, 1, 1),
            tint, delta.ToRotation(), new Vector2(0, 0.5f), new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }

    public sealed override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !Valid)
            return false;
        DrawBehind();
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, Frames, 0, Projectile.frame);
        Main.spriteBatch.Draw(texture, Projectile.Center - Main.screenPosition, frame, Tint, Projectile.rotation,
            frame.Size() * 0.5f, Projectile.scale, Projectile.spriteDirection < 0 ? SpriteEffects.FlipHorizontally :
                SpriteEffects.None, 0);
        return false;
    }
}
