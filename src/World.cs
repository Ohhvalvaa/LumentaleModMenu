using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace LumenTaleMenu;

/// Lost e comparsa dei selvatici: cambia solo i dati delle zone di comparsa caricate
/// (probabilita' Lost del gioco e tabella degli incontri), con il livello originale della zona.
public static class World
{
    class SingleBackup { public SingleEncounterAnimonData S; public float Lost; public FormData Form; public AnimonData Data; public FormGUIDReference Ref; }
    class AreaBackup
    {
        public SpawnArea Area;
        public List<SingleBackup> Singles = new();
        public int LostOdds = -1;
    }

    static readonly Dictionary<IntPtr, AreaBackup> Backups = new();
    public static FormData ForcedForm;
    public static string ForcedName = "";
    public static int AreasTouched;

    static AreaBackup Backup(SpawnArea a)
    {
        if (Backups.TryGetValue(a.Pointer, out var b)) return b;
        b = new AreaBackup { Area = a };
        var seen = new HashSet<IntPtr>();
        foreach (var enc in Each(a.m_Encounters))
            foreach (var s in Singles(enc))
                if (seen.Add(s.Pointer))
                    b.Singles.Add(new SingleBackup { S = s, Lost = s.IncreasedLostAnimonChance, Form = s._formData, Data = s._data, Ref = s.Animon });
        var lostArea = a.TryCast<SpawnAreaLost>();
        if (lostArea != null) b.LostOdds = lostArea.LostSpawnOdds;
        Backups[a.Pointer] = b;
        return b;
    }

    public static IEnumerable<T> Each<T>(Il2CppSystem.Collections.Generic.List<T> list)
    {
        if (list == null) yield break;
        for (int i = 0; i < list.Count; i++) yield return list[i];
    }

    static IEnumerable<SingleEncounterAnimonData> Singles(OverworldEncounterData e)
    {
        if (e == null) yield break;
        if (e.BaseEncounter != null) yield return e.BaseEncounter;
        foreach (var x in Each(e.ExtraEncounters)) if (x != null) yield return x;
    }

    /// Chiamata ogni ~1 s: applica le scelte alle zone caricate (anche dopo un cambio mappa).
    /// Cambia solo le voci degli incontri gia' presenti (forma e probabilita' Lost); il livello resta quello della zona.
    public static void Apply()
    {
        foreach (var k in Backups.Where(kv => kv.Value.Area == null || kv.Value.Area.WasCollected).Select(kv => kv.Key).ToList()) Backups.Remove(k);
        bool active = ForcedForm != null || Settings.LostPercent > 0;
        int touched = 0;
        foreach (var a in UnityEngine.Object.FindObjectsOfType<SpawnArea>())
        {
            if (a == null) continue;
            if (!active && !Backups.ContainsKey(a.Pointer)) continue;
            var b = Backup(a);
            foreach (var sb in b.Singles)
            {
                var s = sb.S;
                if (ForcedForm != null)
                {
                    if (s._formData == null || s._formData.Pointer != ForcedForm.Pointer)
                    {
                        s._formData = ForcedForm;
                        if (ForcedForm.ParentData != null) s._data = ForcedForm.ParentData;
                        s.Animon = ForcedForm;
                    }
                }
                else if (sb.Form == null ? s._formData != null : (s._formData == null || s._formData.Pointer != sb.Form.Pointer))
                {
                    s._formData = sb.Form; s._data = sb.Data; s.Animon = sb.Ref;
                }
                s.IncreasedLostAnimonChance = Settings.LostPercent > 0 ? Math.Min(100f, Math.Max(sb.Lost, Settings.LostPercent)) : sb.Lost;
            }
            var lostArea = a.TryCast<SpawnAreaLost>();
            if (lostArea != null && b.LostOdds >= 0)
                lostArea.LostSpawnOdds = Settings.LostPercent >= 100 ? 1 : b.LostOdds;
            if (!active) Backups.Remove(a.Pointer);
            touched++;
        }
        AreasTouched = touched;
    }

    /// The regional forms (north/south variants): the only forms that count as separate dex animon.
    public static readonly string[] Regional = { "Felicis", "Furor", "Mestus", "Horrens", "Sereum" };
    static bool IsRegional(FormData f) { var n = Names.Safe(() => f.FormName).Trim(); return Regional.Any(r => r.Equals(n, StringComparison.OrdinalIgnoreCase)); }

    /// The game's dex (AniWiki species list): one entry per species, using its first dex form,
    /// except species with regional forms, which get one entry per regional form.
    /// Ability/mode/colour forms (Veveso essences, Minube nebulas, Mestus Sunbathed...), boss forms and Eterjian stay out.
    public static List<FormData> Spawnable()
    {
        var res = new List<FormData>();
        var db = FormDatabase.LoadFromAsset();
        AniWikiListData list = null;
        try { var lists = UnityEngine.Resources.FindObjectsOfTypeAll<AniWikiListData>(); list = lists?.Length > 0 ? lists.OrderByDescending(l => l.Species?.Count ?? 0).First() : null; } catch { }
        if (list == null) return res;
        var dexForms = new List<FormData>();
        foreach (var f in Each(list.Forms)) if (f != null && f.ParentData != null) dexForms.Add(f);
        foreach (var sp in Each(list.Species))
        {
            if (sp == null) continue;
            var forms = dexForms.Where(f => f.ParentData.Pointer == sp.Pointer).ToList();
            if (forms.Count == 0 && db != null) foreach (var f in Each(db.Collection)) if (f != null && f.ParentData != null && f.ParentData.Pointer == sp.Pointer) forms.Add(f);
            var regional = forms.Where(IsRegional).ToList();
            if (regional.Count > 0) res.AddRange(regional);
            else if (forms.Count > 0) res.Add(forms.FirstOrDefault(f => { var n = Names.Safe(() => f.FormName); return n == "" || n.IndexOf("Base Form", StringComparison.OrdinalIgnoreCase) >= 0; }) ?? forms[0]);
        }
        res = res.Where(f => !string.IsNullOrWhiteSpace(Names.Form(f)) && !Names.LooksLikeTest(Names.Form(f))).GroupBy(f => f.Pointer).Select(g => g.First()).ToList();
        int species = res.Select(f => f.ParentData.Pointer).Distinct().Count();
        Plugin.L.LogInfo($"spawn list: {species} species, {res.Count} entries: " + string.Join(", ", res.Select(Names.Form)));
        return res;
    }
    /// Numero del dex (SpeciesID della specie); senza numero vanno in fondo.
    public static int Dex(FormData f) { int n = LumenTaleMenu.Dex.Number(f); return n > 0 ? n : 99999; }

    /// Selvatici gia' presenti: quanti sono Lost e quali specie (per controllo).
    public static string WildSummary()
    {
        try
        {
            var list = WildAnimonController.List;
            if (list == null) return "no wild animon";
            int n = 0, lost = 0;
            var count = new Dictionary<string, int>();
            for (int i = 0; i < list.Count; i++)
            {
                var w = list[i]; if (w == null || w.WasCollected || !w.gameObject.activeInHierarchy) continue;
                var d = w.Data; if (d == null) continue;
                n++; if (d.lost) lost++;
                var k = Names.Animon(d); count[k] = count.TryGetValue(k, out var c) ? c + 1 : 1;
            }
            return $"wild animon around: {n}, Lost: {lost}. " + string.Join(", ", count.OrderByDescending(kv => kv.Value).Take(5).Select(kv => kv.Key + " x" + kv.Value));
        }
        catch (Exception e) { return "wild animon: " + e.Message; }
    }
}
