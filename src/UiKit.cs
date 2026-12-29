// New look: icon rail navigation (vector icons drawn in code) and a thin bar gauge.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Icons {
    static PointF P(float x, float y) { return new PointF(x, y); }
    // 24 x 24 grid, drawn with the pen given by the caller.
    public static void Draw(Graphics g, Pen p, string key) {
        switch (key) {
            case "home":
                g.DrawLines(p, new PointF[] { P(3, 11), P(12, 3), P(21, 11) });
                g.DrawLines(p, new PointF[] { P(5, 10), P(5, 21), P(19, 21), P(19, 10) });
                g.DrawLines(p, new PointF[] { P(10, 21), P(10, 15), P(14, 15), P(14, 21) });
                break;
            case "boost": case "fps":
                g.DrawPolygon(p, new PointF[] { P(13, 2), P(4, 14), P(11, 14), P(10, 22), P(20, 10), P(13, 10) });
                break;
            case "gpu":  // graphics card with two fans
                g.DrawRectangle(p, 2f, 6f, 20f, 11f);
                g.DrawEllipse(p, 4.5f, 8f, 7f, 7f); g.DrawEllipse(p, 12.5f, 8f, 7f, 7f);
                g.DrawLine(p, 5f, 17f, 5f, 20f); g.DrawLine(p, 5f, 20f, 13f, 20f);
                break;
            case "bench":  // speedometer
                g.DrawArc(p, 2.5f, 5f, 19f, 19f, 160f, 220f);
                g.DrawLine(p, 12f, 14.5f, 17f, 9f);
                using (SolidBrush b = new SolidBrush(p.Color)) g.FillEllipse(b, 10.4f, 12.9f, 3.2f, 3.2f);
                break;
            case "latency":  // stopwatch
                g.DrawEllipse(p, 4f, 5f, 16f, 16f); g.DrawLine(p, 12f, 13f, 12f, 9f); g.DrawLine(p, 12f, 13f, 15f, 15f);
                g.DrawLine(p, 9.5f, 2f, 14.5f, 2f); g.DrawLine(p, 12f, 2f, 12f, 5f); g.DrawLine(p, 18.5f, 5.5f, 20f, 7f);
                break;
            case "memory":  // a memory module with chips and pins
                g.DrawRectangle(p, 2f, 6f, 20f, 10f);
                g.DrawRectangle(p, 5f, 9f, 3f, 4f); g.DrawRectangle(p, 10.5f, 9f, 3f, 4f); g.DrawRectangle(p, 16f, 9f, 3f, 4f);
                for (int i = 0; i < 5; i++) g.DrawLine(p, 4f + i * 4f, 16f, 4f + i * 4f, 19f);
                break;
            case "check":  // shield with a tick
                g.DrawPolygon(p, new PointF[] { P(12, 2.5f), P(20, 5.5f), P(20, 11.5f), P(12, 21.5f), P(4, 11.5f), P(4, 5.5f) });
                g.DrawLines(p, new PointF[] { P(8.5f, 12), P(11, 14.5f), P(15.5f, 9.5f) });
                break;
            case "game":  // monitor with two sliders: the game's settings
                using (GraphicsPath gp = G.RR(new Rectangle(2, 3, 20, 14), 3)) g.DrawPath(p, gp);
                g.DrawLine(p, 12f, 17f, 12f, 21f); g.DrawLine(p, 8f, 21f, 16f, 21f);
                g.DrawLine(p, 6f, 8f, 18f, 8f); g.DrawLine(p, 6f, 12f, 18f, 12f);
                using (SolidBrush b = new SolidBrush(p.Color)) { g.FillEllipse(b, 12.2f, 6.2f, 3.6f, 3.6f); g.FillEllipse(b, 7.2f, 10.2f, 3.6f, 3.6f); }
                break;
            case "alert":  // triangle with an exclamation mark
                g.DrawPolygon(p, new PointF[] { P(12, 3), P(22, 20.5f), P(2, 20.5f) });
                g.DrawLine(p, 12f, 9.5f, 12f, 14f); g.DrawLine(p, 12f, 17.3f, 12f, 17.4f);
                break;
            case "info":
                g.DrawEllipse(p, 3f, 3f, 18f, 18f); g.DrawLine(p, 12f, 11f, 12f, 16.5f); g.DrawLine(p, 12f, 7.6f, 12f, 7.7f);
                break;
            case "gamemode":
                using (GraphicsPath gp = G.RR(new Rectangle(2, 7, 20, 12), 6)) g.DrawPath(p, gp);
                g.DrawLine(p, 6f, 13f, 10f, 13f); g.DrawLine(p, 8f, 11f, 8f, 15f);
                using (SolidBrush b = new SolidBrush(p.Color)) { g.FillEllipse(b, 14.6f, 10.6f, 2.4f, 2.4f); g.FillEllipse(b, 17.1f, 13.1f, 2.4f, 2.4f); }
                break;
            case "profiles":
                g.DrawRectangle(p, 3f, 3f, 7f, 7f); g.DrawRectangle(p, 14f, 3f, 7f, 7f); g.DrawRectangle(p, 3f, 14f, 7f, 7f); g.DrawRectangle(p, 14f, 14f, 7f, 7f);
                break;
            case "input":
                using (GraphicsPath gp = G.RR(new Rectangle(6, 2, 12, 20), 6)) g.DrawPath(p, gp);
                g.DrawLine(p, 12f, 2f, 12f, 10f);
                break;
            case "system":
                g.DrawRectangle(p, 6f, 6f, 12f, 12f);
                for (int i = 0; i < 3; i++) {
                    float t = 9f + i * 3f;
                    g.DrawLine(p, t, 3f, t, 6f); g.DrawLine(p, t, 18f, t, 21f); g.DrawLine(p, 3f, t, 6f, t); g.DrawLine(p, 18f, t, 21f, t);
                }
                break;
            case "net":
                g.DrawArc(p, -2f, 5f, 28f, 28f, 225f, 90f); g.DrawArc(p, 3f, 10f, 18f, 18f, 225f, 90f); g.DrawArc(p, 8f, 15f, 8f, 8f, 225f, 90f);
                using (SolidBrush b = new SolidBrush(p.Color)) g.FillEllipse(b, 10.8f, 19.8f, 2.4f, 2.4f);
                break;
            case "fortnite":
                g.DrawEllipse(p, 5f, 5f, 14f, 14f);
                g.DrawLine(p, 12f, 1f, 12f, 7f); g.DrawLine(p, 12f, 17f, 12f, 23f); g.DrawLine(p, 1f, 12f, 7f, 12f); g.DrawLine(p, 17f, 12f, 23f, 12f);
                break;
            case "analyzer":
                g.DrawEllipse(p, 3f, 3f, 18f, 18f); g.DrawEllipse(p, 8f, 3f, 8f, 18f); g.DrawLine(p, 3f, 12f, 21f, 12f);
                break;
            case "lab":
                g.DrawPolygon(p, new PointF[] { P(10, 3), P(10, 10), P(4, 20), P(20, 20), P(14, 10), P(14, 3) });
                g.DrawLine(p, 9f, 3f, 15f, 3f);
                break;
            case "diag":
                g.DrawLines(p, new PointF[] { P(2, 12), P(7, 12), P(10, 5), P(14, 19), P(17, 12), P(22, 12) });
                break;
            case "clean":
                g.DrawLine(p, 4f, 6f, 20f, 6f);
                g.DrawLines(p, new PointF[] { P(9, 6), P(9, 3), P(15, 3), P(15, 6) });
                g.DrawPolygon(p, new PointF[] { P(6, 6), P(7, 21), P(17, 21), P(18, 6) });
                g.DrawLine(p, 10f, 10f, 10f, 17f); g.DrawLine(p, 14f, 10f, 14f, 17f);
                break;
            case "startup":
                g.DrawArc(p, 5f, 5f, 14f, 14f, -50f, 280f); g.DrawLine(p, 12f, 2f, 12f, 12f);
                break;
            case "backups":
                g.DrawEllipse(p, 3f, 3f, 18f, 18f);
                g.DrawLines(p, new PointF[] { P(12, 7), P(12, 12), P(16, 14) });
                break;
            case "account":
                g.DrawEllipse(p, 8f, 3f, 8f, 8f); g.DrawArc(p, 4f, 14f, 16f, 16f, 180f, 180f);
                break;
            case "settings":
                g.DrawEllipse(p, 8f, 8f, 8f, 8f);
                for (int k = 0; k < 8; k++) {
                    double a = k * Math.PI / 4;
                    g.DrawLine(p, (float)(12 + 7 * Math.Cos(a)), (float)(12 + 7 * Math.Sin(a)), (float)(12 + 10 * Math.Cos(a)), (float)(12 + 10 * Math.Sin(a)));
                }
                g.DrawEllipse(p, 5f, 5f, 14f, 14f);
                break;
            case "discord":  // Discord's controller-face mark, simplified to the outline style of the other icons
                using (GraphicsPath gp = new GraphicsPath()) {
                    gp.AddLine(8.2f, 5.2f, 10f, 6.6f); gp.AddLine(10f, 6.6f, 14f, 6.6f); gp.AddLine(14f, 6.6f, 15.8f, 5.2f);
                    gp.AddBezier(P(15.8f, 5.2f), P(19.2f, 6.2f), P(21.8f, 11f), P(21.5f, 16.8f));
                    gp.AddLine(21.5f, 16.8f, 17.6f, 19.2f); gp.AddLine(17.6f, 19.2f, 16.2f, 17.2f);
                    gp.AddBezier(P(16.2f, 17.2f), P(13.5f, 18.2f), P(10.5f, 18.2f), P(7.8f, 17.2f));
                    gp.AddLine(7.8f, 17.2f, 6.4f, 19.2f); gp.AddLine(6.4f, 19.2f, 2.5f, 16.8f);
                    gp.AddBezier(P(2.5f, 16.8f), P(2.2f, 11f), P(4.8f, 6.2f), P(8.2f, 5.2f));
                    gp.CloseFigure(); g.DrawPath(p, gp);
                }
                using (SolidBrush b = new SolidBrush(p.Color)) { g.FillEllipse(b, 7.6f, 10.4f, 3f, 3.4f); g.FillEllipse(b, 13.4f, 10.4f, 3f, 3.4f); }
                break;
            case "tweaks":  // three sliders
                g.DrawLine(p, 3f, 6f, 21f, 6f); g.DrawLine(p, 3f, 12f, 21f, 12f); g.DrawLine(p, 3f, 18f, 21f, 18f);
                using (SolidBrush b = new SolidBrush(Theme.Side)) { g.FillEllipse(b, 13f, 3.5f, 5f, 5f); g.FillEllipse(b, 5f, 9.5f, 5f, 5f); g.FillEllipse(b, 11f, 15.5f, 5f, 5f); }
                g.DrawEllipse(p, 13f, 3.5f, 5f, 5f); g.DrawEllipse(p, 5f, 9.5f, 5f, 5f); g.DrawEllipse(p, 11f, 15.5f, 5f, 5f);
                break;
            case "library":  // three books on a shelf, the last one leaning
                g.DrawRectangle(p, 3f, 5f, 4f, 15f); g.DrawRectangle(p, 8.5f, 3f, 4f, 17f);
                g.DrawPolygon(p, new PointF[] { P(14, 6.5f), P(17.8f, 5.3f), P(21.5f, 18.8f), P(17.7f, 20) });
                g.DrawLine(p, 2f, 21.5f, 22f, 21.5f);
                break;
            case "pro":  // a cut gem
                g.DrawPolygon(p, new PointF[] { P(7, 4), P(17, 4), P(21, 9), P(12, 21), P(3, 9) });
                g.DrawLine(p, 3f, 9f, 21f, 9f); g.DrawLines(p, new PointF[] { P(9, 4), P(8, 9), P(12, 21), P(16, 9), P(15, 4) });
                break;
            case "games":  // a window with a play sign
                g.DrawRectangle(p, 3f, 4f, 18f, 16f); g.DrawLine(p, 3f, 8.5f, 21f, 8.5f);
                g.DrawPolygon(p, new PointF[] { P(10, 11.2f), P(10, 17.2f), P(15.2f, 14.2f) });
                break;
            case "fixes":  // a wrench
                g.DrawArc(p, 12f, 2.5f, 9.5f, 9.5f, -25f, 250f);
                g.DrawLines(p, new PointF[] { P(21, 5.2f), P(17.8f, 8.2f), P(15.8f, 6.2f), P(18.8f, 3f) });
                g.DrawLines(p, new PointF[] { P(13, 8.6f), P(3.5f, 18), P(6, 20.5f), P(15.4f, 11) });
                break;
            case "share":  // three linked dots
                g.DrawEllipse(p, 3f, 9.5f, 5f, 5f); g.DrawEllipse(p, 15.5f, 3f, 5f, 5f); g.DrawEllipse(p, 15.5f, 16f, 5f, 5f);
                g.DrawLine(p, 7.8f, 10.8f, 15.7f, 6.7f); g.DrawLine(p, 7.8f, 13.2f, 15.7f, 17.3f);
                break;
            case "route":  // stops on a way
                g.DrawEllipse(p, 3f, 15f, 5f, 5f); g.DrawEllipse(p, 16f, 4f, 5f, 5f);
                g.DrawLines(p, new PointF[] { P(8, 17.5f), P(15, 17.5f), P(15, 12), P(9, 12), P(9, 6.5f), P(16, 6.5f) });
                break;
            case "sound":  // a speaker with a wave
                g.DrawPolygon(p, new PointF[] { P(3, 9.5f), P(7, 9.5f), P(12, 5), P(12, 19), P(7, 14.5f), P(3, 14.5f) }); g.DrawArc(p, 12f, 8f, 6f, 8f, -70f, 140f); g.DrawArc(p, 12f, 5f, 10f, 14f, -65f, 130f);
                break;
            case "ads":  // a megaphone, crossed out
                g.DrawPolygon(p, new PointF[] { P(4, 9.5f), P(9, 9.5f), P(17, 5), P(17, 18), P(9, 13.5f), P(4, 13.5f) }); g.DrawLine(p, 7f, 13.5f, 8.5f, 19f); g.DrawLine(p, 3f, 3f, 21f, 21f);
                break;
            case "eye":
                using (GraphicsPath gp = new GraphicsPath()) { gp.AddBezier(P(2, 12), P(7, 4.5f), P(17, 4.5f), P(22, 12)); gp.AddBezier(P(22, 12), P(17, 19.5f), P(7, 19.5f), P(2, 12)); g.DrawPath(p, gp); } g.DrawEllipse(p, 9f, 9f, 6f, 6f);
                break;
            case "lock":
                g.DrawRectangle(p, 5f, 10.5f, 14f, 10f); g.DrawArc(p, 8f, 3f, 8f, 10f, 180f, 180f); g.DrawLine(p, 8f, 8f, 8f, 10.5f); g.DrawLine(p, 16f, 8f, 16f, 10.5f); g.DrawLine(p, 12f, 14.5f, 12f, 16.5f);
                break;
            case "bell":
                using (GraphicsPath gp = new GraphicsPath()) { gp.AddLine(4f, 17f, 6f, 14f); gp.AddBezier(P(6, 14), P(6, 1.5f), P(18, 1.5f), P(18, 14)); gp.AddLine(18f, 14f, 20f, 17f); gp.CloseFigure(); g.DrawPath(p, gp); } g.DrawArc(p, 9.5f, 16f, 5f, 5f, 20f, 140f);
                break;
            case "search":
                g.DrawEllipse(p, 3.5f, 3.5f, 13f, 13f); g.DrawLine(p, 15f, 15f, 21f, 21f);
                break;
            case "pin":
                using (GraphicsPath gp = new GraphicsPath()) { gp.AddBezier(P(12, 22), P(6, 15), P(5, 12.5f), P(5, 9.5f)); gp.AddArc(5f, 2.5f, 14f, 14f, 180f, 180f); gp.AddBezier(P(19, 9.5f), P(19, 12.5f), P(18, 15), P(12, 22)); g.DrawPath(p, gp); } g.DrawEllipse(p, 9.5f, 7f, 5f, 5f);
                break;
            case "news":
                g.DrawRectangle(p, 3f, 4f, 18f, 16f); g.DrawRectangle(p, 6f, 7.5f, 5f, 5f); g.DrawLine(p, 14f, 8f, 18f, 8f); g.DrawLine(p, 14f, 12f, 18f, 12f); g.DrawLine(p, 6f, 16f, 18f, 16f);
                break;
            case "spark":
                using (GraphicsPath gp = new GraphicsPath()) { gp.AddBezier(P(11, 3), P(12, 9.5f), P(13.5f, 11), P(20, 12)); gp.AddBezier(P(20, 12), P(13.5f, 13), P(12, 14.5f), P(11, 21)); gp.AddBezier(P(11, 21), P(10, 14.5f), P(8.5f, 13), P(2, 12)); gp.AddBezier(P(2, 12), P(8.5f, 11), P(10, 9.5f), P(11, 3)); g.DrawPath(p, gp); } g.DrawLine(p, 19.5f, 2.5f, 19.5f, 6.5f); g.DrawLine(p, 17.5f, 4.5f, 21.5f, 4.5f);
                break;
            case "folder":
                g.DrawPolygon(p, new PointF[] { P(3, 5), P(9.5f, 5), P(11.5f, 8), P(21, 8), P(21, 19.5f), P(3, 19.5f) }); g.DrawLine(p, 3f, 11.5f, 21f, 11.5f);
                break;
            case "dock":  // a screen with a taskbar
                g.DrawRectangle(p, 2.5f, 4f, 19f, 15.5f); g.DrawLine(p, 2.5f, 15f, 21.5f, 15f); g.DrawLine(p, 9f, 17.3f, 9.1f, 17.3f); g.DrawLine(p, 12f, 17.3f, 12.1f, 17.3f); g.DrawLine(p, 15f, 17.3f, 15.1f, 17.3f);
                break;
            case "disk":
                g.DrawPolygon(p, new PointF[] { P(6, 5), P(18, 5), P(21.5f, 13.5f), P(21.5f, 19.5f), P(2.5f, 19.5f), P(2.5f, 13.5f) }); g.DrawLine(p, 2.5f, 13.5f, 21.5f, 13.5f); g.DrawLine(p, 6f, 16.6f, 11f, 16.6f); g.DrawLine(p, 18f, 16.6f, 18.1f, 16.6f);
                break;
            case "tasks":  // a list with ticks
                for (int i = 0; i < 3; i++) { float y = 5.5f + i * 6.5f; g.DrawLines(p, new PointF[] { P(3, y), P(4.7f, y + 1.7f), P(7.7f, y - 1.8f) }); g.DrawLine(p, 11f, y, 21f, y); }
                break;
            case "battery":
                g.DrawRectangle(p, 2.5f, 7f, 16.5f, 10f); g.DrawLine(p, 21.5f, 10.5f, 21.5f, 13.5f); g.DrawLine(p, 6f, 10.5f, 6f, 13.5f); g.DrawLine(p, 9.5f, 10.5f, 9.5f, 13.5f);
                break;
            case "help":
                g.DrawEllipse(p, 3f, 3f, 18f, 18f); g.DrawArc(p, 9f, 7f, 6f, 6f, 180f, 225f); g.DrawLine(p, 12f, 13.2f, 12f, 14f); g.DrawLine(p, 12f, 17.1f, 12f, 17.2f);
                break;
            case "bios":  // a motherboard: processor, two memory slots, a slot for the card
                g.DrawRectangle(p, 3f, 3f, 18f, 18f); g.DrawRectangle(p, 6.5f, 6.5f, 6f, 6f); g.DrawLine(p, 15.8f, 6.5f, 15.8f, 12.5f); g.DrawLine(p, 18.2f, 6.5f, 18.2f, 12.5f); g.DrawLine(p, 6.5f, 16.8f, 14.5f, 16.8f);
                break;
            case "fan":  // a fan with three blades
                g.DrawEllipse(p, 2.5f, 2.5f, 19f, 19f); g.DrawEllipse(p, 10.6f, 10.6f, 2.8f, 2.8f); g.DrawArc(p, 9f, 4.6f, 6f, 6f, 80f, 200f); g.DrawArc(p, 13f, 11.6f, 6f, 6f, 200f, 200f); g.DrawArc(p, 5f, 11.6f, 6f, 6f, 320f, 200f);
                break;
            case "update":  // an arrow into a tray
                g.DrawLine(p, 12f, 3.5f, 12f, 15f); g.DrawLines(p, new PointF[] { P(7.2f, 10.4f), P(12f, 15.2f), P(16.8f, 10.4f) });
                g.DrawLines(p, new PointF[] { P(4f, 15.5f), P(4f, 20f), P(20f, 20f), P(20f, 15.5f) });
                break;
            case "mail":  // an envelope
                using (GraphicsPath gp = G.RR(new Rectangle(3, 5, 18, 14), 3)) g.DrawPath(p, gp);
                g.DrawLines(p, new PointF[] { P(4.2f, 7.6f), P(12f, 13.4f), P(19.8f, 7.6f) });
                break;
            case "refresh":
                g.DrawArc(p, 4f, 4f, 16f, 16f, 0f, 300f);
                g.DrawLines(p, new PointF[] { P(14.6f, 1.3f), P(16f, 5.1f), P(12.1f, 5.8f) });
                break;
            case "dns":  // two servers
                using (GraphicsPath gp = G.RR(new Rectangle(3, 4, 18, 7), 2)) g.DrawPath(p, gp); using (GraphicsPath gp = G.RR(new Rectangle(3, 13, 18, 7), 2)) g.DrawPath(p, gp);
                g.DrawLine(p, 7f, 7.5f, 7.1f, 7.5f); g.DrawLine(p, 7f, 16.5f, 7.1f, 16.5f); g.DrawLine(p, 12f, 7.5f, 17f, 7.5f); g.DrawLine(p, 12f, 16.5f, 17f, 16.5f);
                break;
            case "resources":  // a box
                g.DrawPolygon(p, new PointF[] { P(12, 2.5f), P(20.5f, 7), P(20.5f, 17), P(12, 21.5f), P(3.5f, 17), P(3.5f, 7) }); g.DrawLines(p, new PointF[] { P(3.5f, 7), P(12, 11.5f), P(20.5f, 7) }); g.DrawLine(p, 12f, 11.5f, 12f, 21.5f);
                break;
            case "out":  // an arrow to the outside
                g.DrawLine(p, 5f, 19f, 19f, 5f); g.DrawLines(p, new PointF[] { P(7.5f, 5), P(19, 5), P(19, 16.5f) });
                break;
            case "exit":  // a door and an arrow
                g.DrawLines(p, new PointF[] { P(10, 3.5f), P(4, 3.5f), P(4, 20.5f), P(10, 20.5f) }); g.DrawLine(p, 9.5f, 12f, 20.5f, 12f); g.DrawLines(p, new PointF[] { P(16, 7.5f), P(20.5f, 12), P(16, 16.5f) });
                break;
            default:
                g.DrawEllipse(p, 4f, 4f, 16f, 16f);
                break;
        }
    }
}

