// Settings page: how the app looks and behaves, safety, and what is new.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainForm {
    const string NotifySub = "Small messages in the corner of this window.";
    const string FreeList = "Nearly 100 settings\r\nPC Check and FPS benchmark\r\nCleanup, startup and fixes\r\nRevert everything";
    const string ProList = "30 tweaks, more than 200 settings\r\nLatency and mouse tests\r\nGame Mode, Boost-Ups\r\nRevert everything";
    SegBar setClose; Toggle setRun; bool setRunBusy;

    void BuildSettings() {
        Panel p = NewPage("Settings", "Look, behavior and safety.");
        int y = 92;

        Caption(p, "APPEARANCE", 26, y); RoundPanel c = Card(24, y + 22, 742, 4 * RowStep); p.Controls.Add(c); int r = 0;
        SegBar th = new SegBar("Dark", "Light"); th.Sel = Settings.Dark ? 0 : 1;
        th.Picked += delegate(int i) { Settings.Set("theme", i == 0 ? "dark" : "light"); SetStatus("Theme saved. Restart the app to apply it."); };
        r = SetRow(c, r, "Theme", "Applies after a restart of the app.", th);
        r = SetRow(c, r, "Large text", "Bigger letters and lighter small print. Applies after a restart of the app.", Tgl(Settings.Get("large_text", "0") == "1", delegate(bool on) { Settings.Set("large_text", on ? "1" : "0"); SetStatus("Large text is " + (on ? "on" : "off") + ". Restart the app to see it."); }));
        r = SetRow(c, r, "Accent color", "Buttons and highlights. The first one is mint. Applies after a restart.", AccentPicker());
        SetRow(c, r, "Animations", "Short fades and slides. Turn them off on a very slow PC.", Tgl(Prefs.Anim, delegate(bool on) { Settings.Set("anim", on ? "1" : "0"); Prefs.Load(); SetStatus("Settings: animations are " + (on ? "on." : "off.")); }));
        y = c.Bottom + 20;

        Caption(p, "BEHAVIOR", 26, y); c = Card(24, y + 22, 742, 4 * RowStep); p.Controls.Add(c); r = 0;
        setRun = Tgl(Settings.Get("autostart_exe", "").Length > 0, SetAutoStart);
        r = SetRow(c, r, "Start with Windows", Edition.IsFree ? "Opens in the tray, next to the clock, when you sign in." : "Opens in the tray when you sign in, so Game Mode is always ready.", setRun);
        setClose = new SegBar("Quits the app", "Keeps it in the tray"); setClose.Picked += delegate(int i) { Settings.Set("close_to", i == 0 ? "quit" : "tray"); SetStatus("Settings: closing the window " + (i == 0 ? "quits the app." : "keeps the app in the tray.")); };
        r = SetRow(c, r, "Closing the window", Edition.IsFree ? "The tray keeps it one click away." : "Game Mode works only while the app is running.", setClose); SettingsCloseShow();
        setNews = Tgl(UpdWatch.On, SetNews);
        r = SetRow(c, r, "New versions", "A small window tells you after Windows starts, also while the app is closed.", setNews);
        SetRow(c, r, "Notifications", NotifySub, Tgl(Prefs.Notify, delegate(bool on) { Settings.Set("notify", on ? "1" : "0"); Prefs.Load(); SetStatus("Settings: notifications are " + (on ? "on." : "off.")); }));
        y = c.Bottom + 20;

        Caption(p, "SAFETY", 26, y); c = Card(24, y + 22, 742, 4 * RowStep); p.Controls.Add(c); r = 0;
        r = SetRow(c, r, "Read-only mode", "Look around safely: the app changes nothing on this PC while this is on.", Tgl(Settings.ReadOnly, delegate(bool on) { Settings.Set("readonly", on ? "1" : "0"); SetStatus("Settings: read-only mode is " + (on ? "on." : "off.")); }));
        r = SetRow(c, r, "Your data", "Backups, the change history and settings stay on this PC. No telemetry, no tracking.", SetBtn("Open folder", delegate { try { Directory.CreateDirectory(Store.Dir); Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Store.Dir + "\""); } catch { } }));
        r = SetRow(c, r, "Reset the app's settings", "Theme, accent, text size, notifications and window size. Tweaks stay as they are.", SetBtn("Reset", delegate {
            if (Msg.Show(this, "Reset the app's own settings?\r\n\r\nTheme, accent color, large text, animations, notifications, the close button and the window size go back to how they were at first. Your tweaks, backups, Game Mode and Boost-Ups stay as they are.", "Reset settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Settings.Reset(); Prefs.Load(); SettingsCloseShow(); SetStatus("Settings: reset. Restart the app to see the standard look.");
        }));
        SetRow(c, r, "Delete the history", "Remove change and network history. Keep recovery data.", SetBtn("Delete", delegate {
            if (Msg.Show(this, "Delete the change and network history?\r\n\r\nBackups and recovery data stay on this PC. Some changes require their original setting definitions to undo.", "Delete history", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Tweak.PreserveUndoInfo(); } catch (Exception ex) { SetStatus("History kept. Could not save recovery data: " + ex.Message); return; }
            Journal.Clear(); try { File.Delete(Path.Combine(Store.Dir, "nethistory.csv")); } catch { } SetStatus("Settings: history deleted.");
        }));
        y = c.Bottom + 20;

        Caption(p, "ABOUT", 26, y); c = Card(24, y + 22, 742, (Edition.IsFree ? 1 : 2) * RowStep); p.Controls.Add(c); r = 0;
        r = SetRow(c, r, Edition.Name + " " + AppInfo.Version, "Not affiliated with or endorsed by Epic Games.", SetBtn("Check for updates", delegate { CheckUpdates(true); }));
        y = c.Bottom + 20;

        Caption(p, "NEW IN " + AppInfo.Version, 26, y); c = Card(24, y + 22, 742, 30 + AppInfo.News.Length * 26); p.Controls.Add(c);
        for (int i = 0; i < AppInfo.News.Length; i++) {
            DotView d = new DotView(Theme.Good); d.SetBounds(22, 15 + i * 26 + 7, 6, 6); c.Controls.Add(d);
            Lbl(c, AppInfo.News[i], Theme.Small, Theme.Text, 40, 15 + i * 26, 682, 20);
        }
        p.AutoScrollMinSize = new Size(0, c.Bottom + 16);
    }

    Button SetBtn(string text, EventHandler click) {
        Button b = MkBtn(text, false); b.Size = new Size(Math.Max(110, TextRenderer.MeasureText(text, Theme.Bold).Width + 34), 36); b.Click += click; return b;
    }

    Control AccentPicker() {
        string[] hexes = { "", "8B5CF6", "3B82F6", "06B6D4", "E8E8EC", "F59E0B", "EF4444" };  // "" = mint (default)
        string cur = Settings.Get("accent_v2", "").ToUpper(); Panel box = new Panel(); box.BackColor = Theme.Card; box.Size = new Size(hexes.Length * 32 - 6, 28);
        Swatch[] sw = new Swatch[hexes.Length];
        for (int i = 0; i < hexes.Length; i++) {
            string hx = hexes[i];
            Swatch me = new Swatch(hx.Length == 0 ? (Settings.Dark ? Color.FromArgb(52, 230, 160) : Color.FromArgb(16, 122, 80)) : Color.FromArgb(Convert.ToInt32(hx.Substring(0, 2), 16), Convert.ToInt32(hx.Substring(2, 2), 16), Convert.ToInt32(hx.Substring(4, 2), 16)));
            me.Location = new Point(i * 32, 1); me.Chosen = hx == cur; sw[i] = me; box.Controls.Add(me);
            me.Click += delegate { foreach (Swatch o in sw) { o.Chosen = o == me; o.Invalidate(); } Settings.Set("accent_v2", hx); SetStatus("Accent color saved. Restart the app to apply it."); };
        }
        return box;
    }

    void SettingsCloseShow() { if (setClose != null) setClose.Sel = Settings.Get("close_to", "") == "tray" ? 1 : 0; }

    void SetAutoStart(bool on) {
        if (setRunBusy) return; setRunBusy = true;
        Bg(delegate { return AutoStart.Set(on); }, delegate(string err) {
            setRunBusy = false;
            if (err != null) { setRun.On = !on; SetStatus("Error: " + err); return; }
            SetStatus(on ? "Settings: the app starts with Windows, in the tray." : "Settings: the app does not start with Windows.");
        });
    }
}
