using System;
using System.Collections.Generic;
using System.Linq;

namespace LumenTaleMenu;

/// Borsa: aggiunge/toglie solo oggetti normali (mai quelli importanti/di missione).
public static class Bag
{
    public class Entry { public ItemData Data; public string Name; public ItemType Type; public int Max; }

    public static List<Entry> Catalog;
    public static string CatalogInfo = "";

    public static bool Usable(ItemData d, out string why)
    {
        why = "";
        if (d == null) { why = "nullo"; return false; }
        if (d.Type == ItemType.IMPORTANT || d.Type == ItemType.MAXVALUE) { why = "importante"; return false; }
        var n = Names.Item(d);
        if (string.IsNullOrWhiteSpace(n)) { why = "senza nome"; return false; }
        if (Names.LooksLikeTest(n) || Names.LooksLikeTest(d.name)) { why = "test"; return false; }
        bool art = false;
        try { art = d.Icon != null || (d.ArtReference != null && d.ArtReference.RuntimeKeyIsValid()); } catch { }
        if (!art) { why = "senza immagine"; return false; }
        if (System.Text.RegularExpressions.Regex.IsMatch(n, @"^[A-Z0-9_]+$")) { why = "nome interno"; return false; }
        if (n.IndexOf("Kickstarter", StringComparison.OrdinalIgnoreCase) >= 0) { why = "solo sostenitori Kickstarter"; return false; }
        if (d.Price <= 0) { why = "premio di missione (prezzo 0)"; return false; }
        string desc = Names.Safe(() => d.GetDescription());
        if (d.Type != ItemType.FOOD && (string.IsNullOrWhiteSpace(desc) || Names.LooksLikeTest(desc))) { why = "senza descrizione (non usato)"; return false; }
        if (d.MaxStack <= 0) { why = "non accumulabile"; return false; }
        return true;
    }

    public static void LoadCatalog()
    {
        var res = new List<Entry>();
        int scartati = 0;
        var db = ItemDatabase.LoadFromAsset();
        foreach (var d in World.Each(db?.Collection))
        {
            if (!Usable(d, out _)) { scartati++; continue; }
            res.Add(new Entry { Data = d, Name = Names.Item(d), Type = d.Type, Max = d.MaxStack });
        }
        Catalog = res.GroupBy(e => e.Data.Pointer).Select(g => g.First()).OrderBy(e => e.Type).ThenBy(e => e.Name).ToList();
        CatalogInfo = $"{Catalog.Count} oggetti utilizzabili ({scartati} esclusi: importanti, di prova o senza dati)";
    }

    public static int Amount(ItemData d) { try { return Player.Inventory?.GetAmount(d) ?? 0; } catch { return 0; } }

    public static string Change(ItemData d, int delta)
    {
        var inv = Player.Inventory;
        if (inv == null) return "Carica prima la partita.";
        if (d.Type == ItemType.IMPORTANT) return "Gli oggetti importanti non si toccano.";
        int have = inv.GetAmount(d);
        if (delta > 0)
        {
            int room = Math.Max(0, d.MaxStack - have);
            int add = Math.Min(delta, room);
            if (add <= 0) return Names.Item(d) + ": gia' al massimo (" + d.MaxStack + ").";
            inv.AddItem(d, add);
        }
        else
        {
            int rem = Math.Min(-delta, have);
            if (rem <= 0) return Names.Item(d) + ": non ne hai.";
            inv.RemoveItem(d, rem);
        }
        return $"{Names.Item(d)}: {have} -> {inv.GetAmount(d)}";
    }

    /// Oggetti posseduti (anche quelli non utilizzabili, per poterli togliere), esclusi gli importanti.
    public static List<(ItemData d, int n)> Owned()
    {
        var res = new List<(ItemData, int)>();
        var inv = Player.Inventory;
        if (inv == null) return res;
        var seen = new HashSet<IntPtr>();
        for (int i = 0; i < inv.Count; i++)
        {
            var it = inv[i];
            var d = it?.Data;
            if (d == null || d.Type == ItemType.IMPORTANT || !seen.Add(d.Pointer)) continue;
            int n = inv.GetAmount(d);
            if (n > 0) res.Add((d, n));
        }
        return res.OrderBy(x => x.Item1.Type).ThenBy(x => Names.Item(x.Item1)).ToList();
    }
}