// Keyboard use: the thin ring round the focused control, and bringing it into view when Tab moved there.
static class Keyb {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetKeyState(int key);
    public static void Ring(Graphics g, Rectangle r, int radius) { using (GraphicsPath gp = G.RR(r, radius)) using (Pen p = new Pen(Theme.Text, 1.5f)) g.DrawPath(p, gp); }
    // A control that so far only knew the mouse: Tab stops at it and Enter or Space is its click. It draws the ring itself.
    public static void Act(Control c, Action click) {
        c.TabStop = true; c.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; click(); } };
        c.GotFocus += delegate { c.Invalidate(); Reveal(c); }; c.LostFocus += delegate { c.Invalidate(); };
    }
    public static void Reveal(Control c) {
        if (GetKeyState(9) >= 0) return;  // only while Tab is down: a click must never move the page
        Control v = c.Parent; while (v != null && !(v is PageView) && !(v is LowPanel)) v = v.Parent; if (v is LowPanel) { ((LowPanel)v).Show(c); return; }
        PageView page = v as PageView; if (page == null) return;
        int top = page.PointToClient(c.PointToScreen(Point.Empty)).Y;
        if (top < 20) page.Pos += top - 60; else if (top + c.Height > page.ClientSize.Height - 20) page.Pos += top + c.Height - page.ClientSize.Height + 60;
    }
}

