// The page Resources, the same in every plan: shortcuts to tools of Windows, the official pages of useful programs, our guides and where to
// find us. Nothing here changes a setting. A shortcut opens a tool that is part of Windows (always by its full path), a download opens the
// maker's own page in the browser: the app never downloads or starts a program of somebody else.
// Also here: the small menu above the account card in the sidebar.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class ResItem {
    public string Id, Icon, Title, Sub, Act, Target, Args, Words = "", For = "";  // For: the maker of the graphics card or processor it belongs to
    public ResItem(string id, string icon, string title, string sub, string act, string target, string args, string words) { Id = id; Icon = icon; Title = title; Sub = sub; Act = act; Target = target; Args = args; Words = words ?? ""; }
    public ResItem Of(string maker) { For = maker; return this; }
}

static class ResPlaces {
    static ResItem S(string id, string icon, string title, string sub, string target, string args, string words) { return new ResItem(id, icon, title, sub, "Open", target, args, words); }
    static ResItem D(string id, string icon, string title, string sub, string url) { return new ResItem(id, icon, title, sub, "Download", url, null, "download program"); }
    static ResItem G(string page, string icon, string title, string sub) { return new ResItem("g_" + page, icon, title, sub, "Read", Site + "guides/" + page + ".html", null, "guide help"); }
    public const string Site = "https://believertweaks.com/";

    // Target: a file of System32, a page of Windows Settings ("ms-settings:"), or "bios".
    public static readonly ResItem[] Shortcuts = {
        new ResItem("bios", "bios", "Restart into BIOS", "Restarts the PC and opens its BIOS. You are asked first.", "Restart", "bios", null, "uefi firmware"),
        S("display", "dock", "Display settings", "Set the refresh rate of your monitor and its resolution.", "ms-settings:display-advanced", null, "monitor hz"),
        S("graphics", "gpu", "Graphics settings", "Choose which graphics card a game uses.", "ms-settings:display-advancedgraphics", null, "gpu hags"),
        S("mouse", "input", "Mouse settings", "The classic mouse window: speed, buttons and pointer precision.", "main.cpl", null, "pointer acceleration"),
        S("sound", "sound", "Sound devices", "Choose headphones and microphone, set the volume and quality.", "mmsys.cpl", null, "audio headset"),
        S("net", "net", "Network connections", "Your cable and Wi-Fi connections with their properties.", "ncpa.cpl", null, "adapter dns ip"),
        S("devices", "system", "Device Manager", "Every part of the PC and its driver.", "devmgmt.msc", null, "drivers hardware"),
        S("tasks", "analyzer", "Task Manager", "See what uses the processor, the memory and the disk right now.", "taskmgr.exe", null, "processes cpu"),
        S("update", "update", "Windows Update", "Look for updates of Windows and pause them for a while.", "ms-settings:windowsupdate", null, "updates"),
        S("security", "check", "Windows Security", "Virus protection, firewall and the security of this device.", "windowsdefender:", null, "defender antivirus"),
        S("control", "settings", "Control Panel", "The classic settings of Windows.", "control.exe", null, "settings"),
        S("apps", "profiles", "Installed apps", "Remove or repair programs on this PC.", "ms-settings:appsfeatures", null, "uninstall programs"),
        S("info", "info", "System Information", "Lists your parts, drivers and the version of Windows.", "msinfo32.exe", null, "specs hardware"),
        S("restore", "backups", "System Restore", "Takes Windows back to an earlier restore point. You choose the point and confirm it.", "rstrui.exe", null, "restore point"),
        S("reset", "refresh", "Reset this PC", "Opens the recovery page of Windows. Nothing is reset until you start it there.", "ms-settings:recovery", null, "reinstall recovery")
    };
    // Only the makers' own pages.
    public static readonly ResItem[] Downloads = {
        D("nvidia", "gpu", "NVIDIA graphics driver", "The newest driver for GeForce cards.", "https://www.nvidia.com/en-us/drivers/").Of("NVIDIA"),
        D("amd", "gpu", "AMD graphics and chipset driver", "The newest drivers for Radeon cards and Ryzen boards.", "https://www.amd.com/en/support/download/drivers.html").Of("AMD"),
        D("intel", "gpu", "Intel graphics driver", "The newest driver for Intel Arc and built-in graphics.", "https://www.intel.com/content/www/us/en/download-center/home.html").Of("Intel"),
        D("ddu", "clean", "Display Driver Uninstaller (DDU)", "Removes a graphics driver completely before a clean install.", "https://www.wagnardsoft.com/display-driver-uninstaller-ddu"),
        D("cru", "dock", "Custom Resolution Utility (CRU)", "Makes your own resolutions, also stretched ones.", "https://www.monitortests.com/forum/Thread-Custom-Resolution-Utility-CRU"),
        D("afterburner", "bench", "MSI Afterburner", "Shows temperatures and clocks, sets the fans of the graphics card.", "https://www.msi.com/Landing/afterburner/graphics-cards"),
        D("ryzen", "system", "AMD Ryzen Master", "Shows and sets how a Ryzen processor runs.", "https://www.amd.com/en/products/software/ryzen-master.html"),
        D("hwinfo", "analyzer", "HWiNFO", "Every sensor of the PC: temperatures, clocks and power.", "https://www.hwinfo.com/download/"),
        D("cpuz", "info", "CPU-Z", "Shows the processor, the board and the real speed of the memory.", "https://www.cpuid.com/softwares/cpu-z.html"),
        D("latencymon", "latency", "LatencyMon", "Finds the driver behind crackling sound and short freezes.", "https://www.resplendence.com/latencymon"),
        D("diskinfo", "disk", "CrystalDiskInfo", "Shows how healthy your SSD or hard drive is.", "https://crystalmark.info/en/software/crystaldiskinfo/"),
        D("vcredist", "tasks", "Visual C++ runtimes", "For games that do not start because a DLL is missing. From Microsoft.", "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist")
    };
    public static readonly ResItem[] Guides = {
        G("fortnite-stutter", "alert", "Fortnite freezes and stutters", "Where they come from and what to check first."),
        G("fortnite-update", "gamemode", "FPS drops after an update", "What a Fortnite update changes on your PC."),
        G("fortnite-ping", "net", "High ping and packet loss", "Your home, your provider or the server: how to tell."),
        G("mouse-delay", "input", "Mouse delay in Fortnite", "Settings that make aiming feel slow."),
        G("windows-11-fortnite", "settings", "Windows 11 settings for Fortnite", "What is worth changing and what is not."),
        G("bios-gaming", "bios", "BIOS settings for gaming", "Memory speed, Resizable BAR and what to leave alone."),
        G("weak-pc", "bench", "Fortnite on a weak PC", "How to get playable FPS on old parts."),
        G("fortnite-console", "games", "Fortnite on PlayStation and Xbox", "The settings that count on a console.")
    };
    public static readonly ResItem[] Us = {
        new ResItem("discord", "discord", "Our Discord", "Ask for help, share clips and see what is new.", "Join", "discord", null, "community help"),
        new ResItem("site", "home", "Our website", "Plans, guides and downloads.", "Open", Site, null, "believertweaks.com"),
        new ResItem("source", "folder", "Source code of the Free app", "Read on GitHub what the Free app does.", "Open", "https://github.com/believertweaks/believer-tweaks-free", null, "github open source")
    };

