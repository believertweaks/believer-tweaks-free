// Poppins (SIL Open Font License 1.1, fonts\OFL-Poppins.txt), built into the exe as resources by Build.bat and the installer
// builder. Headings, numbers and buttons use it; body text stays Segoe UI, which reads better at small sizes.
// GDI+ (Font objects) gets the fonts through a PrivateFontCollection; GDI (TextRenderer, Labels) finds them by name because they
// are also added to the process with AddFontMemResourceEx. If a resource is missing, Segoe UI is used, so the app never breaks.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

// Set by Theme before the first font is made: Poppins gets the line height of a text font. The installer and Believer Aim keep the original one.
static class FontBox { public static bool Even; }

static class Fonts {
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);
    static readonly PrivateFontCollection pfc = new PrivateFontCollection();
    static readonly Dictionary<string, FontFamily> byName = new Dictionary<string, FontFamily>();
    public static readonly string[] Files = { "Poppins-Regular.ttf", "Poppins-Medium.ttf", "Poppins-SemiBold.ttf", "Poppins-Bold.ttf" };
    public static int Loaded;

    static Fonts() {
        Assembly asm = typeof(Fonts).Assembly;
        foreach (string f in Files) {
            try {
                using (Stream s = asm.GetManifestResourceStream(f)) {
                    if (s == null) continue;
                    byte[] data = new byte[s.Length]; int got = 0; while (got < data.Length) { int n = s.Read(data, got, data.Length - got); if (n <= 0) break; got += n; }
                    if (FontBox.Even) Level(data);
                    IntPtr mem = Marshal.AllocCoTaskMem(data.Length);  // kept for the life of the process: both font lists read from it
                    Marshal.Copy(data, 0, mem, data.Length);
                    uint count = 0; AddFontMemResourceEx(mem, (uint)data.Length, IntPtr.Zero, ref count);
                    pfc.AddMemoryFont(mem, data.Length);
                    Loaded++;
                }
            } catch { }
        }
        foreach (FontFamily ff in pfc.Families) byName[ff.Name] = ff;
    }

    // Poppins keeps a lot of empty room above and below its letters (1.76 em a line), so texts of two or three lines would not fit. The copy in
    // memory gets the line height of a text font (1.3 em) with the capitals in its middle; the letters and the font file stay as they are.
    const int Up = 1000, Down = 300;  // Poppins has 1000 units per em
    static void Level(byte[] d) {
        int n = d[4] << 8 | d[5], os2 = 0, hhea = 0;
        for (int i = 0; i < n; i++) {
            int o = 12 + 16 * i, at = d[o + 8] << 24 | d[o + 9] << 16 | d[o + 10] << 8 | d[o + 11]; string tag = System.Text.Encoding.ASCII.GetString(d, o, 4);
            if (tag == "OS/2") os2 = at; else if (tag == "hhea") hhea = at;
        }
        if (os2 == 0 || hhea == 0) return;
        Put(d, os2 + 68, Up); Put(d, os2 + 70, -Down); Put(d, os2 + 72, 0); Put(d, os2 + 74, Up); Put(d, os2 + 76, Down);
        Put(d, hhea + 4, Up); Put(d, hhea + 6, -Down); Put(d, hhea + 8, 0);
    }
    static void Put(byte[] d, int at, int v) { d[at] = (byte)(v >> 8); d[at + 1] = (byte)v; }

    // weight: "" (Regular), "Medium", "SemiBold" or "Bold". Falls back to Segoe UI.
    public static Font Underlined(float size) {
        FontFamily ff; try { if (byName.TryGetValue("Poppins", out ff) && ff.IsStyleAvailable(FontStyle.Underline)) return new Font(ff, size, FontStyle.Underline); } catch { }
        return new Font("Segoe UI", size, FontStyle.Underline);
    }
    public static Font Poppins(string weight, float size) {
        try {
            FontFamily ff;
            if (weight == "Bold" && byName.TryGetValue("Poppins", out ff) && ff.IsStyleAvailable(FontStyle.Bold)) return new Font(ff, size, FontStyle.Bold);
            string name = weight == "" || weight == "Bold" ? "Poppins" : "Poppins " + weight;
            if (byName.TryGetValue(name, out ff) && ff.IsStyleAvailable(FontStyle.Regular)) return new Font(ff, size, FontStyle.Regular);
        } catch { }
        return new Font(weight == "" ? "Segoe UI" : "Segoe UI Semibold", size, weight == "Bold" ? FontStyle.Bold : FontStyle.Regular);
    }
    // Poppins' line box (win ascent 1.135 + descent 0.627 em) ends 0.377 em below its lowest letters: the pixels a box can lack
    // under its last line without cutting anything (used by the clipped-text check of --shots and to size boxes).
    public static int Spare(Font f) { return f != null && f.Name.StartsWith("Poppins") ? (int)Math.Floor((FontBox.Even ? 0.07 : 0.37) * f.SizeInPoints * 96 / 72) : 0; }
    public static bool Has { get { return byName.ContainsKey("Poppins") && byName.ContainsKey("Poppins SemiBold"); } }
}
