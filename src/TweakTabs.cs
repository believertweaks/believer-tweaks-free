// The tweak pages: FPS Boost, GPU, Input Lag, Network and System.
// The same pages in every plan: in Free they hold the free tweaks and behind them, locked, what a plan adds (LockCard.cs). The tools on them are only in the full app.
// Each page opens with a hero card (what the page is for, a ring with how many of its tweaks are on, Apply recommended / Undo this page),
// then its tweaks in two sections: SURFACE (switches Windows also shows in Settings) and DEEP (drivers, power-plan internals, the scheduler).
// Input Lag adds a mouse polling-rate test and the mouse and USB check (MouseCheck.cs), Network the check of the card and its cable (NicCheck.cs) and a connection test. Retired tweaks that are still on are listed at the bottom of FPS Boost.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class MainForm {
    internal class TabDef {
        public string Key, Icon, Title, Sub, Head, Blurb; public string[] Ids;
        public TabDef(string key, string icon, string title, string sub, string head, string blurb, params string[] ids) { Key = key; Icon = icon; Title = title; Sub = sub; Head = head; Blurb = blurb; Ids = ids; }
    }
    // Every tweak that is offered sits on exactly one page (the self-test checks this).
    internal static readonly TabDef[] TabDefs = {
        new TabDef("fps", "boost", "FPS Boost", "More frames and steadier frame times.",
            "More frames, fewer spikes", "Power, CPU and Windows settings that change your FPS and 1% lows. Every change is journaled and can be undone.",
            "power", "winopt", "gamemode", "dvr", "bgapps", "vbs", "throttle", "park", "mitig", "hyperv"),
        new TabDef("gpu", "gpu", "GPU", "Your graphics card and driver, set up for Fortnite.",
            "Your graphics card, tuned for Fortnite", "Windows graphics settings, and NVIDIA driver settings in the game's own driver profile so other programs keep theirs. The live numbers show if the card is held back.",
            "gpupref", "hags", "msi", "nvpower", "nvlatency", "nvshader", "nvrefresh"),
        new TabDef("input", "input", "Input Lag", "Less delay from your hand to the screen.",
            "Faster from click to screen", "Mouse, keyboard and USB settings, and how Windows runs the game process. Test your mouse's polling rate below.",
            "mouse", "keys", "usb", "ifeo", "fso"),
        new TabDef("net", "net", "Network", "Fewer delay spikes from your own PC and network card.",
            "Steadier connection in fights", "Your ping to Fortnite depends mostly on your internet line and a cable. These remove the delay spikes your own PC adds.",
            "delivery", "wifi", "nicpower", "intmod"),
        new TabDef("system", "system", "System", "Memory, scheduler and power states, out of the game's way.",
            "Windows that stays out of the way", "Fewer background hiccups: memory compression, game priority, PCI Express power states and a real shutdown.",
            "faststart", "pcie", "memcomp", "idle"),
    };

    class TabState { public TabDef Def; public List<Tweak> List; public Label Line; public int EndY; public bool Filled; }
    List<TabState> tabStates = new List<TabState>();
    static readonly Font HeroHead = new Font(Theme.Title.FontFamily, 16.5f, FontStyle.Regular);

    void BuildTweakTabs() {
        foreach (TabDef d in TabDefs) {
            Panel p = NewPage("Tweaks", HubSub);
            List<Tweak> list = d.Ids.Select(id => Tweaks.Get(id)).Where(t => t != null && !t.Hidden && t.Risk == null).ToList();  // the risky ones have their own section
            TabState st = new TabState(); st.Def = d; st.List = list; tabStates.Add(st);
            int y = AddTabHero(p, st);
            if (d.Key == "net") y = AddPresetCard(p, y) + 16;
            y = AddTweakList(p, list, y, Locked.Pages.Where(i => i.Page == d.Key && i.Note != "risky").ToList()) + 22;
            st.EndY = y; p.AutoScrollMinSize = new Size(0, y + 10);
        }
        UpdateHeroes();
    }

    // The buttons of the page next to its name, and under it how many of its tweaks are on. Returns where the page goes on.
    int AddTabHero(Panel p, TabState st) {
        TabState s = st; int y = AddHub(p, st.Def.Key); RoundPanel c = HubCard(p, y, st.Def.Icon, st.Def.Title, out st.Line);
        if (st.List.Count == 0) return y + 84 + 16;  // nothing of this page is in the own plan
        Btn(c, "Undo", false, 742 - 20 - 180 - 10 - 90, 24, 90, delegate { UndoTab(s); }).Height = 36;
        Btn(c, "Apply recommended", true, 742 - 20 - 180, 24, 180, delegate { ApplyTab(s); }).Height = 36;
        return y + 84 + 16;
    }

    // Recommended on a page: its part of the Performance profile on desktops, of the Balanced profile on laptops.
    List<Tweak> TabRecommended(TabState st) {
        HashSet<string> rec = PageRec(); return st.List.Where(t => IsRec(t, rec) && (t.Tier < 2 || License.IsPremium)).ToList();
    }

    void ApplyTab(TabState st) {
        if (profBusy) return;
        if (!License.Has(Edition.IsFree ? "tweaks_basic" : "apply_tweaks")) { NeedPro("Applying tweaks"); return; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to change the system."); return; }
        Cursor = Cursors.WaitCursor;
        List<Tweak> todo = new List<Tweak>(); int skipped = 0;
        foreach (Tweak t in TabRecommended(st)) { if (t.IsOn()) continue; if (t.WhyNot() != null) { skipped++; continue; } todo.Add(t); }
        string left; todo = InUse.Split(todo, out left);
        Cursor = Cursors.Default;
        if (todo.Count == 0 && left.Length > 0) { SetStatus("Nothing was changed: this PC uses what is left on " + st.Def.Title + ". Switch it on by hand if you want it."); return; }
        if (todo.Count == 0) { SetStatus("Everything recommended on " + st.Def.Title + " is already on" + (skipped > 0 ? " (" + skipped + " not needed on this PC)." : ".")); return; }
        string names = string.Join("\r\n", todo.Select(t => "• " + t.Title).ToArray());
        if (Msg.Show(this, "Apply " + todo.Count + " recommended tweak(s) on " + st.Def.Title + "?\r\n\r\n" + names + left + "\r\n\r\nReview your backups before applying these settings.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string restoreNote;
        if (!ConfirmOnUI(out restoreNote)) return;
        Cursor = Cursors.WaitCursor;
        int ok = 0; bool reboot = false; string err = null;
        string operation = Guid.NewGuid().ToString("N");
        foreach (Tweak t in todo) {
            try { t.Enable(operation); ok++; reboot |= t.Reboot; } catch (Exception ex) { err = t.Title + " — " + ex.Message; }
            Application.DoEvents();
        }
        profBusy = false; Cursor = Cursors.Default; RefreshToggles();
        if (err != null) SetStatus("Error: " + err + " (" + ok + " other tweak(s) applied)");
        else SetStatus("Enabled: " + ok + " tweak(s) on " + st.Def.Title + (reboot ? ". Reboot to finish." : "."));
        ShowRestoreNote(restoreNote);
    }

    void UndoTab(TabState st) {
        if (profBusy) return;
        List<Tweak> on = st.List.Where(t => t.IsOn()).ToList();
        if (on.Count == 0) { SetStatus("Nothing to undo on " + st.Def.Title + ": none of its tweaks are on."); return; }
        if (Msg.Show(this, "Switch off the " + on.Count + " tweak(s) that are on on " + st.Def.Title + "? Your original settings are put back.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int n = 0; bool reboot = false;
        foreach (Tweak t in on) { try { t.Disable(); n++; reboot |= t.Reboot; } catch (Exception ex) { SetStatus("Revert error: " + t.Title + " — " + ex.Message); } }
        RefreshToggles(); SetStatus("Reverted: " + n + " tweak(s) on " + st.Def.Title + (reboot ? ". Reboot to finish." : "."));
    }

    void UpdateHeroes() {
        foreach (TabState st in tabStates) {
            int on = st.List.Count(t => t.IsOn()), all = st.List.Count;
            if (all == 0) { st.Line.Text = "Everything here is in Plus. " + st.Def.Sub; continue; }
            st.Line.Text = (on == 0 ? "No tweaks on yet. " : on == all ? "All " + all + " on. " : on + " of " + all + " on. ") + st.Def.Sub;
        }
        UpdatePresetCard();
    }
}
