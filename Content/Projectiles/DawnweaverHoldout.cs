using System;
using System.IO;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverHoldout : ModProjectile
{
    internal const int CutDuration = 30;
    private const int SewDuration = 16;
    internal const int CutFrame = 16;
    internal const int ComboInterval = 2;
    internal const int ComboFinalFrame = 24;
    private const float Reach = 40 * 16f;
    private const float PrecisionStart = Reach * 0.75f;
    private static readonly float HalfAngle = MathHelper.ToRadians(70f);
    private const int Capacity = 3;

    // ai[0] aim angle, ai[1] signed one-based frame (+cut, -sew), ai[2] lifetime or locked combo.
    private const float ComboLocked = -1f;
    private Player Owner => Main.player[Projectile.owner];
    private Vector2 Aim => Projectile.ai[0].ToRotationVector2();
    private Vector2 Mouth => Owner.MountedCenter + Aim * 24f;
    private bool Cutting => Projectile.ai[1] > 0;
    private bool Sewing => Projectile.ai[1] < 0;
    private int ActionFrame => (int)MathF.Abs(Projectile.ai[1]) - 1;
    private bool Combo => Cutting && Projectile.ai[2] == ComboLocked;
    private int ReturnAge => returnCount > 0 && Cutting ? ActionFrame - (Combo ? ComboFinalFrame : CutFrame) : -1;
    internal int DawnAge => Cutting && (Combo || stitchCount == Capacity) ? ActionFrame : -1;
    private bool Precision => (stitchCount >= 1 && IsPrecision(0)) ||
        (stitchCount >= 2 && IsPrecision(1)) || (stitchCount >= 3 && IsPrecision(2));

    private readonly record struct Stitch(NPC Target, int Type, Vector2 Offset);
    private readonly Stitch[] stitches = new Stitch[Capacity];
    private readonly Vector2[] returnPath = new Vector2[Capacity + 1];
    private int stitchCount, returnCount;
    private bool queuedCut, stitchesChanged;
    private int lastCutSound = -1;
    private uint lastStitchTick;
    private float sentAngle;
    private int aimTimer;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
        ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.hide = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;

    public override void AI()
    {
        bool mine = Main.myPlayer == Projectile.owner;
        if ((uint)Projectile.owner >= Main.maxPlayers || !Owner.active || Owner.dead ||
            (mine && Owner.HeldItem.ModItem is not DawnweaversShears))
        {
            Projectile.Kill();
            return;
        }

        // Give equipment sync time to catch up to a newly joined player's holdout.
        if (Owner.HeldItem.ModItem is not DawnweaversShears)
            return;
        Projectile.timeLeft = 60;
        if (ActionFrame >= 0)
        {
            Projectile.ai[1] += Cutting ? 1 : -1;
            if (ActionFrame >= (Cutting ? CutDuration : SewDuration))
            {
                EndAction();
                if (mine)
                    Projectile.netUpdate = true;
            }
        }

        if (mine)
        {
            UpdateInput();
            if (stitchCount > 0)
                UpdateThread();
            // Commit before moving. Losing a knot during the lunge costs thread damage,
            // never the five blade hits. A late third stitch at impact grants no movement.
            if (Cutting && !Combo && stitchCount == Capacity &&
                (ActionFrame == CutFrame - LungeFrames || ActionFrame == CutFrame))
            {
                Projectile.ai[2] = ComboLocked;
                Projectile.netUpdate = true;
            }
            if (Combo)
                UpdateLunge();
            if (Cutting && (ActionFrame == CutFrame || (Combo && ActionFrame > CutFrame &&
                ActionFrame <= ComboFinalFrame && (ActionFrame - CutFrame) % ComboInterval == 0)))
                Cut();

            // A needle may have landed after this projectile's previous update.
            Projectile.netUpdate |= stitchesChanged;
            stitchesChanged = false;
            if (Projectile.netUpdate)
            {
                sentAngle = Projectile.ai[0];
                aimTimer = 0;
            }
        }

        Projectile.Center = Mouth;
        Owner.heldProj = Projectile.whoAmI;
        if (ActionFrame >= 0)
        {
            Owner.ChangeDir(Aim.X < 0f ? -1 : 1);
            Owner.itemAnimationMax = Cutting ? CutDuration : SewDuration;
            Owner.SetDummyItemTime(Math.Min(2, Owner.itemAnimationMax - ActionFrame));
        }
        if (Main.netMode != NetmodeID.Server)
        {
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                BladeDirection.ToRotation() - MathHelper.PiOver2);
            PlayCutSounds(mine ? 1f : 0.5f);
        }
    }

    private void PlayCutSounds(float volume)
    {
        if (!Cutting || ActionFrame < CutFrame)
        {
            lastCutSound = -1;
            if (DawnAge == 4)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.25f, Volume = 0.28f * volume }, Mouth);
            if (Cutting && ActionFrame == CutFrame - 6)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.32f, Volume = 0.42f * volume }, Mouth);
            return;
        }
        bool rapid = DawnAge >= 0;
        int beat = rapid ? Math.Min(ActionFrame, ComboFinalFrame) : CutFrame;
        beat -= (beat - CutFrame) % ComboInterval;
        if (beat > lastCutSound)
        {
            bool light = rapid && beat < ComboFinalFrame;
            float pitch = light ? 0.05f * (beat - CutFrame) : -0.5f;
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = pitch, Volume = (light ? 0.28f : 0.56f) * volume }, Mouth);
            if (beat == ComboFinalFrame)
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.42f, Volume = 0.38f * volume }, Mouth);
            lastCutSound = beat;
        }
        if (Combo && ReturnAge == 3)
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.23f, Volume = 0.28f * volume }, Mouth);
    }

    private void EndAction()
    {
        if (Combo)
        {
            stitchCount = 0;
            Projectile.ai[2] = 0f;
        }
        Projectile.ai[1] = 0;
        returnCount = 0;
    }

    private void UpdateInput()
    {
        bool disabled = Owner.noItems || Owner.CCed;
        if (disabled || !Main.hasFocus || Owner.mouseInterface || Main.blockMouse || !Main.mouseItem.IsAir || Main.mapFullscreen ||
            Main.gameMenu || Main.ingameOptionsWindow || PlayerInput.WritingText || Main.drawingPlayerChat ||
            Owner.talkNPC >= 0 || Owner.chest != -1)
        {
            StopLunge();
            if (ActionFrame >= 0 && (disabled || (Cutting && ActionFrame <= (Combo ? ComboFinalFrame : CutFrame))))
            {
                EndAction();
                Projectile.netUpdate = true;
            }
            queuedCut = false;
            return;
        }

        if (!Cutting)
        {
            Vector2 target = Main.MouseWorld - Owner.MountedCenter;
            if (target.LengthSquared() > 0.01f)
                Projectile.ai[0] = target.ToRotation();
            if (++aimTimer >= 8 && Math.Abs(MathHelper.WrapAngle(Projectile.ai[0] - sentAngle)) > 0.025f)
                Projectile.netUpdate = true;
        }

        if (Sewing && PlayerInput.Triggers.JustPressed.MouseLeft)
            queuedCut = true;
        if (ActionFrame >= 0)
            return;

        bool cut = queuedCut || PlayerInput.Triggers.Current.MouseLeft;
        queuedCut = false;
        if ((!cut && !PlayerInput.Triggers.Current.MouseRight) || !CombinedHooks.CanUseItem(Owner, Owner.HeldItem))
            return;

        Projectile.ai[1] = cut ? 1 : -1;
        Projectile.netUpdate = true;
        if (cut)
        {
            lungeClosed = false;
            lungeTravel = 0;
            return;
        }

        Item weapon = Owner.HeldItem;
        Projectile.NewProjectile(Owner.GetSource_ItemUse(weapon), Owner.MountedCenter,
            Aim * DawnweaverNeedle.Speed, ModContent.ProjectileType<DawnweaverNeedle>(),
            Owner.GetWeaponDamage(weapon) * 3 / 2, Owner.GetWeaponKnockback(weapon),
            Projectile.owner, Projectile.identity);
    }

    // Target dummies are immortal. Damage still goes through the normal NPC and player hit hooks.
    internal static bool Valid(NPC npc) => npc.active && npc.life > 0 && !npc.dontTakeDamage &&
        !npc.friendly && (npc.type == NPCID.TargetDummy || (!npc.immortal && !npc.CountsAsACritter));

    internal void AddStitch(NPC target, Vector2 point)
    {
        if (Combo || Owner.dead || Owner.HeldItem.ModItem is not DawnweaversShears)
            return;
        bool filling = stitchCount == Capacity - 1;
        if (stitchCount == Capacity)
        {
            Array.Copy(stitches, 1, stitches, 0, Capacity - 1);
            stitchCount--;
        }
        stitches[stitchCount++] = new Stitch(target, target.type, point - target.Center);
        lastStitchTick = Main.GameUpdateCount;
        Projectile.ai[2] = 180;
        TrimThread();
        stitchesChanged = Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server && filling && stitchCount == Capacity)
            Pluck(point);
    }

    private static void Pluck(Vector2 point) =>
        SoundEngine.PlaySound(SoundID.Item26 with { Pitch = 0.4f, Volume = 0.7f }, point);

    private int StitchRoot(int i) => Root(stitches[i].Target);
    private Vector2 StitchPoint(int i)
    {
        Stitch stitch = stitches[i];
        return stitch.Target.Hitbox.ClosestPointInRect(stitch.Target.Center + stitch.Offset);
    }

    private static int Root(NPC npc)
    {
        if ((uint)npc.realLife < Main.maxNPCs)
            return npc.realLife;
        // The Eater of Worlds has independent segment HP. Follow its current chain to the head.
        for (int i = 0; i < Main.maxNPCs && npc.type is NPCID.EaterofWorldsTail or NPCID.EaterofWorldsBody; i++)
        {
            int previous = (int)npc.ai[1];
            if ((uint)previous >= Main.maxNPCs ||
                Main.npc[previous].type is not (NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody))
                break;
            npc = Main.npc[previous];
        }
        return npc.whoAmI;
    }

    private void UpdateThread()
    {
        int before = stitchCount;
        // A lower-index needle can run before the holdout on its impact tick.
        if (!Combo && lastStitchTick != Main.GameUpdateCount && --Projectile.ai[2] <= 0f)
        {
            stitchCount = 0;
            Projectile.ai[2] = 0f;
        }
        else
            TrimThread();
        if (stitchCount != before)
            Projectile.netUpdate = true;
    }

    private void TrimThread()
    {
        Vector2 previous = Mouth;
        int previousRoot = -1;
        int kept = 0;
        if (Visible(Owner.MountedCenter, previous))
        {
            for (int i = 0; i < stitchCount; i++)
            {
                Stitch stitch = stitches[i];
                NPC npc = stitch.Target;
                if (!Valid(npc) || npc.type != stitch.Type || Main.npc[npc.whoAmI] != npc)
                    continue;
                int root = StitchRoot(i);
                if (root != previousRoot)
                {
                    Vector2 point = StitchPoint(i);
                    if (!Visible(previous, point))
                        break;
                    previousRoot = root;
                    previous = point;
                }
                stitches[kept++] = stitch;
            }
        }
        stitchCount = kept;
        if (kept == 0 && !Combo)
            Projectile.ai[2] = 0f;
    }

    private static bool Visible(Vector2 start, Vector2 end) => Collision.CanHitLine(start, 1, 1, end, 1, 1);

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)stitchCount);
        for (int i = 0; i < stitchCount; i++)
        {
            writer.Write((byte)stitches[i].Target.whoAmI);
            writer.WriteVector2(stitches[i].Offset);
        }
        writer.Write((byte)returnCount);
        for (int i = 0; i < returnCount; i++)
            writer.WriteVector2(returnPath[i]);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int oldCount = stitchCount;
        int count = reader.ReadByte();
        stitchCount = 0;
        for (int i = 0; i < count; i++)
        {
            int index = reader.ReadByte();
            Vector2 offset = reader.ReadVector2();
            if (index >= Main.maxNPCs || stitchCount >= Capacity || !float.IsFinite(offset.LengthSquared()))
                continue;
            NPC target = Main.npc[index];
            stitches[stitchCount++] = new Stitch(target, target.type, offset);
        }
        count = reader.ReadByte();
        returnCount = 0;
        for (int i = 0; i < count; i++)
        {
            Vector2 point = reader.ReadVector2();
            if (returnCount < returnPath.Length && float.IsFinite(point.LengthSquared()))
                returnPath[returnCount++] = point;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient && oldCount == Capacity - 1 && stitchCount == Capacity)
            Pluck(StitchPoint(Capacity - 1));
    }
}
