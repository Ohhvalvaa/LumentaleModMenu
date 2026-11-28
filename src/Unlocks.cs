using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LumenTaleMenu;

/// Recipes and designs: unlocks every real crafting project with the game's own GameState.AddProject.
public static class Recipes
{
    public static List<CraftingProjectData> All()
    {
        var res = new List<CraftingProjectData>();
        var db = CraftingDatabase.LoadFromAsset();
        foreach (var p in World.Each(db?.Collection))
        {
            if (p == null) continue;
            var n = Names.Safe(() => p.GetName());
            if (string.IsNullOrWhiteSpace(n)) n = Names.Safe(() => p.Name);
            if (string.IsNullOrWhiteSpace(n) || Names.LooksLikeTest(n) || Names.LooksLikeTest(p.name)) continue;
            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"^[A-Z0-9_]+$")) continue;
            res.Add(p);
        }
        return res.GroupBy(p => p.Pointer).Select(g => g.First()).ToList();
    }

    static bool Learned(GameState gs, CraftingProjectData p)
    {
        var l = gs.LearnedProjects;
        if (l == null) return false;
        for (int i = 0; i < l.Count; i++) if (l[i] != null && l[i].Pointer == p.Pointer) return true;
        return false;
    }

    public static (int known, int total) Count()
    {
        var gs = Player.GameStateInstance; if (gs == null) return (0, 0);
        var all = All();
        return (all.Count(p => Learned(gs, p)), all.Count);
    }

    public static string UnlockAll()
    {
        var gs = Player.GameStateInstance;
        if (gs == null) return "Load a save first.";
        int added = 0;
        foreach (var p in All())
        {
            if (Learned(gs, p)) continue;
            try { gs.AddProject(p); added++; } catch (Exception e) { Plugin.L.LogWarning("recipe: " + e.Message); }
        }
        var (k, t) = Count();
        return added == 0 ? $"All recipes and designs are already unlocked ({k}/{t})." : $"{added} recipes and designs unlocked ({k}/{t}).";
    }
}

/// Furniture: added to the Anispace storage with the game's own AnispaceData.AddFurniture (+ palette, like when you buy one).
public static class Furniture
{
    public class Entry { public FurnitureData Data; public string Name; public string Variant = ""; }
    public static List<Entry> Catalog;
    public static string Info = "";

    public static void Load()
    {
        var res = new List<Entry>(); int skipped = 0;
        var db = FurnitureDatabase.LoadFromAsset();
        foreach (var f in World.Each(db?.Collection))
        {
            if (f == null) { skipped++; continue; }
            var n = Names.Safe(() => f.GetName());
            if (string.IsNullOrWhiteSpace(n)) n = Names.Safe(() => f.Name);
            bool art = false;
            try { art = (f.SpriteReference != null && f.SpriteReference.RuntimeKeyIsValid()) || (f.ModelReference != null && f.ModelReference.RuntimeKeyIsValid()); } catch { }
            if (string.IsNullOrWhiteSpace(n) || Names.LooksLikeTest(n) || Names.LooksLikeTest(f.name) || !art
                || System.Text.RegularExpressions.Regex.IsMatch(n, @"^[A-Z0-9_]+$") || n.IndexOf("Kickstarter", StringComparison.OrdinalIgnoreCase) >= 0) { skipped++; continue; }
            res.Add(new Entry { Data = f, Name = n });
        }
        Catalog = res.GroupBy(e => e.Data.Pointer).Select(g => g.First()).OrderBy(e => e.Name).ThenBy(e => Names.Safe(() => e.Data.name)).ToList();
        foreach (var g in Catalog.GroupBy(e => e.Name).Where(g => g.Count() > 1))
        {
            int i = 0;
            foreach (var e in g) e.Variant = "variant " + (++i);
        }
        Info = $"{Catalog.Count} pieces of furniture ({skipped} excluded: test or without model)";
    }

    /// Adds n of EVERY piece of furniture in the catalog.
    public static string AddAll(int n)
    {
        var an = Player.Anispace;
        if (an == null) return "Load a save first.";
        if (Catalog == null) Load();
        int ok = 0;
        foreach (var e in Catalog)
        {
            try { if (an.AddFurniture(e.Data, n)) ok++; an.AddToPalette(e.Data); } catch { }
        }
        return $"Added x{n} of every piece of furniture ({ok}/{Catalog.Count}) to the Anispace storage.";
    }

