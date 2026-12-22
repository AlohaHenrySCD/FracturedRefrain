using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Items;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiGlitchPlayer : ModPlayer
{
    internal static SkyAiGlitchPlayer Current { get; private set; }
    public bool GlitchCurseActive { get; private set; }
    public bool SummonsStrippedUntilMapSwitch { get; private set; }
    private HashSet<int> extraBuffs;
    private GlitchWeaponSource pending;
    private uint? lastDrop;
    private readonly List<EjectedWeapon> ejected = new();

    internal bool HasEjectedWeapons => ejected.Count != 0;

    internal bool Locked(long id)
    {
        foreach (EjectedWeapon weapon in ejected)
            if (weapon.Id == id)
                return true;
        return false;
    }

    internal void Activate()
    {
        if (Player != Main.LocalPlayer || Main.netMode == NetmodeID.Server)
            return;
        Current = this;
        GlitchCurseActive = true;
    }

    // Only a matching Reject after a real debit creates a claim. Never infer one from
    // an absent acknowledgement or an empty world socket.
    private byte pendingRefunds;
    internal bool RefundDue(int orb) => (pendingRefunds & (1 << orb)) != 0;

    public override void SaveData(TagCompound tag)
    {
        if (pendingRefunds != 0)
            tag["GlitchAltarRefunds"] = pendingRefunds;
    }

    public override void LoadData(TagCompound tag) => pendingRefunds = (byte)(tag.GetByte("GlitchAltarRefunds") & 15);

    public override void OnEnterWorld()
    {
        ResetCurse();
        RetryRefunds();
    }

    public override void PostUpdate()
    {
        if (pendingRefunds != 0)
            RetryRefunds();
    }

    private bool CanRefund => Main.netMode != NetmodeID.Server && Player == Main.LocalPlayer &&
        !Main.gameMenu && !WorldGen.gen && SkyAiEncounterSystem.Alive(Player) &&
        (Main.netMode == NetmodeID.SinglePlayer || GlitchAltarSystem.Connected);

    private void RetryRefunds()
    {
        if (pendingRefunds == 0 || !CanRefund)
            return;
        for (int orb = 0; orb < 4; orb++)
            if (RefundDue(orb))
                TryReturnOrb(orb, 0, null);
    }

    internal void RefundRejected(int orb, int slot, Item debit)
    {
        pendingRefunds |= (byte)(1 << orb);
        if (!CanRefund || TryReturnOrb(orb, slot, debit))
            return;

        int type = GlitchAltarSystem.OrbType(orb);
        if (Item.cachedItemSpawnsByType[type] != -1 || NPCLoader.blockLoot.Contains(type))
            return;
        // QuickSpawnItem sends SyncItem itself. On a client a *new* sentinel instance
        // means the spawn was submitted. Repeating an unacknowledged spawn could dupe it.
        Item previous = Main.item[Main.maxItems];
        int index = Player.QuickSpawnItem(Player.GetSource_Misc("GlitchAltarRefund"), type, 1);
        if (((uint)index < Main.maxItems || index == Main.maxItems && Main.item[index] != previous) &&
            Main.item[index] is { active: true, stack: 1 } drop && drop.type == type)
            pendingRefunds &= (byte)~(1 << orb);
    }

    private bool TryReturnOrb(int orb, int slot, Item debit)
    {
        int type = GlitchAltarSystem.OrbType(orb);
        for (int n = 0; n < 50; n++, slot = (slot + 1) % 50)
        {
            Item current = Player.inventory[slot];
            if (current.IsAir)
                Player.inventory[slot] = debit ?? new Item(type);
            else if (current.type != type || current.stack >= current.maxStack ||
                !ItemLoader.TryStackItems(current, debit ??= new Item(type), out int moved) || moved != 1)
                continue;
            pendingRefunds &= (byte)~(1 << orb);
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, Player.whoAmI, slot);
            Recipe.FindRecipes(canDelayCheck: true);
            return true;
        }
        return false;
    }

    internal void ResetCurse()
    {
        GlitchCurseActive = SummonsStrippedUntilMapSwitch = false;
        extraBuffs = null;
        lastDrop = null;
        ejected.Clear();
        pending = default;
        if (Current == this)
            Current = null;
    }

    public override void ModifyHitByProjectile(Projectile proj, ref Player.HurtModifiers modifiers)
    {
        if (proj.hostile && proj.ModProjectile is GlitchKingProjectile)
            modifiers.ScalingArmorPenetration += 1f;
    }

    public override bool CanUseItem(Item item) => !SummonsStrippedUntilMapSwitch || !GlitchCurseSystem.IsSummonWeapon(item);

    public override void PreUpdateBuffs()
    {
        if (SummonsStrippedUntilMapSwitch)
            ClearSummonBuffs();
    }

    public override void PostUpdateBuffs()
    {
        if (!SummonsStrippedUntilMapSwitch)
            return;
        ClearSummonBuffs();
        // Vanilla resets immunities immediately after PreUpdateBuffs. Block equipment
        // (notably Stardust armor) from putting a summon buff back later this tick.
        foreach (int type in GlitchCurseSystem.SummonBuffTypes)
            Player.buffImmune[type] = true;
        if (extraBuffs != null)
            foreach (int type in extraBuffs)
                Player.buffImmune[type] = true;
    }

    private void ClearSummonBuffs()
    {
        for (int i = Player.buffType.Length - 1; i >= 0; i--)
        {
            int type = Player.buffType[i];
            if (type > 0 && (GlitchCurseSystem.SummonBuffTypes.Contains(type) || extraBuffs?.Contains(type) == true))
                Player.DelBuff(i);
        }
    }

    private void RemoveSummons()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Player.whoAmI || !(p.minion || p.sentry))
                continue;
            int buff = p.GetGlobalProjectile<GlitchWeaponSourceGlobalProjectile>().SummonBuff;
            if (buff >= BuffID.Count && buff < Player.buffImmune.Length && !Main.debuff[buff])
                (extraBuffs ??= new()).Add(buff);
            p.Kill();
        }
        ClearSummonBuffs();
    }

    internal void StripSummons()
    {
        if (Current != this || SummonsStrippedUntilMapSwitch)
            return;
        SummonsStrippedUntilMapSwitch = true;
        ClearSummonBuffs();
        // Kill at the end of this same tick, outside the attacking minion's Damage loop.
        Notice(GlitchCurseSystem.Text("SummonsStripped", "Summons disabled until you leave this world!",
            "召唤物已被清除，切换地图前无法再召唤！"));
    }

    internal void RequestDrop(GlitchWeaponSource source)
    {
        if (Current == this && pending.ItemType == 0 && source.ItemType > 0 && !source.IsSummonWeapon &&
            !Locked(source.WeaponId) && !(lastDrop is uint last && unchecked(Main.GameUpdateCount - last) < 25))
            pending = source;
    }

    internal void FinishTick()
    {
        if (Player != Main.LocalPlayer || Main.netMode == NetmodeID.Server)
            return;
        if (SummonsStrippedUntilMapSwitch)
            RemoveSummons();
        for (int i = ejected.Count - 1; i >= 0; i--)
        {
            EjectedWeapon weapon = ejected[i];
            weapon.Update();
            if (weapon.GrabDelay == 0 && SkyAiEncounterSystem.Alive(Player) && Player.DistanceSQ(weapon.Position) <= 48 * 48)
            {
                ejected.RemoveAt(i);
                SoundEngine.PlaySound(SoundID.Grab, weapon.Position);
            }
        }
        if (pending.ItemType == 0)
            return;
        // ItemCheck and projectile on-hit effects must finish using the original item first.
        GlitchWeaponSource source = pending;
        pending = default;
        if (SkyAiEncounterSystem.Alive(Player) && GlitchAltarSystem.IsInArena(Player.Center))
            Eject(source);
    }

    private int FindWeapon(GlitchWeaponSource source)
    {
        // Prefer the actual instance over an identical spare. Slot 58 mirrors the cursor.
        int selected = Player.selectedItem;
        bool Matches(int i) => !Player.inventory[i].IsAir && Player.inventory[i].type == source.ItemType &&
            Player.inventory[i].GetGlobalItem<GlitchCurseGlobalItem>().WeaponId == source.WeaponId;
        if ((uint)selected < 50 && Matches(selected))
            return selected;
        for (int i = 0; i < 50; i++)
            if (Matches(i))
                return i;
        if (Main.mouseItem.type == source.ItemType &&
            Main.mouseItem.GetGlobalItem<GlitchCurseGlobalItem>().WeaponId == source.WeaponId)
            return 58;
        return -1;
    }

    private void Eject(GlitchWeaponSource source)
    {
        int slot = FindWeapon(source);
        if (slot < 0 || WorldGen.gen || Locked(source.WeaponId))
            return;

        // Never move, serialize or recreate the real item, even for one frame.
        ejected.Add(new EjectedWeapon(source, Player.MountedCenter + new Vector2(Player.direction * 12, -6)));
        if (Player.selectedItem == slot)
        {
            Player.channel = Player.controlUseItem = false;
            Player.JustDroppedAnItem = true;
            Player.SetItemAnimation(0);
            if ((uint)Player.heldProj < Main.maxProjectiles && Main.projectile[Player.heldProj] is { active: true } held &&
                held.owner == Player.whoAmI)
                held.Kill();
        }
        lastDrop = Main.GameUpdateCount;
        Notice(GlitchCurseSystem.Text("WeaponEjected", "Weapon ejected by a glitch!", "武器被乱码弹出！"));
    }

    internal void DrawEjected(SpriteBatch batch)
    {
        foreach (EjectedWeapon weapon in ejected)
            weapon.Draw(batch);
    }

    private sealed class EjectedWeapon
    {
        internal readonly long Id;
        private readonly int type;
        private readonly Vector2 landing;
        internal int GrabDelay { get; private set; } = 90;
        internal Vector2 Position { get; private set; }
        private Vector2 velocity;
        private bool settled;
        private const float Gravity = .75f;

        internal EjectedWeapon(GlitchWeaponSource source, Vector2 start)
        {
            Id = source.WeaponId;
            type = source.ItemType;
            Position = start;
            // Collide only with the central deck (top of row +51), never intermediate rails.
            landing = SkyAiLayout.World(GlitchAltarSystem.AltarCenter, 0, 50) - new Vector2(0, 8);
            Vector2 delta = landing - start;
            float ticks = MathF.Ceiling(12 + MathF.Sqrt(144 + 2 * MathF.Abs(delta.Y) / Gravity));
            velocity = delta / ticks - new Vector2(0, Gravity * (ticks + 1) / 2);
        }

        internal void Update()
        {
            if (GrabDelay > 0)
                GrabDelay--;
            if (settled)
                return;
            velocity.Y += Gravity;
            Position += velocity;
            if (velocity.Y > 0 && Position.Y >= landing.Y - .05f)
            {
                Position = landing;
                float rebound = Math.Min(6, velocity.Y * .32f);
                settled = rebound <= 1;
                velocity = settled ? Vector2.Zero : new Vector2(0, -rebound);
            }
        }

        internal void Draw(SpriteBatch batch)
        {
            Vector2 center = Position - Main.screenPosition;
            float phase = Main.GlobalTimeWrappedHourly * 5;
            Color tint = GrabDelay > 0 ? Color.HotPink : Color.Cyan;
            void Pixel(Vector2 p, int w, int h, Color color) => batch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)p.X - w / 2, (int)p.Y - h / 2, w, h), new Rectangle(0, 0, 1, 1), color);
            for (int i = 0; i < 12; i++)
            {
                Vector2 at = center - new Vector2(0, i * 8);
                Pixel(at, 16, 8, tint * (.25f - i * .02f));
                Pixel(at, 4, 8, tint * (.9f - i * .07f));
            }
            for (int i = 0; i < 32; i++)
            {
                Vector2 offset = (phase + i * MathHelper.TwoPi / 32).ToRotationVector2();
                Pixel(center + offset * new Vector2(22 + 3 * MathF.Sin(phase), 8) + new Vector2(0, 10),
                    5, 3, i < 16 ? Color.Cyan : Color.HotPink);
            }
            GlitchCurseGlobalItem.DrawMask(type, batch, center, 30, velocity.X * .03f);
        }
    }

    private void Notice(string text)
    {
        CombatText.NewText(Player.Hitbox, Color.HotPink, text, dramatic: true);
        Main.NewText(text, Color.HotPink);
        SoundEngine.PlaySound(SoundID.Item93 with { Pitch = -0.65f, Volume = 0.85f }, Player.Center);
    }
}
