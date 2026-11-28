using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace LumenTaleMenu;

[BepInPlugin("ohhvalvaa.lumentale.modmenu", "LumentaleModMenu", Version)]
public class Plugin : BasePlugin
{
    public const string Version = "1.2.0";
    internal static ManualLogSource L;
    internal static string Folder;

    public override void Load()
    {
        L = Log;
        Folder = Path.Combine(Paths.PluginPath, "LumentaleModMenu");
        Directory.CreateDirectory(Folder);
        Settings.Load();
        var h = new Harmony("ohhvalvaa.lumentale.menu");
        int n = Patches.Install(h);
        AddComponent<Menu>();
        L.LogInfo($"LumentaleModMenu {Version} ready (F9). Hooks: {n}");
    }
}

/// Settings saved in LumentaleModMenu\impostazioni.txt (the file name is kept from v1.0 so old settings still load).
public static class Settings
{
    public static bool SureCatch;
    public static int LostPercent;
    public static bool AutoScan = true;
    public static bool NoEncounters;
    public static bool AlwaysEscape;
    public static int ExpMultiplier = 1;
    static string F => Path.Combine(Plugin.Folder, "impostazioni.txt");

    public static void Load()
    {
        try
        {
            if (!File.Exists(F)) return;
            foreach (var line in File.ReadAllLines(F))
            {
                var p = line.Split('=');
                if (p.Length != 2) continue;
                var k = p[0].Trim(); var v = p[1].Trim();
                if (k == "cattura_sicura") SureCatch = v == "1";
                if (k == "lost_percento") int.TryParse(v, out LostPercent);
                if (k == "scansione_automatica") AutoScan = v == "1";
                if (k == "no_encounters") NoEncounters = v == "1";
                if (k == "always_escape") AlwaysEscape = v == "1";
                if (k == "exp_multiplier" && int.TryParse(v, out var m)) ExpMultiplier = Math.Max(1, Math.Min(10, m));
            }
        }
        catch (Exception e) { Plugin.L.LogWarning("settings: " + e.Message); }
    }

    public static void Save()
    {
        try
        {
            File.WriteAllLines(F, new[]
            {
                "cattura_sicura=" + (SureCatch ? 1 : 0), "lost_percento=" + LostPercent, "scansione_automatica=" + (AutoScan ? 1 : 0),
                "no_encounters=" + (NoEncounters ? 1 : 0), "always_escape=" + (AlwaysEscape ? 1 : 0), "exp_multiplier=" + ExpMultiplier,
            });
        }
        catch (Exception e) { Plugin.L.LogWarning("settings: " + e.Message); }
    }
}

/// Harmony hooks. Each one only changes a result the game already computes (catch rate, EXP gain, escape chance)
/// or skips the wild animon "chase / attack the player" behaviour.
public static class Patches
{
    public static int CatchHits, ExpHits, EscapeHits, EscapeEvents, EscapeCalls, BlockedContacts, BlockedChases;
    public static float LastEscapeChance = -1, LastExpBase = -1;
    public static readonly List<string> Installed = new();

    public static int Install(Harmony h)
    {
        int n = 0;
        n += Try(h, typeof(GameEventMaster), nameof(GameEventMaster.OnCatchrateCalculation), postfix: nameof(RatePostfix));
        n += Try(h, typeof(AnimonMath), "EvaluateCatchSuccess", postfix: nameof(SuccessPostfix));
        n += Try(h, typeof(TreyGameplayController), "EvaluateCatchSuccess", postfix: nameof(SuccessPostfix));
        n += Try(h, typeof(GameEventMaster), nameof(GameEventMaster.OnExpGainCalculation), postfix: nameof(ExpPostfix));
        n += Try(h, typeof(Battle), nameof(Battle.ProcessEscapeAction), prefix: nameof(EscapePrefix));
        n += Try(h, typeof(WildAnimonController), nameof(WildAnimonController.OnTriggerEnter), prefix: nameof(ContactPrefix));
        n += Try(h, typeof(BehaviorDesigner.Runtime.Tasks.SeekPlayer), "OnStart", prefix: nameof(SeekStartPrefix));
        n += Try(h, typeof(BehaviorDesigner.Runtime.Tasks.SeekPlayer), "OnUpdate", prefix: nameof(SeekUpdatePrefix));
        n += Try(h, typeof(BehaviorDesigner.Runtime.Tasks.AttackPlayer), "OnStart", prefix: nameof(AttackStartPrefix));
        return n;
    }

