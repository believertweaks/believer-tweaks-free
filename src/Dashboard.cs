// Home dashboard helpers: live CPU / GPU sampling and the "Optimize now" dialog.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows.Forms;

partial class MainForm {
    volatile float gpuVal = -1f, cpuVal = -1f; volatile bool homeLive; bool liveStarted;

    // One small background thread that reads the Windows load counters. It rests while Home is not on screen, so it costs nothing in a match.
    void StartLiveThreads() {
        System.Threading.Thread g = new System.Threading.Thread(delegate() {
            PdhQuery q = null; IntPtr cpuC = IntPtr.Zero, gpuC = IntPtr.Zero; int n = 0;
            while (true) {
                if (!homeLive) { System.Threading.Thread.Sleep(400); continue; }
                try {
                    if (n % 30 == 0) {  // a fresh query now and then picks up new GPU engines
                        if (q != null) q.Dispose();
                        q = new PdhQuery();
                        // not "% Processor Utility": on some Ryzen CPUs it reads over 100 % on an idle PC
                        cpuC = q.Add(@"\Processor(_Total)\% Processor Time");
                        gpuC = q.Add(@"\GPU Engine(*engtype_3D)\Utilization Percentage");
                        q.Collect(); System.Threading.Thread.Sleep(1000);
                    }
                    q.Collect();
                    double cv = q.Value(cpuC); cpuVal = cv < 0 ? -1f : (float)Math.Min(100.0, cv);
                    // Sum the processes that share one engine, then take the busiest engine (this matches Task Manager).
                    Dictionary<string, double> per = new Dictionary<string, double>();
                    foreach (KeyValuePair<string, double> kv in q.Values(gpuC)) {
                        string key = kv.Key; int k = key.IndexOf("luid_"); if (k >= 0) key = key.Substring(k);
                        double old; per.TryGetValue(key, out old); per[key] = old + kv.Value;
                    }
                    gpuVal = gpuC == IntPtr.Zero || per.Count == 0 ? (gpuC == IntPtr.Zero ? -1f : 0f) : (float)Math.Min(100.0, per.Values.Max());
                } catch { gpuVal = -1f; }
                n++; System.Threading.Thread.Sleep(1000);
            }
        });
        g.IsBackground = true; g.Start();
    }

