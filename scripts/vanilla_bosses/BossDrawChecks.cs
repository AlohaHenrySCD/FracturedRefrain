#if TEST_WALL_SHOTS
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.VanillaBosses;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;

// Inspect FNA's queued sprites without a graphics device, as in scripts/rabbit_watch.
internal static class BossDrawChecks
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly SpriteBatch Batch = Empty<SpriteBatch>();
    private static readonly FieldInfo Count = Field("numSprites");
    private static readonly Texture2D[] Textures;
    private static readonly Array Sprites;
    private static FieldInfo Field(string name) => typeof(SpriteBatch).GetField(name, Instance);

    private static T Empty<T>() where T : class
    {
        var value = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(value);
        return value;
    }

    static BossDrawChecks()
    {
        void Load(string name, int height)
        {
            var texture = Empty<Texture2D>();
            typeof(Texture2D).GetProperty("Width").SetValue(texture, 256);
            typeof(Texture2D).GetProperty("Height").SetValue(texture, height);
            var asset = Empty<Asset<Texture2D>>();
            typeof(Asset<Texture2D>).GetMethod("SubmitLoadedContent", Instance).Invoke(asset, new object[] { texture, null });
            typeof(ModVfxAssets).GetProperty(name).SetValue(null, asset);
        }
        Load(nameof(ModVfxAssets.MeteorStreak), 64);
        Load(nameof(ModVfxAssets.BloomCircle), 256);
        Load(nameof(ModVfxAssets.StarFlare4Pt), 256);
        Field("beginCalled").SetValue(Batch, true);
        Field("sortMode").SetValue(Batch, SpriteSortMode.Texture);
        Array Buffer(string name)
        {
            var field = Field(name);
            var data = Array.CreateInstance(field.FieldType.GetElementType(), 256);
            field.SetValue(Batch, data);
            return data;
        }
        Buffer("vertexInfo");
        Textures = (Texture2D[])Buffer("textureInfo");
        Sprites = Buffer("spriteInfos");
    }

    // Replay every remaining damage frame from a newly received launch, including
    // the last one. Restore the launch state before the existing wipe checks.
    internal static void Replay(BossShot shot)
    {
        Projectile p = shot.Projectile;
        float age = p.ai[1];
        Vector2 center = p.Center;
        try
        {
            for (int i = 0; i < p.timeLeft; i++)
            {
                p.ai[1] = age + i;
                shot.AI();
                bool live = i < p.timeLeft - 1;
                if (shot.DrawLive != live)
                    throw new Exception($"{shot.GetType().Name} unexpected lifetime");
                Verify(shot, live);
            }
        }
        finally
        {
            p.ai[1] = age;
            p.Center = center;
        }
    }

    internal static void Verify(BossShot shot, bool visible = true)
    {
        if (shot is TwinSniper or FlameRush or CursedPillar or PrimeLaser or PrimeBlade)
            return;
        int peer = Main.netMode;
        bool server = Main.dedServ;
        var batch = Main.spriteBatch;
        Color light = Color.Black;
        string context = $"{shot.GetType().Name} frame {shot.DrawAge}";
        try
        {
            Main.spriteBatch = Batch;
            Count.SetValue(Batch, 0);
            if (peer == NetmodeID.Server && (shot.PreDraw(ref light) || (int)Count.GetValue(Batch) != 0))
                throw new Exception($"{context} server drew sprites");
            Main.dedServ = false;
            if (peer == NetmodeID.Server)
                Main.netMode = NetmodeID.SinglePlayer;
            if (shot.PreDraw(ref light))
                throw new Exception($"{context} duplicate base sprite");
            int count = (int)Count.GetValue(Batch);
            if (visible != (count > 0))
                throw new Exception($"{context} incorrect visibility ({count})");
            bool lit = false;
            for (int i = 0; i < count; i++)
            {
                if (Textures[i] != ModVfxAssets.MeteorStreak.Value && Textures[i] != ModVfxAssets.BloomCircle.Value &&
                    Textures[i] != ModVfxAssets.StarFlare4Pt.Value)
                    throw new Exception($"{context} unexpected texture");
                object sprite = Sprites.GetValue(i);
                Color tint = (Color)sprite.GetType().GetField("color", Instance).GetValue(sprite);
                lit |= tint.R > 0 || tint.G > 0 || tint.B > 0;
                float Read(string field) => (float)sprite.GetType().GetField(field, Instance).GetValue(sprite);
                if (!float.IsFinite(Read("destinationX")) || !float.IsFinite(Read("destinationY")))
                    throw new Exception($"{context} invalid coordinates");
            }
            if (visible && !lit)
                throw new Exception($"{context} no visible color");
        }
        finally
        {
            Main.spriteBatch = batch;
            Main.netMode = peer;
            Main.dedServ = server;
        }
    }
}
#endif