    static int Try(Harmony h, Type t, string method, string prefix = null, string postfix = null)
    {
        int n = 0;
        foreach (var m in AccessTools.GetDeclaredMethods(t).Where(x => x.Name == method))
        {
            try
            {
                h.Patch(m, prefix: prefix == null ? null : new HarmonyMethod(typeof(Patches), prefix), postfix: postfix == null ? null : new HarmonyMethod(typeof(Patches), postfix));
                Installed.Add(t.Name + "." + method);
                n++;
            }
            catch (Exception e) { Plugin.L.LogWarning($"hook {t.Name}.{method}: {e.Message}"); }
        }
        return n;
    }

    // ---------- catching ----------
    public static void RatePostfix(ref float __result)
    {
        if (!Settings.SureCatch) return;
        CatchHits++;
        if (__result < 100f) __result = 100f;
    }

    public static void SuccessPostfix(ref bool __result)
    {
        if (!Settings.SureCatch) return;
        CatchHits++;
        __result = true;
    }

    // ---------- battle ----------
    /// EXP multiplier: same place where the game applies its own EXP boosts (camp effects). The story level cap still applies.
    public static void ExpPostfix(ref float __result)
    {
        if (Settings.ExpMultiplier <= 1 || __result <= 0) return;
        LastExpBase = __result;
        ExpHits++;
        __result *= Settings.ExpMultiplier;
    }

    /// Always escape: the same way the game's "Way Out" ability does it (RunAwayInfo.Guaranteed in OnBeforeRunAwayAttempt),
    /// and only in battles where the game lets you run (Battle.CanRun); trainer battles are untouched.
    static readonly HashSet<IntPtr> escapeHooked = new();
    public static void EscapePrefix(Battle __instance)
    {
        EscapeCalls++;
        try
        {
            if (__instance == null || !__instance.CanRun) return;
            if (!escapeHooked.Add(__instance.Pointer)) return;
            if (escapeHooked.Count > 200) { escapeHooked.Clear(); escapeHooked.Add(__instance.Pointer); }
            __instance.OnBeforeRunAwayAttempt.Add(1000, (Il2CppSystem.Action<RunAwayInfo>)(System.Action<RunAwayInfo>)OnRunAway);
        }
        catch (Exception e) { Plugin.L.LogWarning("escape: " + e.Message); }
    }

    static void OnRunAway(RunAwayInfo info)
    {
        try
        {
            EscapeEvents++;
            LastEscapeChance = info.ChanceMultiplier;
            if (!Settings.AlwaysEscape || info.Guaranteed) return;
            if (info.Battle != null && !info.Battle.CanRun) return;
            info.Guaranteed = true;
            EscapeHits++;
        }
        catch { }
    }

    // ---------- wild encounters ----------
    static bool Blocking(WildAnimonController w)
    {
        if (!Settings.NoEncounters || w == null) return false;
        try { if (w.EventAnimon) return false; } catch { } // story / event animon always work
        return true;
    }

    /// Wild animon touching Trey: no battle. Holoken / Bilia hits still work (those are not the player's body).
    public static bool ContactPrefix(WildAnimonController __instance, Collider collision)
    {
        if (!Blocking(__instance)) return true;
        try
        {
            if (collision == null) return true;
            if (collision.GetComponentInParent<PlayerController>() == null) return true;
        }
        catch { return true; }
        BlockedContacts++;
        return false;
    }

    static void Calm(WildAnimonController c)
    {
        if (c == null) return;
        try { c.SeekingPlayer = false; } catch { }
        try { c.IsInRange = false; } catch { }
        try { c.Deaggro(false); } catch { }
    }

    public static bool SeekStartPrefix(BehaviorDesigner.Runtime.Tasks.SeekPlayer __instance)
    {
        if (__instance == null || !Blocking(__instance.controller)) return true;
        try { __instance.IsMoving = false; __instance.Stop(); } catch { }
        Calm(__instance.controller);
        BlockedChases++;
        return false;
    }

    public static bool SeekUpdatePrefix(BehaviorDesigner.Runtime.Tasks.SeekPlayer __instance, ref BehaviorDesigner.Runtime.Tasks.TaskStatus __result)
    {
        if (__instance == null || !Blocking(__instance.controller)) return true;
        try { __instance.IsMoving = false; __instance.Stop(); } catch { }
        Calm(__instance.controller);
        __result = BehaviorDesigner.Runtime.Tasks.TaskStatus.Failure;
        return false;
    }

    public static bool AttackStartPrefix(BehaviorDesigner.Runtime.Tasks.AttackPlayer __instance)
    {
        if (__instance == null || !Blocking(__instance.controller)) return true;
        Calm(__instance.controller);
        BlockedChases++;
        return false;
    }
}