/// Squadra: tutto entro le regole della specie (dati del gioco).
public static class Team
{
    public static List<Animon> Party()
    {
        var res = new List<Animon>();
        var p = Player.Party;
        if (p == null) return res;
        for (int i = 0; i < p.Count; i++) if (p[i] != null) res.Add(p[i]);
        return res;
    }

    public static void Refresh(Animon a)
    {
        try { a.OnBeforeSerialize(); } catch { }
        try { Player.Instance?.OnPartyUpdate?.Invoke(Player.Party); } catch { }
    }

    /// Livelli: passa dall'esperienza del gioco (impara le mosse del livello, rispetta il limite della storia).
    public static string AddLevels(Animon a, int levels)
    {
        int start = a.Level, target = start + levels;
        for (int guard = 0; guard < levels * 3 + 5 && a.Level < target; guard++)
        {
            int before = a.Level;
            float need = a.GetExpForLevel(a.Level + 1) - a.ExpGained;
            int gain = (int)Math.Ceiling(Math.Max(1f, need));
            int capped = a.GetCappedExpGain(gain);
            if (capped <= 0) { Refresh(a); return $"Livello {start} -> {a.Level}: limite di livello della storia raggiunto."; }
            a.GainExp(capped);
            if (a.Level == before)
            {
                // il gioco potrebbe contare l'esperienza totale: riprova con il totale del livello
                int total = a.GetCappedExpGain((int)Math.Ceiling(a.GetExpForLevel(a.Level + 1)));
                if (total > 0) a.GainExp(total);
                if (a.Level == before) { Refresh(a); return $"Livello {start} -> {a.Level}: il gioco non concede altri livelli."; }
            }
        }
        Refresh(a);
        return $"Livello {start} -> {a.Level}";
    }

    // ---------- punti innati (StatRoll) ----------
    // Punti innati: il gioco tiene per ogni statistica un valore 0..(massimo-minimo della specie), in pratica 0-10.
    public static int RollMin(Animon a, int i) => 0;
    public static int RollMax(Animon a, int i)
    {
        var lo = a.FormData?.StatMinValues; var hi = a.FormData?.StatMaxValues;
        if (lo == null || hi == null || i >= lo.Length || i >= hi.Length) return 10;
        int r = hi[i] - lo[i]; return r > 0 ? r : 10;
    }
    public static int RollSum(Animon a) { var r = a.StatRoll; int s = 0; if (r != null) for (int i = 0; i < r.Length; i++) s += r[i]; return s; }

    public static string SetRoll(Animon a, int i, int value)
    {
        var r = a.StatRoll;
        if (r == null || i >= r.Length) return "Punti innati non leggibili.";
        int lo = RollMin(a, i), hi = RollMax(a, i);
        int v = Math.Max(lo, Math.Min(hi, value));
        if (v == r[i]) return $"{Names.Stats[i]}: gia' al limite permesso ({lo}-{hi}).";
        int old = r[i]; r[i] = v; a.StatRoll = r;
        Refresh(a);
        return $"{Names.Stats[i]} innato {old} -> {v} (limiti specie {lo}-{hi})";
    }

    /// Distribuisce il totale massimo della specie dando la priorita' alle statistiche scelte.
    public static string MaxRolls(Animon a)
    {
        var r = a.StatRoll; if (r == null) return "Punti innati non leggibili.";
        int n = Math.Min(6, r.Length);
        for (int i = 0; i < n; i++) r[i] = RollMax(a, i);
        a.StatRoll = r; Refresh(a);
        return $"Punti innati tutti al massimo della specie (totale {RollSum(a)}).";
    }

    // ---------- tipo nascosto ----------
    public static List<EleTypes> HiddenTypes(Animon a)
    {
        var res = new List<EleTypes>();
        foreach (var t in World.Each(a.FormData?.PossibleHiddenTypes)) if (!res.Contains(t)) res.Add(t);
        return res;
    }

    public static string SetHidden(Animon a, EleTypes t)
    {
        if (!HiddenTypes(a).Contains(t)) return "Questa specie non puo' avere quel tipo nascosto.";
        var old = a.HiddenType; a.HiddenType = t; Refresh(a);
        return $"Tipo nascosto {Names.Type(old)} -> {Names.Type(t)}";
    }

    // ---------- abilita' (Quirk) ----------
    public class QuirkChoice { public QuirkInfo Info; public string Name; public string Desc; public bool Hidden; public string TypeName; }