    public static int Amount(FurnitureData d) { try { return Player.Anispace?.GetTotalFurnitureAmount(d) ?? 0; } catch { return 0; } }

    public static string Add(Entry e, int n)
    {
        var an = Player.Anispace;
        if (an == null) return "Load a save first.";
        int before = Amount(e.Data);
        bool ok = an.AddFurniture(e.Data, n);
        try { an.AddToPalette(e.Data); } catch { }
        return ok ? $"{e.Name}: {before} -> {Amount(e.Data)} (in the Anispace furniture storage)" : $"The game refused {e.Name}.";
    }
}

/// Card packs: when a pack draws a card you already have, it is swapped for one you don't have
/// from the SAME pool (same pack, same rarity slot, same weights). Kickstarter pools are left alone.
public static class Cards
{
    public static int Swapped, Draws;
    static readonly HashSet<IntPtr> givenThisPack = new();
    static float lastDraw;
    static readonly System.Random rng = new();

    static bool Owned(GameCardData d)
    {
        if (d == null) return true;
        if (givenThisPack.Contains(d.Pointer)) return true;
        try { return Player.CardAlbum != null && Player.CardAlbum.HasCard(d); } catch { return true; }
    }

    static void NewPackCheck()
    {
        if (Time.unscaledTime - lastDraw > 2f) givenThisPack.Clear();
        lastDraw = Time.unscaledTime;
    }

    static GameCardData Pick(List<(GameCardData d, float w)> cands)
    {
        float tot = cands.Sum(c => Math.Max(0.0001f, c.w));
        double r = rng.NextDouble() * tot;
        foreach (var c in cands) { r -= Math.Max(0.0001f, c.w); if (r <= 0) return c.d; }
        return cands[cands.Count - 1].d;
    }

    public static void AfterPoolPick(CardPoolData pool, Il2CppSystem.Collections.Generic.List<GameCardData> cards, Il2CppSystem.Collections.Generic.List<float> weights, ref GameCardData result)
    {
        if (!Settings.NewCards || result == null) return;
        try
        {
            if (pool != null && pool.IsKickstarterPool) return;
            NewPackCheck(); Draws++;
            if (Owned(result))
            {
                var cands = new List<(GameCardData, float)>();
                for (int i = 0; cards != null && i < cards.Count; i++)
                {
                    var d = cards[i];
                    if (d == null || Owned(d)) continue;
                    float w = weights != null && i < weights.Count ? weights[i] : 1f;
                    if (w > 0) cands.Add((d, w));
                }
                if (cands.Count > 0) { result = Pick(cands); Swapped++; }
            }
            givenThisPack.Add(result.Pointer);
        }
        catch (Exception e) { Plugin.L.LogWarning("cards: " + e.Message); }
    }

    public static void AfterDropPick(CardPoolData pool, Il2CppSystem.Collections.Generic.List<CardPoolData.CardDropInfo> infos, ref GameCardData result)
    {
        if (!Settings.NewCards || result == null) return;
        try
        {
            if (pool != null && pool.IsKickstarterPool) return;
            NewPackCheck(); Draws++;
            if (Owned(result))
            {
                var db = GameCardDatabase.LoadFromAsset();
                var cands = new List<(GameCardData, float)>();
                for (int i = 0; infos != null && i < infos.Count; i++)
                {
                    var info = infos[i];
                    var guid = info?.Card?.CardGUID;
                    if (string.IsNullOrEmpty(guid) || info.Weight <= 0) continue;
                    var d = db?.GetDataByGUID(guid);
                    if (d == null || Owned(d)) continue;
                    cands.Add((d, info.Weight));
                }
                if (cands.Count > 0) { result = Pick(cands); Swapped++; }
            }
            givenThisPack.Add(result.Pointer);
        }
        catch (Exception e) { Plugin.L.LogWarning("cards: " + e.Message); }
    }

    public static (int have, int total) Count()
    {
        try
        {
            var db = GameCardDatabase.LoadFromAsset(); var al = Player.CardAlbum;
            int have = 0, tot = 0;
            foreach (var d in World.Each(db?.Collection)) { if (d == null) continue; tot++; if (al != null && al.HasCard(d)) have++; }
            return (have, tot);
        }
        catch { return (0, 0); }
    }
}
