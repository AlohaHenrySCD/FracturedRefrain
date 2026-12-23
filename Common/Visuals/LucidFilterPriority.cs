using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Mono.Cecil;
using MonoMod.Cil;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

/// <summary>Only the local scene's pass selection changes. The manager keeps its list and post-draw pipeline.</summary>
internal sealed class LucidFilterPriority
{
    internal static readonly LucidFilterPriority Dream = new(LucidRealityVisualSystem.DreamcoreFilterKey, EffectPriority.VeryHigh + 1);
    internal static readonly LucidFilterPriority Film = new(LucidRealityVisualSystem.ProjectorFilterKey, EffectPriority.VeryHigh + 2);
    internal static readonly LucidFilterPriority Page = new("FracturedRefrain:LucidPageTurn", EffectPriority.VeryHigh + 3);

    private readonly string _key;
    private readonly EffectPriority _priority;
    private Filter _filter;
    private static bool _updateMatched, _captureMatched;
    private static Mod _mod;

    private LucidFilterPriority(string key, EffectPriority priority) => (_key, _priority) = (key, priority);

    internal void Bind(ScreenShaderData shader)
    {
        Filter filter = new(shader, _priority);
        Filters.Scene[_key] = filter;
        _filter = filter;
    }

    internal ScreenShaderData Show(Vector2 center, float opacity)
    {
        if (_filter == null)
            return null;
        if (Filters.Scene?[_key] != _filter)
        {
            Stop();
            return null;
        }
        if (!_filter.IsActive())
        {
            Filters.Scene.Activate(_key, center);
            // Activate starts at zero, and Update samples before incrementing. Let the shader's
            // own curve control the fade so the first frame already has a visible pass.
            _filter.Opacity = 1f;
            _filter.GetShader().UseGlobalOpacity(1f);
        }
        return _filter.GetShader().UseOpacity(opacity);
    }

    internal void Stop()
    {
        if (_filter == null || !_filter.IsActive())
            return;
        // FilterManager keeps inactive filters until Opacity reaches zero. Release this frame.
        _filter.Opacity = 0f;
        _filter.GetShader().UseOpacity(0f).UseGlobalOpacity(0f);
        if (Filters.Scene?[_key] == _filter)
            Filters.Scene.Deactivate(_key);
        else
            _filter.Deactivate();
    }

    internal void Clear()
    {
        Stop();
        _filter = null;
    }

    internal static void Load(Mod mod)
    {
        _mod = mod;
        try
        {
            IL_FilterManager.Update += PatchUpdate;
            IL_FilterManager.EndCapture += PatchCapture;
        }
        catch (Exception ex)
        {
            Unload();
            mod.Logger.Warn("Could not install Lucid filter hooks. Keeping vanilla scene filter selection.", ex);
        }
    }

    internal static void Unload()
    {
        if (_mod == null)
            return;
        IL_FilterManager.EndCapture -= PatchCapture;
        IL_FilterManager.Update -= PatchUpdate;
        _updateMatched = _captureMatched = false;
        _mod = null;
    }

    private static void PatchUpdate(ILContext il)
    {
        _updateMatched = Patch(il, capture: false);
        if (!_updateMatched)
            _mod.Logger.Warn("FilterManager.Update changed. Keeping vanilla scene filter selection.");
    }

    private static void PatchCapture(ILContext il)
    {
        _captureMatched = Patch(il, capture: true);
        if (!_captureMatched)
            _mod.Logger.Warn("FilterManager.EndCapture changed. Keeping vanilla scene filter selection.");
    }

    private static bool Patch(ILContext il, bool capture)
    {
        // Both loops walk node.Value, save node.Next and compare the one-based rank with count - limit.
        ILCursor c = new(il);
        int node = -1, filter = -1, rank = -1;
        if (!c.TryGotoNext(MoveType.After,
                i => i.MatchLdloc(out node),
                i => i.Operand is MethodReference { Name: "get_Value" },
                i => i.MatchStloc(out filter),
                i => i.MatchLdloc(node),
                i => i.Operand is MethodReference { Name: "get_Next" }) ||
            il.Body.Variables[node].VariableType is not GenericInstanceType listNode ||
            listNode.ElementType.FullName != typeof(LinkedListNode<>).FullName ||
            listNode.GenericArguments[0].FullName != typeof(Filter).FullName ||
            il.Body.Variables[filter].VariableType.FullName != typeof(Filter).FullName ||
            !c.TryGotoNext(MoveType.After,
                i => i.MatchLdloc(out rank),
                i => i.MatchLdarg(0),
                i => i.MatchLdfld<FilterManager>("_activeFilterCount"),
                i => i.MatchLdarg(0),
                i => i.MatchLdfld<FilterManager>("_filterLimit"),
                i => i.MatchSub()) ||
            il.Body.Variables[rank].VariableType.MetadataType != MetadataType.Int32)
            return false;

        int cutoff = c.Index;
        if (capture)
        {
            if (!c.TryGotoNext(MoveType.After, i => i.MatchLdloc(filter),
                    i => i.MatchCallvirt<GameEffect>(nameof(GameEffect.IsVisible))))
                return false;
            c.EmitLdarg(0);
            c.EmitLdloc(filter);
            c.EmitDelegate<Func<bool, FilterManager, Filter, bool>>(SelectVisible);
        }

        c.Index = cutoff;
        c.EmitLdarg(0);
        c.EmitLdloc(node);
        c.EmitLdloc(rank);
        c.EmitDelegate<Func<int, FilterManager, LinkedListNode<Filter>, int, int>>(AdjustCutoff);
        return true;
    }

    private static bool Applies(FilterManager manager) => _updateMatched && _captureMatched &&
        Main.netMode != NetmodeID.Server && !Main.gameMenu && manager == Filters.Scene;

    private static bool Owns(Filter filter) => filter == Dream._filter || filter == Film._filter || filter == Page._filter;

    private static int AdjustCutoff(int cutoff, FilterManager manager, LinkedListNode<Filter> node, int rank)
    {
        if (rank > cutoff || !Applies(manager))
            return cutoff;
        if (Owns(node.Value))
            return 0;

        // Keep every vanilla update slot. Only the three entries next to the cutoff can be
        // displaced by our three filters. Earlier Lucid entries already count in rank.
        if (cutoff - rank < 3)
        {
            for (var next = node.Next; next != null && rank <= cutoff; next = next.Next)
                if (Owns(next.Value))
                    cutoff--;
        }
        return cutoff;
    }

    private Filter Visible => _filter != null && _filter.IsActive() && _filter.IsVisible() ? _filter : null;

    private static bool SelectVisible(bool visible, FilterManager manager, Filter filter)
    {
        if (!visible || !Applies(manager))
            return visible;

        Filter winner = Page.Visible ?? Film.Visible ?? Dream.Visible;
        return winner == null ? !Owns(filter) : filter == winner;
    }
}
