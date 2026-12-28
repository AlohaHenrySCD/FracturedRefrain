using FracturedRefrain.Common.Biomes;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public abstract class LibraryEnemy : ModNPC
{
    protected static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 2;
        SpawnModBiomes = new[] { ModContent.GetInstance<LibraryVaultBiome>().Type };
    }

    private bool Upgraded => NPC.downedGolemBoss && this is
        Content.NPCs.Library.BookWormNPC or Content.NPCs.Library.OrigamiDragonNPC or
        Content.NPCs.Library.OrigamiWraithNPC or Content.NPCs.Library.WiseMirrorNPC;

    protected void Setup(int width, int height, int life, int damage, int defense, bool flies = false)
    {
        NPC.width = width;
        NPC.height = height;
        NPC.lifeMax = LibraryBalance.Life(life, Upgraded);
        NPC.damage = LibraryBalance.Damage(damage, Upgraded);
        NPC.defense = defense;
        NPC.value = Item.buyPrice(silver: 5);
        NPC.aiStyle = -1;
        NPC.noGravity = flies;
        NPC.knockBackResist = 0.45f;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    protected Player Target()
    {
        NPC.TargetClosest();
        NPC.spriteDirection = NPC.direction;
        return Main.player[NPC.target];
    }

    protected void Shoot<T>(Vector2 velocity, int damage, float ai0 = 0) where T : ModProjectile
    {
        if (Authority)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, ModContent.ProjectileType<T>(),
                LibraryBalance.Damage(damage, Upgraded), 0, Main.myPlayer, ai0);
    }

    public override bool? CanFallThroughPlatforms() =>
        NPC.HasValidTarget && Main.player[NPC.target].Top.Y > NPC.Bottom.Y + 24;
}

internal sealed class LibraryCoreUnlocked : Terraria.GameContent.ItemDropRules.IItemDropRuleCondition
{
    public bool CanDrop(Terraria.GameContent.ItemDropRules.DropAttemptInfo info) => NPC.downedGolemBoss;
    public bool CanShowItemDropInUI() => NPC.downedGolemBoss;
    public string GetConditionDescription() => Condition.DownedGolem.Description.Value;
}
