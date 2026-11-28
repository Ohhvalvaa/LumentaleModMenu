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
    string status = "F9 apre e chiude il menu.";
    float nextApply;

    string filter = "";
    List<(FormData f, string name, string label)> spawnList;
    int partyIndex;
    int bagMode; // 0 = posseduti, 1 = aggiungi
    bool prevCursorVisible; CursorLockMode prevLock;
    static readonly string[] Tabs = { "Cattura e dex", "Lost e comparsa", "Borsa", "Squadra" };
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
        if (Time.unscaledTime >= nextApply)
        {
            nextApply = Time.unscaledTime + 1f;
            if (open) BlockGame();
            try { World.Apply(); } catch (Exception e) { Plugin.L.LogWarning("zone: " + e.Message); }
            if (Settings.AutoScan && InGame && ++scanTick % 3 == 0) { try { Dex.AutoScan(); } catch (Exception e) { Plugin.L.LogWarning("dex: " + e.Message); } }
        }
    }

    void Toggle()
    {
        open = !open;
        if (open) { prevCursorVisible = Cursor.visible; prevLock = Cursor.lockState; BlockGame(); }
        else { Cursor.visible = prevCursorVisible; Cursor.lockState = prevLock; UnblockGame(); }
    }

    // Mentre il menu e' aperto i comandi del gioco sono sospesi (i clic non lanciano l'Holoken, i tasti non muovono Trey).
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
        catch (Exception e) { Plugin.L.LogWarning("blocco comandi: " + e.Message); }
    }
    void UnblockGame()
    {
        foreach (var m in disabledMaps) { try { m?.Enable(); } catch { } }
        disabledMaps.Clear();
    }

    int scanTick;
    bool InGame => Player.Party != null && Player.Inventory != null;

    // ----- stile -----
    GUIStyle box, title, label, small, button, sel, tabOn, tabOff;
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
        small = new GUIStyle(label) { fontSize = 13 }; small.normal.textColor = new Color(0.65f, 0.65f, 0.7f);
        button = new GUIStyle(GUI.skin.button) { fontSize = 15 }; button.normal.background = bgBtn; button.hover.background = bgSel; button.normal.textColor = Color.white; button.hover.textColor = Color.black;
        sel = new GUIStyle(button); sel.normal.background = bgSel; sel.normal.textColor = Color.black;
        tabOn = new GUIStyle(sel) { fontSize = 16, fontStyle = FontStyle.Bold };
        tabOff = new GUIStyle(button) { fontSize = 16 };
    }
    static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t; }

    bool Btn(Rect r, string s, bool selected = false) => GUI.Button(r, s, selected ? sel : button);

    void OnGUI()
    {
        if (!open) return;
        Styles();
        float scale = Mathf.Max(1f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
        var area = new Rect(30, 30, W, H);
        GUI.Box(area, "", box);
        GUI.Label(new Rect(50, 40, 600, 30), "Lumentale Mod Menu", title);
        GUI.Label(new Rect(W - 260, 46, 260, 24), "F9 chiudi - tutto entro le regole", small);
        for (int i = 0; i < Tabs.Length; i++)
            if (GUI.Button(new Rect(50 + i * 235, 80, 225, 36), Tabs[i], tab == i ? tabOn : tabOff)) { tab = i; offset = 0; filter = ""; }
        var body = new Rect(50, 130, W - 40, H - 170);
        try
        {
            if (!InGame && tab != 1) GUI.Label(body, "Carica la partita per usare questa scheda.", label);
            else switch (tab)
            {
                case 0: DrawCatch(body); break;
                case 1: DrawSpawn(body); break;
                case 2: DrawBag(body); break;
                case 3: DrawTeam(body); break;
            }
        }
        catch (Exception e) { status = "Errore: " + e.Message; Plugin.L.LogError(e); }
        GUI.Label(new Rect(50, H - 4, W - 40, 50), status, label);
        if (tab >= 2) GUI.Label(new Rect(50, H - 26, W - 40, 22), "Le modifiche valgono subito: per tenerle salva la partita come sempre.", small);
    }

    // ================= CATTURA =================
    void DrawCatch(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 50), "Cattura sicura: ogni Bilia lanciata cattura l'animon (in battaglia e fuori). Le Bilia vengono consumate come sempre.", label); y += 60;
        if (Btn(new Rect(r.x, y, 300, 44), Settings.SureCatch ? "Cattura sicura: ATTIVA" : "Cattura sicura: spenta", Settings.SureCatch))
        { Settings.SureCatch = !Settings.SureCatch; Settings.Save(); status = Settings.SureCatch ? "Cattura sicura attiva." : "Cattura sicura spenta."; }
        y += 60;
        GUI.Label(new Rect(r.x, y, r.width, 30), $"Catture forzate in questa sessione: {CatchPatches.Hits}", small);
        y += 50;
        GUI.Label(new Rect(r.x, y, r.width, 50), "Scansione automatica: gli animon che catturi o fai evolvere, quelli che hai gia' (squadra e Anispace) e tutti quelli segnati come catturati nell'AniWiki vengono scansionati come con la scansione del gioco, per completare il dex.", label); y += 60;
        if (Btn(new Rect(r.x, y, 300, 44), Settings.AutoScan ? "Scansione automatica: ATTIVA" : "Scansione automatica: spenta", Settings.AutoScan))
        { Settings.AutoScan = !Settings.AutoScan; Settings.Save(); status = Settings.AutoScan ? "Scansione automatica attiva." : "Scansione automatica spenta."; }
        y += 60;
        var wiki = InGame ? Player.PlayerState?.AniWikiInfo : null;
        if (wiki != null) GUI.Label(new Rect(r.x, y, r.width, 30), $"Dex: visti {wiki.GetSeenAmount()}, catturati {wiki.GetCaughtAmount()}, completi {wiki.GetCompleteAmount()}  -  scansionati ora: {Dex.Scanned}{(Dex.Last.Length > 0 ? " (ultimo: " + Dex.Last + ")" : "")}", small);
    }

    // ================= LOST E COMPARSA =================
    void DrawSpawn(Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Probabilita' Lost dei selvatici: {Settings.LostPercent}%  (0 = normale del gioco, resta salvata)", label); y += 30;
        int[] steps = { 0, 5, 10, 25, 50, 100 };
        for (int i = 0; i < steps.Length; i++)
            if (Btn(new Rect(r.x + i * 110, y, 100, 34), steps[i] + "%", Settings.LostPercent == steps[i])) { Settings.LostPercent = steps[i]; Settings.Save(); World.Apply(); status = $"Lost al {steps[i]}% per i prossimi selvatici."; }
        y += 46;
        if (Time.unscaledTime > wildTime) { wildText = World.WildSummary(); wildTime = Time.unscaledTime + 1f; }
        GUI.Label(new Rect(r.x, y, r.width, 24), wildText, small); y += 26;
        if (Btn(new Rect(r.x, y, 330, 34), "Fai ricomparire i selvatici"))
        { int n = Respawn(); status = $"{n} selvatici fatti sparire: ricompaiono con le nuove regole tra pochi secondi."; }
        GUI.Label(new Rect(r.x + 345, y + 2, r.width - 345, 34), "Le scelte valgono per i selvatici che compaiono da ora: questo pulsante rinnova subito quelli gia' in giro.", small);
        y += 50;

        GUI.Label(new Rect(r.x, y, r.width, 26), "Animon da far comparire, in ordine di dex (solo quelli che si trovano in natura; livello della zona; al riavvio torna normale):", label); y += 30;
        GUI.Label(new Rect(r.x, y, 600, 26), World.ForcedForm != null ? "Attivo: " + World.ForcedName + $"  (zone: {World.AreasTouched})" : "Comparsa normale del gioco", small);
        if (World.ForcedForm != null && Btn(new Rect(r.x + 620, y - 4, 250, 32), "Torna alla comparsa normale"))
        { World.ForcedForm = null; World.ForcedName = ""; World.Apply(); status = "Comparsa normale."; }
        y += 32;
        GUI.Label(new Rect(r.x, y, 60, 28), "Cerca:", label);
        SearchBox(new Rect(r.x + 65, y, 300, 28));
        y += 36;
        if (spawnList == null && InGame)
            spawnList = World.Spawnable().Select(f => { int d = World.Dex(f); var n = Names.Form(f); return (f, n, (d < 99999 ? "#" + d.ToString("000") : "#---") + "   " + n); }).ToList();
        var list = (spawnList ?? new()).Where(x => filter.Length == 0 || x.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        var view = new Rect(r.x, y, r.width, r.yMax - y - 10);
        // lista a scorrimento in ordine di dex
        var (first, last) = Page(view, list.Count, 36);
        for (int i = first; i < last; i++)
        {
            var (f, fname, flabel) = list[i];
            var rr = new Rect(view.x, view.y + (i - first) * 36, view.width - 40, 32);
            if (Btn(rr, flabel, World.ForcedForm != null && World.ForcedForm.Pointer == f.Pointer))
            { World.ForcedForm = f; World.ForcedName = fname; World.Apply(); status = fname + ": comparira' nelle zone caricate (usa 'Fai ricomparire')."; }
        }
    }

    // ----- lista a pagine (le liste scorrevoli di Unity non ci sono nel gioco) -----
    int offset; float wheel; bool dragging;
    (int first, int last) Page(Rect view, int rows, float rowH)
    {
        int visible = Math.Max(1, (int)(view.height / rowH));
        int maxOff = Math.Max(0, rows - visible);
        if (Event.current.type == EventType.Repaint && wheel != 0) { offset -= (int)Math.Round(wheel) * 3; wheel = 0; }
        offset = Mathf.Clamp(offset, 0, maxOff);
        if (maxOff > 0)
        {
            // barra di scorrimento: rotellina del mouse, oppure clic/trascina sulla barra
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

    List<(ItemData d, int n, string name)> bagRows; string bagKey; float bagTime;
    // ================= BORSA =================
    void DrawBag(Rect r)
    {
        float y = r.y;
        if (Btn(new Rect(r.x, y, 260, 34), "Oggetti che hai", bagMode == 0)) { bagMode = 0; offset = 0; }
        if (Btn(new Rect(r.x + 270, y, 260, 34), "Aggiungi oggetti", bagMode == 1)) { bagMode = 1; offset = 0; if (Bag.Catalog == null) Bag.LoadCatalog(); }
        GUI.Label(new Rect(r.x + 560, y + 6, 70, 28), "Cerca:", label);
        SearchBox(new Rect(r.x + 625, y + 2, 270, 28));
        y += 44;
        GUI.Label(new Rect(r.x, y, r.width, 24), bagMode == 0 ? "Qui togli gli oggetti in piu' (-1 o Togli tutti). Gli oggetti importanti/di missione non compaiono, cosi' non si rompono le missioni." : "Solo oggetti veri del gioco, fino al massimo della borsa. " + Bag.CatalogInfo, small);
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
            if (n > 0 && Btn(new Rect(x + 240, yy, 100, 30), "Togli tutti")) { status = Bag.Change(d, -n); bagRows = null; }
        }
    }

    // ================= SQUADRA =================
    int teamSub; // 0 statistiche, 1 abilita'/tipo, 2 mosse
    void DrawTeam(Rect r)
    {
        var party = Team.Party();
        if (party.Count == 0) { GUI.Label(r, "Squadra vuota.", label); return; }
        partyIndex = Mathf.Clamp(partyIndex, 0, party.Count - 1);
        float y = r.y;
        float bw = (r.width - 10) / Math.Max(party.Count, 1);
        for (int i = 0; i < party.Count; i++)
            if (Btn(new Rect(r.x + i * bw, y, bw - 6, 34), Short(Names.Animon(party[i]), 18) + " Lv." + party[i].Level, partyIndex == i)) { partyIndex = i; offset = 0; }
        y += 44;
        var a = party[partyIndex];
        string[] subs = { "Livello e statistiche", "Abilita' e tipo nascosto", "Mosse" };
        for (int i = 0; i < subs.Length; i++)
            if (Btn(new Rect(r.x + i * 250, y, 240, 32), subs[i], teamSub == i)) { teamSub = i; offset = 0; }
        y += 42;
        var body = new Rect(r.x, y, r.width, r.yMax - y);
        if (teamSub == 0) DrawStats(a, body);
        else if (teamSub == 1) DrawQuirk(a, body);
        else DrawSkills(a, body);
    }

    void DrawStats(Animon a, Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"{Names.Animon(a)} - Livello {a.Level} - PS {a.HP}/{a.MaxHP} - Tipo nascosto {Names.Type(a.HiddenType)}", label); y += 32;
        GUI.Label(new Rect(r.x, y, 120, 30), "Livelli:", label);
        if (Btn(new Rect(r.x + 120, y, 80, 30), "+1")) status = Team.AddLevels(a, 1);
        if (Btn(new Rect(r.x + 205, y, 80, 30), "+5")) status = Team.AddLevels(a, 5);
        if (Btn(new Rect(r.x + 290, y, 80, 30), "+10")) status = Team.AddLevels(a, 10);
        GUI.Label(new Rect(r.x + 390, y + 4, 500, 26), "(con l'esperienza del gioco: impara le mosse del livello)", small);
        y += 42;
        GUI.Label(new Rect(r.x, y, 120, 30), $"Affetto {a.Affection}", label);
        if (Btn(new Rect(r.x + 160, y, 60, 30), "-10")) status = Team.AddAffection(a, -10);
        if (Btn(new Rect(r.x + 225, y, 60, 30), "+10")) status = Team.AddAffection(a, 10);
        if (Btn(new Rect(r.x + 290, y, 60, 30), "Max")) status = Team.AddAffection(a, 9999);
        GUI.Label(new Rect(r.x + 400, y, 500, 30), $"Fortuna {a.Luck}  (fissa nel gioco: non si modifica)", small);
        y += 46;
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Punti innati (da 0 al massimo della specie) - totale {Team.RollSum(a)}", label); y += 32;
        var roll = a.StatRoll;
        int[] cur = { a.MaxHP, a.Attack, a.Defense, a.SpecialAttack, a.SpecialDefense, a.Speed };
        for (int i = 0; i < 6 && roll != null && i < roll.Length; i++)
        {
            GUI.Label(new Rect(r.x, y + 3, 120, 28), Names.Stats[i], label);
            GUI.Label(new Rect(r.x + 120, y + 3, 230, 28), $"innato {roll[i]} / {Team.RollMax(a, i)}", small);
            GUI.Label(new Rect(r.x + 350, y + 3, 120, 28), $"valore {cur[i]}", small);
            if (Btn(new Rect(r.x + 480, y, 55, 30), "-5")) status = Team.SetRoll(a, i, roll[i] - 5);
            if (Btn(new Rect(r.x + 540, y, 55, 30), "-1")) status = Team.SetRoll(a, i, roll[i] - 1);
            if (Btn(new Rect(r.x + 600, y, 55, 30), "+1")) status = Team.SetRoll(a, i, roll[i] + 1);
            if (Btn(new Rect(r.x + 660, y, 55, 30), "+5")) status = Team.SetRoll(a, i, roll[i] + 5);
            if (Btn(new Rect(r.x + 720, y, 70, 30), "Max")) status = Team.SetRoll(a, i, 9999);
            y += 36;
        }
        if (Btn(new Rect(r.x, y + 6, 330, 32), "Tutti al massimo")) status = Team.MaxRolls(a);
    }

    List<Team.QuirkChoice> quirkCache; IntPtr quirkFor;
    void DrawQuirk(Animon a, Rect r)
    {
        float y = r.y;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Abilita' attuale: " + Names.Safe(() => a.Quirk?.RealName), label); y += 26;
        GUI.Label(new Rect(r.x, y, r.width, 44), Names.Safe(() => a.Quirk?.RealDescription), small); y += 44;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Abilita' possibili per questa specie (clicca per sceglierla; 'nascosta' = rara ma prevista dal gioco):", label); y += 30;
        string cur = Team.CurrentQuirkType(a);
        if (quirkFor != a.Pointer || quirkCache == null) { quirkCache = Team.Quirks(a); quirkFor = a.Pointer; }
        foreach (var q in quirkCache)
        {
            if (Btn(new Rect(r.x, y, 300, 32), q.Name + (q.Hidden ? " (nascosta)" : ""), q.TypeName == cur)) { status = Team.SetQuirk(a, q); quirkCache = null; break; }
            GUI.Label(new Rect(r.x + 310, y, r.width - 310, 40), q.Desc, small);
            y += 44;
        }
        y += 10;
        GUI.Label(new Rect(r.x, y, r.width, 26), "Tipo nascosto (solo quelli possibili per la specie):", label); y += 30;
        var types = Team.HiddenTypes(a);
        if (types.Count == 1) GUI.Label(new Rect(r.x + 160, y + 6, r.width - 160, 26), "(questa specie ha un solo tipo nascosto possibile)", small);
        if (types.Count == 0) GUI.Label(new Rect(r.x, y, r.width, 26), "Questa specie non ha tipi nascosti alternativi.", small);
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
        GUI.Label(new Rect(r.x, y, r.width, 26), "In uso: " + string.Join(", ", known), label); y += 28;
        GUI.Label(new Rect(r.x, y, r.width, 46), "In panchina: " + (bench.Count == 0 ? "-" : string.Join(", ", bench)), small); y += 48;
        if (learnFor != a.Pointer || learnCache == null) { learnCache = Team.Learnable(a); learnFor = a.Pointer; }
        GUI.Label(new Rect(r.x, y, r.width, 26), $"Mosse che puo' imparare adesso ({learnCache.Count}): vanno nelle mosse in uso se c'e' posto, altrimenti in panchina.", label); y += 32;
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
        string shown = filter.Length == 0 && !searchFocus ? "(clicca e scrivi)" : filter + (searchFocus ? "_" : "");
        if (GUI.Button(r, shown, searchFocus ? sel : button)) searchFocus = !searchFocus;
        if (filter.Length > 0 && GUI.Button(new Rect(r.xMax + 5, r.y, 30, r.height), "x", button)) { filter = ""; searchFocus = false; }
    }

    static string Short(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + ".";
}

