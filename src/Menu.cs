using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LumenTaleMenu;

/// One scrolling window with collapsible sections, in the style of REFramework's menu (MH Rise / Wilds).
public class Menu : MonoBehaviour
{
    public Menu(IntPtr p) : base(p) { }

    bool open;
    string status = "F9 opens and closes the menu.";
    float nextApply;
    int partyIndex;
    bool prevCursorVisible; CursorLockMode prevLock;
    List<(FormData f, string name, string label)> spawnList;

    // ================= frame loop (logic, unchanged) =================
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F9)) Toggle();
        if (Input.GetKeyDown(KeyCode.F10)) status = Diag.Dump();
        if (open) { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; }
        if (open && searchFocus != null)
        {
            string f = Filter(searchFocus);
            foreach (char c in Input.inputString ?? "")
            {
                if (c == '\b') { if (f.Length > 0) f = f.Substring(0, f.Length - 1); }
                else if (c == '\n' || c == '\r') { searchFocus = null; break; }
                else if (!char.IsControl(c) && f.Length < 30) f += c;
            }
            if (searchFocus != null) { filters[searchFocus] = f; listOffset[searchFocus] = 0; }
            if (Input.GetKeyDown(KeyCode.Escape)) searchFocus = null;
        }
        if (!open) searchFocus = null;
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

    // ================= style (ImGui dark, like REFramework) =================
    GUIStyle sWin, sTitle, sText, sDim, sBold, sHead, sHead2, sBtn, sBtnOn, sFrame, sCheck, sNone, sBar, sThumb;
    Texture2D tLine, tTick, tCross;
    static Color C(float r, float g, float b, float a = 1f) => new(r, g, b, a);
    // the game renders in linear colour space: convert so the colours look like the ImGui ones
    static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c.linear); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t; }
    static GUIStyle Fill(GUIStyle s, Color n, Color? h = null) { s.normal.background = Tex(n); s.hover.background = Tex(h ?? n); s.active.background = Tex(h ?? n); return s; }

    void Styles()
    {
        if (sWin != null) return;
        var white = C(1, 1, 1); var dim = C(0.62f, 0.64f, 0.68f);
        sWin = Fill(new GUIStyle(GUI.skin.box), C(0.04f, 0.04f, 0.04f, 0.96f));
        sTitle = Fill(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, padding = new RectOffset(10, 10, 0, 0), alignment = TextAnchor.MiddleLeft }, C(0.14f, 0.14f, 0.14f));
        sTitle.normal.textColor = white;
        sText = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip }; sText.normal.textColor = C(0.92f, 0.92f, 0.92f);
        sDim = new GUIStyle(sText) { fontSize = 13 }; sDim.normal.textColor = dim;
        sBold = new GUIStyle(sText) { fontStyle = FontStyle.Bold }; sBold.normal.textColor = white;
        sHead = Fill(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 0, 0) }, C(0.22f, 0.22f, 0.22f), C(0.34f, 0.34f, 0.34f));
        sHead.normal.textColor = white; sHead.hover.textColor = white;
        sHead2 = Fill(new GUIStyle(sHead) { fontSize = 15 }, C(0.15f, 0.15f, 0.15f), C(0.27f, 0.27f, 0.27f));
        sHead2.normal.textColor = white; sHead2.hover.textColor = white;
        sBtn = Fill(new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleCenter }, C(0.26f, 0.26f, 0.26f), C(0.42f, 0.42f, 0.42f));
        sBtn.normal.textColor = white; sBtn.hover.textColor = white; sBtn.active.textColor = white;
        sBtnOn = Fill(new GUIStyle(sBtn), C(0.92f, 0.92f, 0.92f), C(1f, 1f, 1f));
        sBtnOn.normal.textColor = C(0.05f, 0.05f, 0.05f); sBtnOn.hover.textColor = C(0.05f, 0.05f, 0.05f); sBtnOn.active.textColor = C(0.05f, 0.05f, 0.05f);
        sFrame = Fill(new GUIStyle(GUI.skin.box), C(0.33f, 0.33f, 0.33f), C(0.45f, 0.45f, 0.45f));
        sCheck = Fill(new GUIStyle(GUI.skin.box), C(0.95f, 0.95f, 0.95f));
        sNone = new GUIStyle();
        sBar = Fill(new GUIStyle(GUI.skin.box), C(0.02f, 0.02f, 0.02f, 0.6f));
        sThumb = Fill(new GUIStyle(GUI.skin.box), C(0.31f, 0.31f, 0.31f), C(0.41f, 0.41f, 0.41f));
        tLine = Tex(C(1, 1, 1, 0.07f)); tTick = Tex(C(1, 1, 1)); tCross = Tex(C(0.55f, 0.55f, 0.55f));
    }

    // ================= layout engine =================
    const float WinX = 20, WinY = 40, Pad = 10, RowH = 28, Sp = 4, Indent = 16, ScrollW = 12;
    float WinW => Settings.MenuW;
    float WinH => Settings.MenuH;
    bool resizing;
    static float Scale => Mathf.Max(1f, Screen.height / 1080f);
    /// Size of the inside of the window, like REFramework's font size: 16 = normal. The window itself never changes.
    float Zoom => Settings.FontSize / 16f;
    Rect outer;

    void FontSizeRow()
    {
        var r = Next(RowH);
        if (!Shown(r)) return;
        GUI.Label(new Rect(r.x, r.y, 150, r.height), "Font size", sText);
        int v = Settings.FontSize, nv = v;
        if (GUI.Button(new Rect(r.x + 150, r.y + 1, 30, r.height - 2), "<", sBtn)) nv = v - 1;
        GUI.Box(new Rect(r.x + 184, r.y + 1, 50, r.height - 2), "", sFrame);
        GUI.Label(new Rect(r.x + 184, r.y, 50, r.height), v.ToString(), new GUIStyle(sBold) { alignment = TextAnchor.MiddleCenter });
        if (GUI.Button(new Rect(r.x + 238, r.y + 1, 30, r.height - 2), ">", sBtn)) nv = v + 1;
        GUI.Label(new Rect(r.x + 278, r.y, r.width - 278, r.height), $"({Settings.FontMin}-{Settings.FontMax}, 16 = normal; the window keeps its size)", sDim);
        nv = Math.Max(Settings.FontMin, Math.Min(Settings.FontMax, nv));
        if (nv != v) { Settings.FontSize = nv; Settings.Save(); status = $"Font size {nv}."; }
    }
    float cy, indent, scroll, contentH;
    Rect view;
    float wheel;
    readonly HashSet<string> openHeads = new();
    readonly List<(Rect r, string id)> listAreas = new();

    float Width => view.width - indent;
    Rect Next(float h) { var r = new Rect(view.x + indent, view.y + cy - scroll, Width, h); cy += h + Sp; return r; }
    bool Shown(Rect r) => r.y >= view.y - 1 && r.yMax <= view.yMax + 1;

    void OnGUI()
    {
        if (!open) return;
        Styles();
        float scale = Scale;
        // the window always fits the screen
        float maxH = Screen.height / scale - WinY - 10;
        if (Settings.MenuH > maxH) Settings.MenuH = Math.Max(300, maxH);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
        GUI.Box(new Rect(WinX, WinY, WinW, WinH), "", sWin);
        GUI.Label(new Rect(WinX, WinY, WinW, 32), "LumentaleModMenu", sTitle);
        GUI.Label(new Rect(WinX + WinW - 210, WinY, 200, 32), $"v{Plugin.Version}  ·  F9 close", new GUIStyle(sDim) { alignment = TextAnchor.MiddleRight });

        outer = new Rect(WinX + Pad, WinY + 40, WinW - Pad * 2 - ScrollW - 4, WinH - 40 - 64);
        float z = Zoom;
        // the inside is drawn zoomed around the top-left corner of the content area
        var baseM = GUI.matrix;
        GUI.matrix = baseM * Matrix4x4.TRS(new Vector3(outer.x, outer.y, 0), Quaternion.identity, new Vector3(z, z, 1)) * Matrix4x4.TRS(new Vector3(-outer.x, -outer.y, 0), Quaternion.identity, Vector3.one);
        view = new Rect(outer.x, outer.y, outer.width / z, outer.height / z);
        // mouse wheel: the list under the mouse scrolls, otherwise the whole window
        var ev = Event.current;
        if (ev.type == EventType.Repaint && wheel != 0)
        {
            var hit = listAreas.FirstOrDefault(a => a.r.Contains(ev.mousePosition));
            if (hit.id != null) listOffset[hit.id] = Math.Max(0, Off(hit.id) - (int)Math.Round(wheel) * 3);
            else scroll -= wheel * 40 / z;
            wheel = 0;
        }
        listAreas.Clear();
        scroll = Mathf.Clamp(scroll, 0, Math.Max(0, contentH - view.height));
        cy = 0; indent = 0;
        try
        {
            if (!InGame) Text("Load a save to use the menu.");
            else
            {
                FontSizeRow();
                if (Check("Always remember my changes", Settings.Remember, Settings.Remember ? "kept after restarting the game" : "off: every game start is vanilla"))
                { Settings.Remember = !Settings.Remember; Settings.Save(); status = Settings.Remember ? "Your settings will be kept after restarting the game." : "Settings are forgotten when the game closes: next start is vanilla."; }
                Sep();
                if (Header("Catching & Dex")) { indent += Indent; DrawCatch(); indent -= Indent; }
                if (Header("World")) { indent += Indent; DrawWorld(); indent -= Indent; }
                if (Header("Battle")) { indent += Indent; DrawBattle(); indent -= Indent; }
                if (Header("Party")) { indent += Indent; DrawParty(); indent -= Indent; }
                if (Header("Inventory")) { indent += Indent; DrawInventory(); indent -= Indent; }
                if (Header("Trophies")) { indent += Indent; DrawTrophies(); indent -= Indent; }
            }
        }
        catch (Exception e) { status = "Error: " + e.Message; Plugin.L.LogError(e); }
        contentH = cy;
        GUI.matrix = baseM;
        DrawScrollbar(z);
        // footer
        float fy = WinY + WinH - 58;
        GUI.DrawTexture(new Rect(WinX + Pad, fy, WinW - Pad * 2, 1), tLine);
        GUI.Label(new Rect(WinX + Pad, fy + 4, WinW - Pad * 2, 26), status, new GUIStyle(sText) { wordWrap = true, fontSize = 14 });
        GUI.Label(new Rect(WinX + Pad, fy + 30, WinW - Pad * 2, 22), "Changes apply right away. Save the game to keep them. Drag the corner to resize.", sDim);
        DrawResizeGrip();
    }

    /// ImGui-style grip in the bottom-right corner: drag to change width and height.
    void DrawResizeGrip()
    {
        var grip = new Rect(WinX + WinW - 18, WinY + WinH - 18, 18, 18);
        GUI.Box(new Rect(grip.x + 10, grip.y + 4, 4, 10), "", sThumb);
        GUI.Box(new Rect(grip.x + 4, grip.y + 10, 10, 4), "", sThumb);
        var ev = Event.current;
        if (ev.type == EventType.MouseDown && grip.Contains(ev.mousePosition)) { resizing = true; ev.Use(); }
        if (resizing && ev.type == EventType.MouseDrag)
        {
            float scale = Scale;
            Settings.MenuW = Mathf.Clamp(ev.mousePosition.x - WinX + 9, 560, Screen.width / scale - WinX - 10);
            Settings.MenuH = Mathf.Clamp(ev.mousePosition.y - WinY + 9, 300, Screen.height / scale - WinY - 10);
            ev.Use();
        }
        if (resizing && ev.type == EventType.MouseUp) { resizing = false; Settings.Save(); }
    }

    bool draggingBar;
    void DrawScrollbar(float z)
    {
        if (contentH <= view.height) { scroll = 0; return; }
        var track = new Rect(outer.xMax + 4, outer.y, ScrollW, outer.height);
        GUI.Box(track, "", sBar);
        float th = Mathf.Max(30, track.height * view.height / contentH);
        float max = contentH - view.height;
        float ty = track.y + (track.height - th) * scroll / max;
        GUI.Box(new Rect(track.x, ty, track.width, th), "", sThumb);
        var ev = Event.current;
        if ((ev.type == EventType.MouseDown && track.Contains(ev.mousePosition)) || (ev.type == EventType.MouseDrag && draggingBar))
        {
            draggingBar = true;
            scroll = Mathf.Clamp01((ev.mousePosition.y - track.y - th / 2) / Math.Max(1, track.height - th)) * max;
            ev.Use();
        }
        if (ev.type == EventType.MouseUp) draggingBar = false;
    }

    // ================= widgets =================
    /// Collapsible header (top level or nested). Remembers open/closed.
    bool Header(string id, string label = null, bool nested = false)
    {
        bool isOpen = openHeads.Contains(id);
        var r = Next(nested ? 26 : 30);
        if (Shown(r) && GUI.Button(r, (isOpen ? "▼  " : "▶  ") + (label ?? id), nested ? sHead2 : sHead))
        {
            if (isOpen) openHeads.Remove(id); else openHeads.Add(id);
            isOpen = !isOpen;
        }
        if (isOpen && !nested) cy += 2;
        return isOpen;
    }

    void Text(string s, bool dim = false)
    {
        var r = Next(dim ? 20 : 24);
        if (Shown(r)) GUI.Label(r, s, dim ? sDim : sText);
    }

    void Gap(float h = 6) => cy += h;

    void Sep() { cy += 2; var r = Next(1); if (Shown(r)) GUI.DrawTexture(r, tLine); cy += 2; }

    /// Checkbox row: [x] Label   (grey info on the right). Returns true when clicked.
    bool Check(string label, bool value, string info = null)
    {
        var r = Next(RowH);
        if (!Shown(r)) return false;
        var box = new Rect(r.x, r.y + 4, 20, 20);
        GUI.Box(box, "", sFrame);
        Mark(box, value);
        float lw = sText.CalcSize(new GUIContent(label)).x;
        GUI.Label(new Rect(r.x + 30, r.y, lw + 4, r.height), label, sText);
        if (!string.IsNullOrEmpty(info)) GUI.Label(new Rect(r.x + 30 + lw + 8, r.y, r.width - lw - 38, r.height), "(" + info + ")", sDim);
        return GUI.Button(new Rect(r.x, r.y, 30 + lw + 8, r.height), "", sNone);
    }

    /// White check mark when on, grey X when off (drawn with rotated bars: no font glyph needed).
    void Mark(Rect b, bool on)
    {
        if (on)
        {
            Line(new Vector2(b.x + 4, b.y + 10), new Vector2(b.x + 8.5f, b.y + 15), 3f, tTick);
            Line(new Vector2(b.x + 7.5f, b.y + 15), new Vector2(b.x + 16.5f, b.y + 4.5f), 3f, tTick);
        }
        else
        {
            Line(new Vector2(b.x + 5.5f, b.y + 5.5f), new Vector2(b.x + 14.5f, b.y + 14.5f), 2f, tCross);
            Line(new Vector2(b.x + 14.5f, b.y + 5.5f), new Vector2(b.x + 5.5f, b.y + 14.5f), 2f, tCross);
        }
    }

    void Line(Vector2 a, Vector2 b, float w, Texture2D t)
    {
        var m = GUI.matrix;
        var d = b - a; float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        GUI.matrix = m * Matrix4x4.TRS(new Vector3(a.x, a.y, 0), Quaternion.Euler(0, 0, ang), Vector3.one) * Matrix4x4.TRS(new Vector3(-a.x, -a.y, 0), Quaternion.identity, Vector3.one);
        GUI.DrawTexture(new Rect(a.x - w / 2, a.y - w / 2, d.magnitude + w, w), t);
        GUI.matrix = m;
    }

    /// Label on the left and a row of small buttons; returns the clicked index or -1.
    int Choice(string label, string[] opts, int selected, float labelW = 150, float btnW = 0)
    {
        var r = Next(RowH);
        if (!Shown(r)) return -1;
        if (label != null) GUI.Label(new Rect(r.x, r.y, labelW, r.height), label, sText);
        float x = r.x + (label != null ? labelW : 0);
        float w = btnW > 0 ? btnW : Math.Min(90, (r.xMax - x - Sp * (opts.Length - 1)) / opts.Length);
        int hit = -1;
        for (int i = 0; i < opts.Length; i++)
            if (GUI.Button(new Rect(x + i * (w + Sp), r.y + 1, w, r.height - 2), opts[i], i == selected ? sBtnOn : sBtn)) hit = i;
        return hit;
    }

    /// Row of buttons filling the width; returns the clicked index or -1.
    int Buttons(params string[] names) => Choice(null, names, -1, 0, Math.Min(200, (Width - Sp * (names.Length - 1)) / names.Length));

    bool Button(string name, string info = null)
    {
        var r = Next(RowH);
        if (!Shown(r)) return false;
        if (!string.IsNullOrEmpty(info)) GUI.Label(new Rect(r.x + 236, r.y, r.width - 236, r.height), "(" + info + ")", sDim);
        return GUI.Button(new Rect(r.x, r.y + 1, 226, r.height - 2), name, sBtn);
    }

    // ----- search boxes and scrolling lists inside a section -----
    readonly Dictionary<string, string> filters = new();
    readonly Dictionary<string, int> listOffset = new();
    string searchFocus;
    string Filter(string id) => filters.TryGetValue(id, out var f) ? f : "";
    int Off(string id) => listOffset.TryGetValue(id, out var o) ? o : 0;
    bool Match(string id, string s) { var f = Filter(id); return f.Length == 0 || s.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0; }

    void Search(string id)
    {
        var r = Next(RowH);
        if (!Shown(r)) return;
        GUI.Label(new Rect(r.x, r.y, 70, r.height), "Search", sText);
        string f = Filter(id);
        string shown = f.Length == 0 && searchFocus != id ? "click and type..." : f + (searchFocus == id ? "_" : "");
        if (GUI.Button(new Rect(r.x + 70, r.y + 1, 260, r.height - 2), shown, searchFocus == id ? sBtnOn : sFrame)) searchFocus = searchFocus == id ? null : id;
        if (f.Length > 0 && GUI.Button(new Rect(r.x + 336, r.y + 1, 28, r.height - 2), "x", sBtn)) { filters[id] = ""; searchFocus = null; listOffset[id] = 0; }
    }

    /// Fixed-height scrolling list (its own scroll bar and mouse wheel). drawRow(index, rowRect).
    void List(string id, int count, int visibleRows, Action<int, Rect> drawRow, float rowH = 30)
    {
        int rows = Math.Min(visibleRows, Math.Max(1, count));
        var area = Next(rows * rowH);
        if (count == 0) { if (Shown(area)) GUI.Label(area, "  (nothing to show)", sDim); return; }
        int maxOff = Math.Max(0, count - rows);
        int off = Mathf.Clamp(Off(id), 0, maxOff); listOffset[id] = off;
        listAreas.Add((area, id));
        float w = area.width - (maxOff > 0 ? 16 : 0);
        for (int i = 0; i < rows && off + i < count; i++)
        {
            var rr = new Rect(area.x, area.y + i * rowH, w, rowH - 2);
            if (!Shown(rr)) continue;
            if (i % 2 == 1) GUI.DrawTexture(rr, tLine);
            drawRow(off + i, rr);
        }
        if (maxOff > 0 && Shown(area))
        {
            var track = new Rect(area.xMax - 12, area.y, 12, area.height);
            GUI.Box(track, "", sBar);
            float th = Mathf.Max(20, track.height * rows / count);
            GUI.Box(new Rect(track.x, track.y + (track.height - th) * off / maxOff, 12, th), "", sThumb);
            var ev = Event.current;
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && track.Contains(ev.mousePosition))
            { listOffset[id] = Mathf.RoundToInt(Mathf.Clamp01((ev.mousePosition.y - track.y) / track.height) * maxOff); ev.Use(); }
        }
    }

    static bool Btn(Rect r, string s, GUIStyle st) => GUI.Button(r, s, st);
    static string[] X(float[] a) => a.Select(v => "x" + v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    static string[] X(int[] a) => a.Select(v => "x" + v).ToArray();
    static int IndexOf(float[] a, float v) { for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - v) < 0.01f) return i; return -1; }

    // ================= CATCHING & DEX =================
    (int have, int total) cardCount; float cardTime;
    void DrawCatch()
    {
        if (Check("Sure catch", Settings.SureCatch, "every Bilia catches, Bilias still used"))
        { Settings.SureCatch = !Settings.SureCatch; Settings.Save(); status = Settings.SureCatch ? "Sure catch on." : "Sure catch off."; }
        var wiki = Player.PlayerState?.AniWikiInfo;
        string dex = wiki != null ? $"dex: seen {wiki.GetSeenAmount()} · caught {wiki.GetCaughtAmount()} · complete {wiki.GetCompleteAmount()}" : "";
        if (Check("Auto scan AniWiki", Settings.AutoScan, dex))
        { Settings.AutoScan = !Settings.AutoScan; Settings.Save(); status = Settings.AutoScan ? "Auto scan on: owned and caught animon get scanned." : "Auto scan off."; }
        if (Time.unscaledTime > cardTime) { cardCount = Cards.Count(); cardTime = Time.unscaledTime + 3f; }
        if (Check("Always new cards in packs", Settings.NewCards, $"album {cardCount.have}/{cardCount.total}"))
        { Settings.NewCards = !Settings.NewCards; Settings.Save(); status = Settings.NewCards ? "Packs give cards you don't have first (same pack and rarity)." : "Normal card packs."; }
        Gap();
    }

    // ================= WORLD =================
    static readonly float[] WalkSteps = { 1f, 1.5f, 2f, 3f };
    static readonly int[] LostSteps = { 0, 5, 10, 25, 50, 100 };
    static readonly (string name, float hour)[] Hours = { ("Morning", 6f), ("Day", 10f), ("Evening", 18f + 1f / 60f), ("Night", 21f + 1f / 60f) };
    List<Weathers> weatherCache; float weatherTime;
    string wildText = ""; float wildTime;

    void DrawWorld()
    {
        int i = Choice("Walking speed", X(WalkSteps), IndexOf(WalkSteps, Settings.WalkSpeed), 150, 70);
        if (i >= 0) { Settings.WalkSpeed = WalkSteps[i]; Settings.Save(); status = i == 0 ? "Normal walking speed." : $"Walking speed {X(WalkSteps)[i]} (only Trey, out of battle)."; }
        if (Check("Avoid wild animon", Settings.NoEncounters, "no chasing or touch battles"))
        { Settings.NoEncounters = !Settings.NoEncounters; Settings.Save(); status = Settings.NoEncounters ? "Wild animon leave you alone (Holoken and Bilia still start battles)." : "Wild encounters back to normal."; }
        if (Time.unscaledTime > wildTime) { wildText = World.WildSummary(); int dot = wildText.IndexOf('.'); if (dot > 0) wildText = wildText.Substring(0, dot); wildTime = Time.unscaledTime + 1f; }
        if (Button("Respawn wild animon", wildText)) { int n = Respawn(); status = $"{n} wild animon removed: new ones appear in a few seconds."; }
        Sep();

        int h = Choice("Time  " + Clock.Text(), Hours.Select(x => x.name).ToArray(), -1, 190, 86);
        if (h >= 0) status = Clock.Set(Hours[h].hour) + " (start of the " + Hours[h].name.ToLower() + ")";
        if (weatherCache == null || Time.unscaledTime > weatherTime) { weatherCache = WeatherCtl.Possible(); weatherTime = Time.unscaledTime + 1f; }
        if (WeatherCtl.Indoors()) Text("Weather: none indoors or in the Anispace", true);
        else if (weatherCache.Count > 0)
        {
            var opts = weatherCache.Select(Names.Weather).ToList(); opts.Add("Game");
            int sel = WeatherCtl.Forced != null ? weatherCache.IndexOf(WeatherCtl.Forced.Value) : opts.Count - 1;
            int w = Choice("Weather", opts.ToArray(), sel, 150, 0);
            if (w >= 0) status = w == opts.Count - 1 ? WeatherCtl.Reset() : WeatherCtl.Set(weatherCache[w]);
            Text("Only this map's own weathers; the choice ends when you leave the map.", true);
        }
        Sep();

        int l = Choice("Lost chance", LostSteps.Select(v => v == 0 ? "Game" : v + "%").ToArray(), Array.IndexOf(LostSteps, Settings.LostPercent), 150, 0);
        if (l >= 0) { Settings.LostPercent = LostSteps[l]; Settings.Save(); World.Apply(); status = l == 0 ? "Lost chance back to the normal game one." : $"Lost at {LostSteps[l]}% for the next wild animon (respawn to apply now)."; }
        Text("Game = the game's normal Lost chance, nothing changed.", true);
        if (Header("World/spawn", "Spawn an animon" + (World.ForcedForm != null ? "  (" + World.ForcedName + ")" : ""), true))
        {
            indent += Indent;
            Text("Only animon found in the wild, at the zone's level. Resets when the game restarts.", true);
            if (World.ForcedForm != null && Button("Back to normal spawns")) { World.ForcedForm = null; World.ForcedName = ""; World.Apply(); status = "Normal spawns."; }
            Search("spawn");
            spawnList ??= World.Spawnable().Select(f => { int d = World.Dex(f); var n = Names.Form(f); return (f, n, (d < 99999 ? "#" + d.ToString("000") : "#---") + "  " + n); }).ToList();
            var list = spawnList.Where(x => Match("spawn", x.name)).ToList();
            List("spawn", list.Count, 8, (k, rr) =>
            {
                var (f, fname, flabel) = list[k];
                bool on = World.ForcedForm != null && World.ForcedForm.Pointer == f.Pointer;
                if (GUI.Button(rr, flabel, on ? sBtnOn : sBtn)) { World.ForcedForm = f; World.ForcedName = fname; World.Apply(); int n = Respawn(); status = $"{fname} will spawn ({n} wild animon refreshed)."; }
            });
            indent -= Indent;
        }
        Gap();
    }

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

    // ================= BATTLE =================
    static readonly float[] BattleSteps = { 1f, 1.5f, 2f, 3f };
    static readonly int[] ExpSteps = { 1, 2, 3, 5, 10 }, MoneySteps = { 1, 2, 3, 5, 10 }, DropSteps = { 1, 2, 3, 5 };
    void DrawBattle()
    {
        if (Check("Always escape", Settings.AlwaysEscape, "only where fleeing is allowed"))
        { Settings.AlwaysEscape = !Settings.AlwaysEscape; Settings.Save(); status = Settings.AlwaysEscape ? "Escape always works (wild battles)." : "Escape back to normal."; }
        int b = Choice("Battle speed", X(BattleSteps), IndexOf(BattleSteps, Settings.BattleSpeed), 150, 70);
        if (b >= 0) { Settings.BattleSpeed = BattleSteps[b]; Settings.Save(); status = b == 0 ? "Normal battle speed." : $"Battle speed {X(BattleSteps)[b]} (only during battles)."; }
        Sep();
        int e = Choice("EXP", X(ExpSteps), Array.IndexOf(ExpSteps, Settings.ExpMultiplier), 150, 70);
        if (e >= 0) { Settings.ExpMultiplier = ExpSteps[e]; Settings.Save(); status = $"EXP x{ExpSteps[e]} (story level cap still applies)."; }
        int m = Choice("Money", X(MoneySteps), Array.IndexOf(MoneySteps, Settings.MoneyMultiplier), 150, 70);
        if (m >= 0) { Settings.MoneyMultiplier = MoneySteps[m]; Settings.Save(); status = $"Money earned x{MoneySteps[m]} (spending is never multiplied)."; }
        int d = Choice("Item drops", X(DropSteps), Array.IndexOf(DropSteps, Settings.DropMultiplier), 150, 70);
        if (d >= 0) { Settings.DropMultiplier = DropSteps[d]; Settings.Save(); status = $"Item drops x{DropSteps[d]}."; }
        Text("Rewards use the game's own boosts (the camp effects).", true);
        Gap();
    }

    // ================= PARTY =================
    void DrawParty()
    {
        var party = Team.Party();
        if (party.Count == 0) { Text("Party is empty."); return; }
        partyIndex = Mathf.Clamp(partyIndex, 0, party.Count - 1);
        if (Button("Heal whole party", "game's full heal: HP, status, move uses")) status = Heal.Party();
        if (Check("Instant Anispace training", Settings.InstantTraining, Training.Running > 0 ? $"{Training.Running} running now" : "normal result, finished by the game"))
        { Settings.InstantTraining = !Settings.InstantTraining; Settings.Save(); status = Settings.InstantTraining ? "Trainings finish right away." : "Normal training time."; }
        // party selector: 3 per row
        for (int row = 0; row * 3 < party.Count; row++)
        {
            var r = Next(RowH);
            float w = (r.width - Sp * 2) / 3;
            for (int c = 0; c < 3; c++)
            {
                int i = row * 3 + c; if (i >= party.Count || !Shown(r)) continue;
                var a0 = party[i];
                if (GUI.Button(new Rect(r.x + c * (w + Sp), r.y + 1, w, r.height - 2), Short(Names.Animon(a0), 16) + "  Lv." + a0.Level, i == partyIndex ? sBtnOn : sBtn)) partyIndex = i;
            }
        }
        var a = party[partyIndex];
        Text($"{Names.Animon(a)}  ·  Lv.{a.Level}  ·  HP {a.HP}/{a.MaxHP}  ·  hidden type {Names.Type(a.HiddenType)}", true);

        if (Header("Party/stats", "Level & stats", true)) { indent += Indent; DrawStats(a); indent -= Indent; }
        if (Header("Party/quirk", "Ability & hidden type", true)) { indent += Indent; DrawQuirk(a); indent -= Indent; }
        if (Header("Party/moves", "Moves", true)) { indent += Indent; DrawSkills(a); indent -= Indent; }
        Gap();
    }

    void DrawStats(Animon a)
    {
        if (Button("Heal this animon")) status = Heal.One(a);
        int l = Choice("Levels", new[] { "+1", "+5", "+10" }, -1, 150, 70);
        Text("Always works, even past the story level cap (moves learned as usual).", true);
        if (l >= 0) status = Team.AddLevels(a, new[] { 1, 5, 10 }[l]);
        int f = Choice($"Affection {a.Affection}", new[] { "-10", "+10", "Max" }, -1, 150, 70);
        if (f >= 0) status = Team.AddAffection(a, new[] { -10, 10, 9999 }[f]);
        Text($"Luck {a.Luck} is fixed by the game.", true);
        var roll = a.StatRoll;
        int[] cur = { a.MaxHP, a.Attack, a.Defense, a.SpecialAttack, a.SpecialDefense, a.Speed };
        Text($"Innate points (0 to the species max)  ·  total {Team.RollSum(a)}", true);
        for (int i = 0; i < 6 && roll != null && i < roll.Length; i++)
        {
            int k = Choice($"{Names.Stats[i]}  {roll[i]}/{Team.RollMax(a, i)}  ({cur[i]})", new[] { "-1", "+1", "Max" }, -1, 230, 60);
            if (k == 0) status = Team.SetRoll(a, i, roll[i] - 1);
            if (k == 1) status = Team.SetRoll(a, i, roll[i] + 1);
            if (k == 2) status = Team.SetRoll(a, i, 9999);
        }
        if (Button("All innate points to max")) status = Team.MaxRolls(a);
    }

    List<Team.QuirkChoice> quirkCache; IntPtr quirkFor;
    void DrawQuirk(Animon a)
    {
        Text("Ability: " + Names.Safe(() => a.Quirk?.RealName));
        if (quirkFor != a.Pointer || quirkCache == null) { quirkCache = Team.Quirks(a); quirkFor = a.Pointer; }
        string cur = Team.CurrentQuirkType(a);
        foreach (var q in quirkCache.ToList())
        {
            var r = Next(RowH);
            if (!Shown(r)) continue;
            if (GUI.Button(new Rect(r.x, r.y + 1, 226, r.height - 2), q.Name + (q.Hidden ? " (hidden)" : ""), q.TypeName == cur ? sBtnOn : sBtn)) { status = Team.SetQuirk(a, q); quirkCache = null; }
            GUI.Label(new Rect(r.x + 236, r.y, r.width - 236, r.height), q.Desc, sDim);
        }
        var types = Team.HiddenTypes(a);
        if (types.Count == 0) Text("Hidden type: no alternatives for this species.", true);
        else
        {
            int t = Choice("Hidden type", types.Select(Names.Type).ToArray(), types.IndexOf(a.HiddenType), 150, 0);
            if (t >= 0) status = Team.SetHidden(a, types[t]);
        }
    }

    List<SkillData> learnCache; IntPtr learnFor;
    void DrawSkills(Animon a)
    {
        var known = new List<string>();
        if (a.Skills != null) for (int i = 0; i < a.Skills.Count; i++) if (a.Skills[i]?.Data != null) known.Add(Names.Skill(a.Skills[i].Data));
        Text("In use: " + string.Join(", ", known), true);
        if (learnFor != a.Pointer || learnCache == null) { learnCache = Team.Learnable(a); learnFor = a.Pointer; }
        Text($"Can learn now ({learnCache.Count}) - goes to the bench if the moves are full:", true);
        var list = learnCache;
        List("moves", list.Count, 6, (k, rr) =>
        {
            GUI.Label(new Rect(rr.x + 6, rr.y, rr.width - 100, rr.height), Names.Skill(list[k]), sText);
            if (GUI.Button(new Rect(rr.xMax - 86, rr.y + 1, 80, rr.height - 2), "Learn", sBtn)) { status = Team.Teach(a, list[k]); learnCache = null; }
        });
    }

    // ================= INVENTORY =================
    List<(ItemData d, int n, string name)> addRows; float addTime;
    readonly Dictionary<IntPtr, int> furnAmount = new(); float furnTime;
    void DrawInventory()
    {
        int m = Choice($"Money  {Money.Get():N0}", new[] { "+10,000", "+50,000", "+100,000" }, -1, 230, 100);
        if (m >= 0) status = Money.Add(new[] { 10_000, 50_000, 100_000 }[m]);
        if (Check("Sure crafting", Settings.SureCraft, "materials used as usual"))
        { Settings.SureCraft = !Settings.SureCraft; Settings.Save(); status = Settings.SureCraft ? "Crafting always succeeds." : "Normal crafting success rate."; }
        if (Time.unscaledTime > recipeTime) { recipeCount = Recipes.Count(); recipeTime = Time.unscaledTime + 3f; }
        if (Button("Unlock all recipes", $"known {recipeCount.known}/{recipeCount.total}")) { status = Recipes.UnlockAll(); recipeTime = 0; }

        if (Header("Inv/add", "Add items", true))
        {
            indent += Indent;
            if (Bag.Catalog == null) Bag.LoadCatalog();
            Text("Only real game items, up to the bag maximum.", true);
            Search("add");
            if (addRows == null || Time.unscaledTime > addTime) { addRows = Bag.Catalog.Select(e => (e.Data, Bag.Amount(e.Data), e.Name)).ToList(); addTime = Time.unscaledTime + 2f; }
            var rows = addRows.Where(x => Match("add", x.Item3)).ToList();
            List("add", rows.Count, 8, (k, rr) =>
            {
                var (d, n, name) = rows[k];
                GUI.Label(new Rect(rr.x + 6, rr.y, rr.width - 300, rr.height), name, sText);
                GUI.Label(new Rect(rr.xMax - 290, rr.y, 90, rr.height), $"{n}/{d.MaxStack}", sDim);
                if (GUI.Button(new Rect(rr.xMax - 196, rr.y + 1, 60, rr.height - 2), "+1", sBtn)) { status = Bag.Change(d, 1); addRows = null; }
                if (GUI.Button(new Rect(rr.xMax - 132, rr.y + 1, 60, rr.height - 2), "+10", sBtn)) { status = Bag.Change(d, 10); addRows = null; }
                if (GUI.Button(new Rect(rr.xMax - 68, rr.y + 1, 62, rr.height - 2), "Max", sBtn)) { status = Bag.Change(d, d.MaxStack); addRows = null; }
            });
            indent -= Indent;
        }
        if (Header("Inv/furniture", "Furniture", true))
        {
            indent += Indent;
            if (Furniture.Catalog == null) Furniture.Load();
            Text("Real game furniture, added to the Anispace furniture storage.", true);
            int all = Choice("Add every piece", new[] { "x1", "x10", "x50" }, -1, 150, 70);
            if (all >= 0) { status = Furniture.AddAll(new[] { 1, 10, 50 }[all]); furnAmount.Clear(); }
            Search("furn");
            var rows = Furniture.Catalog.Where(e => Match("furn", e.Name)).ToList();
            if (Time.unscaledTime > furnTime) { furnAmount.Clear(); furnTime = Time.unscaledTime + 2f; }
            List("furn", rows.Count, 8, (k, rr) =>
            {
                var e = rows[k];
                if (!furnAmount.TryGetValue(e.Data.Pointer, out var n)) furnAmount[e.Data.Pointer] = n = Furniture.Amount(e.Data);
                GUI.Label(new Rect(rr.x + 6, rr.y, rr.width - 240, rr.height), e.Name + (e.Variant.Length > 0 ? "  (" + e.Variant + ")" : ""), sText);
                GUI.Label(new Rect(rr.xMax - 210, rr.y, 70, rr.height), "x" + n, sDim);
                if (GUI.Button(new Rect(rr.xMax - 132, rr.y + 1, 60, rr.height - 2), "+1", sBtn)) { status = Furniture.Add(e, 1); furnAmount.Remove(e.Data.Pointer); }
                if (GUI.Button(new Rect(rr.xMax - 68, rr.y + 1, 62, rr.height - 2), "+5", sBtn)) { status = Furniture.Add(e, 5); furnAmount.Remove(e.Data.Pointer); }
            });
            indent -= Indent;
        }
        Gap();
    }

    (int known, int total) recipeCount; float recipeTime;

    // ================= TROPHIES =================
    List<Trophies.Entry> trophyRows; float trophyTime; (int done, int total) trophyCount; IntPtr trophyConfirm;
    void DrawTrophies()
    {
        if (trophyRows == null || Time.unscaledTime > trophyTime) { trophyRows = Trophies.Missing(); trophyCount = Trophies.Count(); trophyTime = Time.unscaledTime + 3f; }
        Text($"Unlocked {trophyCount.done}/{trophyCount.total}  ·  only the missing ones are listed", true);
        Text("Unlocks in the game and on Steam: it can't be undone. Click Unlock, then Sure? to confirm.", true);
        Search("troph");
        var rows = trophyRows.Where(x => Match("troph", x.Name + " " + x.Desc)).ToList();
        List("troph", rows.Count, 7, (k, rr) =>
        {
            var e = rows[k];
            GUI.Label(new Rect(rr.x + 6, rr.y + 2, rr.width - 110, 24), e.Name, sBold);
            GUI.Label(new Rect(rr.x + 6, rr.y + 24, rr.width - 110, rr.height - 26), e.Desc, new GUIStyle(sDim) { wordWrap = true, alignment = TextAnchor.UpperLeft });
            bool sure = trophyConfirm == e.Data.Pointer;
            if (GUI.Button(new Rect(rr.xMax - 96, rr.y + 12, 90, 30), sure ? "Sure?" : "Unlock", sure ? sBtnOn : sBtn))
            {
                if (!sure) trophyConfirm = e.Data.Pointer;
                else { status = Trophies.Unlock(e.Data); trophyConfirm = IntPtr.Zero; trophyRows = null; }
            }
        }, 62);
    }

    static string Short(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + ".";
}