    public static List<QuirkChoice> Quirks(Animon a)
    {
        var res = new List<QuirkChoice>();
        foreach (var q in World.Each(a.FormData?.PossibleQuirks))
        {
            if (q?.Type == null) continue;
            var inst = Create(q);
            string name = inst != null ? Names.Safe(() => inst.RealName) : "";
            if (string.IsNullOrWhiteSpace(name) && inst != null) name = Names.Safe(() => inst.Name);
            if (string.IsNullOrWhiteSpace(name)) name = Names.Safe(() => q.Type.Name);
            res.Add(new QuirkChoice { Info = q, Name = name, Desc = inst != null ? Names.Safe(() => inst.RealDescription) : "", Hidden = q.IsHidden, TypeName = Names.Safe(() => q.Type.Name) });
        }
        return res;
    }

    public static string CurrentQuirkType(Animon a)
    {
        try { return a.Quirk == null ? "" : a.Quirk.GetIl2CppType().Name; } catch { return ""; }
    }

    static Quirk Create(QuirkInfo q)
    {
        try
        {
            var t = q.Type.SystemType;
            if (t == null) { q.Type.GetSystemType(); t = q.Type.SystemType; }
            if (t == null) return null;
            var o = Il2CppSystem.Activator.CreateInstance(t);
            return o?.TryCast<Quirk>();
        }
        catch (Exception e) { Plugin.L.LogWarning("abilita': " + e.Message); return null; }
    }

    public static string SetQuirk(Animon a, QuirkChoice c)
    {
        if (!Quirks(a).Any(x => x.TypeName == c.TypeName)) return "Questa specie non puo' avere quell'abilita'.";
        var q = Create(c.Info);
        if (q == null) return "Impossibile creare l'abilita'.";
        string old = Names.Safe(() => a.Quirk?.RealName);
        a.Quirk = q; Refresh(a);
        return $"Abilita' {old} -> {c.Name}";
    }

    // ---------- affetto e fortuna ----------
    public static string AddAffection(Animon a, int d)
    {
        int old = a.Affection; a.Affection = Math.Max(0, Math.Min(Limits.Affection, old + d)); Refresh(a);
        return $"Affetto {old} -> {a.Affection} (massimo {Limits.Affection})";
    }



    // ---------- mosse ----------
    public static List<SkillData> Known(Animon a)
    {
        var res = new List<SkillData>();
        void add(SkillSet s) { if (s == null) return; for (int i = 0; i < s.Count; i++) { var k = s[i]; if (k?.Data != null) res.Add(k.Data); } }
        add(a.Skills); add(a.SkillBench);
        return res;
    }

    /// Mosse che QUESTO animon puo' imparare adesso secondo il gioco (livello o compatibilita'), non ancora conosciute.
    public static List<SkillData> Learnable(Animon a)
    {
        var res = new List<SkillData>();
        var known = new HashSet<IntPtr>(Known(a).Select(s => s.Pointer));
        var pool = a.FormData?.GetFullSkillPool(true);
        foreach (var info in World.Each(pool?.Skills))
        {
            var sd = info?.Skill; if (sd == null || known.Contains(sd.Pointer)) continue;
            bool ok = false;
            foreach (var m in World.Each(info.LearnMethods)) { try { if (info.CanLearn(a, m.Method, false)) { ok = true; break; } } catch { } }
            if (!ok) continue;
            var n = Names.Skill(sd);
            if (string.IsNullOrWhiteSpace(n) || Names.LooksLikeTest(n)) continue;
            if (!res.Any(x => x.Pointer == sd.Pointer)) res.Add(sd);
        }
        return res.OrderBy(Names.Skill).ToList();
    }

    public static string Teach(Animon a, SkillData sd)
    {
        if (!Learnable(a).Any(x => x.Pointer == sd.Pointer)) return "Questa mossa non si puo' imparare ora.";
        var sk = new Skill(sd);
        bool ok = false;
        if (a.Skills != null && a.Skills.Count < a.Skills.Size) { a.Skills.Add(sk); ok = true; }
        else if (a.SkillBench != null) ok = a.SkillBench.AddSkill(sk);
        Refresh(a);
        return ok ? $"{Names.Animon(a)} ha imparato {Names.Skill(sd)}." : "Nessuno spazio per la mossa.";
    }
}

/// Limiti di affetto e fortuna: letti dal gioco se possibile, altrimenti valori prudenti.
public static class Limits
{
    public static int Affection = 100; // massimo mostrato dal gioco
}

