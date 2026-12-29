// Network presets (3.5; Free has the first one): the settings of the network that belong together, switched as one. A preset is only a list of settings the app already
// has, each with its own source, check and undo. What a preset switched on is remembered, so choosing Off puts back exactly that and nothing else.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Settings one place of the app switched on for the user. Only these go off again from there; what the user switched on by hand stays.
class OwnedSet {
    readonly string key; public OwnedSet(string key) { this.key = key; }
    internal static Func<string, Tweak> Find = delegate(string id) { return Tweaks.Get(id) ?? Catalog.Items.FirstOrDefault(t => t.Id == id); };
    public List<string> Ids { get { return Settings.Get(key, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(); } }
    void Keep(List<string> ids) { Settings.Set(key, string.Join(",", ids.Distinct().ToArray())); }
    public List<Tweak> On() { return Ids.Select(id => Find(id)).Where(t => t != null && t.IsOn()).ToList(); }
    // First the ones that go off, then the ones that go on. Returns the errors; what failed stays as it was. Written down after every step.
    public List<string> Switch(List<Tweak> on, List<Tweak> off, Action<string> step) {
        List<string> bad = new List<string>(), ids = Ids; string op = Guid.NewGuid().ToString("N"); int k = 0, all = on.Count + off.Count;
        foreach (Tweak t in off) { k++; if (step != null) step(k + " of " + all + ": " + t.Title); try { t.Disable(); ids.Remove(t.Id); Keep(ids); } catch (Exception ex) { bad.Add(t.Title + ": " + ex.Message); } }
        foreach (Tweak t in on) { k++; if (step != null) step(k + " of " + all + ": " + t.Title); try { t.Enable(op); ids.Add(t.Id); Keep(ids); } catch (Exception ex) { bad.Add(t.Title + ": " + ex.Message); } }
        Keep(ids.Where(id => { Tweak t = Find(id); return t == null || t.IsOn(); }).ToList()); return bad;
    }
}

class NetPreset {
    public readonly string Key, Title, What; public readonly string[] Ids;
    NetPreset(string key, string title, string what, params string[] ids) { Key = key; Title = title; What = what; Ids = ids; }
    public static readonly NetPreset[] All = { new NetPreset("stable", "Stable", "Wi-Fi doesn't go to sleep, and Windows doesn't share updates with other PCs. In Plus the network card stays awake too.", "delivery", "wifi") };
    public static NetPreset Now { get { string k = Settings.Get("net_preset", ""); return All.FirstOrDefault(p => p.Key == k); } }
    internal static readonly OwnedSet Owned = new OwnedSet("net_preset_on");
    // The switches a change of preset needs. to == null: Off.
    internal static void Diff(NetPreset to, Func<Tweak, bool> can, List<Tweak> on, List<Tweak> off, List<Tweak> skip) {
        off.AddRange(Owned.On().Where(t => to == null || !to.Ids.Contains(t.Id)));
        if (to != null) foreach (string id in to.Ids) { Tweak t = OwnedSet.Find(id); if (t == null || t.IsOn()) continue; if (can(t)) on.Add(t); else skip.Add(t); }
    }
}

partial class MainForm {
    SegBar netSeg; Label netNow, netWhat;
    int AddPresetCard(Panel p, int y) {
        int high = Theme.Large ? 116 : 108; RoundPanel c = Card(24, y, 742, high); p.Controls.Add(c);
        IconBox ib = new IconBox("net"); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.Location = new Point(16, 16); c.Controls.Add(ib);
        Label head = Lbl(c, "Network preset", Theme.Head, Theme.Text, 60, 15, 300, 24); Fluid.Set(head, "L"); netNow = Lbl(c, "", Theme.Small, Theme.Dim, 61, 40, 270, 18); netNow.AutoEllipsis = true; Fluid.Set(netNow, "W");
        netSeg = new SegBar(new[] { "Off" }.Concat(NetPreset.All.Select(n => n.Title)).ToArray()); netSeg.AccessibleName = "Network preset"; netSeg.Location = new Point(742 - 18 - netSeg.Width, 20); netSeg.Picked += NetPick; netNow.Width = netSeg.Left - 61 - 12; head.Width = netNow.Width; c.Controls.Add(netSeg); Fluid.Set(netSeg, "R");
        netWhat = Lbl(c, "", Theme.Small, Theme.Dim, 61, 70, 742 - 61 - 18, 34); Fluid.Set(netWhat, "W");
        Chip more = new Chip("Low delay and Streaming", Theme.Ice, true); more.Location = new Point(742 - 18 - more.Width, 68); more.AccessibleName = "Low delay and Streaming are in Plus"; more.Click += delegate { OpenPlans("Low delay and Streaming", 1); }; c.Controls.Add(more); more.BringToFront(); Fluid.Set(more, "R");
        netWhat.Width = more.Left - 61 - 12;
        return y + high;
    }
    void UpdatePresetCard() {
        if (netSeg == null) return;
        NetPreset n = NetPreset.Now; netSeg.Sel = n == null ? 0 : Array.IndexOf(NetPreset.All, n) + 1;
        int on = n == null ? 0 : n.Ids.Count(id => { Tweak t = OwnedSet.Find(id); return t != null && t.IsOn(); });
        netNow.Text = n == null ? "Several settings with one choice" : on + (on == 1 ? " setting is on" : " settings are on");
        netWhat.Text = n == null ? Edition.IsFree ? "Two settings against short drop-outs. Off puts back what you had." : "Pick one, then compare your ping and the bufferbloat grade below before and after." : n.What;
    }
    void NetPick(int i) {
        Action back = delegate { UpdatePresetCard(); }; NetPreset to = i == 0 ? null : NetPreset.All[i - 1];
        if (profBusy) { back(); return; }
        if (to != null && !License.Has(Edition.IsFree ? "tweaks_basic" : "apply_tweaks")) { NeedPro("Network presets"); back(); return; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to change the system."); back(); return; }
        List<Tweak> on = new List<Tweak>(), off = new List<Tweak>(), skip = new List<Tweak>(); Cursor = Cursors.WaitCursor;
        NetPreset.Diff(to, delegate(Tweak t) { return CanApply(t) && t.WhyNot() == null; }, on, off, skip); Cursor = Cursors.Default;
        string note = null; bool reboot = on.Concat(off).Any(t => t.Reboot);
        if (on.Count + off.Count > 0) {
            Func<List<Tweak>, string> list = delegate(List<Tweak> l) { return string.Join("\r\n", l.Select(t => "\u2022 " + t.Title).ToArray()); };
            string q = (to == null ? "Turn the network preset off?" : "Use the preset \u201C" + to.Title + "\u201D?") + (on.Count > 0 ? "\r\n\r\nSwitches on:\r\n" + list(on) : "") + (off.Count > 0 ? "\r\n\r\nGoes back to what you had:\r\n" + list(off) : "")
                + (skip.Count > 0 ? "\r\n\r\n" + skip.Count + (skip.Count == 1 ? " more does" : " more do") + " not fit this PC or your plan." : "") + (reboot ? "\r\n\r\nNetwork card settings need a restart." : "");
            if (Msg.Show(this, q, "Network preset", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { back(); return; }
            if (on.Count > 0 && !ConfirmOnUI(out note)) { back(); return; }
        }
        profBusy = true; Cursor = Cursors.WaitCursor; List<string> bad = NetPreset.Owned.Switch(on, off, delegate(string at) { SetStatus("Switching " + at); }); Settings.Set("net_preset", to == null ? "" : to.Key); profBusy = false; Cursor = Cursors.Default; RefreshToggles(); back();
        SetStatus(bad.Count > 0 ? "Error: " + bad[0] : (to == null ? "The network preset is off" : on.Count + off.Count == 0 ? to.Title + ": nothing had to change on this PC" : to.Title + " is on") + (reboot ? ". Restart the PC to finish." : "."));
        if (note != null) ShowRestoreNote(note);
    }
}