    // The file and its arguments for a shortcut. Consoles and Control Panel pages are opened by the program of Windows that shows them.
    public static ProcessStartInfo Start(ResItem r) {
        string sys = Environment.SystemDirectory, t = r.Target; ProcessStartInfo i;
        if (t.EndsWith(":") || t.StartsWith("ms-settings:")) i = new ProcessStartInfo(t);
        else if (t.EndsWith(".msc")) i = new ProcessStartInfo(Path.Combine(sys, "mmc.exe"), "\"" + Path.Combine(sys, t) + "\"");
        else if (t.EndsWith(".cpl")) i = new ProcessStartInfo(Path.Combine(sys, "control.exe"), "\"" + Path.Combine(sys, t) + "\"");
        else i = new ProcessStartInfo(Path.Combine(sys, t), r.Args ?? "");
        i.UseShellExecute = true; return i;
    }
    public static bool Exists(ResItem r) {
        string t = r.Target; return t == "bios" || t == "windowsdefender:" || t.StartsWith("ms-settings:") || File.Exists(Path.Combine(Environment.SystemDirectory, t));
    }
}

// A shortcut: the look of a tweak card, with a wide button where the switch would be.
class ResTile : RoundPanel, IGridCard {
    const int Pad = 24; readonly IconBox icon; readonly Label title, desc; readonly Button go; readonly string text; int sepY;
    public ResTile(ResItem r, Action run) {
        text = r.Sub; icon = new IconBox(r.Icon); icon.Tint = Theme.Ice; icon.Size = new Size(36, 36); icon.BackColor = Color.Transparent; icon.Location = new Point(Pad - 3, 12); Controls.Add(icon);
        title = Text1(r.Title, TweakCard.TitleF, Theme.Text); desc = Text1(r.Sub, Theme.Body, Theme.Dim); desc.AccessibleName = r.Sub;
        go = MainForm.MkBtn(r.Act, false); go.AccessibleName = r.Act + ": " + r.Title; go.Click += delegate { run(); }; Controls.Add(go);
    }
    Label Text1(string s, Font f, Color c) { Label l = new Label(); l.UseMnemonic = false; l.AutoEllipsis = true; l.Text = s; l.Font = f; l.ForeColor = c; Controls.Add(l); return l; }
    public int Needs(int w) { return TweakCard.TextTop + TweakCard.Two + 24 + 72; }
    public void Lay() {
        sepY = TweakCard.TextTop + TweakCard.Two + 22; title.SetBounds(Pad + 36, 21, Width - 2 * Pad - 36, 24); TweakCard.FitName(title);
        int dw = Width - 2 * Pad + 4; desc.Text = TweakCard.Fit(text, dw - 6); desc.SetBounds(Pad - 3, TweakCard.TextTop, dw, TweakCard.Two + 2);
        go.SetBounds(Pad, sepY + 16, Width - 2 * Pad, 36); Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); if (sepY <= 0) return; Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.None;
        using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.05f))) { p.DashPattern = new[] { 10f, 5f }; g.DrawLine(p, Pad, sepY, Width - Pad, sepY); }
    }
}

