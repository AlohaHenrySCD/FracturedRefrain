using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public abstract class FoundryGear : ModItem
{
    public override string LocalizationCategory => "Grimm.Items";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 1);
    }
}

public sealed class EmployeeBadge : FoundryGear
{
    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<SafetyPlayer>().Badge = true;
}

public sealed class ForemanHorn : FoundryGear
{
    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.maxTurrets++;
        player.GetDamage(DamageClass.Summon) += .12f;
    }
}

public sealed class EmergencyStop : FoundryGear
{
    public override void UpdateAccessory(Player player, bool hideVisual) =>
        player.GetModPlayer<SafetyPlayer>().Button = true;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        var keys = SafetyPlayer.StopKey.GetAssignedKeys(PlayerInput.UsingGamepad ? InputMode.XBoxGamepad : InputMode.Keyboard);
        string key = keys.Count > 0 ? keys[0] : Language.GetTextValue("Mods.FracturedRefrain.Grimm.Unbound");
        foreach (var line in tooltips)
            if (line.Mod == "Terraria" && line.Name.StartsWith("Tooltip", StringComparison.Ordinal))
                line.Text = line.Text.Replace("[X]", $"[{key}]");
    }
}

public abstract class SafetyLock : ModBuff
{
    public override string LocalizationCategory => "Grimm.Buffs";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}

public sealed class MachineStopped : SafetyLock
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.buffNoSave[Type] = true;
    }
}

public sealed class MachineRestarting : SafetyLock;

public sealed class SafetyPlayer : ModPlayer
{
    internal static ModKeybind StopKey { get; private set; }
    public override void Load() => StopKey = KeybindLoader.RegisterKeybind(Mod, "FoundryEmergency", "X");
    public override void Unload() => StopKey = null;

    internal bool Badge, Button;
    private bool pressed;
    private int streak, remaining;
    private bool Owner => Player.whoAmI == Main.myPlayer && Main.netMode != NetmodeID.Server;
    private bool Stopped => Player.HasBuff<MachineStopped>();

    public override void ResetEffects() => Badge = Button = false;
    public override void ProcessTriggers(TriggersSet triggersSet) => pressed = StopKey.JustPressed;
    public override void UpdateDead()
    {
        pressed = false;
        streak = remaining = 0;
    }
    public override void OnEnterWorld() => UpdateDead();

    // Only the attacking player consumes this temporary personal streak.
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Owner || !Badge || target.life > 0 || target.friendly || target.lifeMax <= 5 ||
            target.realLife >= 0 || target.SpawnedFromStatue || target.type == NPCID.TargetDummy)
            return;
        streak = Math.Min(streak + 1, 5);
        remaining = 360;
        CombatText.NewText(Player.Hitbox, Color.Gold,
            Language.GetTextValue("Mods.FracturedRefrain.Grimm.Streak", streak));
    }

    public override void PostUpdateEquips()
    {
        if (!Owner)
            return;
        bool activate = pressed;
        pressed = false;
        if (Button && activate && !Stopped && !Player.HasBuff<MachineRestarting>() &&
            !Player.dead && !Player.ghost && !Player.CCed && !Player.noItems)
        {
            Player.AddBuff(ModContent.BuffType<MachineRestarting>(), 1800);
            if (Player.HasBuff<MachineRestarting>())
            {
                Player.AddBuff(ModContent.BuffType<MachineStopped>(), 90);
                Player.channel = Player.controlUseItem = false;
                Player.itemAnimation = Player.itemTime = 0;
                Player.RemoveAllGrapplingHooks();
                if (Player.mount.Active)
                    Player.mount.Dismount(Player);
            }
        }

        if (!Badge || remaining <= 0)
        {
            streak = remaining = 0;
            return;
        }
        remaining--;
        Player.moveSpeed += streak * .04f;
        Player.GetAttackSpeed(DamageClass.Generic) += streak * .025f;
        Player.pickSpeed -= streak * .04f;
    }

    public override void SetControls()
    {
        if (!Owner || !Stopped)
            return;
        Player.controlLeft = Player.controlRight = Player.controlJump = Player.controlUp = Player.controlDown = false;
        Player.controlUseItem = Player.controlUseTile = Player.controlMount = Player.controlHook = Player.channel = false;
    }

    public override void PreUpdateMovement()
    {
        if (Owner && Stopped)
            Player.velocity = Vector2.Zero;
    }

    public override bool CanUseItem(Item item) => !Stopped;
    public override bool CanHitNPC(NPC target) => !Stopped;
    public override bool? CanHitNPCWithProj(Projectile proj, NPC target) => Stopped ? false : null;
    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (Stopped)
            modifiers.FinalDamage *= .15f;
    }
}
