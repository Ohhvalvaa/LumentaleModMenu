using System;
using System.Collections.Generic;
using System.Linq;

namespace LumenTaleMenu;

/// Trophies (achievements): uses the game's own AchievementManager, so the game saves them and sends them to Steam itself.
public static class Trophies
{
    public class Entry { public AchievementData Data; public string Name; public string Desc; }

    static List<AchievementData> all;

    static List<AchievementData> All()
    {
        if (all != null) return all;
        var res = new List<AchievementData>();
        var db = AchievementDatabase.LoadFromAsset();
        foreach (var d in World.Each(db?.Collection))
        {
            if (d == null) continue;
            bool listed = false; try { listed = d.CountForList; } catch { }
            if (!listed) continue; // cut from the game: not in the in-game list and not on Steam
            var n = Name(d);
            if (string.IsNullOrWhiteSpace(n) || Names.LooksLikeTest(n) || Names.LooksLikeTest(d.name)) continue;
            res.Add(d);
        }
        all = res.GroupBy(d => d.Pointer).Select(g => g.First()).ToList();
        return all;
    }

    static string Name(AchievementData d)
    {
        var n = Names.Safe(() => d.LocalizedName);
        if (string.IsNullOrWhiteSpace(n)) n = Names.Safe(() => d.Name);
        return n?.Trim() ?? "";
    }

    static string Desc(AchievementData d)
    {
        var s = Names.Safe(() => d.LocalizedDescription);
        if (string.IsNullOrWhiteSpace(s)) s = Names.Safe(() => d.Description);
        s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        int steps = 0; try { steps = d.Steps; } catch { }
        if (steps > 1)
        {
            int p = 0; try { p = AchievementManager.GetProgress(d); } catch { }
            s += $"  [progress {Math.Min(p, steps)}/{steps}]";
        }
        return s.Length == 0 ? "(the game gives no description)" : s;
    }

    static bool Done(AchievementData d) { try { return AchievementManager.IsCompleted(d); } catch { return false; } }

    /// Trophies not unlocked yet, in the game's order.
    public static List<Entry> Missing() => All().Where(d => !Done(d)).Select(d => new Entry { Data = d, Name = Name(d), Desc = Desc(d) }).ToList();

    public static (int done, int total) Count() { var a = All(); return (a.Count(Done), a.Count); }

    public static string Unlock(AchievementData d)
    {
        if (Done(d)) return Name(d) + ": already unlocked.";
        int steps = 1; try { steps = Math.Max(1, d.Steps); } catch { }
        try { AchievementManager.SetProgress(d, steps); } catch (Exception e) { Plugin.L.LogWarning("trophy progress: " + e.Message); }
        if (!Done(d))
        {
            try
            {
                var list = AchievementManager.Achievements;
                string guid = d.GUID.ToString();
                for (int i = 0; list != null && i < list.Count; i++)
                    if (list[i] != null && string.Equals(list[i].GUID, guid, StringComparison.OrdinalIgnoreCase)) { AchievementManager.CompleteAchievement(list[i]); break; }
            }
            catch (Exception e) { Plugin.L.LogWarning("trophy complete: " + e.Message); }
        }
        if (!Done(d)) return Name(d) + ": the game did not accept it.";
        try { AchievementManager.EarnOnSteam(d); } catch { }
        try { AchievementManager.CheckForPlatinum(); } catch { }
        try { SaveData.SaveAchievements(AchievementManager.Achievements); } catch (Exception e) { Plugin.L.LogWarning("trophy save: " + e.Message); }
        return Name(d) + ": unlocked (in the game and on Steam).";
    }
}