// A text link the keyboard can reach: Tab moves to it, Enter or Space opens it, and it shows the focus ring round its text.
class LinkText : Label {
    public LinkText() { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); } }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (!Focused || !ShowFocusCues) return;
        int w = Math.Min(Width - 2, TextRenderer.MeasureText(Text, Font).Width + 8);
        bool right = TextAlign == ContentAlignment.MiddleRight || TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.BottomRight;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Keyb.Ring(e.Graphics, new Rectangle(right ? Width - 2 - w : 0, 0, w, Height - 2), 4);
    }
    protected override AccessibleObject CreateAccessibilityInstance() { AccessibleRole = AccessibleRole.Link; return base.CreateAccessibilityInstance(); }
}

// A small tinted button with a word and an arrow ("All steps  >"): the quick actions on cards. Focusable like LinkText.
class Chip : LinkText {
    static readonly Font F = Theme.Caps;
    public Color Tint = Color.Empty; public bool Arrow = true, KeepRight; float hov;  // KeepRight: a new text grows it to the left
    public Chip(string text, Color tint, bool arrow) {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false; UseMnemonic = false; Font = F; Tint = tint; Arrow = arrow; Cursor = Cursors.Hand; BackColor = Color.Transparent; Text = text; Height = 24; Fit();
    }
    public int Fit() {
        int w = TextRenderer.MeasureText(Text, F, Size.Empty, TextFormatFlags.NoPadding).Width + (Arrow ? 34 : 24), old = Width;
        if (w == old) return w;
        if (KeepRight) SetBounds(Left + old - w, Top, w, Height); else Width = w;
        return w;
    }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { hov = 1; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = 0; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        Color c = Tint.IsEmpty ? Theme.Accent : Tint, tc = G.Dark ? Anim.Mix(c, Theme.Text, 0.3f * hov) : c;
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 7)) {
            using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(24 + 20 * hov), c))) g.FillPath(b, gp); using (Pen p = new Pen(Color.FromArgb(G.Dark ? 52 : 90, c))) g.DrawPath(p, gp);
        }
        TextRenderer.DrawText(g, Text, F, new Rectangle(12, 0, Width - (Arrow ? 30 : 22), Height), tc, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        if (Arrow) using (Pen ap = new Pen(tc, 1.5f)) { ap.StartCap = LineCap.Round; ap.EndCap = LineCap.Round; int cx = Width - 14, cy = Height / 2; g.DrawLines(ap, new[] { new Point(cx - 2, cy - 4), new Point(cx + 2, cy), new Point(cx - 2, cy + 4) }); }
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 6);
    }
}

