// One place for every tweak. The menu has a single entry "Tweaks"; behind it are several pages (the library, FPS, GPU, Input,
// Network and System) that share the same top: name, search and a row of sections. So it feels like one page, while every page keeps
// its own tools. Here too: a switch that slides at once and does its work in the background, one change after the other.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

partial class MainForm {
    internal class HubTab { public string Key, Text, Page; public HubTab(string key, string text, string page) { Key = key; Text = text; Page = page; } }
    internal static readonly HubTab[] HubTabs = {
        new HubTab("best", "Recommended", "library"), new HubTab("active", "Switched on", "library"),
        new HubTab("fps", "FPS", "fps"), new HubTab("gpu", "GPU", "gpu"), new HubTab("input", "Input", "input"), new HubTab("net", "Network", "net"), new HubTab("system", "System", "system"),
        new HubTab("g_windows", "Windows", "library"), new HubTab("g_back", "Background", "library"), new HubTab("risky", "Risky", "library")
    };
    // Sections made of several categories of the library.
    internal static readonly Dictionary<string, string[]> HubGroups = new Dictionary<string, string[]> {
        { "g_windows", new[] { "apps", "ui", "privacy", "desktop" } }, { "g_back", new[] { "background", "services", "tasks", "browsers" } }
    };
    // Categories of the library that are shown at the end of a page.
    internal static readonly Dictionary<string, string[]> HubMore = new Dictionary<string, string[]> { { "fps", new[] { "power" } }, { "input", new[] { "gaming" } }, { "net", new[] { "network" } } };

    internal static CatDef HubCat(string key) {
        switch (key) {
            case "g_windows": return new CatDef(key, "Windows", "Ads, privacy, built-in apps, the taskbar and Explorer. Built-in apps are only removed one by one.", "settings", 0);
            case "g_back": return new CatDef(key, "Background", "What Windows and browsers do by themselves while you play.", "startup", 1);
            case "risky": return new CatDef(key, "Risky", "Strong effect with a real cost. Never part of Apply recommended: read the warning first.", "check", 0);
            default: CatDef d = Catalog.Cat(key); LockedCat k = d == null ? Locked.Cat(key) : null; return k == null ? d : new CatDef(key, k.Title, k.Sub, k.Icon, k.Tier);  // a category this plan does not have
        }
    }
    static bool InHub(string page) { return HubTabs.Any(t => t.Page == page); }

    // Page tweaks that "Apply recommended" includes on this PC (no experimental or risky one is in a profile).
    HashSet<string> PageRec() { return new HashSet<string>((hw.Laptop ? Profiles.Balanced(hw) : Profiles.Performance(hw)).Ids); }
    bool IsRec(Tweak t, HashSet<string> page) { return t.Cat != null ? t.Rec : page.Contains(t.Id); }

    // Everything of a section, also what cannot change on this PC.
    List<Tweak> HubAll(string cat) {
        List<Tweak> l = LibIn(cat);
        if (cat == "best") { HashSet<string> rec = PageRec(); l.InsertRange(0, Tweaks.Live.Where(t => rec.Contains(t.Id))); }
        else if (cat == "active") l.InsertRange(0, Tweaks.All.Where(t => t.IsOn()));
        else if (cat == "risky") l = Tweaks.Live.Where(t => t.Risk != null).ToList();
        else if (cat == null) l.InsertRange(0, Tweaks.Live);
        return l;
    }
    List<Tweak> HubList(string key) {
        TabState st = tabStates.FirstOrDefault(s => s.Def.Key == key); if (st != null) return st.List;
        return LibAvailable(key);
    }
    // What the own plan does not have of a section, by its public names.
    internal static List<LockedItem> HubLocked(string cat) {
        if (cat == "active") return new List<LockedItem>(); if (cat == "best") return Locked.More(Locked.Items.Where(i => i.Rec)); if (cat == "risky") return Locked.More(Locked.Pages.Where(i => i.Note == "risky"));
        string[] group; if (!HubGroups.TryGetValue(cat, out group)) group = new[] { cat }; return Locked.More(group.SelectMany(k => Locked.In(k)));
    }

    // ------------------------------------------------------------ the shared top of the pages
    readonly List<KeyValuePair<string, ChipFlow>> hubRows = new List<KeyValuePair<string, ChipFlow>>();

