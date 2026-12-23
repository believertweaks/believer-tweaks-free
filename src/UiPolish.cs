// Final pass over the built UI: text with "&" shown as is, transparent text on the hero banner,
// dark Windows controls (scroll bars, lists, combo boxes, text boxes) in the dark theme.
using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class DarkNative {
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string idList);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] static extern int SetPreferredAppMode(int mode);
    [DllImport("uxtheme.dll", EntryPoint = "#104")] static extern void RefreshImmersiveColorPolicyState();
    [DllImport("uxtheme.dll", EntryPoint = "#133")] static extern bool AllowDarkModeForWindow(IntPtr h, bool allow);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OSVI { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Csd; }
    [DllImport("ntdll.dll")] static extern int RtlGetVersion(ref OSVI v);
    static bool ok = true;

    // Call once before any window is created. Builds older than Windows 10 1809 simply ignore it.
    public static void Init() {
        if (!Settings.Dark) { ok = false; return; }
        // Environment.OSVersion reports Windows 8 to apps without a compatibility manifest, so ask the kernel.
        OSVI v = new OSVI(); v.Size = Marshal.SizeOf(typeof(OSVI));
        if (RtlGetVersion(ref v) != 0 || v.Major < 10 || v.Build < 17763) { ok = false; return; }
        try { SetPreferredAppMode(2); RefreshImmersiveColorPolicyState(); } catch { ok = false; }
    }

    static void Theme(IntPtr h, string cls) {
        try { AllowDarkModeForWindow(h, true); SetWindowTheme(h, cls, null); SendMessage(h, 0x031A, IntPtr.Zero, IntPtr.Zero); } catch { }
    }

    public static void Apply(Control c) {
        if (!ok) return;
        if (c.IsHandleCreated) Now(c);
        c.HandleCreated += delegate { Now(c); };
    }

    static void Now(Control c) {
        if (c is ComboBox) Theme(c.Handle, "DarkMode_CFD");
        else if (c is TextBox && !((TextBox)c).Multiline) Theme(c.Handle, "DarkMode_CFD");
        else if (c is ListView) {
            Theme(c.Handle, "DarkMode_CFD");
            IntPtr hdr = SendMessage(c.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
            if (hdr != IntPtr.Zero) Theme(hdr, "DarkMode_ItemsView");
        }
        else if (c is NumericUpDown) { Theme(c.Handle, "DarkMode_Explorer"); foreach (Control k in c.Controls) if (k.IsHandleCreated) Theme(k.Handle, "DarkMode_Explorer"); }
        else Theme(c.Handle, "DarkMode_Explorer");
    }
}

partial class MainForm {
    // Each control is treated once, however often a page is polished again.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> watched = new System.Runtime.CompilerServices.ConditionalWeakTable<Control, object>(), polished = new System.Runtime.CompilerServices.ConditionalWeakTable<Control, object>();
    static bool First(System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> t, Control c) { object o; if (t.TryGetValue(c, out o)) return false; t.Add(c, c); return true; }
    void Polish(Control root) {
        foreach (Control c in root.Controls.Cast<Control>().ToList()) PolishOne(c);
        if (First(watched, root)) root.ControlAdded += delegate(object s, ControlEventArgs e) { PolishOne(e.Control); };
    }

    void PolishOne(Control c) {
        if (!First(polished, c)) return;
        Label l = c as Label;
        if (l != null) {
            l.UseMnemonic = false;
            RoundPanel rp = l.Parent as RoundPanel;
            if (rp != null && rp.Hero) l.BackColor = Color.Transparent;
        }
        ButtonBase b = c as ButtonBase; if (b != null) b.UseMnemonic = false;
        ComboBox cb = c as ComboBox; if (cb != null && Settings.Dark && !(cb is FlatCombo)) cb.FlatStyle = FlatStyle.Standard;
        ListView lv = c as ListView; if (lv != null) FillLastColumn(lv);
        if (c is ScrollableControl || c is TextBoxBase || c is ListBox || c is ListView || c is ComboBox || c is NumericUpDown) DarkNative.Apply(c);
        if (!(c is NumericUpDown)) Polish(c);
    }

    // The empty header area right of the last column is drawn white by Windows: let the last column fill the width.
    static void FillLastColumn(ListView lv) {
        EventHandler fit = delegate {
            if (lv.Columns.Count == 0) return;
            int used = 0; for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
            int rest = lv.ClientSize.Width - used;
            if (rest > 40) lv.Columns[lv.Columns.Count - 1].Width = rest;
        };
        lv.Resize += fit; lv.HandleCreated += fit; fit(null, EventArgs.Empty);
    }
}
