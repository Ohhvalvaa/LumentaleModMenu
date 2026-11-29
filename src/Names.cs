using System;
using System.Linq;

namespace LumenTaleMenu;

public static class Names
{
    static readonly System.Text.RegularExpressions.Regex TestRx = new(
        @"(^|[^a-z])(test|tests|debug|dummy|placeholder|todo|unused|deprecated|missing|wip|dev|tmp|prova)([^a-z]|$)|^[\[#<_]|no translation|loc_|missing key",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static bool LooksLikeTest(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return true;
        return TestRx.IsMatch(s.Trim());
    }

    /// Numbers with dots between thousands (10.000).
    public static string Num(long n) => n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", ".");

    public static string Safe(Func<string> f)
    {
        try { return f() ?? ""; } catch { return ""; }
    }

    public static string Item(ItemData d)
    {
        if (d == null) return "";
        var n = Safe(() => d.LocalizedName);
        if (string.IsNullOrWhiteSpace(n)) n = Safe(() => d.GetName());
        if (string.IsNullOrWhiteSpace(n)) n = Safe(() => d.Name);
        return n;
    }

    public static string Form(FormData f)
    {
        if (f == null) return "";
        var sp = f.ParentData != null ? Safe(() => f.ParentData.LocalizedSpecies) : "";
        if (string.IsNullOrWhiteSpace(sp) && f.ParentData != null) sp = Safe(() => f.ParentData.Species);
        var fn = Safe(() => f.FormName);
        if (!string.IsNullOrWhiteSpace(fn) && !string.Equals(fn, sp, StringComparison.OrdinalIgnoreCase) && fn.IndexOf("Base Form", StringComparison.OrdinalIgnoreCase) < 0 && !fn.Equals("base", StringComparison.OrdinalIgnoreCase))
            return sp + " (" + fn + ")";
        return sp;
    }

    public static string Animon(Animon a)
    {
        if (a == null) return "";
        var nick = Safe(() => a.Nickname);
        var sp = a.FormData != null ? Form(a.FormData) : Safe(() => a.Species);
        if (!string.IsNullOrWhiteSpace(nick) && nick != sp && !sp.StartsWith(nick)) return nick + " [" + sp + "]";
        return sp;
    }

    public static string Skill(SkillData s)
    {
        if (s == null) return "";
        var n = Safe(() => s.GetLocalizedName());
        if (string.IsNullOrWhiteSpace(n)) n = Safe(() => s.GetName());
        if (string.IsNullOrWhiteSpace(n)) n = Safe(() => s.Name);
        return n;
    }

    public static readonly string[] Types = { "None", "Chakra", "Electric", "Aura", "Anomalous", "Geo", "Virus", "Ice", "Ancient", "Fire", "Demon", "Water", "Data", "Grass" };
    public static string Type(EleTypes t) { int i = (int)t; return i >= 0 && i < Types.Length ? Types[i] : t.ToString(); }

    public static readonly string[] Stats = { "HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed" };

    public static string Weather(Weathers w) => w switch
    {
        Weathers.Clear => "Clear", Weathers.HarshSun => "Harsh sun", Weathers.Rain => "Rain", Weathers.HeavyRain => "Heavy rain",
        Weathers.SandStorm => "Sandstorm", Weathers.Hail => "Hail", Weathers.Rainbow => "Rainbow", Weathers.Fog => "Fog",
        Weathers.Snow => "Snow", Weathers.AshesRain => "Ash rain", _ => w.ToString()
    };
}