// A card chosen like a radio button: Tab moves to it, Space or Enter chooses it.
class PickCard : RoundPanel {
    public PickCard() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Glow = true; }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); } }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (Focused && ShowFocusCues) Keyb.Ring(e.Graphics, new Rectangle(5, 5, Width - 11, Height - 11), 9); }
    protected override AccessibleObject CreateAccessibilityInstance() { AccessibleRole = AccessibleRole.RadioButton; return base.CreateAccessibilityInstance(); }
}

// One item of the sidebar: icon and name. Selected = framed pill (light outline). Optional status dot on the right.
// Profile = the account card at the bottom: round avatar with the first letter, name, and a status line with a dot.
class NavBtn : Control {
    bool sel; float hov; string key, name;
    public Color IconColor = Color.Empty;  // fixed icon colour (brand mark), otherwise it follows the text
    public Color Dot = Color.Empty;        // small status dot at the right edge (Color.Empty = none)
    public bool Profile; public string Sub = ""; public Color SubDot = Color.Empty;
    Image pic; public void SetPic(Image i) { if (pic != null) pic.Dispose(); pic = i; Invalidate(); }  // the account card: the picture of the account, else the first letter
    protected override void Dispose(bool d) { if (d && pic != null) { pic.Dispose(); pic = null; } base.Dispose(d); }
    Color lit = Color.Empty; public Color Lit { get { return lit; } set { if (lit == value) return; lit = value; Invalidate(); } }  // icon and name in this colour: Game Mode while it is on, Get Pro
    public bool Compact;  // icon only (narrow sidebar, top bar); the name is shown as a tooltip
    public NavBtn(string key, string name) {
        this.key = key; this.name = name; Size = new Size(204, 30); Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; OnClick(EventArgs.Empty); } }
    protected override AccessibleObject CreateAccessibilityInstance() { AccessibleRole = AccessibleRole.PushButton; AccessibleName = name; return base.CreateAccessibilityInstance(); }
    void PaintCompact(Graphics g) {
        Color bg = Parent != null ? Parent.BackColor : Theme.Side; g.Clear(bg);
        if (sel || hov > 0.02f) using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 9))
            using (SolidBrush b = new SolidBrush(sel ? Theme.Sel : Color.FromArgb((int)(150 * hov), Theme.CardHi))) g.FillPath(b, gp);
        if (sel) using (SolidBrush ab = new SolidBrush(Theme.Accent)) using (GraphicsPath bp = G.RR(new Rectangle(0, Height / 2 - 8, 3, 16), 1)) g.FillPath(ab, bp);
        Color c = sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, hov);
        using (Pen p = new Pen(IconColor.IsEmpty ? c : IconColor, 1.7f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            GraphicsState st = g.Save(); float s = 19f / 24f;
            g.TranslateTransform((Width - 19f) / 2f, (Height - 19f) / 2f); g.ScaleTransform(s, s);
            Icons.Draw(g, p, key); g.Restore(st);
        }
        if (!Dot.IsEmpty) using (SolidBrush db = new SolidBrush(Dot)) using (Pen rp = new Pen(bg, 2f)) { g.FillEllipse(db, Width - 17, 6, 7, 7); g.DrawEllipse(rp, Width - 17, 6, 7, 7); }
    }
    // Account chip in the top bar: avatar with a status dot, then the name.
    void PaintChip(Graphics g, Color c) {
        Color bg = Parent != null ? Parent.BackColor : Theme.Bg; g.Clear(bg);
        if (sel || hov > 0.02f) using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
            using (SolidBrush b = new SolidBrush(sel ? Theme.Sel : Color.FromArgb((int)(150 * hov), Theme.CardHi))) g.FillPath(b, gp);
        int a = Height - 8, ay = 4;
        AvatarView.Face(g, new Rectangle(4, ay, a, a), pic, name, SubDot == Theme.On, Theme.Small);

        if (!SubDot.IsEmpty) using (SolidBrush db = new SolidBrush(SubDot)) using (Pen rp = new Pen(bg, 2f)) { g.FillEllipse(db, 4 + a - 8, ay + a - 8, 8, 8); g.DrawEllipse(rp, 4 + a - 8, ay + a - 8, 8, 8); }
        TextRenderer.DrawText(g, name, Theme.Bold, new Rectangle(a + 12, 0, Width - a - 18, Height), c, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
    public string Caption { get { return name; } set { name = value; AccessibleName = value; Invalidate(); } }
    public void SetSel(bool s) { sel = s; Invalidate(); }
    void To(float target) { float from = hov; Anim.Run(this, "h", 150, delegate(float t) { hov = from + (target - from) * t; Invalidate(); }, null); }
    protected override void OnMouseEnter(EventArgs e) { To(1f); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { To(0f); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs pe) { Draw(pe); if (Focused && ShowFocusCues) Keyb.Ring(pe.Graphics, new Rectangle(1, 1, Width - 3, Height - 3), 8); }
    void Draw(PaintEventArgs pe) {
        Graphics g = pe.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Profile && Compact) { PaintChip(g, sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, 0.6f + 0.4f * hov)); return; }
        if (Compact) { PaintCompact(g); return; }
        g.Clear(Theme.Side);
        if (Profile) {
            using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 10)) using (SolidBrush b = new SolidBrush(Anim.Mix(Theme.Card, Theme.Sel, sel ? 1f : hov))) using (Pen bp = new Pen(Theme.Border)) { g.FillPath(b, gp); g.DrawPath(bp, gp); }
            PaintProfile(g, sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, hov)); return;
        }
        if (sel || hov > 0.02f) using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 8)) using (SolidBrush b = new SolidBrush(sel ? Theme.Sel : Color.FromArgb((int)(130 * hov), Theme.Sel))) g.FillPath(b, gp);
        Color c = !lit.IsEmpty ? lit : sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, hov);
        if (!Dot.IsEmpty) using (SolidBrush db = new SolidBrush(Dot)) g.FillEllipse(db, Width - 18, Height / 2 - 3, 6, 6);
        using (Pen p = new Pen(!IconColor.IsEmpty ? IconColor : sel && lit.IsEmpty ? Theme.Accent : c, 1.7f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            GraphicsState st = g.Save(); float s = 16f / 24f;
            g.TranslateTransform(12f, (Height - 16f) / 2f); g.ScaleTransform(s, s);
            Icons.Draw(g, p, key); g.Restore(st);
        }
        TextRenderer.DrawText(g, name, Theme.Nav, new Rectangle(40, 0, Width - (Dot.IsEmpty ? 44 : 62), Height), c, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
    void PaintProfile(Graphics g, Color c) {
        int a = 30, ay = (Height - a) / 2;
        AvatarView.Face(g, new Rectangle(8, ay, a, a), pic, name, SubDot == Theme.On, Theme.Bold);

        TextRenderer.DrawText(g, name, Theme.Bold, new Rectangle(48, Height / 2 - 18, Width - 68, 18), Theme.Text, TextFormatFlags.NoPadding | TextFormatFlags.Bottom | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        int sx = 46;
        if (!SubDot.IsEmpty) { using (SolidBrush db = new SolidBrush(SubDot)) g.FillEllipse(db, 47, Height / 2 + 6, 6, 6); sx = 57; }
        TextRenderer.DrawText(g, Sub, Theme.Small, new Rectangle(sx + 2, Height / 2 + 1, Width - sx - 20, 20), Theme.Dim, TextFormatFlags.NoPadding | TextFormatFlags.Top | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using (Pen ch = new Pen(c, 1.5f)) { ch.StartCap = LineCap.Round; ch.EndCap = LineCap.Round; int cx = Width - 14, cy = Height / 2; g.DrawLines(ch, new Point[] { new Point(cx - 3, cy - 4), new Point(cx + 1, cy), new Point(cx - 3, cy + 4) }); }
    }
}

// Small caps label with a little letter spacing: section names in the sidebar and captions on the panels.
class CapsLabel : Control {
    public CapsLabel(string text) { Text = text; Height = 16; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); ForeColor = Theme.Dim; Font = Theme.Caps; }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    // Width of the painted text, measured the same way OnPaint lays it out.
    public static int TextWidth(string text, Font f) {
        return TextRenderer.MeasureText(G.Say(text), f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        TextRenderer.DrawText(g, G.Say(Text), Font, Point.Empty, ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

// Rounded badge drawn from a Label: "FREE", "PRO", "Update available". Text colour = outline colour.
class PillLabel : Label {
    Color tint = Color.Empty; public Color Tint { get { return tint; } set { if (tint == value) return; tint = value; Invalidate(); } }  // a state in its colour
    public PillLabel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); TextAlign = ContentAlignment.MiddleCenter; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), Math.Min(7, Height / 2))) {
            using (SolidBrush b = new SolidBrush(Tint.IsEmpty ? Theme.CardHi : Color.FromArgb(26, Tint))) g.FillPath(b, gp);
        }
        TextRenderer.DrawText(g, G.Say(Text), Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
}

// 3.3.3: a tag on a tweak card: a small drawing and/or a short word in its colour, on a tint of it. A big effect ("BENCHMARK")
// shows rising bars, a risk a triangle, a restart a round arrow; what a drawing alone means is in Tip (a tooltip, and for screen readers).
class IconChip : PillLabel {
    public string Glyph = "", Word = "", Tip;
    public static IconChip For(string key, Color c) {
        IconChip p = new IconChip(); p.ForeColor = c; p.UseMnemonic = false;
        switch (key) {
            case "BENCHMARK": p.Glyph = "bars"; p.ForeColor = Theme.Accent; p.Tip = "Big effect: worth measuring in Benchmark"; break;
            case "RESTART": p.Glyph = "restart"; p.Tip = "Takes effect after a restart"; break;
            case "RISKY": p.Glyph = "warn"; p.Word = key; p.Tip = "Risky: read the risk before you switch it on"; break;
            case "EXPERIMENTAL": p.Glyph = "warn"; p.Word = key; p.Tip = "Experimental: check the result on your own PC"; break;
            case "IN USE HERE": p.Glyph = "warn"; p.Word = key; p.Tip = "This PC uses what it stops: open it to see what"; break;
            case "LOWERS PROTECTION": p.Glyph = "warn"; p.Word = key; p.Tip = "It turns down a Windows protection"; break;
            default: p.Word = key; break;
        }
        p.Text = p.Word.Length > 0 ? p.Word : p.Tip; p.AccessibleName = p.Tip ?? p.Word;
        int w = p.Word.Length == 0 ? 14 : 4 + (p.Glyph.Length > 0 ? 17 : 0) + TextRenderer.MeasureText(G.Say(p.Word), Theme.Caps, Size.Empty, TextFormatFlags.NoPadding).Width;
        p.Size = new Size(w, 22); return p;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        float x = 1f, y = (Height - 12) / 2f;
        if (Glyph.Length > 0) { Draw(g, Glyph, x, y, ForeColor); x += 17; }
        if (Word.Length > 0) TextRenderer.DrawText(g, G.Say(Word), Theme.Caps, new Rectangle((int)x, 0, Width - (int)x, Height), ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
    internal static void Draw(Graphics g, string k, float x, float y, Color c) {
        using (Pen p = new Pen(c, 1.5f)) using (SolidBrush b = new SolidBrush(c)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            if (k == "bars") { for (int i = 0; i < 3; i++) { float h = 4 + 4 * i; g.FillRectangle(b, x + 1 + i * 4.2f, y + 12 - h, 2.6f, h); } }
            else if (k == "lock") {
                g.DrawRectangle(p, x + 1f, y + 5.4f, 9.6f, 6.4f); g.DrawArc(p, x + 3f, y - 0.2f, 5.4f, 6f, 180, 165); g.DrawLine(p, x + 3f, y + 2.8f, x + 3f, y + 5.4f); g.DrawLine(p, x + 5.8f, y + 8f, x + 5.8f, y + 9.2f);
            }
            else if (k == "shield") {
                g.DrawPolygon(p, new[] { new PointF(x + 6, y + 0.4f), new PointF(x + 11, y + 2.4f), new PointF(x + 10.4f, y + 7.4f), new PointF(x + 6, y + 11.6f), new PointF(x + 1.6f, y + 7.4f), new PointF(x + 1, y + 2.4f) });
                g.DrawLines(p, new[] { new PointF(x + 3.9f, y + 5.9f), new PointF(x + 5.5f, y + 7.5f), new PointF(x + 8.3f, y + 4.4f) });
            }
            else if (k == "warn") {
                g.DrawPolygon(p, new PointF[] { new PointF(x + 6, y + 0.6f), new PointF(x + 11.8f, y + 11.2f), new PointF(x + 0.2f, y + 11.2f) });
                g.DrawLine(p, x + 6, y + 4.6f, x + 6, y + 7.4f); g.FillEllipse(b, x + 5.2f, y + 8.7f, 1.6f, 1.6f);
            } else if (k == "restart") {  // a circle open at the top, with an arrowhead at its end: "restart"
                float cx = x + 6, cy = y + 6.5f, rr = 4.8f;
                g.DrawArc(p, cx - rr, cy - rr, 2 * rr, 2 * rr, 300, 290);
                double th = 230 * Math.PI / 180; PointF e = new PointF(cx + rr * (float)Math.Cos(th), cy + rr * (float)Math.Sin(th));
                float tx = -(float)Math.Sin(th), ty = (float)Math.Cos(th), nx = (float)Math.Cos(th), ny = (float)Math.Sin(th);
                g.FillPolygon(b, new PointF[] { new PointF(e.X + 3.4f * tx, e.Y + 3.4f * ty), new PointF(e.X + 2.4f * nx, e.Y + 2.4f * ny), new PointF(e.X - 2.4f * nx, e.Y - 2.4f * ny) });
            }
        }
    }
}

// Small round status dot (ForeColor), anti-aliased.
class DotView : Control {
    public DotView(Color c) { ForeColor = c; Size = new Size(8, 8); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true); }
    protected override void OnForeColorChanged(EventArgs e) { base.OnForeColorChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; if (BackColor.A == 255) g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        using (SolidBrush b = new SolidBrush(ForeColor)) g.FillEllipse(b, 0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
    }
}

// Thin horizontal meter (score breakdown on Home): track plus a filled part.
class MiniBar : Control {
    float v; public Color Fill = Color.Empty;
    public MiniBar() { Height = 4; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
    public float Val { get { return v; } set { v = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        using (GraphicsPath t = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2)) using (SolidBrush b = new SolidBrush(Theme.CardHi)) g.FillPath(b, t);
        int w = (int)((Width - 1) * v / 100f);
        if (w >= Height) using (GraphicsPath f = G.RR(new Rectangle(0, 0, w, Height - 1), Height / 2)) using (SolidBrush b = new SolidBrush(Fill.IsEmpty ? Theme.Accent2 : Fill)) g.FillPath(b, f);
    }
}

// Small live graph for the Home cards: the last 40 values as a line with a soft fill.
class BarGauge : Control {
    float target; List<float> hist = new List<float>(); const int Max = 40;
    public BarGauge() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Height = 22; }
    public float Val {
        get { return target; }
        set { target = Math.Max(0, Math.Min(100, value)); hist.Add(target); if (hist.Count > Max) hist.RemoveAt(0); Invalidate(); }
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        if (hist.Count < 2) { using (Pen p0 = new Pen(Theme.CardHi)) g.DrawLine(p0, 0, Height - 2, Width, Height - 2); return; }
        PointF[] pts = new PointF[hist.Count];
        for (int i = 0; i < hist.Count; i++) pts[i] = new PointF((Width - 1) * (float)(i + Max - hist.Count) / (Max - 1), Height - 2 - (Height - 4) * hist[i] / 100f);
        Color c = target > 85 ? Theme.Warn : Theme.Accent2;
        using (GraphicsPath fill = new GraphicsPath()) {
            fill.AddLines(pts); fill.AddLine(pts[pts.Length - 1].X, Height, pts[0].X, Height); fill.CloseFigure();
            using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(0, 0, Width, Height + 1), Color.FromArgb(60, c), Color.FromArgb(0, c), 90f)) g.FillPath(lb, fill);
        }
        using (Pen p = new Pen(c, 1.5f)) { p.LineJoin = LineJoin.Round; g.DrawLines(p, pts); }
    }
}

// Icon at the top of a card, without a box behind it. Tint = Color.Empty gives the colour of the text.
class IconBox : Control {
    string key; public Color Tint = Color.Empty; public bool Soft;
    public string Key { get { return key; } set { if (value == key) return; key = value ?? ""; Invalidate(); } }  // an icon that follows its content (Home's coach)
    public IconBox(string key) {
        this.key = key; Size = new Size(36, 36);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false); TabStop = false;  // a picture: Tab must not stop on it
        BackColor = Theme.Card;
    }
    // BackColor = Transparent: drawn over the parent (for icons on a hero card with a gradient).
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; if (BackColor.A == 255) g.Clear(Parent != null ? Parent.BackColor : BackColor);
        Color t = Tint.IsEmpty ? Theme.Accent2 : Tint;
        using (Pen p = new Pen(Tint.IsEmpty ? Theme.Text : Soft ? Anim.Mix(Theme.Dim, t, 0.5f) : t, 1.8f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            float s = (Width - 12) / 24f; g.TranslateTransform(3f, 6f); g.ScaleTransform(s, s); Icons.Draw(g, p, key);
        }
    }
}

// ---------------------------------------------------------------- animation engine
// User preferences read once at start and when changed in Settings.
static class Prefs {
    public static bool Anim = true, Notify = true, HomePing = true;
    public static void Load() {
        try { Anim = Settings.Get("anim", "1") != "0"; Notify = Settings.Get("notify", "1") != "0"; HomePing = Settings.Get("homeping", "1") != "0"; } catch { }
    }
}

// One shared 15 ms timer drives every tween. Starting a tween with the same owner and name replaces the running one.
static class Anim {
    class Tw { public object Owner; public string Name; public DateTime T0; public int Ms; public Action<float> Step; public Action Done; }
    static List<Tw> list = new List<Tw>(); static Timer tm;
    public static Color Mix(Color a, Color b, float t) {
        t = Math.Max(0f, Math.Min(1f, t));
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
    public static void Run(object owner, string name, int ms, Action<float> step, Action done) {
        if (!Prefs.Anim || ms <= 0) { step(1f); if (done != null) done(); return; }
        for (int i = list.Count - 1; i >= 0; i--) if (list[i].Owner == owner && list[i].Name == name) list.RemoveAt(i);
        Tw w = new Tw(); w.Owner = owner; w.Name = name; w.T0 = DateTime.UtcNow; w.Ms = ms; w.Step = step; w.Done = done; list.Add(w);
        if (tm == null) { tm = new Timer(); tm.Interval = 15; tm.Tick += Tick; }
        tm.Start();
    }
    public static void Stop(object owner, string name) { for (int i = list.Count - 1; i >= 0; i--) if (list[i].Owner == owner && list[i].Name == name) list.RemoveAt(i); }
    static void Tick(object s, EventArgs e) {
        Tw[] snap = list.ToArray(); DateTime now = DateTime.UtcNow;
        foreach (Tw w in snap) {
            if (!list.Contains(w)) continue;
            float t = (float)((now - w.T0).TotalMilliseconds / w.Ms); bool fin = t >= 1f; if (fin) t = 1f;
            float u = 1f - t;
            try { w.Step(1f - u * u * u); } catch { }
            if (fin) { list.Remove(w); if (w.Done != null) { try { w.Done(); } catch { } } }
        }
        if (list.Count == 0) tm.Stop();
    }
}

// Rounded, anti-aliased button whose colour fades on hover and darkens while pressed.
class AButton : Button {
    Color baseC = Theme.CardHi, hoverC = Theme.CardHi, fill = Theme.CardHi; float h; bool down;
    public int Radius = 8; public string Glyph = "";  // Glyph: a drawing of Icons in front of the text
    public AButton() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = Color.Transparent;
    }
    public void SetBase(Color b, Color hv) { baseC = b; hoverC = hv; Paint2(); }
    void Paint2() {
        fill = down ? Anim.Mix(baseC, Color.Black, 0.25f) : Anim.Mix(baseC, hoverC, h);
        ForeColor = Enabled ? Theme.Contrast(fill) : Theme.Dim; Invalidate();
    }
    protected override void OnEnabledChanged(EventArgs e) { Paint2(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Keyb.Reveal(this); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics;
        Color bg = Theme.Bg; for (Control p = Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) { bg = p.BackColor; break; }
        RoundPanel rp = Parent as RoundPanel;
        if (rp != null && rp.Hero) base.OnPaintBackground(e); else g.Clear(bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color c = Enabled ? fill : Anim.Mix(baseC, bg, 0.55f);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), Radius)) {
            // Flat: the accent button is one colour, the others have a thin outline.
            bool own = baseC != Theme.CardHi;
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
            using (Pen bp = new Pen(own ? c : Anim.Mix(Theme.Border, Theme.Text, 0.12f + 0.15f * h))) g.DrawPath(bp, gp);
        }
        if (Focused && ShowFocusCues) using (GraphicsPath gp2 = G.RR(new Rectangle(1, 1, Width - 3, Height - 3), Radius - 1)) using (Pen p = new Pen(Color.FromArgb(120, Theme.Contrast(c)), 1f)) g.DrawPath(p, gp2);
        Font f = TextRenderer.MeasureText(Text, Font).Width > Width - 8 ? Theme.Small : Font;
        if (Glyph.Length > 0) {
            Color gc = Enabled ? Theme.Contrast(c) : Theme.Dim; int tw = TextRenderer.MeasureText(g, Text, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width, x0 = Math.Max(10, (Width - tw - 32) / 2);
            using (Pen ip = new Pen(gc, 2f)) {
                ip.StartCap = LineCap.Round; ip.EndCap = LineCap.Round; ip.LineJoin = LineJoin.Round; GraphicsState st = g.Save();
                g.TranslateTransform(x0, (Height - 21f) / 2f); g.ScaleTransform(21f / 24f, 21f / 24f); Icons.Draw(g, ip, Glyph); g.Restore(st);
            }
            TextRenderer.DrawText(g, Text, f, new Rectangle(x0 + 32, 0, Width - x0 - 34, Height), gc, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            return;
        }
        TextRenderer.DrawText(g, Text, f, ClientRectangle, Enabled ? Theme.Contrast(c) : Theme.Dim,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
    void To(float target) { float from = h; Anim.Run(this, "h", 140, delegate(float t) { h = from + (target - from) * t; Paint2(); }, null); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); To(1f); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); down = false; To(0f); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Paint2(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Paint2(); }
}

// Small message that slides up in the bottom-right corner and hides itself.
class ToastView : Control {
    string msg = ""; Color col = Theme.Accent; Timer hide; int homeY; float slide;
    public ToastView() {
        Size = new Size(360, 54); Visible = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Region = new Region(G.RR(new Rectangle(0, 0, Width, Height), 12));
        hide = new Timer(); hide.Interval = 3400; hide.Tick += delegate { hide.Stop(); Dismiss(); };
    }
    public void Place(int x, int y) { Left = x; homeY = y; Top = y; }
    public void ShowMsg(string text, Color c) {
        msg = text.Length > 130 ? text.Substring(0, 127) + "..." : text; col = c; Invalidate();
        bool wasHidden = !Visible; Visible = true; BringToFront();
        if (wasHidden) { slide = 1f; Top = homeY + 36; }
        float from = slide;
        Anim.Run(this, "s", 220, delegate(float t) { slide = from * (1f - t); Top = homeY + (int)(36 * slide); }, null);
        hide.Stop(); hide.Start();
    }
    void Dismiss() {
        float from = slide;
        Anim.Run(this, "s", 200, delegate(float t) { slide = from + (1f - from) * t; Top = homeY + (int)(36 * slide); }, delegate { Visible = false; });
    }
    protected override void OnClick(EventArgs e) { hide.Stop(); Dismiss(); base.OnClick(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.CardHi);
        using (Pen p = new Pen(Theme.Border)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        using (SolidBrush b = new SolidBrush(col)) g.FillRectangle(b, 0, 0, 5, Height);
        TextRenderer.DrawText(g, msg, Theme.Small, new Rectangle(16, 4, Width - 26, Height - 8), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }
}

// Round colour sample used to pick the accent colour.
class Swatch : Control {
    public Color C; public bool Chosen;
    public Swatch(Color c) { C = c; AccessibleRole = AccessibleRole.RadioButton; Keyb.Act(this, delegate { OnClick(EventArgs.Empty); }); Size = new Size(26, 26); Cursor = Cursors.Hand; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        using (SolidBrush b = new SolidBrush(C)) g.FillEllipse(b, 3, 3, 19, 19);
        if (Chosen) using (Pen p = new Pen(Theme.Text, 2f)) g.DrawEllipse(p, 1, 1, 22, 22);
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 6);
    }
}

// How much of something is on: one round bar, filled from the left.
class MeterBar : Control {
    float shown; public Color Tint = Color.Empty;
    public MeterBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Height = 8; TabStop = false; AccessibleRole = AccessibleRole.ProgressBar; }
    public void Set(int n, int total) { Go(n, total); AccessibleName = n + " of " + total; }
    public void Share(double part, double whole) { Go(part, whole); }
    void Go(double n, double total) {
        float target = total <= 0 ? 0f : (float)Math.Max(0, Math.Min(1, n / total)), from = shown;
        if (!IsHandleCreated || !Visible) { shown = target; Invalidate(); return; }
        Anim.Run(this, "m", 420, delegate(float k) { shown = from + (target - from) * k; Invalidate(); }, null);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg); Color c = Tint.IsEmpty ? Theme.Good : Tint;
        const int h = 6; int y = (Height - h) / 2, w = (int)Math.Round((Width - 1) * shown); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath gp = G.RR(new Rectangle(0, y, Width - 1, h), h / 2)) using (SolidBrush off = new SolidBrush(Theme.CardHi)) g.FillPath(off, gp);
        if (w >= h) using (GraphicsPath gp = G.RR(new Rectangle(0, y, w, h), h / 2)) using (SolidBrush lit = new SolidBrush(c)) g.FillPath(lit, gp);
    }
}

// The top of a page: its name and what it is for, straight on the page. Buttons of the page sit at its right end (Room keeps the texts away).
class Banner : RoundPanel {
    public readonly Label Name1, Sub1;
    public Banner(string key, string title, string sub) {
        Plain = true; BackColor = Theme.Bg; SetBounds(24, 0, 742, 76);
        Name1 = new Label(); Name1.UseMnemonic = false; Name1.AutoEllipsis = true; Name1.Text = title; Name1.Font = Theme.Page; Name1.ForeColor = Theme.Text; Name1.SetBounds(-7, 2, 747, 44); Controls.Add(Name1); Fluid.Set(Name1, "W");
        Sub1 = new Label(); Sub1.UseMnemonic = false; Sub1.AutoEllipsis = true; Sub1.Text = sub; Sub1.Font = Theme.Body; Sub1.ForeColor = Anim.Mix(Theme.Dim, Theme.Text, 0.25f); Sub1.SetBounds(-2, 46, 744, 20); Controls.Add(Sub1); Fluid.Set(Sub1, "W");
    }
    public void Room(int right) { Name1.Width = 748 - right; Sub1.Width = 744 - right; }
}
