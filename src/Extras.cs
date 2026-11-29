using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LumenTaleMenu;

/// Money: uses the game's own Player.ChangeMoney / SetMoney.
public static class Money
{
    public const int Max = 9_999_999;

    public static int Get() { try { return Player.GetMoney(); } catch { return 0; } }

    public static string Add(int delta)
    {
        int before = Get();
        int target = Math.Max(0, Math.Min(Max, before + delta));
        if (target == before) return $"Money is already at the maximum ({Names.Num(Max)}).";
        Player.ChangeMoney(target - before, true); // true = no game multipliers, exact amount
        return $"Money {Names.Num(before)} -> {Names.Num(Get())}";
    }
}

/// Healing: the game's own full heal (HP, status and move uses), like resting at a healing point.
public static class Heal
{
    public static string Party()
    {
        var p = Player.Party;
        if (p == null) return "Load a save first.";
        p.FullHeal();
        try { Player.Instance?.OnPartyUpdate?.Invoke(p); } catch { }
        return "Whole party fully healed.";
    }

    public static string One(Animon a)
    {
        if (a == null) return "";
        a.FullHeal();
        Team.Refresh(a);
        return $"{Names.Animon(a)} fully healed ({a.HP}/{a.MaxHP} HP).";
    }
}

/// Weather: only the weathers the CURRENT map can have (the map's own list), set with the game's WeatherController.
public static class WeatherCtl
{
    public static Weathers? Forced;
    static Weathers? before;
    static string forcedMap = "";

    public static MapController Map() { try { return PlayerController.Instance?.CurrentMap; } catch { return null; } }

    public static List<Weathers> Possible()
    {
        var res = new List<Weathers>();
        var pw = Map()?.PossibleWeathers;
        if (pw == null) return res;
        foreach (Weathers w in Enum.GetValues(typeof(Weathers)))
        {
            try { if (pw.TryGetValue(w, out var weight) && weight > 0) res.Add(w); } catch { }
        }
        return res;
    }

    public static Weathers Current() { try { return WeatherController.Instance?.CurrentWeather ?? Weathers.Clear; } catch { return Weathers.Clear; } }

    public static bool Indoors() { try { return WeatherController.Instance?.IsInsideOrAnispace ?? true; } catch { return true; } }

    public static string Set(Weathers w)
    {
        if (Indoors()) return "You are indoors or in the Anispace: no weather here.";
        if (!Possible().Contains(w)) return $"{Names.Weather(w)} never happens on this map.";
        if (Forced == null) before = Current();
        Forced = w; forcedMap = Map()?.MapGUID ?? "";
        WeatherController.ChangeWeather(w);
        return $"Weather: {Names.Weather(w)} (kept while you stay on this map).";
    }

    public static Weathers? Before => before;

    /// Weather button: the game's own weather (the one before your pick) hands control back to the game.
    public static string Pick(Weathers w)
    {
        if (Forced != null && before != null && w == before.Value) return Reset();
        if (Forced == null && w == Current()) return $"It is already {Names.Weather(w)} (the game's weather).";
        return Set(w);
    }

    public static string Reset()
    {
        var back = before ?? Weathers.Clear;
        Forced = null; forcedMap = ""; before = null;
        if (!Indoors()) WeatherController.ChangeWeather(back);
        return $"Weather back to the game's own ({Names.Weather(back)}).";
    }

    /// Called every second: keeps the chosen weather on the same map; leaving the map hands weather back to the game.
    public static void Apply()
    {
        if (Forced == null) return;
        var map = Map();
        if (map == null) return;
        if ((map.MapGUID ?? "") != forcedMap) { Forced = null; forcedMap = ""; before = null; return; }
        if (Indoors()) return;
        if (Current() != Forced.Value) WeatherController.ChangeWeather(Forced.Value);
    }
}

/// Time of day: moves the game clock (DaylightController.DayTime = live clock, GameState.DayTime = saved; hours 0-24) like sleeping does.
public static class Clock
{
    public static float Hour()
    {
        try { var dl = DaylightController.Instance; if (dl != null) return dl.DayTime; } catch { }
        try { return Player.GameStateInstance?.DayTime ?? 0; } catch { return 0; }
    }