// The menu above the account card. Arrow keys, Enter and Esc work.
class AccMenu : Control {
    public class Entry { public string Icon, Text; public bool Out, Line; public Color Tint = Color.Empty; public Action Go; }  // Out: opens the browser. Line: a line above it
    const int RowH = 38, LineH = 11, Pad = 6; List<Entry> items = new List<Entry>(); int sel = -1; public event Action<Entry> Pick; public event Action Closed;
    public AccMenu() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Visible = false; AccessibleRole = AccessibleRole.MenuPopup; AccessibleName = "Account menu"; }
    public List<Entry> Items { get { return items; } }
    public void Set(List<Entry> l) { items = l; sel = -1; Height = 2 * Pad + l.Count * RowH + l.Count(i => i.Line) * LineH + 1; Invalidate(); }
    Rectangle Row(int n) { int y = Pad; for (int i = 0; i <= n; i++) { if (items[i].Line) y += LineH; if (i < n) y += RowH; } return new Rectangle(Pad, y, Width - 2 * Pad - 1, RowH - 2); }
    int At(Point p) { for (int i = 0; i < items.Count; i++) if (Row(i).Contains(p)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.Location); Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; if (i != sel) { sel = i; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); int i = At(e.Location); if (i >= 0 && e.Button == MouseButtons.Left && Pick != null) Pick(items[i]); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Enter || k == Keys.Escape || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e); int n = items.Count; if (n == 0) return;
        if (e.KeyCode == Keys.Down) sel = (sel + 1) % n; else if (e.KeyCode == Keys.Up) sel = sel <= 0 ? n - 1 : sel - 1;
        else if (e.KeyCode == Keys.Escape) { if (Closed != null) Closed(); } else if (e.KeyCode == Keys.Enter) { if (sel >= 0 && Pick != null) Pick(items[sel]); } else return;
        e.Handled = true; Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Side);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 12)) { using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Card, Theme.CardHi, 0.55f))) g.FillPath(b, gp); using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.14f))) g.DrawPath(p, gp); }
        for (int i = 0; i < items.Count; i++) {
            Entry x = items[i]; Rectangle r = Row(i); Color c = !x.Tint.IsEmpty ? x.Tint : i == sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, 0.75f);
            if (x.Line) using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.08f))) g.DrawLine(p, r.X + 8, r.Y - LineH / 2 - 1, r.Right - 8, r.Y - LineH / 2 - 1);
            if (i == sel) using (GraphicsPath gp = G.RR(r, 8)) using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Sel, Theme.Text, 0.06f))) g.FillPath(b, gp);
            using (Pen p = new Pen(c, 1.9f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; Pic(g, p, x.Icon, r.X + 10, r.Y + (r.Height - 16) / 2, 16); if (x.Out) Pic(g, p, "out", r.Right - 22, r.Y + (r.Height - 11) / 2, 11); }
            TextRenderer.DrawText(g, x.Text, Theme.Nav, new Rectangle(r.X + 36, r.Y, r.Width - 36 - (x.Out ? 26 : 8), r.Height), c, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
    static void Pic(Graphics g, Pen p, string key, float x, float y, float s) { GraphicsState st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(s / 24f, s / 24f); Icons.Draw(g, p, key); g.Restore(st); }
}

partial class MainForm {
    internal static readonly string[] ResTabs = { "Shortcuts", "Downloads", "Guides", "Community" };
    PageView resPage; ChipFlow resRow; int resTab = -1; readonly Dictionary<int, Control> resParts = new Dictionary<int, Control>(); RowList resLoads;

    void BuildResources() {
        Panel p = NewPage("Resources", "Tools of Windows, useful programs and our guides in one place."); resPage = (PageView)p;
        resRow = new ChipFlow(); resRow.SetBounds(24, 84, 742, 40); p.Controls.Add(resRow);
        for (int i = 0; i < ResTabs.Length; i++) { ChipBtn c = new ChipBtn(); int n = i; c.Key = "res" + i; c.Quiet = true; c.Text = ResTabs[i]; c.Width = c.PreferredWidth(); c.Click += delegate { ResShow(n); resPage.Pos = 0; }; resRow.Controls.Add(c); }
        resRow.Height = resRow.Flow(742); ResShow(0);
    }

    // Only the open tab is on the page; the others are made when they are needed.
    void ResShow(int n) {
        if (n == 1 && resLoads != null) resLoads.Set(ResRows(1));  // the graphics card is known a moment after the start
        if (n == resTab) return;
        Design(resPage, delegate {
            Control old, now; if (resParts.TryGetValue(resTab, out old)) resPage.Controls.Remove(old);
            bool made = !resParts.TryGetValue(n, out now); if (made) { now = resParts[n] = n == 0 ? ResGrid() : ResList(n); if (started) now.Left += 16; }  // see MainForm(): pages are written from x = 24
            resPage.Controls.Add(now); resTab = n; resPage.AutoScrollMinSize = new Size(0, now.Bottom + 16); if (made && started) Polish(resPage);
        });
        foreach (ChipBtn b in resRow.Controls.OfType<ChipBtn>()) { b.Sel = b.Key == "res" + n; b.Invalidate(); }
    }
    Control ResGrid() {
        TweakGrid g = new TweakGrid(); foreach (ResItem x in ResPlaces.Shortcuts) { ResItem r = x; if (ResPlaces.Exists(r)) g.Controls.Add(new ResTile(r, delegate { ResOpen(r); })); }
        g.SetBounds(24, resRow.Bottom + 14, Fluid.W0, g.Flow(Fluid.W0)); return g;
    }
    static readonly string[] ResNotes = { "", "Each button opens the official page of its maker in your browser. Nothing is downloaded by Believer Tweaks itself.", "Short guides on our website. They open in your browser.", "Questions, ideas and news." };
    Control ResList(int n) {
        RoundPanel c = Card(24, resRow.Bottom + 14, 742, 100); Label l = Lbl(c, ResNotes[n], Theme.Small, Theme.Dim, 18, 14, 706, 18); Fluid.Set(l, "W");
        RowList list = new RowList(); list.SetBounds(2, 42, 738, 60); Fluid.Set(list, "W"); c.Controls.Add(list); list.Set(ResRows(n)); c.Height = list.Bottom + 8; if (n == 1) resLoads = list; return c;
    }
    List<RowList.Row> ResRows(int n) {
        List<RowList.Row> rows = new List<RowList.Row>(); ResItem[] all = n == 1 ? ResPlaces.Downloads : n == 2 ? ResPlaces.Guides : ResPlaces.Us;
        foreach (ResItem x in all) {
            ResItem r = x; if (r.Target == "discord" && DiscordInvite.Length == 0) continue;
            bool mine = r.For.Length > 0 && r.For == hw.GpuVendor; RowList.Row w = new RowList.Row(); w.Icon = r.Icon; w.Tint = r.Target == "discord" ? DiscordBlue : Theme.Ice; w.Title = r.Title; w.Sub = r.Sub; w.Right = mine ? "Your graphics card" : ""; w.RightTint = Theme.Good;
            w.Acts = new[] { r.Act }; w.Do = delegate { ResOpen(r); }; if (mine) rows.Insert(0, w); else rows.Add(w);
        }
        return rows;
    }

    void ResOpen(ResItem r) {
        if (r.Target == "discord") { OpenInvite(); return; }
        if (r.Target == "bios") { RestartToBios(false); return; }
        if (r.Target.StartsWith("https://")) { SetStatus(OpenUrl(r.Target) ? r.Title + ": opened in your browser." : "Could not open the browser. Open this address yourself: " + r.Target); return; }
        try { using (Process.Start(ResPlaces.Start(r))) { } SetStatus("Opened: " + r.Title + "."); }
        catch (Exception e) { SetStatus("Error: Windows could not open " + r.Title + ". " + e.Message); }
    }

    // shutdown /r /fw, always after a question. list: asked from the BIOS page, which has a list to take along.
    void RestartToBios(bool list) {
        string key = "\r\n\r\nIf your drive is encrypted with BitLocker, have the recovery key at hand first.";
        string first = list ? "Save your work, close your games and send the list to your phone first: the BIOS can't show this page." : "Save your work and close your games first.";
        if (Msg.Show(this, "Restart the PC now and open the BIOS?\r\n\r\n" + first + key + "\r\n\r\nBeliever Tweaks changes nothing in the BIOS. You change the settings yourself, then choose Save and Exit.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string o = Sys.Run("shutdown.exe", "/r /fw /t 5");
        if (o.Trim().Length > 0) Msg.Show(this, "Windows could not restart into the BIOS: " + o.Trim() + "\r\n\r\nRestart and press Del or F2 while the PC starts instead.", "Believer Tweaks", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    IEnumerable<SearchHit> ResHits() {
        foreach (ResItem x in ResPlaces.Shortcuts.Where(ResPlaces.Exists).Concat(ResPlaces.Downloads).Concat(ResPlaces.Guides)) {
            ResItem r = x; yield return new SearchHit { Title = r.Title, Where = r.Act == "Read" ? "Guide" : r.Act == "Download" ? "Official page" : "Shortcut", Icon = r.Icon, Words = r.Words + " " + r.Sub, Go = delegate { ResOpen(r); } };
        }
    }

    // ------------------------------------------------------------ the menu of the account card
    AccMenu accMenu; ClickAway accAway;
    internal List<AccMenu.Entry> AccEntries() {
        List<AccMenu.Entry> l = new List<AccMenu.Entry>();
        l.Add(new AccMenu.Entry { Icon = "account", Text = "Account", Go = delegate { GoTo(Array.IndexOf(navKeys, "account")); } });
        l.Add(new AccMenu.Entry { Icon = "settings", Text = "Settings", Go = delegate { GoTo(Array.IndexOf(navKeys, "settings")); } });
        if (License.RateOpen) l.Add(new AccMenu.Entry { Icon = "news", Text = "Rate the app", Go = RateAsk });  // only while the server takes stars from this account
        if (!TopPlan) l.Add(new AccMenu.Entry { Icon = "pro", Text = "Upgrade", Tint = Theme.Accent, Go = delegate { OpenPlans(null, 0); } });
        if (DiscordInvite.Length > 0) l.Add(new AccMenu.Entry { Icon = "discord", Text = "Join our Discord", Out = true, Line = true, Go = OpenInvite });
        l.Add(new AccMenu.Entry { Icon = "exit", Text = "Sign out", Line = true, Go = DoSignOut });
        return l;
    }
    // Signed out there is nothing to choose from: the card leads to the page with the sign-in.
    void AccCardClick() {
        if (accMenu != null && accMenu.Visible) { AccMenuHide(); return; }
        if (Api.Refresh == null && Api.Access == null) { GoTo(Array.IndexOf(navKeys, "account")); return; }
        AccMenuShow();
    }
    void AccMenuShow() {
        if (accMenu == null) {
            accMenu = new AccMenu(); sidePanel.Controls.Add(accMenu); accMenu.Closed += delegate { AccMenuHide(); navAccount.Focus(); }; accMenu.Pick += delegate(AccMenu.Entry e) { AccMenuHide(); e.Go(); };
            accAway = new ClickAway(delegate(Point p) { if (!accMenu.RectangleToScreen(accMenu.ClientRectangle).Contains(p) && !navAccount.RectangleToScreen(navAccount.ClientRectangle).Contains(p)) AccMenuHide(); });
        }
        accMenu.Set(AccEntries()); accMenu.SetBounds(navAccount.Left, navAccount.Top - accMenu.Height - 6, navAccount.Width, accMenu.Height); accMenu.Visible = true; accMenu.BringToFront(); accMenu.Focus();
        Application.RemoveMessageFilter(accAway); Application.AddMessageFilter(accAway);
    }
    void AccMenuHide() { if (accMenu == null) return; accMenu.Visible = false; Application.RemoveMessageFilter(accAway); }
}