    // Name, search and sections. Returns where the page goes on.
    int AddHub(Panel p, string page) {
        // Searching is done by the box at the top of the window; "All tweaks with ..." there fills this one, which is not shown.
        if (page == "library") { libSearch = Txt(p, 24, 0, 240, false); libSearch.Visible = false; }
        ChipFlow row = new ChipFlow(); row.SetBounds(24, 84, 742, 40); p.Controls.Add(row);
        foreach (HubTab t in HubTabs) {
            ChipBtn c = new ChipBtn(); c.Key = t.Key; c.Quiet = true; c.Text = t.Text; c.Width = c.PreferredWidth(); row.Controls.Add(c);
            HubTab to = t; c.Click += delegate { HubGo(to); };
        }
        row.Height = row.Flow(742); hubRows.Add(new KeyValuePair<string, ChipFlow>(page, row)); HubSel();
        AddMineBox(p.Controls.OfType<Banner>().First()); return row.Bottom + 14;
    }

    void HubGo(HubTab t) {
        if (t.Page == "library") { libCat = t.Key; libSearch.Text = ""; if (libTimer != null) libTimer.Stop(); ShowLib(); ((PageView)libPage).Pos = 0; }
        GoTo(Array.IndexOf(navKeys, t.Page)); HubSel();
    }

    void HubSel() {
        bool search = libSearch != null && libSearch.Text.Trim().Length >= 2;
        string lib = HubTabs.Any(t => t.Key == libCat) ? libCat : HubGroups.Where(g => g.Value.Contains(libCat)).Select(g => g.Key).FirstOrDefault();
        foreach (KeyValuePair<string, ChipFlow> r in hubRows) foreach (ChipBtn b in r.Value.Controls.OfType<ChipBtn>()) {
            bool sel = r.Key == "library" ? !search && b.Key == lib : b.Key == r.Key; if (b.Sel != sel) { b.Sel = sel; b.Invalidate(); }
        }
    }

    // How many are on in every section, the same on every page.
    void HubCounts() {
        if (!libScanned) return;
        Dictionary<string, string> text = new Dictionary<string, string>(); HashSet<string> lit = new HashSet<string>(), off = new HashSet<string>();
        foreach (HubTab t in HubTabs) {
            List<Tweak> l = HubList(t.Key); int on = l.Count(x => x.IsOn());
            text[t.Key] = t.Key == "active" || on == 0 ? l.Count.ToString() : on + "/" + l.Count; if (on > 0) lit.Add(t.Key); if (l.Count == 0 && t.Page == "library" && t.Key != "active" && t.Key != "best" && HubLocked(t.Key).Count == 0) off.Add(t.Key);
        }
        foreach (KeyValuePair<string, ChipFlow> r in hubRows) {
            bool moved = false;
            foreach (ChipBtn b in r.Value.Controls.OfType<ChipBtn>()) {
                int n; bool plain = int.TryParse(text[b.Key], out n);  // only what is worth a look: how many are on
                b.Count = b.Key == "active" ? (n > 0 ? text[b.Key] : "") : plain || text[b.Key].Contains("/") ? "" : text[b.Key]; b.AccessibleName = b.Text + ", " + text[b.Key]; b.Lit = lit.Contains(b.Key); if (b.Off != off.Contains(b.Key)) { b.Off = !b.Off; moved = true; }  // a section that goes leaves no gap
                b.Visible = !b.Off;
                int w = b.PreferredWidth(); if (w != b.Width) { b.Width = w; moved = true; } b.Invalidate();
            }
            if (!moved || !started) continue;
            PageView pv = (PageView)pages[Array.IndexOf(navKeys, r.Key)]; if (pv.Visible) Reflow(pv); else pv.Dirty = true;
        }
    }

    // The card under the sections: which one it is, a line about it, and room for its buttons.
    RoundPanel HubCard(Panel p, int y, string icon, string title, out Label line, int text = 330) {
        RoundPanel c = Card(24, y, 742, 84); p.Controls.Add(c);
        IconBox ib = new IconBox(icon); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.Location = new Point(18, 24); c.Controls.Add(ib);
        Lbl(c, title, Theme.Head, Theme.Text, 64, 18, text, 24); line = Lbl(c, "", Theme.Small, Theme.Dim, 64, 44, text, 18); line.AutoEllipsis = true; return c;
    }