    public static string Text()
    {
        float h = Hour(); int hh = (int)h, mm = (int)((h - hh) * 60);
        string phase = "";
        try
        {
            // phases overlap at the edges (10:00 morning+day, 21:00-22:00 evening+night): show the newer one
            if (DaylightController.IsNightTime(false)) phase = "night";
            else if (DaylightController.IsEveningTime()) phase = "evening";
            else if (DaylightController.IsDayTime(false)) phase = "day";
            else if (DaylightController.IsMorningTime()) phase = "morning";
            else phase = "before dawn";
        }
        catch { }
        return $"{hh:00}:{mm:00}" + (phase.Length > 0 ? " (" + phase + ")" : "");
    }

    public static string Set(float hour)
    {
        var gs = Player.GameStateInstance;
        var dl = DaylightController.Instance;
        if (gs == null || dl == null) return "Load a save first.";
        hour = ((hour % 24) + 24) % 24;
        dl.DayTime = hour;   // the live clock (shown next to the minimap)
        gs.DayTime = hour;   // the saved clock
        int mins = (int)Math.Round(hour * 60) % (24 * 60);
        return $"Clock set to {mins / 60:00}:{mins % 60:00}. The light changes in a few seconds.";
    }
}

/// Money and drop multipliers: the game's own multiplier events (Player.OnBeforeChangeMoney / OnBeforeEvaluateDrops),
/// the same ones the Money Boost and Drop Boost camp effects use. Spending money is never multiplied by the game's events.
public static class Rewards
{
    static IntPtr hookedPlayer;
    public static int MoneyHits, DropHits;

    /// Called every second: (re)subscribes when a save is loaded (new Player instance).
    public static void Apply()
    {
        var p = Player.Instance;
        if (p == null || p.Pointer == hookedPlayer) return;
        try
        {
            p.OnBeforeChangeMoney?.Add(1000, (Il2CppSystem.Action<MultiplierInfo>)(System.Action<MultiplierInfo>)OnMoney);
            p.OnBeforeEvaluateDrops?.Add(1000, (Il2CppSystem.Action<MultiplierInfo>)(System.Action<MultiplierInfo>)OnDrops);
            hookedPlayer = p.Pointer;
            Plugin.L.LogInfo("rewards: multiplier events hooked");
        }
        catch (Exception e) { Plugin.L.LogWarning("rewards: " + e.Message); hookedPlayer = p.Pointer; }
    }

    static void OnMoney(MultiplierInfo info)
    {
        if (info == null || Settings.MoneyMultiplier <= 1) return;
        info.Multiplier *= Settings.MoneyMultiplier; MoneyHits++;
    }

    static void OnDrops(MultiplierInfo info)
    {
        if (info == null || Settings.DropMultiplier <= 1) return;
        info.Multiplier *= Settings.DropMultiplier; DropHits++;
    }
}

/// Battle speed: speeds up the game clock only while a battle is on; never touches pauses or the game's own slow-motion.
public static class BattleSpeed
{
    static float applied = 1f;
    public static bool InBattle() { try { return GameMaster.Instance != null && GameMaster.Instance.IsInBattle; } catch { return false; } }

    /// Called every frame.
    public static void Apply()
    {
        bool battle = InBattle() && Settings.BattleSpeed > 1.001f;
        float ts = Time.timeScale;
        if (battle)
        {
            // only from normal speed (1) or our own value: a pause (0) or a game slow-motion is left alone
            if (Mathf.Abs(ts - 1f) < 0.001f || Mathf.Abs(ts - applied) < 0.001f)
            {
                applied = Settings.BattleSpeed;
                if (Mathf.Abs(ts - applied) > 0.001f) Time.timeScale = applied;
            }
        }
        else if (applied > 1.001f)
        {
            if (Mathf.Abs(ts - applied) < 0.001f) Time.timeScale = 1f;
            applied = 1f;
        }
    }
}

/// Instant Anispace training: data only (no hook: the game's DecreaseTime is too small to hook safely).
/// Brings the timer of each running training to its last second, so the game's own tick completes it normally.
public static class Training
{
    public static int Running, Completed;

    public static void Apply()
    {
        Running = 0;
        var an = Player.Anispace;
        if (an == null) return;
        foreach (var t in World.Each(an.FacilityDatas))
        {
            if (t == null) continue;
            try
            {
                if (t.HeldAnimon == null || t.Claimed || t.Timeleft <= 0) continue;
                Running++;
                if (!Settings.InstantTraining || t.Timeleft <= 1) continue;
                t.Timeleft = 1;
                Completed++;
            }
            catch { }
        }
    }
}