    // The big OPTIMIZE NOW button: choose a profile, review the list, apply with progress and a result for each item.
    void OptimizeNow(int pickIndex = 0) {
        if (profBusy) return;
        if (!License.Has("tweaks_basic")) { NeedPro("Optimize now"); return; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to optimize."); return; }
        Form f = new Form(); f.Text = "Optimize now"; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.StartPosition = FormStartPosition.CenterParent;
        f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false; f.ClientSize = new Size(560, 500); f.BackColor = Theme.Bg; f.ForeColor = Theme.Text;
        Lbl(f, "Optimize now", Theme.Head, Theme.Text, 20, 16, 400, 26);
        Lbl(f, "Review the selected changes. We will request a Windows restore point first. If Windows reports an error, you can retry or cancel.", Theme.Small, Theme.Dim, 20, 46, 520, 34);
        ComboBox cb = Combo(f, 20, 90, 280, new string[] { "Recommended (Balanced)", "Maximum performance", "Safe" }); cb.SelectedIndex = pickIndex;
        ListView lv = new ListView(); lv.SetBounds(20, 128, 520, 250); lv.View = View.Details; lv.CheckBoxes = true; lv.FullRowSelect = true; lv.HeaderStyle = ColumnHeaderStyle.None;
        lv.BackColor = Theme.Card; lv.ForeColor = Theme.Text; lv.Font = Theme.Body; lv.BorderStyle = BorderStyle.None; lv.ShowItemToolTips = true; lv.HideSelection = true;
        lv.Columns.Add("Change", 380); lv.Columns.Add("Result", 110); f.Controls.Add(lv);
        Label info = Lbl(f, "", Theme.Small, Theme.Dim, 20, 386, 520, 18);
        TextBox result = new TextBox();
        result.ReadOnly = result.Multiline = true; result.ScrollBars = ScrollBars.Vertical;
        result.BackColor = Theme.Card; result.ForeColor = Theme.Text; result.Font = Theme.Small;
        result.SetBounds(20, 332, 520, 86); result.Visible = false; f.Controls.Add(result);
        ProgBar pb = new ProgBar(); pb.SetBounds(20, 412, 520, 8); f.Controls.Add(pb);
        bool running = false;
        Func<Profile> pick = delegate { return cb.SelectedIndex == 1 ? Profiles.Performance(hw) : (cb.SelectedIndex == 2 ? Profiles.Safe(hw) : Profiles.Balanced(hw)); };
        Action fill = delegate {
            lv.Items.Clear(); int n = 0, pro = 0, skip = 0;
            List<Tweak> all = pick().Ids.Select(id => Tweaks.All.FirstOrDefault(x => x.Id == id)).Where(t => t != null).ToList();
            bool lib = cb.SelectedIndex != 2; if (lib && libScanned) all.AddRange(LibIn("best").Where(t => libAvail.Contains(t.Id)));  // the recommended settings of the library, without built-in apps
            foreach (Tweak t in all) {
                if (t.IsOn()) continue;
                if (t.WhyNot() != null) { skip++; continue; }
                if (!CanApply(t)) { pro++; continue; }
                ListViewItem it = new ListViewItem(t.Title + (t.Exp ? "   [experimental]" : InUse.Of(t) != null ? "   [this PC uses it]" : "")); it.Tag = t; it.UseItemStyleForSubItems = false;
                it.SubItems.Add(""); it.Checked = !t.Exp && InUse.Of(t) == null; lv.Items.Add(it); n++;
            }
            if (n == 0) { ListViewItem none = new ListViewItem("Everything in this profile is already on."); none.SubItems.Add(""); lv.Items.Add(none); }
            info.Text = n + " change(s) can be applied." + (pro > 0 ? " " + pro + " more with Plus or Premium." : "") + (skip > 0 ? " " + skip + " not needed on this PC." : "") + (lib && !libScanned ? " Still checking more settings..." : ""); pb.Value = 0;
        };
        cb.SelectedIndexChanged += delegate { if (!running) fill(); };
        fill();
        if (!libScanned) {  // the library is read in the background: its settings join the list as soon as they are known
            LibOpen(); Timer wait = new Timer(); wait.Interval = 200; wait.Tick += delegate { if (!libScanned && !f.IsDisposed) return; wait.Stop(); wait.Dispose(); if (!running && !f.IsDisposed) fill(); }; wait.Start();
            f.FormClosed += delegate { wait.Stop(); };
        }
        Button run = null, close = null;
        run = Btn(f, "Optimize", true, 330, 440, 100, delegate {
            List<ListViewItem> items = new List<ListViewItem>();
            foreach (ListViewItem it in lv.Items) if (it.Checked && it.Tag is Tweak) items.Add(it);
            if (items.Count == 0) { info.Text = "Nothing selected."; return; }
            string rpErr = null; bool reboot = false;
            running = true; profBusy = true; run.Enabled = false; close.Enabled = false; cb.Enabled = false; lv.Enabled = false; info.Text = "Requesting a restore point...";
            pb.Maximum = items.Count; pb.Value = 0; pb.Busy = true;
            System.Threading.Thread th = new System.Threading.Thread(delegate() {
                int ok = 0, fail = 0;
                if (!RestoreGate.Confirm(f, true, out rpErr)) {
                    try { f.BeginInvoke((MethodInvoker)delegate {
                        running = profBusy = pb.Busy = false;
                        run.Visible = info.Visible = pb.Visible = false;
                        close.Enabled = true; close.Text = "Close"; lv.Height = 196;
                        result.Text = "Stopped. No settings changed. " + rpErr; result.Visible = true;
                    }); } catch { }
                    return;
                }
                try { f.BeginInvoke((MethodInvoker)delegate { info.Text = "Applying..."; pb.Busy = false; }); } catch { }
                string operation = Guid.NewGuid().ToString("N");
                for (int i = 0; i < items.Count; i++) {
                    ListViewItem it = items[i]; Tweak tw = (Tweak)it.Tag; string res = "done", err = null;
                    try { tw.Enable(operation); ok++; if (tw.Reboot) reboot = true; } catch (Exception ex) { res = "failed"; err = ex.Message; fail++; }
                    int d = i + 1; string r2 = res, e2 = err;
                    try {
                        f.BeginInvoke((MethodInvoker)delegate {
                            it.SubItems[1].Text = r2; it.SubItems[1].ForeColor = r2 == "done" ? Theme.Good : Color.FromArgb(239, 68, 68);
                            if (e2 != null) it.ToolTipText = e2;
                            pb.Value = d;
                        });
                    } catch { }
                }
                int ok2 = ok, fail2 = fail;
                try {
                    f.BeginInvoke((MethodInvoker)delegate {
                        running = false; profBusy = false; run.Visible = false; close.Enabled = true; close.Text = "Close";
                        lv.Height = 196; info.Visible = pb.Visible = false;
                        result.Text = ok2 + " applied" + (fail2 > 0 ? ", " + fail2 + " failed" : "") + "." + (reboot ? " Restart the PC to finish." : "") + " See the Undo page for recovery options." + (rpErr == null ? "" : "\r\n" + rpErr);
                        result.Visible = true;
                        RefreshToggles(); SetStatus(result.Text.Replace("\r\n", " "));
                    });
                } catch { }
            });
            th.IsBackground = true; th.Start();
        });
        close = Btn(f, "Cancel", false, 440, 440, 100, delegate { if (!running) f.Close(); });
        f.FormClosing += delegate(object s, FormClosingEventArgs ev) { if (running) ev.Cancel = true; };
        f.ShowDialog(this); f.Dispose();
    }
}