    int AddDepthSection(Panel p, string name, string note, List<Tweak> list, int y, List<LockedItem> more = null) {
        if (list.Count == 0 && (more == null || more.Count == 0)) return y;
        int w = CapsLabel.TextWidth(name, Theme.Caps) + 2;
        CapsLabel cl = new CapsLabel(name); cl.ForeColor = name == "RISKY" ? Theme.Bad : name.StartsWith("REMOVED") ? Theme.Warn : Theme.Text; cl.SetBounds(26, y, w, 16); p.Controls.Add(cl);
        Fluid.Set(cl, "L"); Label n = Lbl(p, note, Theme.Small, Theme.Dim, 26 + w + 8, y - 1, 766 - (26 + w + 8), 18); n.AutoEllipsis = true; Fluid.Set(n, "W");
        return AddTweakList(p, list, y + 24, more) + 22;
    }

    // Once it is known what this PC has: the library's categories that belong to a page go to its end.
    void HubFill() {
        foreach (TabState st in tabStates) {
            string[] cats; if (st.Filled || !HubMore.TryGetValue(st.Def.Key, out cats)) continue; st.Filled = true;
            Panel p = pages[Array.IndexOf(navKeys, st.Def.Key)]; TabState s = st;
            Design(p, delegate {
                int y = s.EndY, before = p.Controls.Count;
                foreach (string k in cats) { List<Tweak> l = LibAvailable(k); CatDef c = HubCat(k); if (c == null) continue; s.List.AddRange(l); y = AddDepthSection(p, c.Title.ToUpperInvariant(), c.Sub, l, y, HubLocked(k)); }
                for (int i = before; i < p.Controls.Count; i++) p.Controls[i].Left += 16;
                p.AutoScrollMinSize = new Size(0, y + 10); Polish(p);
            });
        }
        UpdateHeroes();
    }

    // ------------------------------------------------------------ switching
    class Flip { public Tweak T; public bool On; public Toggle Tg; public Action After; }
    readonly Queue<Flip> flipQ = new Queue<Flip>(); Thread flipTh; readonly HashSet<Tweak> flipping = new HashSet<Tweak>(); bool flipRun; internal static bool FlipTest;  // --gmtest: the background way, on made-up settings

    // The switch slides at once; the change itself runs in the background, one after the other. If it fails, the switch slides back.
    void OnToggle(Tweak t, Toggle tg, Action after = null) {
        bool on = tg.On;
        if (flipping.Contains(t)) { tg.On = !on; return; }
        if (profBusy && !flipRun) { tg.On = !on; SetStatus("Wait a moment: other changes are still running."); return; }
        try {
            if (on) {
                if (!CanApply(t)) { tg.On = false; NeedPro("Applying tweaks"); return; }
                if (t.Risk != null ? !ConfirmRisk(t) : !ConfirmUse(t)) { tg.On = false; SetStatus("Not changed: " + t.Title + "."); return; }
                MakeRestore();
            }
        } catch (Exception ex) { tg.On = !on; SetStatus("Error: " + t.Title + " \u2014 " + ex.Message); return; }
        Flip f = new Flip { T = t, On = on, Tg = tg, After = after };
        if (License.RunningSelfTest && !FlipTest) { FlipDone(f, FlipDo(f)); return; }
        flipping.Add(t); profBusy = flipRun = true; status.Text = (on ? "Switching on: " : "Switching off: ") + t.Title + "...";
        lock (flipQ) {
            flipQ.Enqueue(f); if (flipTh != null) return;
            flipTh = new Thread(FlipLoop); flipTh.SetApartmentState(ApartmentState.STA); flipTh.IsBackground = false; flipTh.Start();  // not a background thread: closing the app never cuts a change in half
        }
    }
    static string FlipDo(Flip f) { try { if (f.On) f.T.Enable(); else f.T.Disable(); return null; } catch (Exception ex) { return ex.Message; } }
    void FlipLoop() {
        while (true) {
            Flip f; lock (flipQ) { if (flipQ.Count == 0) { flipTh = null; return; } f = flipQ.Dequeue(); }
            string err = FlipDo(f); try { BeginInvoke((MethodInvoker)delegate { FlipDone(f, err); }); } catch (InvalidOperationException) { }  // the window is gone, the change is done
        }
    }
    void FlipDone(Flip f, string err) {
        flipping.Remove(f.T); if (flipRun && flipping.Count == 0) profBusy = flipRun = false;
        if (err != null) { if (!f.Tg.IsDisposed) f.Tg.On = !f.On; SetStatus("Error: " + f.T.Title + " \u2014 " + err); }
        else SetStatus((f.On ? "Enabled: " : "Reverted: ") + f.T.Title + (f.T.Reboot ? " (reboot required)" : ""));
        RefreshToggles(); if (f.After != null) f.After();
    }
}
