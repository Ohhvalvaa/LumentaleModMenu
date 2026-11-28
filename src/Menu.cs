using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace LumenTaleMenu;

public class Menu : MonoBehaviour
{
    public Menu(IntPtr p) : base(p) { }

    bool open;
    int tab;
    string status = "F9 opens and closes the menu.";
    float nextApply;

    string filter = "";
    List<(FormData f, string name, string label)> spawnList;
    int partyIndex;
    bool prevCursorVisible; CursorLockMode prevLock;

    // Tabs grouped by context: what you catch, the world around you, battles, your animon, your stuff.
    static readonly string[] Tabs = { "Catching & Dex", "World", "Battle", "Party", "Inventory", "Anispace" };
    int worldSub, teamSub, invSub;
    const float W = 980, H = 760;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F9)) Toggle();
        if (Input.GetKeyDown(KeyCode.F10)) status = Diag.Dump();
        if (open) { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; }
        if (open && searchFocus)
        {
            string s = Input.inputString ?? "";
            foreach (char c in s)
            {
                if (c == '\b') { if (filter.Length > 0) filter = filter.Substring(0, filter.Length - 1); }
                else if (c == '\n' || c == '\r') searchFocus = false;
                else if (!char.IsControl(c) && filter.Length < 30) filter += c;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) searchFocus = false;
            offset = 0;
        }
        if (!open) searchFocus = false;
        if (open) wheel += Input.mouseScrollDelta.y;
        try { BattleSpeed.Apply(); } catch { }
        if (Time.unscaledTime >= nextApply)
        {
            nextApply = Time.unscaledTime + 1f;
            if (open) BlockGame();
            try { World.Apply(); } catch (Exception e) { Plugin.L.LogWarning("spawn areas: " + e.Message); }
            try { WeatherCtl.Apply(); } catch (Exception e) { Plugin.L.LogWarning("weather: " + e.Message); }
            try { Rewards.Apply(); } catch (Exception e) { Plugin.L.LogWarning("rewards: " + e.Message); }
            try { if (InGame) Training.Apply(); } catch (Exception e) { Plugin.L.LogWarning("training: " + e.Message); }
            if (Settings.AutoScan && InGame && ++scanTick % 3 == 0) { try { Dex.AutoScan(); } catch (Exception e) { Plugin.L.LogWarning("dex: " + e.Message); } }
        }
    }

    void Toggle()
    {
        open = !open;
        if (open) { prevCursorVisible = Cursor.visible; prevLock = Cursor.lockState; BlockGame(); }
        else { Cursor.visible = prevCursorVisible; Cursor.lockState = prevLock; UnblockGame(); }
    }

    // While the menu is open the game's controls are paused (clicks don't throw the Holoken, keys don't move Trey).
    readonly List<UnityEngine.InputSystem.InputActionMap> disabledMaps = new();
    void BlockGame()
    {
        try
        {
            foreach (var pi in UnityEngine.Object.FindObjectsOfType<UnityEngine.InputSystem.PlayerInput>())
            {
                if (pi == null || pi.actions == null) continue;
                var maps = pi.actions.actionMaps;
                for (int i = 0; i < maps.Count; i++)
                {
                    var m = maps[i];
                    if (m != null && m.enabled) { m.Disable(); disabledMaps.Add(m); }
                }
            }
        }
        catch (Exception e) { Plugin.L.LogWarning("input block: " + e.Message); }
    }
    void UnblockGame()
    {
        foreach (var m in disabledMaps) { try { m?.Enable(); } catch { } }
        disabledMaps.Clear();
    }

    int scanTick;
    bool InGame => Player.Party != null && Player.Inventory != null;

    // ----- style -----
    GUIStyle box, title, label, small, head, button, sel, tabOn, tabOff;
    Texture2D bg, bgBtn, bgSel;
    void Styles()
    {
        if (box != null) return;
        bg = Tex(new Color(0.06f, 0.07f, 0.09f, 0.96f));
        bgBtn = Tex(new Color(0.18f, 0.2f, 0.24f, 1f));
        bgSel = Tex(new Color(0.85f, 0.85f, 0.85f, 1f));
        box = new GUIStyle(GUI.skin.box); box.normal.background = bg;
        title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold }; title.normal.textColor = Color.white;
        label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true }; label.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
        head = new GUIStyle(label) { fontSize = 17, fontStyle = FontStyle.Bold }; head.normal.textColor = Color.white;
        small = new GUIStyle(label) { fontSize = 13 }; small.normal.textColor = new Color(0.65f, 0.65f, 0.7f);
        button = new GUIStyle(GUI.skin.button) { fontSize = 15 }; button.normal.background = bgBtn; button.hover.background = bgSel; button.normal.textColor = Color.white; button.hover.textColor = Color.black;
        sel = new GUIStyle(button); sel.normal.background = bgSel; sel.normal.textColor = Color.black;
        tabOn = new GUIStyle(sel) { fontSize = 16, fontStyle = FontStyle.Bold };
        tabOff = new GUIStyle(button) { fontSize = 16 };
    }
    static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t; }

    bool Btn(Rect r, string s, bool selected = false) => GUI.Button(r, s, selected ? sel : button);
    bool Toggle(Rect r, string name, bool on) => Btn(r, name + (on ? ": ON" : ": off"), on);

    /// Row of sub-tabs; returns the selected index.
    int SubTabs(ref float y, Rect r, string[] names, int current)
    {
        float w = Math.Min(260, (r.width - 10) / names.Length);
        for (int i = 0; i < names.Length; i++)
            if (Btn(new Rect(r.x + i * (w + 8), y, w, 32), names[i], current == i)) { current = i; offset = 0; filter = ""; }
        y += 46;
        return current;
    }

    void OnGUI()
    {
        if (!open) return;
        Styles();
        float scale = Mathf.Max(1f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
        var area = new Rect(30, 30, W, H);
        GUI.Box(area, "", box);
        GUI.Label(new Rect(50, 40, 600, 30), "Lumentale Mod Menu", title);
        GUI.Label(new Rect(W - 300, 46, 300, 24), $"v{Plugin.Version} - F9 close - always within game rules", small);
        float tw = (W - 40) / Tabs.Length;
        for (int i = 0; i < Tabs.Length; i++)
            if (GUI.Button(new Rect(50 + i * tw, 80, tw - 8, 36), Tabs[i], tab == i ? tabOn : tabOff)) { tab = i; offset = 0; filter = ""; }
        var body = new Rect(50, 130, W - 40, H - 170);
        try
        {
            if (!InGame) GUI.Label(body, "Load a save to use the menu.", label);
            else switch (tab)
            {
                case 0: DrawCatch(body); break;
                case 1: DrawWorld(body); break;
                case 2: DrawBattle(body); break;
                case 3: DrawTeam(body); break;
                case 4: DrawInventory(body); break;
                case 5: DrawAnispace(body); break;
            }
        }
        catch (Exception e) { status = "Error: " + e.Message; Plugin.L.LogError(e); }
        GUI.Label(new Rect(50, H - 4, W - 40, 50), status, label);
        if (tab == 3 || tab == 4) GUI.Label(new Rect(50, H - 26, W - 40, 22), "Changes apply right away: save the game as usual to keep them.", small);
    }

    // ================= CATCHING & DEX =================
    void DrawCatch(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Catching", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 44), "Sure catch: every Bilia you throw catches the animon (in battle and in the overworld). Bilias are used up as usual.", label); y += 50;
        if (Toggle(new Rect(r.x, y, 300, 40), "Sure catch", Settings.SureCatch))
        { Settings.SureCatch = !Settings.SureCatch; Settings.Save(); status = Settings.SureCatch ? "Sure catch on." : "Sure catch off."; }
        GUI.Label(new Rect(r.x + 320, y + 10, 500, 26), $"Catches forced this session: {Patches.CatchHits}", small);
        y += 66;
        GUI.Label(new Rect(r.x, y, r.width, 26), "AniWiki (dex)", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 66), "Auto scan: animon you catch or evolve, the ones you already own (party and Anispace) and every entry marked as caught in the AniWiki are scanned with the game's own scan, to complete the dex.", label); y += 70;
        if (Toggle(new Rect(r.x, y, 300, 40), "Auto scan", Settings.AutoScan))
        { Settings.AutoScan = !Settings.AutoScan; Settings.Save(); status = Settings.AutoScan ? "Auto scan on." : "Auto scan off."; }
        y += 56;
        var wiki = Player.PlayerState?.AniWikiInfo;
        if (wiki != null) GUI.Label(new Rect(r.x, y, r.width, 30), $"Dex: seen {wiki.GetSeenAmount()}, caught {wiki.GetCaughtAmount()}, complete {wiki.GetCompleteAmount()}  -  scanned now: {Dex.Scanned}{(Dex.Last.Length > 0 ? " (last: " + Dex.Last + ")" : "")}", small);
        y += 40;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Card packs", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 44), "New cards: when a pack would give you a card you already have, you get one you don't have yet from the same pack and rarity slot. When that slot has nothing new left, duplicates come back as usual.", label); y += 50;
        if (Toggle(new Rect(r.x, y, 300, 40), "Always new cards", Settings.NewCards))
        { Settings.NewCards = !Settings.NewCards; Settings.Save(); status = Settings.NewCards ? "Packs give new cards first." : "Normal card packs."; }
        if (Time.unscaledTime > cardTime) { cardCount = Cards.Count(); cardTime = Time.unscaledTime + 3f; }
        GUI.Label(new Rect(r.x + 320, y + 10, 600, 26), $"Album: {cardCount.have}/{cardCount.total} cards  -  swapped for new ones this session: {Cards.Swapped}", small);
    }
    (int have, int total) cardCount; float cardTime;


    // ================= WORLD =================
    static readonly string[] WorldSubs = { "Exploration", "Time & weather", "Spawns & Lost" };
    void DrawWorld(Rect r)
    {
        float y = r.y;
        worldSub = SubTabs(ref y, r, WorldSubs, worldSub);
        var body = new Rect(r.x, y, r.width, r.yMax - y);
        if (worldSub == 0) DrawEncounters(body);
        else if (worldSub == 1) DrawTimeWeather(body);
        else DrawSpawn(body);
    }

    void DrawEncounters(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Walking speed", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Trey moves x{Settings.WalkSpeed:0.#} out of battle (other animon and people are not affected).", label); y += 30;
        float[] ws = { 1f, 1.5f, 2f, 3f };
        for (int i = 0; i < ws.Length; i++)
            if (Btn(new Rect(r.x + i * 110, y, 100, 34), "x" + ws[i].ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), Mathf.Abs(Settings.WalkSpeed - ws[i]) < 0.01f))
            { Settings.WalkSpeed = ws[i]; Settings.Save(); status = ws[i] <= 1f ? "Normal walking speed." : $"Walking speed x{ws[i]:0.#}."; }
        y += 52;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Wild encounters", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 66), "Wild encounters off: wild animon stop chasing and attacking Trey, and touching them does not start a battle. You can still start a battle yourself with the Holoken or a Bilia. Story and event animon always work.", label); y += 72;
        if (Btn(new Rect(r.x, y, 330, 40), Settings.NoEncounters ? "Wild encounters: OFF" : "Wild encounters: normal", Settings.NoEncounters))
        { Settings.NoEncounters = !Settings.NoEncounters; Settings.Save(); status = Settings.NoEncounters ? "Wild animon leave you alone." : "Wild encounters back to normal."; }
        GUI.Label(new Rect(r.x + 350, y + 10, 560, 26), $"Blocked this session: {Patches.BlockedContacts} contacts, {Patches.BlockedChases} chases", small);
        y += 60;
        if (Time.unscaledTime > wildTime) { wildText = World.WildSummary(); wildTime = Time.unscaledTime + 1f; }
        GUI.Label(new Rect(r.x, y, r.width, 24), wildText, small); y += 30;
        if (Btn(new Rect(r.x, y, 330, 34), "Respawn wild animon"))
        { int n = Respawn(); status = $"{n} wild animon removed: new ones appear in a few seconds."; }
    }

    // First minute of each phase, read from the game (DaylightController.IsMorningTime / IsDayTime / IsEveningTime / IsNightTime).
    static readonly (string name, float hour)[] Hours = { ("Morning 06:00", 6f), ("Day 10:00", 10f), ("Evening 18:01", 18f + 1f / 60f), ("Night 21:01", 21f + 1f / 60f) };
    List<Weathers> weatherCache; float weatherTime;
    void DrawTimeWeather(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Time of day", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 44), $"Clock: {Clock.Text()}. Moves the game clock like sleeping does; then time keeps running normally. Some animon only appear by day or by night.", label); y += 50;
        for (int i = 0; i < Hours.Length; i++)
            if (Btn(new Rect(r.x + i * 200, y, 192, 34), Hours[i].name)) status = Clock.Set(Hours[i].hour);
        y += 42;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Each button jumps to the first minute of that part of the day, when the map changes.", small);
        y += 46;

        GUI.Label(new Rect(r.x, y, r.width, 26), "Weather", head); y += 28;
        if (weatherCache == null || Time.unscaledTime > weatherTime) { weatherCache = WeatherCtl.Possible(); weatherTime = Time.unscaledTime + 1f; }
        string forced = WeatherCtl.Forced != null ? "chosen: " + Names.Weather(WeatherCtl.Forced.Value) : "the game's own";
        GUI.Label(new Rect(r.x, y, r.width, 44), $"Now: {Names.Weather(WeatherCtl.Current())} ({forced}). Only the weathers this map can really have are listed; the choice lasts until you leave the map.", label); y += 50;
        if (WeatherCtl.Indoors()) { GUI.Label(new Rect(r.x, y, r.width, 26), "You are indoors or in the Anispace: no weather here.", small); return; }
        if (weatherCache.Count == 0) GUI.Label(new Rect(r.x, y, r.width, 26), "This map has no weather list.", small);
        for (int i = 0; i < weatherCache.Count; i++)
        {
            var w = weatherCache[i];
            if (Btn(new Rect(r.x + (i % 5) * 180, y + (i / 5) * 40, 172, 34), Names.Weather(w), WeatherCtl.Forced == w)) status = WeatherCtl.Set(w);
        }
        y += ((weatherCache.Count + 4) / 5) * 40 + 6;
        if (WeatherCtl.Forced != null && Btn(new Rect(r.x, y, 260, 34), "Back to the game's weather")) status = WeatherCtl.Reset();
    }

    void DrawSpawn(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Lost chance for wild animon: {Settings.LostPercent}%  (0 = the game's normal chance, saved)", label); y += 30;
        int[] steps = { 0, 5, 10, 25, 50, 100 };
        for (int i = 0; i < steps.Length; i++)
            if (Btn(new Rect(r.x + i * 110, y, 100, 34), steps[i] + "%", Settings.LostPercent == steps[i])) { Settings.LostPercent = steps[i]; Settings.Save(); World.Apply(); status = $"Lost at {steps[i]}% for the next wild animon."; }
        y += 44;
        if (Btn(new Rect(r.x, y, 330, 34), "Respawn wild animon"))
        { int n = Respawn(); status = $"{n} wild animon removed: they come back with the new rules in a few seconds."; }
        GUI.Label(new Rect(r.x + 345, y + 2, r.width - 345, 34), "Choices apply to animon that spawn from now on: this button refreshes the ones already around.", small);
        y += 46;

        GUI.Label(new Rect(r.x, y, r.width, 26), "Animon to spawn, in dex order (only ones found in the wild; zone level; resets on restart):", label); y += 28;
        GUI.Label(new Rect(r.x, y, 600, 26), World.ForcedForm != null ? "Active: " + World.ForcedName + $"  (areas: {World.AreasTouched})" : "Normal game spawns", small);
        if (World.ForcedForm != null && Btn(new Rect(r.x + 620, y - 4, 250, 32), "Back to normal spawns"))
        { World.ForcedForm = null; World.ForcedName = ""; World.Apply(); status = "Normal spawns."; }
        y += 32;
        GUI.Label(new Rect(r.x, y, 60, 28), "Search:", label);
        SearchBox(new Rect(r.x + 65, y, 300, 28));
        y += 36;
        if (spawnList == null)
            spawnList = World.Spawnable().Select(f => { int d = World.Dex(f); var n = Names.Form(f); return (f, n, (d < 99999 ? "#" + d.ToString("000") : "#---") + "   " + n); }).ToList();
        var list = spawnList.Where(x => filter.Length == 0 || x.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        var view = new Rect(r.x, y, r.width, r.yMax - y - 10);
        var (first, last) = Page(view, list.Count, 36);
        for (int i = first; i < last; i++)
        {
            var (f, fname, flabel) = list[i];
            var rr = new Rect(view.x, view.y + (i - first) * 36, view.width - 40, 32);
            if (Btn(rr, flabel, World.ForcedForm != null && World.ForcedForm.Pointer == f.Pointer))
            { World.ForcedForm = f; World.ForcedName = fname; World.Apply(); status = fname + ": will spawn in the loaded areas (use 'Respawn wild animon')."; }
        }
    }

    // ================= BATTLE =================
    void DrawBattle(Rect r)
    {
        float y = r.y;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Escape", head); y += 26;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Running away always works, only in battles where the game lets you run (wild battles).", label); y += 28;
        if (Toggle(new Rect(r.x, y, 300, 34), "Always escape", Settings.AlwaysEscape))
        { Settings.AlwaysEscape = !Settings.AlwaysEscape; Settings.Save(); status = Settings.AlwaysEscape ? "Escape always works." : "Escape back to normal."; }
        GUI.Label(new Rect(r.x + 320, y + 8, 560, 26), $"Escape attempts this session: {Patches.EscapeCalls}, made sure by the mod: {Patches.EscapeHits}", small);
        y += 50;

        GUI.Label(new Rect(r.x, y, r.width, 26), "Battle speed", head); y += 26;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"x{Settings.BattleSpeed.ToString("0.#", inv)}: speeds up animations and turns, only while a battle is on.", label);
        GUI.Label(new Rect(r.x + 600, y + 30, 300, 24), $"game speed now: x{Time.timeScale.ToString("0.##", inv)}", small); y += 28;
        float[] bs = { 1f, 1.5f, 2f, 3f };
        for (int i = 0; i < bs.Length; i++)
            if (Btn(new Rect(r.x + i * 110, y, 100, 32), "x" + bs[i].ToString("0.#", inv), Mathf.Abs(Settings.BattleSpeed - bs[i]) < 0.01f))
            { Settings.BattleSpeed = bs[i]; Settings.Save(); status = bs[i] <= 1f ? "Normal battle speed." : $"Battle speed x{bs[i].ToString("0.#", inv)}."; }
        y += 48;

        GUI.Label(new Rect(r.x, y, r.width, 26), "Experience", head); y += 26;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"EXP x{Settings.ExpMultiplier}, like the game's own EXP boosts; the story level cap still applies.", label); y += 28;
        int[] mult = { 1, 2, 3, 5, 10 };
        for (int i = 0; i < mult.Length; i++)
            if (Btn(new Rect(r.x + i * 110, y, 100, 32), "x" + mult[i], Settings.ExpMultiplier == mult[i])) { Settings.ExpMultiplier = mult[i]; Settings.Save(); status = mult[i] == 1 ? "Normal EXP." : $"EXP x{mult[i]}."; }
        GUI.Label(new Rect(r.x + 570, y + 8, 330, 24), $"EXP gains multiplied: {Patches.ExpHits}", small);
        y += 48;

        GUI.Label(new Rect(r.x, y, r.width, 26), "Rewards", head); y += 26;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Same as the game's Money Boost and Drop Boost camp effects. Spending money is never multiplied.", label); y += 28;
        GUI.Label(new Rect(r.x, y + 6, 120, 26), $"Money x{Settings.MoneyMultiplier}", label);
        int[] mm = { 1, 2, 3, 5, 10 };
        for (int i = 0; i < mm.Length; i++)
            if (Btn(new Rect(r.x + 130 + i * 90, y, 82, 32), "x" + mm[i], Settings.MoneyMultiplier == mm[i])) { Settings.MoneyMultiplier = mm[i]; Settings.Save(); status = $"Money earned x{mm[i]}."; }
        GUI.Label(new Rect(r.x + 600, y + 8, 300, 24), $"multiplied: {Rewards.MoneyHits}", small);
        y += 40;
        GUI.Label(new Rect(r.x, y + 6, 120, 26), $"Drops x{Settings.DropMultiplier}", label);
        int[] dm = { 1, 2, 3, 5 };
        for (int i = 0; i < dm.Length; i++)
            if (Btn(new Rect(r.x + 130 + i * 90, y, 82, 32), "x" + dm[i], Settings.DropMultiplier == dm[i])) { Settings.DropMultiplier = dm[i]; Settings.Save(); status = $"Item drops x{dm[i]}."; }
        GUI.Label(new Rect(r.x + 600, y + 8, 300, 24), $"multiplied: {Rewards.DropHits}", small);
    }

    // ================= ANISPACE & CRAFTING =================
    (int known, int total) recipeCount; float recipeTime;
    void DrawAnispace(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Anispace training", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 44), "Instant training: every training in the Anispace finishes right away. The game completes it with its own timer, so the animon gets exactly the normal training result.", label); y += 50;
        if (Toggle(new Rect(r.x, y, 300, 40), "Instant training", Settings.InstantTraining))
        { Settings.InstantTraining = !Settings.InstantTraining; Settings.Save(); status = Settings.InstantTraining ? "Trainings finish right away." : "Normal training time."; }
        GUI.Label(new Rect(r.x + 320, y + 10, 560, 26), $"Trainings running now: {Training.Running}, sped up this session: {Training.Completed}", small);
        y += 70;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Crafting", head); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 44), "Crafting in LumenTale is already instant, but some projects can fail. Sure crafting: every project succeeds, materials are used as usual. Unlock all recipes: learns every recipe and design of the game.", label); y += 50;
        if (Toggle(new Rect(r.x, y, 300, 40), "Sure crafting", Settings.SureCraft))
        { Settings.SureCraft = !Settings.SureCraft; Settings.Save(); status = Settings.SureCraft ? "Crafting always succeeds." : "Normal crafting success rate."; }
        if (Time.unscaledTime > recipeTime) { recipeCount = Recipes.Count(); recipeTime = Time.unscaledTime + 3f; }
        if (Btn(new Rect(r.x, y + 56, 300, 40), "Unlock all recipes")) { status = Recipes.UnlockAll(); recipeTime = 0; }
        GUI.Label(new Rect(r.x + 320, y + 66, 560, 26), $"Recipes and designs known: {recipeCount.known}/{recipeCount.total} (only real game projects)", small);
        GUI.Label(new Rect(r.x + 320, y + 10, 560, 26), $"Crafts made sure this session: {Patches.CraftHits}" + (Patches.LastCraftRate >= 0 ? $" (last normal rate {Patches.LastCraftRate:0.##})" : ""), small);
    }

    // ----- paged list (Unity's scroll views are stripped from the game) -----
    int offset; float wheel; bool dragging;
    (int first, int last) Page(Rect view, int rows, float rowH)
    {
        int visible = Math.Max(1, (int)(view.height / rowH));
        int maxOff = Math.Max(0, rows - visible);
        if (Event.current.type == EventType.Repaint && wheel != 0) { offset -= (int)Math.Round(wheel) * 3; wheel = 0; }
        offset = Mathf.Clamp(offset, 0, maxOff);
        if (maxOff > 0)
        {
            // scroll bar: mouse wheel, or click/drag on the bar
            var track = new Rect(view.xMax - 26, view.y, 22, visible * rowH - 4);
            GUI.Box(track, "", button);
            float thumbH = Mathf.Max(30, track.height * visible / rows);
            float thumbY = track.y + (track.height - thumbH) * offset / maxOff;
            GUI.Box(new Rect(track.x + 2, thumbY, track.width - 4, thumbH), "", sel);
            var ev = Event.current;
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && (dragging || track.Contains(ev.mousePosition)))
            {
                dragging = ev.type == EventType.MouseDrag || track.Contains(ev.mousePosition);
                float t = Mathf.Clamp01((ev.mousePosition.y - track.y - thumbH / 2) / Math.Max(1, track.height - thumbH));
                offset = Mathf.RoundToInt(t * maxOff);
                ev.Use();
            }
            if (ev.type == EventType.MouseUp) dragging = false;
        }
        return (offset, Math.Min(rows, offset + visible));
    }

    string wildText = ""; float wildTime;
    int Respawn()
    {
        int n = 0;
        var list = WildAnimonController.List;
        if (list == null) return 0;
        var copy = new List<WildAnimonController>();
        for (int i = 0; i < list.Count; i++) if (list[i] != null) copy.Add(list[i]);
        foreach (var w in copy)
        {
            try { if (w.EventAnimon || w.IsDefeated) continue; w.Disappear(0.3f); n++; } catch { }
        }
        return n;
    }

    // ================= INVENTORY =================
    static readonly string[] InvSubs = { "Money", "Items you have", "Add items", "Furniture" };
    List<(ItemData d, int n, string name)> bagRows; string bagKey; float bagTime;
    void DrawInventory(Rect r)
    {
        float y = r.y;
        int before = invSub;
        invSub = SubTabs(ref y, r, InvSubs, invSub);
        if (invSub == 2 && before != 2 && Bag.Catalog == null) Bag.LoadCatalog();
        var body = new Rect(r.x, y, r.width, r.yMax - y);
        if (invSub == 3 && Furniture.Catalog == null) Furniture.Load();
        if (invSub == 0) DrawMoney(body); else if (invSub == 3) DrawFurniture(body); else DrawBag(body, invSub == 1 ? 0 : 1);
    }

    void DrawFurniture(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y + 2, 70, 28), "Search:", label);
        SearchBox(new Rect(r.x + 70, y, 270, 28));
        y += 36;
        GUI.Label(new Rect(r.x, y, r.width, 24), "Real game furniture, added to the Anispace furniture storage (as if you bought it). Same name = colour/style variants. " + Furniture.Info, small);
        y += 28;
        var rows = Furniture.Catalog.Where(e => filter.Length == 0 || e.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        var view = new Rect(r.x, y, r.width, r.yMax - y - 10);
        var (first, last) = Page(view, rows.Count, 36);
        for (int i = first; i < last; i++)
        {
            var e = rows[i];
            float yy = view.y + (i - first) * 36;
            GUI.Label(new Rect(view.x, yy + 5, 440, 28), e.Name, label);
            if (e.Variant.Length > 0) GUI.Label(new Rect(view.x + 230, yy + 8, 220, 24), e.Variant, small);
            if (Time.frameCount % 30 == 0 || !furnAmount.ContainsKey(e.Data.Pointer)) furnAmount[e.Data.Pointer] = Furniture.Amount(e.Data);
            GUI.Label(new Rect(view.x + 450, yy + 7, 90, 28), $"x{furnAmount[e.Data.Pointer]}", small);
            float x = view.x + 540;
            if (Btn(new Rect(x, yy, 55, 30), "+1")) { status = Furniture.Add(e, 1); furnAmount.Remove(e.Data.Pointer); }
            if (Btn(new Rect(x + 60, yy, 60, 30), "+5")) { status = Furniture.Add(e, 5); furnAmount.Remove(e.Data.Pointer); }
        }
    }
    readonly Dictionary<IntPtr, int> furnAmount = new();

    void DrawMoney(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 30), $"Money: {Money.Get():N0}", title); y += 40;
        GUI.Label(new Rect(r.x, y, r.width, 44), $"Uses the game's own money functions. Maximum {Money.Max:N0}.", label); y += 50;
        int[] add = { 10_000, 50_000, 100_000 };
        for (int i = 0; i < add.Length; i++)
            if (Btn(new Rect(r.x + i * 170, y, 160, 36), "+" + add[i].ToString("N0"))) status = Money.Add(add[i]);
    }

    void DrawBag(Rect r, int bagMode)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y + 2, 70, 28), "Search:", label);
        SearchBox(new Rect(r.x + 70, y, 270, 28));
        y += 36;
        GUI.Label(new Rect(r.x, y, r.width, 24), bagMode == 0 ? "Remove extra items here (-1 or Remove all). Key/quest items are not listed, so quests never break." : "Only real game items, up to the bag maximum. " + Bag.CatalogInfo, small);
        y += 28;
        string key = bagMode + "|" + filter;
        if (bagRows == null || bagKey != key || Time.unscaledTime > bagTime)
        {
            var all = bagMode == 0 ? Bag.Owned() : Bag.Catalog.Select(e => (e.Data, Bag.Amount(e.Data))).ToList();
            bagRows = all.Select(x => (x.Item1, x.Item2, Names.Item(x.Item1))).Where(x => filter.Length == 0 || x.Item3.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            bagKey = key; bagTime = Time.unscaledTime + 2f;
        }
        var rows = bagRows;
        var view = new Rect(r.x, y, r.width, r.yMax - y - 10);
        var (first, last) = Page(view, rows.Count, 36);
        for (int i = first; i < last; i++)
        {
            var (d, n, name) = rows[i];
            float yy = view.y + (i - first) * 36;
            float x0 = view.x;
            GUI.Label(new Rect(x0, yy + 5, 400, 28), name, label);
            GUI.Label(new Rect(x0 + 400, yy + 7, 120, 28), $"x{n} / {d.MaxStack}", small);
            float x = x0 + 510;
            if (Btn(new Rect(x - 20, yy, 55, 30), "-1")) { status = Bag.Change(d, -1); bagRows = null; }
            if (Btn(new Rect(x + 40, yy, 55, 30), "+1")) { status = Bag.Change(d, 1); bagRows = null; }
            if (Btn(new Rect(x + 100, yy, 60, 30), "+10")) { status = Bag.Change(d, 10); bagRows = null; }
            if (Btn(new Rect(x + 165, yy, 60, 30), "Max")) { status = Bag.Change(d, d.MaxStack); bagRows = null; }
            if (n > 0 && Btn(new Rect(x + 240, yy, 100, 30), "Remove all")) { status = Bag.Change(d, -n); bagRows = null; }
        }
    }

    // ================= PARTY =================
    static readonly string[] TeamSubs = { "Level & stats", "Ability & hidden type", "Moves" };
    void DrawTeam(Rect r)
    {
        var party = Team.Party();
        if (party.Count == 0) { GUI.Label(r, "Party is empty.", label); return; }
        partyIndex = Mathf.Clamp(partyIndex, 0, party.Count - 1);
        float y = r.y;
        if (Btn(new Rect(r.x, y, 260, 32), "Heal whole party")) status = Heal.Party();
        GUI.Label(new Rect(r.x + 275, y + 6, 600, 26), "The game's own full heal: HP, status and move uses.", small);
        y += 42;
        float bw = (r.width - 10) / Math.Max(party.Count, 1);
        for (int i = 0; i < party.Count; i++)
            if (Btn(new Rect(r.x + i * bw, y, bw - 6, 34), Short(Names.Animon(party[i]), 18) + " Lv." + party[i].Level, partyIndex == i)) { partyIndex = i; offset = 0; }
        y += 44;
        var a = party[partyIndex];
        teamSub = SubTabs(ref y, r, TeamSubs, teamSub);
        y -= 4;
        var body = new Rect(r.x, y, r.width, r.yMax - y);
        if (teamSub == 0) DrawStats(a, body);
        else if (teamSub == 1) DrawQuirk(a, body);
        else DrawSkills(a, body);
    }

    void DrawStats(Animon a, Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, 700, 26), $"{Names.Animon(a)} - Level {a.Level} - HP {a.HP}/{a.MaxHP} - Hidden type {Names.Type(a.HiddenType)}", label);
        if (Btn(new Rect(r.x + 720, y - 2, 170, 30), "Heal this one")) status = Heal.One(a);
        y += 34;
        GUI.Label(new Rect(r.x, y, 120, 30), "Levels:", label);
        if (Btn(new Rect(r.x + 120, y, 80, 30), "+1")) status = Team.AddLevels(a, 1);
        if (Btn(new Rect(r.x + 205, y, 80, 30), "+5")) status = Team.AddLevels(a, 5);
        if (Btn(new Rect(r.x + 290, y, 80, 30), "+10")) status = Team.AddLevels(a, 10);
        GUI.Label(new Rect(r.x + 390, y + 4, 500, 26), "(through the game's EXP: learns the level-up moves)", small);
        y += 40;
        GUI.Label(new Rect(r.x, y, 140, 30), $"Affection {a.Affection}", label);
        if (Btn(new Rect(r.x + 160, y, 60, 30), "-10")) status = Team.AddAffection(a, -10);
        if (Btn(new Rect(r.x + 225, y, 60, 30), "+10")) status = Team.AddAffection(a, 10);
        if (Btn(new Rect(r.x + 290, y, 60, 30), "Max")) status = Team.AddAffection(a, 9999);
        GUI.Label(new Rect(r.x + 400, y, 500, 30), $"Luck {a.Luck}  (fixed by the game: not editable)", small);
        y += 40;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Innate points (0 to the species maximum) - total {Team.RollSum(a)}", label); y += 30;
        var roll = a.StatRoll;
        int[] cur = { a.MaxHP, a.Attack, a.Defense, a.SpecialAttack, a.SpecialDefense, a.Speed };
        for (int i = 0; i < 6 && roll != null && i < roll.Length; i++)
        {
            GUI.Label(new Rect(r.x, y + 3, 120, 28), Names.Stats[i], label);
            GUI.Label(new Rect(r.x + 120, y + 3, 230, 28), $"innate {roll[i]} / {Team.RollMax(a, i)}", small);
            GUI.Label(new Rect(r.x + 350, y + 3, 120, 28), $"value {cur[i]}", small);
            if (Btn(new Rect(r.x + 480, y, 55, 30), "-5")) status = Team.SetRoll(a, i, roll[i] - 5);
            if (Btn(new Rect(r.x + 540, y, 55, 30), "-1")) status = Team.SetRoll(a, i, roll[i] - 1);
            if (Btn(new Rect(r.x + 600, y, 55, 30), "+1")) status = Team.SetRoll(a, i, roll[i] + 1);
            if (Btn(new Rect(r.x + 660, y, 55, 30), "+5")) status = Team.SetRoll(a, i, roll[i] + 5);
            if (Btn(new Rect(r.x + 720, y, 70, 30), "Max")) status = Team.SetRoll(a, i, 9999);
            y += 34;
        }
        if (Btn(new Rect(r.x, y + 4, 330, 30), "All to maximum")) status = Team.MaxRolls(a);
    }

    List<Team.QuirkChoice> quirkCache; IntPtr quirkFor;
    void DrawQuirk(Animon a, Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Current ability: " + Names.Safe(() => a.Quirk?.RealName), label); y += 26;
        GUI.Label(new Rect(r.x, y, r.width, 40), Names.Safe(() => a.Quirk?.RealDescription), small); y += 40;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Abilities this species can have (click to pick; 'hidden' = rare but allowed by the game):", label); y += 30;
        string cur = Team.CurrentQuirkType(a);
        if (quirkFor != a.Pointer || quirkCache == null) { quirkCache = Team.Quirks(a); quirkFor = a.Pointer; }
        foreach (var q in quirkCache)
        {
            if (Btn(new Rect(r.x, y, 300, 32), q.Name + (q.Hidden ? " (hidden)" : ""), q.TypeName == cur)) { status = Team.SetQuirk(a, q); quirkCache = null; break; }
            GUI.Label(new Rect(r.x + 310, y, r.width - 310, 40), q.Desc, small);
            y += 42;
        }
        y += 8;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Hidden type (only the ones this species can have):", label); y += 30;
        var types = Team.HiddenTypes(a);
        if (types.Count == 1) GUI.Label(new Rect(r.x + 160, y + 6, r.width - 160, 26), "(this species has only one possible hidden type)", small);
        if (types.Count == 0) GUI.Label(new Rect(r.x, y, r.width, 26), "This species has no alternative hidden types.", small);
        for (int i = 0; i < types.Count; i++)
            if (Btn(new Rect(r.x + (i % 6) * 150, y + (i / 6) * 38, 140, 32), Names.Type(types[i]), a.HiddenType == types[i])) status = Team.SetHidden(a, types[i]);
    }

    List<SkillData> learnCache; IntPtr learnFor;
    void DrawSkills(Animon a, Rect r)
    {
        float y = r.y;
        var known = new List<string>();
        if (a.Skills != null) for (int i = 0; i < a.Skills.Count; i++) if (a.Skills[i]?.Data != null) known.Add(Names.Skill(a.Skills[i].Data));
        var bench = new List<string>();
        if (a.SkillBench != null) for (int i = 0; i < a.SkillBench.Count; i++) if (a.SkillBench[i]?.Data != null) bench.Add(Names.Skill(a.SkillBench[i].Data));
        GUI.Label(new Rect(r.x, y, r.width, 26), "In use: " + string.Join(", ", known), label); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 46), "On the bench: " + (bench.Count == 0 ? "-" : string.Join(", ", bench)), small); y += 48;
        if (learnFor != a.Pointer || learnCache == null) { learnCache = Team.Learnable(a); learnFor = a.Pointer; }
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Moves it can learn right now ({learnCache.Count}): they go to the moves in use if there is room, otherwise to the bench.", label); y += 32;
        var view = new Rect(r.x, y, r.width, r.yMax - y - 10);
        int cols = 3; float cw = (r.width - 80) / cols;
        var (first, last) = Page(view, (learnCache.Count + cols - 1) / cols, 38);
        for (int row = first; row < last && learnCache != null; row++)
            for (int c = 0; c < cols; c++)
            {
                int i = row * cols + c; if (i >= learnCache.Count) break;
                if (Btn(new Rect(view.x + c * cw, view.y + (row - first) * 38, cw - 8, 34), Names.Skill(learnCache[i]))) { status = Team.Teach(a, learnCache[i]); learnCache = null; break; }
            }
    }

    bool searchFocus;
    void SearchBox(Rect r)
    {
        filter ??= "";
        string shown = filter.Length == 0 && !searchFocus ? "(click and type)" : filter + (searchFocus ? "_" : "");
        if (GUI.Button(r, shown, searchFocus ? sel : button)) searchFocus = !searchFocus;
        if (filter.Length > 0 && GUI.Button(new Rect(r.xMax + 5, r.y, 30, r.height), "x", button)) { filter = ""; searchFocus = false; }
    }

    static string Short(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + ".";
}
