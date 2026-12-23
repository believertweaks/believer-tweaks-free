// The window: drag its edges to any size (kept for the next start), fill the monitor with the button in the top bar or a double
// click on it (the taskbar stays), or press F11 for the whole screen (Esc leaves). Pages follow the width (Fluid.cs).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class MainForm {
    bool full, fullWhole; Rectangle normalBounds;
    Panel sidePanel, topPanel; Label btnClose, btnMax, btnMin;
    readonly List<KeyValuePair<string, int>> sideCaps = new List<KeyValuePair<string, int>>();  // the names of the menu groups and where they stand
    static readonly Font CaptionIcons = MakeCaptionFont();
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    bool dwmCorners;

    static Font MakeCaptionFont() {
        try { Font f = new Font("Segoe MDL2 Assets", 8.5f); if (f.Name == "Segoe MDL2 Assets") return f; f.Dispose(); } catch { }
        return null;
    }

    // The size from last time, or a comfortable one; never larger than the screen it opens on.
    static Size StartSize() {
        Rectangle wa = Screen.PrimaryScreen.WorkingArea; int w = 1240, h = 800;
        string[] p = Settings.Get("win_size", "").Split('x'); int pw, ph;
        if (p.Length == 2 && int.TryParse(p[0], out pw) && int.TryParse(p[1], out ph)) { w = pw; h = ph; }
        return new Size(Math.Max(WinW, Math.Min(w, wa.Width - 40)), Math.Max(700, Math.Min(h, wa.Height - 40)));
    }
    void SaveSize() { if (!full && !Quiet && WindowState == FormWindowState.Normal) Settings.Set("win_size", ClientSize.Width.ToString(CultureInfo.InvariantCulture) + "x" + ClientSize.Height.ToString(CultureInfo.InvariantCulture)); }

    protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.Style |= 0x20000; return cp; } }  // WS_MINIMIZEBOX: the taskbar button minimizes
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e); OneCopy.Listen(Handle);
        int round = 2, edge = ColorTranslator.ToWin32(Theme.Border);  // Windows 11 rounds the corners itself, smoothly, and draws the thin outline
        try { dwmCorners = DwmSetWindowAttribute(Handle, 33, ref round, 4) == 0; if (dwmCorners) DwmSetWindowAttribute(Handle, 34, ref edge, 4); } catch { dwmCorners = false; }
        Corners();
    }
    internal static void RoundCorners(Form f) { int round = 2; try { DwmSetWindowAttribute(f.Handle, 33, ref round, 4); } catch { } }
    void Corners() {
        if (dwmCorners) { if (Region != null) Region = null; return; }
        Region old = Region; Region = full ? null : Region.FromHrgn(CreateRoundRectRgn(0, 0, Width + 1, Height + 1, 18, 18)); if (old != null) old.Dispose();
    }

    Label AddMaxButton() {
        Label l = TopBtn("□", 0, delegate { SetFull(!full, false); }); l.Top = 14;
        if (CaptionIcons != null) { l.Font = CaptionIcons; l.Text = "\uE922"; }
        if (navTip != null) navTip.SetToolTip(l, "Full screen (F11)");
        return l;
    }

    bool OverlayUp {
        get {
            return gate != null && gate.Visible;
        }
    }

    // While the sign-in screen or the setup covers the window, Tab stays on it: the pages under it are hidden from view,
    // so the keyboard must not move there. Returns false when no such screen is up.
    internal bool OverlayTab(bool forward) {
        Control layer = gate != null && gate.Visible ? (Control)gate : null;
        if (layer == null) return false;
        Control at = ActiveControl;
        while (at is ContainerControl && ((ContainerControl)at).ActiveControl != null) at = ((ContainerControl)at).ActiveControl;
        if (at != null && !layer.Contains(at)) at = null;
        if (!layer.SelectNextControl(at, forward, true, true, true) && at == null) return false;
        return true;
    }

    internal void SetFull(bool on, bool whole) {
        if (on == full && whole == fullWhole) return;
        if (on && !full) normalBounds = Bounds;
        full = on; fullWhole = on && whole;
        if (on) { Screen sc = Screen.FromControl(this); Bounds = whole ? sc.Bounds : sc.WorkingArea; }
        else Bounds = normalBounds;
        Corners();
        if (btnMax != null) {
            if (CaptionIcons != null) btnMax.Text = full ? "\uE923" : "\uE922"; else btnMax.Text = full ? "❐" : "□";
            if (navTip != null) navTip.SetToolTip(btnMax, full ? "Exit full screen" : "Full screen (F11)");
        }
        Relayout();
    }

    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        if (started && WindowState != FormWindowState.Minimized && ClientSize.Width >= WinW) { Corners(); Relayout(); }
    }
    protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); if (started) SaveSize(); }

    // Places everything for the current window size. Also used once at start.
    Size laidOut;
    internal void Relayout() {
        if (sidePanel == null) return;
        int w = ClientSize.Width, h = ClientSize.Height;
        SuspendLayout();
        LaySidebar(h);
        topPanel.Width = w - SideW; int tw = topPanel.Width;
        btnClose.Left = tw - 44; btnMax.Left = tw - 80; btnMin.Left = tw - 116;
        if (navDiscord != null) navDiscord.Left = tw - 116 - 8 - 40;
        pageHost.SetBounds(SideW, TopH, w - SideW, h - TopH - 28);
        if (laidOut != pageHost.Size || !started) {
            laidOut = pageHost.Size; int hidden = SystemInformation.VerticalScrollBarWidth;  // Windows' own bar sits past the edge, SlimBar replaces it
            foreach (Panel pg in pages) { pg.SetBounds(0, 0, pageHost.Width + hidden, pageHost.Height); ((PageView)pg).Dirty = true; }
            foreach (Panel pg in pages) if (pg.Visible) Reflow((PageView)pg);
        }
        slim.SetBounds(pageHost.Width - 12, 2, 10, pageHost.Height - 4); slim.BringToFront();
        LaySearch();
        if (lblUpdate != null) lblUpdate.Left = ContentX + SearchW + 14;
        if (status != null) status.SetBounds(SideW + ContentX, h - 24, ContentW, 20);
        if (toast != null) toast.Place(w - toast.Width - 16, h - 54 - 40);
        LayOverlays(w, h); LayGrips(w, h);
        ResumeLayout();
    }

    // For the self-test: every page is in the menu once (the account has its own card at the bottom).
    internal static bool MenuHasAllPages() {
        string[] keys = PageKeys.Where(k => k != "account").OrderBy(k => k).ToArray(), menu = sideMenu.SelectMany(m => m.Skip(1)).OrderBy(k => k).ToArray(); return keys.SequenceEqual(menu);
    }
    void NavDot(string key, Color c) { int i = Array.IndexOf(navKeys, key); if (i < 0 || i >= navs.Count) return; navs[i].Dot = c; navs[i].Invalidate(); }

    // Sidebar: the groups from the top, the account card at the bottom. The rows get closer in a low window, so every page stays in sight.
    void LaySidebar(int h) {
        sidePanel.Height = h; sideCaps.Clear(); const int top = 64, cap = 26; int tab = 0, y = top, n = sideMenu.Sum(m => m.Length - 1), step = Math.Max(24, Math.Min(35, (h - top - 76 - sideMenu.Length * cap) / n));
        foreach (string[] m in sideMenu) {
            sideCaps.Add(new KeyValuePair<string, int>(m[0], y + 8)); y += cap;
            foreach (string k in m.Skip(1)) { NavBtn b = navs[Array.IndexOf(navKeys, k)]; b.SetBounds(12, y, SideW - 25, step - 2); b.TabIndex = tab++; y += step; }
        }
        if (navAccount != null) { navAccount.TabIndex = tab; navAccount.Top = h - 64; }
        sidePanel.Invalidate();
    }

    // The sign-in screen and the setup wizard fill the window; their content keeps its size and is centred.
    static readonly Dictionary<Control, Point> overlayAt = new Dictionary<Control, Point>();
    static Point DrawnAt(Control c) { Point p; if (!overlayAt.TryGetValue(c, out p)) { p = c.Location; overlayAt[c] = p; } return p; }
    void LayOverlays(int w, int h) {
        if (gate != null) {
            foreach (Control c in gate.Controls) {
                Point p = DrawnAt(c);
                if (c == gateForm) c.Location = new Point(430 + (w - 430 - c.Width) / 2, p.Y + (h - WinH) / 2);
                else c.Location = new Point(p.X + (p.X >= WinW - 90 ? w - WinW : 0), p.Y + (p.Y >= 600 ? h - WinH : 0));
            }
            gate.SetBounds(0, 0, w, h);
        }
        if (xr != null) {
            foreach (Control c in xr.Controls) { Point p = DrawnAt(c); bool btn = p.X >= WinW - 90; c.Location = new Point(p.X + (btn ? w - WinW : (w - WinW) / 2), p.Y + (btn ? 0 : Math.Max(0, (h - WinH) / 2))); }
            xr.SetBounds(0, 0, w, h);
        }
    }

    // Five thin strips along the edges that resize the window.
    void LayGrips(int w, int h) {
        if (grips.Count == 0) {
            grips.Add(new EdgeGrip(10, Cursors.SizeWE, Theme.Side)); grips.Add(new EdgeGrip(11, Cursors.SizeWE, Theme.Bg));   // left, right
            grips.Add(new EdgeGrip(15, Cursors.SizeNS, Theme.Side)); grips.Add(new EdgeGrip(15, Cursors.SizeNS, Theme.Bg));   // bottom, under the sidebar and under the page
            grips.Add(new EdgeGrip(17, Cursors.SizeNWSE, Theme.Bg));  // the corner
            foreach (EdgeGrip g in grips) Controls.Add(g);
        }
        grips[0].SetBounds(0, 0, 4, h); grips[1].SetBounds(w - 4, 0, 4, h); grips[2].SetBounds(0, h - 4, SideW - 1, 4); grips[3].SetBounds(SideW, h - 4, w - SideW, 4); grips[4].SetBounds(w - 10, h - 10, 10, 10);
        foreach (EdgeGrip g in grips) { g.Visible = !full; if (!full && !OverlayUp) g.BringToFront(); }
    }

    // Screenshots only: the layout at a given size, without moving the off-screen window onto a monitor.
    internal void DevFullSize(Size s) { normalBounds = Bounds; full = true; fullWhole = false; Corners(); Size = s; Relayout(); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        if (keyData == Keys.F11) { SetFull(!(full && fullWhole), true); return true; }
        if ((keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift)) && OverlayTab(keyData == Keys.Tab)) return true;
        if (keyData == (Keys.Control | Keys.K) || keyData == (Keys.Control | Keys.F)) { if (!OverlayUp) SearchFocus(); return true; }
        if (keyData == Keys.Escape && SearchClose()) return true;
        if (keyData == Keys.Escape && full && fullWhole) { SetFull(false, false); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // A double click on the empty top bar or sidebar would let Windows maximize the borderless window over the
    // taskbar in its own way; use our full screen instead.
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0xA3 && m.WParam.ToInt32() == 2) { SetFull(!full, false); return; }  // WM_NCLBUTTONDBLCLK on the caption
        if (m.Msg == OneCopy.ShowMsg) { FromTray(); return; }  // Tray.cs: the app was started a second time
        if (m.Msg == OneCopy.QuitMsg) { Quit(); return; }      // the installer closes the app
        base.WndProc(ref m);
    }
}
