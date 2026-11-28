using System;
using System.Collections.Generic;
using System.Linq;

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
        if (target == before) return $"Money is already at the maximum ({Max:N0}).";
        Player.ChangeMoney(target - before, true); // true = no game multipliers, exact amount
        return $"Money {before:N0} -> {Get():N0}";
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
