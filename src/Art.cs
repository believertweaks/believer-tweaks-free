// The look of each section: a drawing for the banner at the top of its page, in the app's two calm colours.
// Everything is drawn in code (no picture files), on a 260 x 80 canvas that is scaled to the banner.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Tints {
    // The colour of a page on its banner and its icons. Only Home has the accent: everywhere else mint means "on", so the drawings stay a quiet blue.
    public static Color Page(string key) { return key == "home" ? Theme.Good : Theme.Ice; }
}

static class Art {
    static PointF P(double x, double y) { return new PointF((float)x, (float)y); }
    static Pen Pn(Color c, int a, float w) { Pen p = new Pen(Color.FromArgb(a, c), w); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; return p; }
    static GraphicsPath Box(float x, float y, float w, float h, float r) {
        GraphicsPath p = new GraphicsPath(); float d = r * 2;
        p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    // A line with a soft light round it.
    static void Glow(Graphics g, GraphicsPath p, Color c, float w, int a) {
        using (Pen x = Pn(c, a / 14, w + 5)) g.DrawPath(x, p); using (Pen x = Pn(c, a, w)) g.DrawPath(x, p);
    }
    static void Line(Graphics g, Color c, float w, int a, params PointF[] pts) { using (GraphicsPath p = new GraphicsPath()) { p.AddLines(pts); Glow(g, p, c, w, a); } }
    static void Ring(Graphics g, Color c, float w, int a, float cx, float cy, float r) { using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r); Glow(g, p, c, w, a); } }
    static void Dot(Graphics g, Color c, int a, double cx, double cy, double r) { using (SolidBrush b = new SolidBrush(Color.FromArgb(a, c))) g.FillEllipse(b, (float)(cx - r), (float)(cy - r), (float)(2 * r), (float)(2 * r)); }
    static void Fill(Graphics g, GraphicsPath p, Color c, int a) { using (SolidBrush b = new SolidBrush(Color.FromArgb(a, c))) g.FillPath(b, p); }
    static void Gear(Graphics g, Color c, float cx, float cy, float r, int teeth, int a) {
        using (GraphicsPath p = new GraphicsPath()) {
            List<PointF> pts = new List<PointF>();
            for (int i = 0; i < teeth; i++) { double t = 2 * Math.PI / teeth; foreach (double[] k in new[] { new[] { 0.00, 1.0 }, new[] { 0.28, 1.0 }, new[] { 0.38, 1.22 }, new[] { 0.68, 1.22 }, new[] { 0.78, 1.0 } }) pts.Add(P(cx + Math.Cos(t * (i + k[0])) * r * k[1], cy + Math.Sin(t * (i + k[0])) * r * k[1])); }
            p.AddPolygon(pts.ToArray()); Fill(g, p, c, a / 10); Glow(g, p, c, 1.6f, a);
        }
        Ring(g, c, 1.6f, a, cx, cy, r * 0.42f);
    }
    static void Fan(Graphics g, Color c, float cx, float cy, float r) {
        Dot(g, c, 12, cx, cy, r); Ring(g, c, 1.4f, 200, cx, cy, r); Ring(g, c, 1.2f, 200, cx, cy, r * 0.24f);
        using (Pen p = Pn(c, 120, 1.3f)) for (int i = 0; i < 9; i++) { double a = i * 2 * Math.PI / 9; g.DrawBezier(p, P(cx + Math.Cos(a) * r * 0.26, cy + Math.Sin(a) * r * 0.26), P(cx + Math.Cos(a + 0.1) * r * 0.55, cy + Math.Sin(a + 0.1) * r * 0.55), P(cx + Math.Cos(a + 0.45) * r * 0.75, cy + Math.Sin(a + 0.45) * r * 0.75), P(cx + Math.Cos(a + 0.75) * r * 0.9, cy + Math.Sin(a + 0.75) * r * 0.9)); }
    }

    // Draws the picture of a page into the area; the area keeps the 260 x 80 shape.
    public static void Draw(Graphics g, string key, RectangleF area, Color c) {
        GraphicsState st = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(area.X, area.Y); g.ScaleTransform(area.Width / 260f, area.Height / 80f);
        switch (key) {
            case "gpu": Gpu(g, c); break; case "input": Mouse(g, c); break; case "net": case "dns": Net(g, c); break; case "system": Chip(g, c); break;
            case "library": Switches(g, c); break; case "check": Check(g, c); break; case "backups": Backups(g, c); break; case "games": Games(g, c); break;
            case "gamemode": Pad(g, c); break; case "bench": Bench(g, c); break; case "latency": Latency(g, c); break; case "clean": Clean(g, c); break;
            case "lab": Halves(g, c); break;
            case "startup": Startup(g, c); break; case "fixes": Fixes(g, c); break; case "settings": Gear(g, c, 206, 46, 27, 10, 190); Gear(g, c, 155, 20, 15, 8, 110); Gear(g, c, 252, 12, 12, 8, 70); break;
            case "account": Account(g, c); break; case "pro": Gem(g, c); break; default: Frames(g, c); break;
        }
        g.Restore(st);
    }

    // Frame times: spikes at the left, calm and even at the right. What tuning is for.
    static void Frames(Graphics g, Color c) {
        double[] h = { 30, 46, 26, 60, 34, 24, 54, 30, 68, 28, 42, 24, 50, 27, 36, 25, 40, 25, 31, 24, 28, 24, 26, 24, 25, 24, 24, 24, 24, 24, 24, 24 };
        List<PointF> top = new List<PointF>();
        for (int i = 0; i < h.Length; i++) {
            float x = 4 + i * 8f, y = (float)(80 - h[i]); int a = 12 + i * 3;
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y - 1, 5, (float)h[i] + 2), Color.FromArgb(Math.Min(130, a + 34), c), Color.FromArgb(6, c), 90f)) g.FillRectangle(b, x, y, 5, (float)h[i]);
            top.Add(P(x + 2.5, y - 5));
        }
        using (GraphicsPath p = new GraphicsPath()) { p.AddCurve(top.ToArray(), 0.35f); Glow(g, p, c, 1.7f, 210); }
        PointF e = top[top.Count - 1]; Dot(g, c, 50, e.X, e.Y, 6); Dot(g, c, 255, e.X, e.Y, 2.8);
    }
    static void Gpu(Graphics g, Color c) {
        using (GraphicsPath p = Box(34, 12, 218, 54, 7)) { Fill(g, p, c, 14); Glow(g, p, c, 1.6f, 200); }
        Fan(g, c, 70, 39, 21); Fan(g, c, 143, 39, 21); Fan(g, c, 216, 39, 21);
        Line(g, c, 1.6f, 190, P(26, 8), P(26, 74)); Line(g, c, 1.6f, 190, P(26, 14), P(34, 14));
        using (Pen p = Pn(c, 150, 2.2f)) for (int i = 0; i < 16; i++) if (i != 5) g.DrawLine(p, 62 + i * 6, 69, 62 + i * 6, 74);
        using (Pen p = Pn(c, 90, 1.2f)) for (int i = 0; i < 2; i++) for (int k = 0; k < 5; k++) g.DrawLine(p, 101 + i * 73 + k * 2.6f, 18, 101 + i * 73 + k * 2.6f, 60);
    }
    static void Mouse(Graphics g, Color c) {
        using (GraphicsPath p = new GraphicsPath()) { p.AddBezier(P(2, 66), P(60, 84), P(78, 6), P(128, 30)); p.AddBezier(P(128, 30), P(148, 40), P(152, 52), P(168, 48)); p.Flatten(); PointF[] q = p.PathPoints; float go = 0; int n = 0; for (int i = 1; i < q.Length; i++) { float dx = q[i].X - q[i - 1].X, dy = q[i].Y - q[i - 1].Y, len = (float)Math.Sqrt(dx * dx + dy * dy), at = go; while (at < len && len > 0) { Dot(g, c, Math.Min(230, 30 + n * 8), q[i - 1].X + dx * at / len, q[i - 1].Y + dy * at / len, 1.1 + n * 0.035); n++; at += 7; } go = at - len; } }
        for (int i = 3; i >= 1; i--) using (Pen p = Pn(c, 100 - i * 24, 1.4f)) g.DrawArc(p, 212 - 24 - i * 13, 40 - 24 - i * 13, 48 + i * 26, 48 + i * 26, 150, 60);
        GraphicsState st = g.Save(); g.TranslateTransform(212, 42); g.RotateTransform(14);
        using (GraphicsPath p = Box(-19, -31, 38, 62, 19)) { Fill(g, p, c, 20); Glow(g, p, c, 1.8f, 220); }
        Line(g, c, 1.5f, 190, P(0, -31), P(0, -6)); Line(g, c, 1.4f, 130, P(-19, -6), P(19, -6));
        using (GraphicsPath p = Box(-3, -23, 6, 12, 3)) { Fill(g, p, c, 200); } g.Restore(st);
    }
    static void Net(Graphics g, Color c) {
        PointF[] n = { P(8, 58), P(56, 30), P(104, 50), P(152, 22), P(200, 44), P(244, 26) };
        using (Pen p = Pn(c, 34, 1.1f)) { foreach (int[] k in new[] { new[] { 0, 2 }, new[] { 1, 3 }, new[] { 2, 4 }, new[] { 3, 5 } }) g.DrawLine(p, n[k[0]], n[k[1]]); foreach (PointF a in new[] { P(80, 8), P(128, 72), P(178, 70), P(222, 6) }) { foreach (PointF b in n) if (Math.Abs(a.X - b.X) < 50) g.DrawLine(p, a, b); Dot(g, c, 90, a.X, a.Y, 1.8); } }
        Line(g, c, 1.8f, 210, n);
        for (int i = 0; i < n.Length; i++) { bool end = i == n.Length - 1 || i == 0; Dot(g, c, 34, n[i].X, n[i].Y, end ? 10 : 7); Dot(g, Theme.Bg, 255, n[i].X, n[i].Y, end ? 5 : 3.6); Ring(g, c, 1.8f, 230, n[i].X, n[i].Y, end ? 5 : 3.6f); }
        for (int i = 1; i <= 2; i++) using (Pen p = Pn(c, 110 - i * 34, 1.3f)) g.DrawEllipse(p, 244 - 6 - i * 7, 26 - 6 - i * 7, 12 + i * 14, 12 + i * 14);
    }
    static void Chip(Graphics g, Color c) {
        float x = 152, y = 12, s = 56;
        for (int i = 0; i < 5; i++) {
            float t = 18 + i * 11; int a = 170 - i * 14;
            double bend = (i - 2) * 9; using (Pen p = Pn(c, a, 1.3f)) { g.DrawLines(p, new[] { P(x, t), P(x - 16 - i * 4, t), P(x - 26 - i * 4, t + bend), P(x - 60 - (i % 3) * 22, t + bend) }); g.DrawLines(p, new[] { P(x + s, t), P(x + s + 12, t), P(x + s + 20, t + bend), P(264, t + bend) }); }
            Dot(g, c, a + 40, x - 60 - (i % 3) * 22, t + bend, 2.3);
        }
        using (GraphicsPath p = Box(x, y, s, s, 7)) { Fill(g, p, Theme.Bg, 255); Fill(g, p, c, 22); Glow(g, p, c, 1.8f, 220); }
        using (GraphicsPath p = Box(x + 13, y + 13, s - 26, s - 26, 4)) { Fill(g, p, c, 46); Glow(g, p, c, 1.4f, 200); }
        Dot(g, c, 230, x + 8, y + 8, 1.7);
    }
    static void Switches(Graphics g, Color c) {
        bool[] on = { true, false, true, true, true, true, false, true, false, true, true, true };
        for (int i = 0; i < 12; i++) {
            int col = i % 4, row = i / 4; float x = 10 + col * 64, y = 8 + row * 24; int a = 80 + col * 40; bool o = on[i];
            using (GraphicsPath p = Box(x, y, 50, 16, 8)) { Fill(g, p, c, o ? 26 + col * 14 : 8); using (Pen q = Pn(c, o ? a : a / 3, 1.3f)) g.DrawPath(q, p); }
            if (o) Dot(g, c, 40, x + 42, y + 8, 8); Dot(g, c, o ? Math.Min(255, a + 60) : a / 2, o ? x + 42 : x + 8, y + 8, 4.6);
        }
    }
    static void Check(Graphics g, Color c) {
        using (GraphicsPath p = Box(92, 10, 92, 54, 6)) { Fill(g, p, c, 14); Glow(g, p, c, 1.6f, 170); }
        Line(g, c, 1.6f, 150, P(138, 64), P(138, 73)); Line(g, c, 1.6f, 150, P(120, 74), P(156, 74));
        using (Pen p = Pn(c, 90, 1.4f)) { g.DrawLine(p, 102, 24, 142, 24); g.DrawLine(p, 102, 34, 130, 34); g.DrawLine(p, 102, 44, 150, 44); }
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(92, 43, 92, 14), Color.FromArgb(0, c), Color.FromArgb(50, c), 90f)) g.FillRectangle(b, 94, 44, 88, 12);
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(new[] { P(208, 12), P(236, 22), P(236, 42), P(228, 58), P(208, 70), P(188, 58), P(180, 42), P(180, 22) }); Fill(g, p, Theme.Bg, 235); Fill(g, p, c, 30); Glow(g, p, c, 1.9f, 230); }
        Line(g, c, 2.8f, 250, P(196, 41), P(205, 50), P(222, 31));
    }
    static void Backups(Graphics g, Color c) {
        for (int i = 3; i >= 0; i--) using (GraphicsPath p = Box(60 + i * 14, 8 + i * 6, 80, 46, 6)) { Fill(g, p, Theme.Bg, 200); Fill(g, p, c, 10 + (3 - i) * 4); using (Pen q = Pn(c, 60 + (3 - i) * 34, 1.3f)) g.DrawPath(q, p); }
        Dot(g, Theme.Bg, 255, 206, 40, 34); Dot(g, c, 20, 206, 40, 28);
        using (GraphicsPath p = new GraphicsPath()) { p.AddArc(178, 12, 56, 56, 215, 310); Glow(g, p, c, 2f, 220); }
        Line(g, c, 2f, 220, P(180, 12), P(183, 25), P(196, 22)); Line(g, c, 2f, 220, P(206, 24), P(206, 41), P(218, 47));
    }
    static void Games(Graphics g, Color c) {
        for (int i = 0; i < 4; i++) {
            GraphicsState st = g.Save(); g.TranslateTransform(62 + i * 52, 44 - i % 2 * 5); g.RotateTransform(-8 + i * 4); int a = 90 + i * 40;
            using (GraphicsPath p = Box(-21, -29, 42, 58, 6)) { Fill(g, p, Theme.Bg, 220); Fill(g, p, c, 10 + i * 8); Glow(g, p, c, 1.5f, a); }
            if (i == 3) using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(new[] { P(-6, -14), P(-6, 6), P(11, -4) }); Fill(g, p, c, 235); }
            else if (i == 2) { Line(g, c, 1.6f, a, P(-9, -4), P(9, -4)); Line(g, c, 1.6f, a, P(0, -13), P(0, 5)); Ring(g, c, 1.3f, a, 0, -4, 6); }
            else if (i == 1) Line(g, c, 1.6f, a, P(-10, 4), P(-2, -12), P(3, -2), P(10, -14)); else Ring(g, c, 1.6f, a, 0, -4, 9);
            using (Pen p = Pn(c, a / 2, 1.6f)) g.DrawLine(p, -12, 18, 12, 18); g.Restore(st);
        }
    }
    static void Pad(Graphics g, Color c) {
        GraphicsState st = g.Save(); g.TranslateTransform(172, 37); g.RotateTransform(-7); g.ScaleTransform(0.86f, 0.86f);
        using (GraphicsPath p = new GraphicsPath()) {
            p.AddBezier(P(-40, -26), P(-20, -32), P(-16, -22), P(0, -22)); p.AddBezier(P(0, -22), P(16, -22), P(20, -32), P(40, -26));
            p.AddBezier(P(40, -26), P(60, -20), P(74, 24), P(62, 34)); p.AddBezier(P(62, 34), P(48, 42), P(36, 14), P(22, 14));
            p.AddLine(P(22, 14), P(-22, 14)); p.AddBezier(P(-22, 14), P(-36, 14), P(-48, 42), P(-62, 34)); p.AddBezier(P(-62, 34), P(-74, 24), P(-60, -20), P(-40, -26)); p.CloseFigure();
            Fill(g, p, c, 22); Glow(g, p, c, 1.9f, 225);
        }
        Line(g, c, 2.4f, 220, P(-42, -6), P(-26, -6)); Line(g, c, 2.4f, 220, P(-34, -14), P(-34, 2));
        foreach (double[] b in new[] { new double[] { 34, -14 }, new double[] { 42, -6 }, new double[] { 26, -6 }, new double[] { 34, 2 } }) Dot(g, c, b[0] == 42 ? 255 : 170, b[0], b[1], 3.1);
        Ring(g, c, 1.5f, 190, -15, 5, 6.4f); Ring(g, c, 1.5f, 190, 15, 5, 6.4f); g.Restore(st);
        for (int i = 1; i <= 3; i++) using (Pen p = Pn(c, 90 - i * 22, 1.3f)) { g.DrawArc(p, 172 - 70 - i * 9, 40 - 40, 30, 70, 130, 90); g.DrawArc(p, 172 + 40 + i * 9, 34 - 40, 30, 70, -45, 90); }
    }
    static void Bench(Graphics g, Color c) {
        float cx = 176, cy = 70, r = 56;
        for (int i = 0; i <= 24; i++) { double a = Math.PI * (1 + i / 24.0); bool big = i % 4 == 0; using (Pen p = Pn(c, i < 18 ? 190 : 60, big ? 2f : 1.2f)) g.DrawLine(p, P(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r), P(cx + Math.Cos(a) * (r - (big ? 9 : 5)), cy + Math.Sin(a) * (r - (big ? 9 : 5)))); }
        using (GraphicsPath p = new GraphicsPath()) { p.AddArc(cx - 40, cy - 40, 80, 80, 180, 135); Glow(g, p, c, 4f, 210); } using (Pen p = Pn(c, 36, 4f)) g.DrawArc(p, cx - 40, cy - 40, 80, 80, 318, 42);
        Line(g, c, 2.4f, 245, P(cx, cy), P(cx + Math.Cos(-Math.PI / 4) * 34, cy + Math.Sin(-Math.PI / 4) * 34)); Dot(g, c, 255, cx, cy, 4.4);
        using (Pen p = Pn(c, 60, 1.4f)) { g.DrawLine(p, 20, 70, 108, 70); double[] h = { 12, 20, 15, 28, 24, 34, 30, 40 }; for (int i = 0; i < 8; i++) using (SolidBrush b = new SolidBrush(Color.FromArgb(26 + i * 12, c))) g.FillRectangle(b, 24 + i * 10.5f, (float)(69 - h[i]), 7, (float)h[i]); }
    }
    // Smart Lab: a row of settings, halved and halved again until one is left.
    static void Halves(Graphics g, Color c) {
        int[] from = { 0, 8, 8, 10, 11 }, count = { 16, 8, 4, 2, 1 };
        for (int row = 0; row < 5; row++) {
            float y = 2 + row * 16f;
            for (int i = 0; i < 16; i++) {
                bool left = i >= from[row] && i < from[row] + count[row]; float x = 12 + i * 15.2f;
                using (GraphicsPath p = Box(x, y, 10, 10, 3)) {
                    if (left) { Fill(g, p, c, 34 + row * 40); using (Pen q = Pn(c, 110 + row * 34, 1.2f)) g.DrawPath(q, p); }
                    else using (Pen q = Pn(c, 26, 1f)) g.DrawPath(q, p);
                }
            }
            if (row < 4) { float a = 12 + from[row + 1] * 15.2f - 2.6f, b = 12 + (from[row + 1] + count[row + 1]) * 15.2f - 2.6f; using (Pen q = Pn(c, 60 + row * 30, 1.2f)) { g.DrawLine(q, a, y + 13, b, y + 13); } }
        }
        Dot(g, c, 40, 12 + 11 * 15.2 + 5, 71, 13);
    }
    static void Latency(Graphics g, Color c) {
        Line(g, c, 1.7f, 170, P(0, 46), P(58, 46), P(66, 46), P(72, 30), P(80, 66), P(87, 40), P(92, 46), P(160, 46));
        Dot(g, Theme.Bg, 255, 200, 44, 33); Dot(g, c, 18, 200, 44, 30); Ring(g, c, 2f, 225, 200, 44, 30);
        using (Pen p = Pn(c, 140, 1.4f)) for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6; g.DrawLine(p, P(200 + Math.Cos(a) * 25, 44 + Math.Sin(a) * 25), P(200 + Math.Cos(a) * (i % 3 == 0 ? 19 : 22), 44 + Math.Sin(a) * (i % 3 == 0 ? 19 : 22))); }
        using (GraphicsPath p = new GraphicsPath()) { p.AddPie(200 - 17, 44 - 17, 34, 34, -90, 70); Fill(g, p, c, 70); }
        Line(g, c, 2.2f, 245, P(200, 44), P(214, 37)); Dot(g, c, 255, 200, 44, 3); Line(g, c, 2.2f, 210, P(194, 7), P(206, 7)); Line(g, c, 1.8f, 210, P(200, 8), P(200, 14)); Line(g, c, 1.8f, 190, P(223, 18), P(227, 14));
    }
    static void Clean(Graphics g, Color c) {
        float cx = 196, cy = 40; float[] from = { -90, 52, 128, 196 }, len = { 136, 70, 62, 68 }; int[] a = { 225, 130, 80, 40 };
        for (int i = 0; i < 4; i++) using (GraphicsPath p = new GraphicsPath()) { p.AddArc(cx - 27, cy - 27, 54, 54, from[i] + 3, len[i] - 6); using (Pen q = new Pen(Color.FromArgb(a[i], c), 9f)) g.DrawPath(q, p); }
        Ring(g, c, 1.2f, 90, cx, cy, 37); Dot(g, c, 60, cx, cy, 10); Dot(g, c, 230, cx, cy, 4);
        double[] w = { 96, 70, 52, 30 }; for (int i = 0; i < 4; i++) { float y = 14 + i * 15; using (GraphicsPath p = Box(36, y, 100, 7, 3.5f)) Fill(g, p, c, 16); using (GraphicsPath p = Box(36, y, (float)w[i], 7, 3.5f)) Fill(g, p, c, 170 - i * 34); Dot(g, c, 150 - i * 25, 24, y + 3.5, 3); }
    }
    static void Startup(Graphics g, Color c) {
        for (int i = 0; i < 6; i++) { using (GraphicsPath p = Box(14 + i * 20, 33, 14, 14, 4)) { Fill(g, p, c, 14 + i * 12); using (Pen q = Pn(c, 50 + i * 26, 1.3f)) g.DrawPath(q, p); } }
        Dot(g, c, 18, 196, 40, 36); Ring(g, c, 1.1f, 60, 196, 40, 36);
        using (GraphicsPath p = new GraphicsPath()) { p.AddArc(196 - 23, 40 - 21, 46, 46, -52, 284); Glow(g, p, c, 3.2f, 230); } Line(g, c, 3.2f, 240, P(196, 12), P(196, 38));
    }
    static void Fixes(Graphics g, Color c) {
        Gear(g, c, 150, 46, 22, 9, 130); GraphicsState st = g.Save(); g.TranslateTransform(206, 40); g.RotateTransform(42);
        using (GraphicsPath p = new GraphicsPath()) {
            p.AddLine(P(8, -36), P(8, -24)); p.AddLine(P(8, -24), P(0, -19)); p.AddLine(P(0, -19), P(-8, -24)); p.AddLine(P(-8, -24), P(-8, -36));
            p.AddBezier(P(-8, -36), P(-18, -30), P(-18, -14), P(-7, -9)); p.AddLine(P(-7, -9), P(-7, 28)); p.AddBezier(P(-7, 28), P(-7, 38), P(7, 38), P(7, 28)); p.AddLine(P(7, 28), P(7, -9)); p.AddBezier(P(7, -9), P(18, -14), P(18, -30), P(8, -36)); p.CloseFigure();
            Fill(g, p, Theme.Bg, 255); Fill(g, p, c, 30); Glow(g, p, c, 1.9f, 230);
        }
        Ring(g, c, 1.4f, 180, 0, 27, 2.6f); g.Restore(st); Line(g, c, 1.6f, 130, P(84, 22), P(100, 28)); Line(g, c, 1.6f, 100, P(78, 44), P(96, 44)); Line(g, c, 1.6f, 70, P(84, 66), P(100, 60));
    }
    static void Account(Graphics g, Color c) {
        using (GraphicsPath p = Box(130, 12, 108, 58, 8)) { Fill(g, p, c, 14); Glow(g, p, c, 1.6f, 180); }
        Ring(g, c, 1.7f, 210, 157, 34, 8.5f); using (GraphicsPath p = new GraphicsPath()) { p.AddArc(142, 47, 30, 26, 190, 160); Glow(g, p, c, 1.7f, 210); }
        using (Pen p = Pn(c, 130, 3f)) { g.DrawLine(p, 184, 30, 224, 30); } using (Pen p = Pn(c, 70, 3f)) { g.DrawLine(p, 184, 42, 214, 42); g.DrawLine(p, 184, 54, 220, 54); }
    }
    static void Gem(Graphics g, Color c) {
        for (int i = 0; i < 9; i++) { double a = Math.PI * (1.04 + i * 0.115); using (Pen p = Pn(c, 60, 1.3f)) g.DrawLine(p, P(196 + Math.Cos(a) * 46, 44 + Math.Sin(a) * 40), P(196 + Math.Cos(a) * 58, 44 + Math.Sin(a) * 52)); }
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(new[] { P(176, 16), P(216, 16), P(232, 33), P(196, 73), P(160, 33) }); Fill(g, p, c, 34); Glow(g, p, c, 2f, 230); }
        Line(g, c, 1.4f, 170, P(160, 33), P(232, 33)); Line(g, c, 1.4f, 170, P(176, 16), P(184, 33), P(196, 73), P(208, 33), P(216, 16)); Line(g, c, 1.4f, 170, P(184, 33), P(196, 16), P(208, 33));
    }
}
