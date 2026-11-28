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

[BepInPlugin("ohhvalvaa.lumentale.modmenu", "LumentaleModMenu", "1.0.0")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource L;
    internal static string Folder;

    public override void Load()
    {
        L = Log;
        Folder = Path.Combine(Paths.PluginPath, "LumentaleModMenu");
        Directory.CreateDirectory(Folder);
        Settings.Load();
        var h = new Harmony("ohhvalvaa.lumentale.menu");
        int n = CatchPatches.Install(h);
        AddComponent<Menu>();
        L.LogInfo($"LumentaleModMenu 1.0.0 pronto (F9). Agganci cattura: {n}");
    }
}

/// Impostazioni salvate in LumenTaleMenu\impostazioni.txt
public static class Settings
{
    public static bool SureCatch;
    public static int LostPercent;
    public static bool AutoScan = true;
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
                if (p[0] == "cattura_sicura") SureCatch = p[1].Trim() == "1";
                if (p[0] == "lost_percento") int.TryParse(p[1], out LostPercent);
                if (p[0] == "scansione_automatica") AutoScan = p[1].Trim() == "1";
            }
        }
        catch (Exception e) { Plugin.L.LogWarning("impostazioni: " + e.Message); }
    }

    public static void Save()
    {
        try { File.WriteAllLines(F, new[] { "cattura_sicura=" + (SureCatch ? 1 : 0), "lost_percento=" + LostPercent, "scansione_automatica=" + (AutoScan ? 1 : 0) }); }
        catch (Exception e) { Plugin.L.LogWarning("impostazioni: " + e.Message); }
    }
}

/// Cattura sicura: usa lo stesso punto in cui il gioco applica i bonus di cattura (effetti del campo).
public static class CatchPatches
{
    public static int Hits;

    public static int Install(Harmony h)
    {
        int n = 0;
        n += Try(h, typeof(GameEventMaster), nameof(GameEventMaster.OnCatchrateCalculation), nameof(RatePostfix));
        n += Try(h, typeof(AnimonMath), "EvaluateCatchSuccess", nameof(SuccessPostfix));
        n += Try(h, typeof(TreyGameplayController), "EvaluateCatchSuccess", nameof(SuccessPostfix));
        return n;
    }

    static int Try(Harmony h, Type t, string method, string postfix)
    {
        int n = 0;
        foreach (var m in AccessTools.GetDeclaredMethods(t).Where(x => x.Name == method))
        {
            try
            {
                h.Patch(m, postfix: new HarmonyMethod(typeof(CatchPatches), postfix));
                n++;
            }
            catch (Exception e) { Plugin.L.LogWarning($"aggancio {t.Name}.{method}: {e.Message}"); }
        }
        return n;
    }

    public static void RatePostfix(ref float __result)
    {
        if (!Settings.SureCatch) return;
        Hits++;
        if (__result < 100f) __result = 100f;
    }

    public static void SuccessPostfix(ref bool __result)
    {
        if (!Settings.SureCatch) return;
        Hits++;
        __result = true;
    }
}
