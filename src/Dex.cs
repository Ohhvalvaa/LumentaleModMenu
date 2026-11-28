using System;
using System.Collections.Generic;
using System.Linq;

namespace LumenTaleMenu;

/// AniWiki (dex): ordine del dex e scansione automatica degli animon che possiedi
/// (appena catturati o evoluti), con la stessa funzione di scansione del gioco.
public static class Dex
{
    static Dictionary<string, int> order;
    public static int Scanned;
    public static string Last = "";

    static string Guid(FormData f)
    {
        var g = Names.Safe(() => f._guid);
        if (string.IsNullOrEmpty(g)) g = Names.Safe(() => f.GUID.ToString());
        return (g ?? "").ToLowerInvariant();
    }

    /// Numero nel dex (1, 2, 3...) secondo l'elenco dell'AniWiki del gioco; 0 se sconosciuto.
    public static int Number(FormData f)
    {
        if (f == null) return 0;
        if (order == null || order.Count == 0) Build();
        if (order.TryGetValue(Guid(f), out var n)) return n;
        var sp = f.ParentData;
        if (sp != null && order.TryGetValue("sp:" + Names.Safe(() => sp._guid).ToLowerInvariant(), out n)) return n;
        return 0;
    }

    static void Build()
    {
        order = new Dictionary<string, int>();
        try
        {
            var lists = UnityEngine.Resources.FindObjectsOfTypeAll<AniWikiListData>();
            var list = lists?.Length > 0 ? lists.OrderByDescending(l => l.Species?.Count ?? 0).First() : null;
            if (list != null)
            {
                int i = 0;
                foreach (var sp in World.Each(list.Species)) { i++; if (sp != null) order["sp:" + Names.Safe(() => sp._guid).ToLowerInvariant()] = i; }
                if (order.Count > 0) return;
                i = 0;
                foreach (var f in World.Each(list.Forms)) { i++; if (f != null) order.TryAdd(Guid(f), i); }
                if (order.Count > 0) return;
            }
        }
        catch (Exception e) { Plugin.L.LogWarning("dex: " + e.Message); }
        try
        {
            var wiki = Player.PlayerState?.AniWikiInfo;
            int i = 0;
            foreach (var e in World.Each(wiki?.Entries)) { i++; if (e != null) order.TryAdd((e.AnimonFormGUID ?? "").ToLowerInvariant(), i); }
        }
        catch (Exception e) { Plugin.L.LogWarning("dex: " + e.Message); }
    }

    static readonly HashSet<(IntPtr, IntPtr)> tried = new();
    public static void Reset() { order = null; tried.Clear(); triedGuid.Clear(); }

    /// Scansiona gli animon posseduti (squadra e Anispace) che nel dex non sono ancora completi.
    public static void AutoScan()
    {
        var wiki = Player.PlayerState?.AniWikiInfo;
        if (wiki == null) return;
        var all = new List<Animon>(Team.Party());
        try { foreach (var a in World.Each(Player.Anispace?.GetAllAnimon())) if (a != null) all.Add(a); } catch { }
        try { foreach (var a in World.Each(Player.PlayerState.Anispace)) if (a != null && !all.Any(x => x.Pointer == a.Pointer)) all.Add(a); } catch { }
        foreach (var a in all)
        {
            var f = a.FormData; if (f == null) continue;
            if (!tried.Add((a.Pointer, f.Pointer))) continue; // una volta per animon e forma (anche dopo un'evoluzione)
            AniWikiEntry e = null;
            try { e = wiki.GetEntry(f); } catch { }
            if (e != null && e.Complete) continue;
            for (int k = 0; k < 6; k++)
            {
                wiki.Scan(a);
                try { e = wiki.GetEntry(f); } catch { e = null; }
                if (e == null || e.Complete) break;
            }
            Scanned++;
            Plugin.L.LogInfo($"dex: scansionato {Names.Animon(a)} -> {(e == null ? "?" : $"conoscenza {e.KnowledgeLevel}, completo {e.Complete}")}");
            Last = Names.Animon(a);
        }
        ScanCaughtEntries(wiki);
    }

    static readonly HashSet<string> triedGuid = new();

    /// Tutte le voci dell'AniWiki segnate come catturate (anche animon che non hai piu') vengono scansionate.
    static void ScanCaughtEntries(AniWikiInfo wiki)
    {
        var entries = new List<AniWikiEntry>();
        foreach (var e in World.Each(wiki.Entries)) if (e != null) entries.Add(e);
        foreach (var e in entries)
        {
            if (!(e.Caught || e.CaughtLost) || e.Complete) continue;
            var guid = e.AnimonFormGUID;
            if (string.IsNullOrEmpty(guid) || !triedGuid.Add(guid)) continue;
            for (int k = 0; k < 6 && !e.Complete; k++) wiki.Scan(guid, false); // senza reindirizzamento: tocca solo questa voce
            Scanned++;
            Last = Names.Safe(() => { var f = FormDatabase.LoadFromAsset()?.GetDataByGUID(guid); return f != null ? Names.Form(f) : guid; });
            Plugin.L.LogInfo($"dex: voce catturata scansionata {Last} -> conoscenza {e.KnowledgeLevel}, completo {e.Complete}");
        }
    }
}
