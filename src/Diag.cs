using System;
using System.IO;
using System.Linq;
using System.Text;

namespace LumenTaleMenu;

/// F10: writes LumentaleModMenu\diagnosi.txt (read only, changes nothing).
public static class Diag
{
    public static string Dump()
    {
        var sb = new StringBuilder();
        void S(string name, System.Action a) { sb.AppendLine("== " + name); try { a(); } catch (Exception e) { sb.AppendLine("ERRORE " + e); } }
        S("time-weather-money", () =>
        {
            var gs = Player.GameStateInstance;
            sb.AppendLine($"GameState.DayTime {gs?.DayTime} frozen {gs?.TimeScaleFrozen}");
            var dl = DaylightController.Instance;
            sb.AppendLine($"Daylight.DayTime {dl?.DayTime} manual {dl?.ManualClock} fixed {dl?.FixedTime} inside {dl?.IsInsideMap} anispace {dl?.InAnispace}");
            sb.AppendLine($"morning {DaylightController.IsMorningTime()} day {DaylightController.IsDayTime(false)} evening {DaylightController.IsEveningTime()} night {DaylightController.IsNightTime(false)} dayEnc {DaylightController.IsDayTime(true)} nightEnc {DaylightController.IsNightTime(true)}");
            var tc = TimeController.Instance;
            sb.AppendLine($"TimeController {tc?.Days}d {tc?.Hours}h {tc?.Minutes}m {tc?.Seconds}s scale {tc?.TimeScale} std {tc?.StandardTimeScale} elapsed {tc?.ElapsedTime}");
            var wc = WeatherController.Instance;
            sb.AppendLine($"weather {wc?.CurrentWeather} gm {GameMaster.Instance?.CurrentWeather} insideOrAnispace {wc?.IsInsideOrAnispace}");
            var map = PlayerController.Instance?.CurrentMap;
            sb.Append($"map {map?.name}: possible ");
            var pw = map?.PossibleWeathers;
            foreach (Weathers w in Enum.GetValues(typeof(Weathers))) { float v = 0; if (pw != null && pw.TryGetValue(w, out v)) sb.Append($"{w}={v} "); }
            sb.AppendLine();
            sb.AppendLine($"money {Player.GetMoney()} hooks {string.Join(",", Patches.Installed)} esc {Patches.LastEscapeChance} exp {Patches.LastExpBase}");
        });
        S("oggetti", () =>
        {
            foreach (var d in World.Each(ItemDatabase.LoadFromAsset()?.Collection))
            {
                bool ok = Bag.Usable(d, out var why);
                sb.AppendLine($"{(ok ? "SI" : "NO")}\t{why}\t{d?.Type}\t{Names.Item(d)}\t{d?.name}\tmax {d?.MaxStack}\tprezzo {d?.Price}\tposs {Bag.Amount(d)}");
            }
        });
        S("forme", () =>
        {
            foreach (var f in World.Each(FormDatabase.LoadFromAsset()?.Collection))
            {
                if (f == null) continue;
                bool forb = false; try { forb = f.IsForbiddenToSpawn(); } catch { }
                sb.AppendLine($"{Names.Form(f)}\t{f.name}\tmappe {f.SpawnMaps?.Count}\tvietato {forb}\tcatch {f.CatchRate}\tBST {f.MinBST}-{f.MaxBST}\tnascosti {string.Join(",", World.Each(f.PossibleHiddenTypes).Select(Names.Type))}\tquirk {f.PossibleQuirks?.Count}\tbaseAff {f.BaseAffection}\tlostLocked {f.ParentData?.LostLocked}");
            }
        });
        S("squadra", () =>
        {
            foreach (var a in Team.Party())
            {
                sb.AppendLine($"{Names.Animon(a)} Lv{a.Level} exp {a.ExpGained} next {a.GetExpForLevel(a.Level + 1)} aff {a.Affection} luck {a.Luck} pers {a.Personality} hidden {Names.Type(a.HiddenType)} quirk {Names.Safe(() => a.Quirk?.RealName)} ({Team.CurrentQuirkType(a)}) lost {a.lost}");
                var r = a.StatRoll; sb.AppendLine("  roll " + (r == null ? "-" : string.Join(",", Enumerable.Range(0, r.Length).Select(i => r[i]))) + "  min " + string.Join(",", Enumerable.Range(0, 6).Select(i => Team.RollMin(a, i))) + "  max " + string.Join(",", Enumerable.Range(0, 6).Select(i => Team.RollMax(a, i))));
                var b = a.StatBoost; sb.AppendLine("  boost " + (b == null ? "-" : string.Join(",", Enumerable.Range(0, b.Length).Select(i => b[i]))) + $" BP {a.AvailableBP}/{a.TotalBP}");
                sb.AppendLine("  quirks: " + string.Join(" | ", Team.Quirks(a).Select(q => q.Name + (q.Hidden ? "*" : "") + " [" + q.TypeName + "]")));
                sb.AppendLine("  mosse: " + string.Join(", ", Team.Known(a).Select(Names.Skill)));
                sb.AppendLine("  imparabili: " + string.Join(", ", Team.Learnable(a).Select(Names.Skill)));
            }
        });
        S("zone", () =>
        {
            foreach (var ar in UnityEngine.Object.FindObjectsOfType<SpawnArea>())
            {
                var lost = ar.TryCast<SpawnAreaLost>();
                sb.Append($"{ar.name} lostOdds {(lost != null ? lost.LostSpawnOdds.ToString() : "-")}: ");
                foreach (var e in World.Each(ar.m_Encounters))
                {
                    var s = e?.BaseEncounter; if (s == null) continue;
                    sb.Append($"{Names.Form(s.FormData)} Lv{s.Level.x}-{s.Level.y} ch {s.Chance} lost {s.IncreasedLostAnimonChance}; ");
                }
                sb.AppendLine();
            }
            sb.AppendLine(World.WildSummary());
        });
        S("aniwiki", () =>
        {
            var wiki = Player.PlayerState?.AniWikiInfo;
            var db = FormDatabase.LoadFromAsset();
            foreach (var e in World.Each(wiki?.Entries))
            {
                if (e == null) continue;
                var f = db?.GetDataByGUID(e.AnimonFormGUID);
                sb.AppendLine($"{e.AnimonFormGUID}	{(f != null ? Names.Form(f) : "?")}	visto {e.Seen}	catturato {e.Caught}	vistoLost {e.SeenLost}	catturatoLost {e.CaughtLost}	conoscenza {e.KnowledgeLevel}	completo {e.Complete}");
            }
        });
        S("dex-mancanti", () =>
        {
            var wiki = Player.PlayerState?.AniWikiInfo;
            var db = FormDatabase.LoadFromAsset();
            var byGuid = new System.Collections.Generic.Dictionary<string, AniWikiEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in World.Each(wiki?.Entries)) if (e != null && !string.IsNullOrEmpty(e.AnimonFormGUID)) byGuid[e.AnimonFormGUID] = e;
            int n = 0, caught = 0, seen = 0;
            AniWikiListData wl = null;
            try { var lists = UnityEngine.Resources.FindObjectsOfTypeAll<AniWikiListData>(); wl = lists?.Length > 0 ? lists.OrderByDescending(l => l.Forms?.Count ?? 0).First() : null; } catch { }
            foreach (var f in World.Each(wl?.Forms))
            {
                if (f == null) continue;
                var g = Names.Safe(() => f._guid);
                n++; byGuid.TryGetValue(g ?? "", out var e);
                bool c = e != null && (e.Caught || e.CaughtLost), v = e != null && (e.Seen || e.SeenLost || c);
                if (c) caught++; if (v) seen++;
                if (!c) sb.AppendLine($"MANCA\t{Names.Form(f)}\t{(v ? "visto" : "mai visto")}");
            }
            sb.AppendLine($"forme dex {n}, viste {seen}, catturate {caught}, GetCaughtAmount {Names.Safe(() => wiki.GetCaughtAmount().ToString())}, GetSeenAmount {Names.Safe(() => wiki.GetSeenAmount().ToString())}");
            var t = typeof(SpeciesCaughtCheckCondition);
            foreach (int k in new[] { 0, 1 })
            {
                var c = new SpeciesCaughtCheckCondition();
                var spProp = t.GetProperty("SpeciesCheck");
                spProp?.SetValue(c, spProp.PropertyType.IsEnum ? Enum.ToObject(spProp.PropertyType, k) : (object)k);
                string ev = "?";
                try { var m = t.GetMethods().FirstOrDefault(x => x.Name == "Evaluate"); ev = m?.Invoke(c, m.GetParameters().Select(p => (object)null).ToArray())?.ToString(); } catch (Exception e) { ev = "errore " + (e.InnerException?.Message ?? e.Message); }
                sb.AppendLine($"-- SpeciesCheck {k} ({spProp?.GetValue(c)}) -> Evaluate {ev}");
                foreach (var pr in t.GetProperties())
                {
                    if (pr.Name == "SpeciesCheck" || pr.GetIndexParameters().Length > 0) continue;
                    object v; try { v = pr.GetValue(c); } catch { continue; }
                    if (v == null) continue;
                    var cnt = v.GetType().GetProperty("Count"); var item = v.GetType().GetMethod("get_Item");
                    if (cnt == null || item == null) { sb.AppendLine($"   {pr.Name} = {v}"); continue; }
                    int count = (int)cnt.GetValue(v);
                    sb.AppendLine($"   {pr.Name}: {count} elementi ({v.GetType().Name})");
                    for (int i = 0; i < count; i++)
                    {
                        var it = item.Invoke(v, new object[] { i });
                        string label = it?.ToString() ?? "null", state = "";
                        var sid = it as string;
                        if (sid == null && it != null) { var gp = it.GetType().GetProperty("_guid"); if (gp != null) sid = gp.GetValue(it) as string; }
                        if (!string.IsNullOrEmpty(sid))
                        {
                            var forms = World.Each(db?.Collection).Where(f => f != null && f.ParentData != null && (Names.Safe(() => f.ParentData._guid).Equals(sid, StringComparison.OrdinalIgnoreCase) || Names.Safe(() => f._guid).Equals(sid, StringComparison.OrdinalIgnoreCase))).ToList();
                            if (forms.Count > 0) label = Names.Form(forms[0]);
                            bool any = forms.Any(f => byGuid.TryGetValue(Names.Safe(() => f._guid), out var e) && (e.Caught || e.CaughtLost));
                            state = any ? "catturato" : "MANCA";
                        }
                        sb.AppendLine($"   [{i}] {label}\t{state}\t{sid}");
                    }
                }
            }
        });
        var path = Path.Combine(Plugin.Folder, "diagnosi.txt");
        File.WriteAllText(path, sb.ToString());
        return "Diagnostics written (read only): " + path;
    }
}

