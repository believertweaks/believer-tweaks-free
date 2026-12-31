// Run "BelieverTweaks.exe --selftest": checks the core safety logic on this PC (uses only HKCU and a temp folder).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

static class SelfTest {
    static StringBuilder log = new StringBuilder(); static int pass, fail;
    // BT_SELFTEST_OUT=<file>: the report goes there and this run has its own test key, so several builds can be tested at once.
    static readonly string Out = Environment.GetEnvironmentVariable("BT_SELFTEST_OUT");
    static readonly string TestKey = @"Software\BelieverTweaksSelfTest" + (string.IsNullOrEmpty(Out) ? "" : "_" + System.Diagnostics.Process.GetCurrentProcess().Id);

    static void Check(string name, bool ok, string detail) {
        if (ok) pass++; else fail++;
        log.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (ok || detail == null ? "" : "  -> " + detail));
    }
    static void Guard(string name, Action a) { try { a(); } catch (Exception ex) { Check(name, false, "exception: " + ex.Message); } }

    public static void Run() {
        string tmp = Path.Combine(Path.GetTempPath(), "bt_selftest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(tmp);
        string oldDir = Store.Dir, oldB = Store.BackupFile, oldS = Store.StateFile;
        Store.Dir = tmp; Store.BackupFile = Path.Combine(tmp, "backup.txt"); Store.StateFile = Path.Combine(tmp, "state.txt"); Settings.ClearCache();
        try {
            Guard("texts", delegate {
                // The obfuscator changed a text that equals a class name, so the menu showed letters instead of "Games". Written backwards here, a word can't be hit.
                string[] words = { "Games", "Settings", "Tweaks", "Theme", "Fix", "Device", "Services", "Tasks", "Lab" }, back = { "semaG", "sgnitteS", "skaewT", "emehT", "xiF", "eciveD", "secivreS", "sksaT", "baL" };
                List<string> hit = back.Select(b => new string(b.Reverse().ToArray())).Where((b, i) => b != words[i]).ToList();
                Check("texts that are also class names are still readable", hit.Count == 0, string.Join(", ", hit.ToArray()));
            });
            Guard("ini", delegate {
                string f = Path.Combine(tmp, "t.ini"); File.WriteAllText(f, "[A]\r\nX=1\r\n");
                Ini.Set(f, "A", "X", "2"); Ini.Set(f, "B", "Y", "3");
                Check("ini set/get round trip", Ini.Get(f, "A", "X") == "2" && Ini.Get(f, "B", "Y") == "3" && Ini.Get(f, "A", "Nope") == null, null);
            });
            Guard("journal", delegate {
                string id = Journal.Add("t", "HKCU|x|y", null, "1", "pending");
                bool pend = Journal.Pending() == 1; Journal.SetState(id, "ok");
                List<JournalEntry> all = Journal.All();
                Check("journal pending -> ok", pend && Journal.Pending() == 0 && all.Count == 1 && all[0].Old == "<absent>" && all[0].State == "ok", null);
            });
            Guard("registry", delegate {
                Reg.Set("HKCU", TestKey, "A", 1, RegistryValueKind.DWord);
                Reg.Save("HKCU", TestKey, "A"); Reg.Set("HKCU", TestKey, "A", 2, RegistryValueKind.DWord);
                bool changed = Reg.Read("HKCU", TestKey, "A") == "2";
                Reg.Restore("HKCU", TestKey, "A");
                Check("registry restores an existing value", changed && Reg.Read("HKCU", TestKey, "A") == "1", null);
                Reg.Save("HKCU", TestKey, "B"); Reg.Set("HKCU", TestKey, "B", "x", RegistryValueKind.String); Reg.Restore("HKCU", TestKey, "B");
                Check("registry restores an absent value (deletes it)", Reg.Read("HKCU", TestKey, "B") == null, null);
            });
            Guard("tweak", delegate {
                Tweak t = new Tweak("selftest", "x", "t", "d", false, false).Dw("HKCU", TestKey, "V", 5);
                t.Enable();
                bool on = t.IsOn() && Reg.Read("HKCU", TestKey, "V") == "5";
                Check("matching registry values are skipped", t.WhyNot() != null, null);
                t.Disable();
                bool off = !t.IsOn() && Reg.Read("HKCU", TestKey, "V") == null;
                Check("tweak enable/disable is verified and journaled", on && off && Journal.All().Count >= 3, null);
                Settings.Set("readonly", "1"); bool refused = false;
                try { t.Enable(); } catch (Exception) { refused = true; }
                Settings.Set("readonly", "0");
                Check("diagnostics-only mode refuses changes", refused && !t.IsOn(), null);
            });
            Guard("switch-on cut short", delegate {
                // the bar "starts working after a restart" (RestartBar.cs)
            {
                Tweak rs = new Tweak("zz_restart", "x", "Restart test", "d", false, true).Dw("HKCU", TestKey, "Restart", 1), quick = new Tweak("zz_quick", "x", "Quick test", "d", false, false).Dw("HKCU", TestKey, "Quick", 1);
                int before = RestartNote.Ids().Count; quick.Enable(); quick.Disable(); bool still = RestartNote.Ids().Count == before;
                rs.Enable(); bool asked = RestartNote.Ids().Contains("zz_restart"); rs.Disable(); bool back = !RestartNote.Ids().Contains("zz_restart");
                Check("restart bar: only for settings that need it, gone when they are put back", still && asked && back, null);
                rs.Enable(); string rf = Path.Combine(Store.Dir, "restart.txt"); Dictionary<string, string> rd = Store.Load(rf); rd["_tick"] = long.MaxValue.ToString(); Store.Save(rf, rd);
                bool after = RestartNote.Ids().Count == 0; rs.Disable(); bool offAsks = RestartNote.Ids().SequenceEqual(new[] { "zz_restart" }); Store.Save(rf, new Dictionary<string, string>());
                Check("restart bar: gone after a restart, back when such a setting is switched off", after && offAsks && !RestartNote.Restarted(1000, 0, 700000, 699000) && RestartNote.Restarted(900000, 0, 40000, 60000), null);
            }
            // 4.0 (Interrupted): the app closed in the middle of a switch-on. The steps Enable takes are done by hand and stop
                // before the setting is recorded as on, as after a crash; Finish() is what the next start runs.
                try {
                    Reg.Set("HKCU", TestKey, "Cut2", 3, RegistryValueKind.DWord);
                    Tweak c = new Tweak("zz_cut", "x", "Cut test", "d", false, false).Dw("HKCU", TestKey, "Cut1", 1).Dw("HKCU", TestKey, "Cut2", 9);
                    Tweaks.All.Add(c);
                    Interrupted.Begin(c.Id, "op_cut");
                    string j1 = Journal.Add(c.Id, "HKCU|" + TestKey + "|Cut1", null, "1", "pending", "op_cut");
                    Reg.Save("HKCU", TestKey, "Cut1"); Reg.Set("HKCU", TestKey, "Cut1", 1, RegistryValueKind.DWord); Journal.SetState(j1, "ok");
                    Journal.Add(c.Id, "HKCU|" + TestKey + "|Cut2", "3", "9", "pending", "op_cut");
                    Reg.Save("HKCU", TestKey, "Cut2"); Reg.Set("HKCU", TestKey, "Cut2", 9, RegistryValueKind.DWord);
                    Interrupted.Report = null; Interrupted.Finish();
                    Check("a switch-on cut short by a crash is put back at the next start",
                          Reg.Read("HKCU", TestKey, "Cut1") == null && Reg.Read("HKCU", TestKey, "Cut2") == "3" && !c.IsOn() && Interrupted.Open().Count == 0
                          && Journal.All().Count(e => e.Tweak == c.Id && e.State == "pending") == 0 && Interrupted.Report != null && Interrupted.Report.Contains("Cut test"), Interrupted.Report);

                    // a value another switched-on setting also changed keeps its original for that setting
                    Tweak owner = new Tweak("zz_owner", "x", "Owner", "d", false, false).Dw("HKCU", TestKey, "Shared", 5);
                    Tweaks.All.Add(owner); owner.Enable();
                    Tweak c2 = new Tweak("zz_cut2", "x", "Cut test 2", "d", false, false).Dw("HKCU", TestKey, "Shared", 6);
                    Tweaks.All.Add(c2);
                    Interrupted.Begin(c2.Id, "op_cut2");
                    Journal.Add(c2.Id, "HKCU|" + TestKey + "|Shared", "5", "6", "pending", "op_cut2");
                    Reg.Save("HKCU", TestKey, "Shared"); Reg.Set("HKCU", TestKey, "Shared", 6, RegistryValueKind.DWord);
                    Interrupted.Finish();
                    bool keptForOwner = Reg.Read("HKCU", TestKey, "Shared") == "6" && owner.IsOn() && !c2.IsOn() && Interrupted.Open().Count == 0;
                    owner.Disable();
                    Check("a cut-short change to a value another setting owns keeps that setting's original", keptForOwner && Reg.Read("HKCU", TestKey, "Shared") == null, null);

                    // the setting's own action had started: it is recorded as on and switches off like any other
                    Tweak a = new Tweak("zz_cutact", "x", "Cut action", "d", false, false)
                        .With(delegate { Reg.Set("HKCU", TestKey, "Act", 1, RegistryValueKind.DWord); }, delegate { Reg.Delete("HKCU", TestKey, "Act"); });
                    Tweaks.All.Add(a);
                    Interrupted.Begin(a.Id, "op_act");
                    Journal.Add(a.Id, "action|" + a.Id + "|", null, "applied", "pending", "op_act");
                    Reg.Set("HKCU", TestKey, "Act", 1, RegistryValueKind.DWord);
                    Interrupted.Report = null; Interrupted.Finish();
                    bool adopted = a.IsOn() && Interrupted.Report != null && Interrupted.Report.Contains("shown as on");
                    a.Disable();
                    Check("a cut-short setting whose action had started shows as on and can be switched off", adopted && !a.IsOn() && Reg.Read("HKCU", TestKey, "Act") == null && Interrupted.Open().Count == 0, Interrupted.Report);

                    // a finished or a failed switch-on leaves no note, so switching it off later is never undone at a start
                    Tweak f = new Tweak("zz_done", "x", "Done", "d", false, false).Dw("HKCU", TestKey, "Done", 1);
                    Tweaks.All.Add(f); f.Enable(); bool noNote = Interrupted.Open().Count == 0; f.Disable();
                    Tweak bad = new Tweak("zz_bad", "x", "Bad", "d", false, false).Dw("HKCU", TestKey, "Bad", 1).With(delegate { throw new Exception("test"); }, null);
                    Tweaks.All.Add(bad); bool threw = false;
                    try { bad.Enable(); } catch { threw = true; }
                    Interrupted.Report = null; Interrupted.Finish();
                    Check("a finished or failed switch-on leaves no note for the next start", noNote && threw && !f.IsOn() && !bad.IsOn() && Reg.Read("HKCU", TestKey, "Done") == null
                          && Reg.Read("HKCU", TestKey, "Bad") == null && Interrupted.Open().Count == 0 && Interrupted.Report == null, Interrupted.Report);
                    // a registry value Windows refuses (here: text for a number) must not stop every later change
                    Tweak no = new Tweak("zz_bad", "x", "Refused", "d", false, false);
                    no.Regs.Add(new RegOp("HKCU", TestKey, "Refused", "text", RegistryValueKind.DWord));
                    Tweaks.All.Add(no); bool refusedReg = false;
                    try { no.Enable(); } catch { refusedReg = true; }
                    string gate = null; try { RestoreGate.CheckStorage(); } catch (Exception ex) { gate = ex.Message; }
                    Check("a registry value Windows refuses leaves nothing pending", refusedReg && !no.IsOn() && Journal.Pending() == 0 && gate == null && Journal.All().Last(e => e.Tweak == "zz_bad").State == "failed", gate);

                    // left over from 4.0.1: settled at the start, an open switch-on is left alone
                    Journal.Add("zz_bad", "HKCU|" + TestKey + "|Old", null, "1", "pending", "op_old");
                    Interrupted.Begin("zz_cut", "op_open"); string open = Journal.Add("zz_cut", "HKCU|" + TestKey + "|Open", null, "1", "pending", "op_open");
                    int settled = Interrupted.Settle(); bool openKept = Journal.All().First(e => e.Id == open).State == "pending";
                    Interrupted.End("zz_cut"); int rest = Interrupted.Settle();
                    gate = null; try { RestoreGate.CheckStorage(); } catch (Exception ex) { gate = ex.Message; }
                    Check("entries left pending by older versions are settled at the start", settled == 1 && openKept && rest == 1 && gate == null, gate);
                } finally {
                    Tweaks.All.RemoveAll(t => t.Id.StartsWith("zz_cut") || t.Id == "zz_owner" || t.Id == "zz_done" || t.Id == "zz_bad");
                    Interrupted.Report = null;
                }
            });
            Guard("x-ray", delegate {
                // 4.0 X-Ray: the score only adds up what was found, and every finding says who fixes it
                XResult s = XRay.Sample(Edition.IsFree);
                Check("x-ray: the score is 100 minus the points found, never below 0 or above 100",
                      s.Score == 100 - s.Items.Sum(i => i.Cost) && XRay.Score(new XItem[0]) == 100
                      && XRay.Score(new[] { new XItem("a", 3, 80, "a", "a", "you", ""), new XItem("b", 3, 80, "b", "b", "you", "") }) == 0, "score " + s.Score);
                Meas calm = new Meas(); calm.Ok = true; calm.MaxGapMs = 0.4; Meas spiky = new Meas(); spiky.Ok = true; spiky.Over1ms = 5; spiky.MaxGapMs = 3.1;
                XItem lc = XRay.FromLatency(calm, true), ls = XRay.FromLatency(spiky, true);
                Check("x-ray: latency stalls are judged by what was measured", lc.Level == Finding.Ok && lc.Cost == 0 && ls.Level == Finding.Bad && ls.Cost == 15
                      && ls.Fact.Contains("5 times") && XRay.FromLatency(null, true) == null, ls.Fact);
                XItem silent = XRay.FromPings(new List<long> { -1, -1, -1 }, true), wifi = XRay.FromPings(new List<long> { 3, 14, 2, -1, 9, 4 }, true), wired = XRay.FromPings(new List<long> { 0, 1, 0, 0, 1 }, true);
                Check("x-ray: a router that answers no ping says nothing; loss and jitter are found", silent == null && wifi.Level >= Finding.Warn && wifi.Who == "you" && wired.Level == Finding.Ok, wifi.Fact);
                List<XItem> apps = XRay.FromApps(new Dictionary<string, double> { { "chrome", 40 }, { "discord", 30 }, { "steam", 20 }, { "spotify", 15 }, { "notepad", 2 } }, true);
                Check("x-ray: at most three background apps, at most 10 points", apps.Count == 3 && apps.Sum(a => a.Cost) <= 10 && apps[0].Title.StartsWith("Chrome"), apps.Count + " apps, " + apps.Sum(a => a.Cost) + " points");
                Finding hz = new Finding("hz", Finding.Bad, "t", "t"); hz.Action = "Set 144 Hz"; Finding ram = new Finding("ram", Finding.Warn, "t", "t");
                Check("x-ray: a PC Check finding with a fix button is fixed in the app, one without by you; fine ones are not shown",
                      XRay.FromCheck(hz).Who == "free" && XRay.FromCheck(hz).Cost == 12 && XRay.FromCheck(ram).Who == "you" && XRay.FromCheck(new Finding("x", Finding.Ok, "t", "t")) == null, null);
                List<XItem> setF = XRay.FromSettings(0, 0, true), setP = XRay.FromSettings(12, 4, false);
                Check("x-ray: settings still off cost at most 15 points, and a higher plan is offered without a cost",
                      setF.Any(i => i.Id == "settings_more" && i.Who == "plus" && i.Cost == 0) && setP[0].Cost == 4 && setP.Any(i => i.Id == "settings_more" && i.Who == "premium")
                      && XRay.FromSettings(300, 0, false)[0].Cost == 15, null);
                Check("x-ray: every finding is in words a player understands (title and fact end without a dot in the title)",
                      s.Items.All(i => i.Title.Length > 0 && i.Title.Length <= 60 && !i.Title.EndsWith(".") && i.Fact.EndsWith(".")), null);
                Check("pc check: the settings behind its Fix buttons are in this edition", Tweaks.All.Any(t => t.Id == "gpupref") && Tweaks.All.Any(t => t.Id == "power"), null);
                // the report for a help post: the codes our support answers go by, one Discord message at most, nobody named
                Hw rh = new Hw(); rh.Known = true; rh.Cpu = "Test CPU"; rh.Gpu = "Test GPU"; rh.Os = "Windows 11 Pro"; rh.RamGb = 16; rh.Hz = 60; rh.Disk = "SSD";
                string rep = XRay.Report(s, rh, "Free", 26200);
                Check("x-ray: the report has the version, the parts, the score and a code for every finding, and no offer",
                      rep.StartsWith("Believer Tweaks " + AppInfo.Version + " Free") && rep.Contains("(build 26200)") && rep.Contains("Test GPU") && rep.Contains("Setup score: " + s.Score + " of 100")
                      && rep.Contains("[hz] ") && rep.Contains("[ram] ") && rep.Contains("[latency] ") && rep.Contains("[app] ") && rep.Contains("[settings] ") && !rep.Contains("settings_more") && !rep.Contains("Not finished"), rep.Length + " characters");
                XResult big = new XResult(); for (int i = 0; i < 60; i++) big.Items.Add(new XItem("check_x" + i, Finding.Bad, 60 - i, "Finding number " + i, new string('a', 220) + ".", "you", ""));
                string repBig = XRay.Report(big, rh, "Plus", 0), repNone = XRay.Report(new XResult(), null, "Free", 0);
                Check("x-ray: a long report still fits into one Discord message, the costly findings first",
                      repBig.Length <= XRay.ReportMax && repBig.Replace("\r\n", "\n").Length > 1000 && repBig.IndexOf("[x0] ") > 0 && repBig.IndexOf("[x0] ") < repBig.IndexOf("[x1] ") && repBig.Contains(" more in PC Check")
                      && repBig.Contains("Not finished: PC setup, CPU stalls, router, background apps, settings") && repNone.Contains("Nothing to fix was found."), repBig.Length + " characters");
                // the real scan on this PC: it only reads (the app's files stay as they were), every step reports, and it ends in time
                Func<string> snap = delegate {
                    try { return string.Join("|", Directory.GetFiles(Store.Dir).OrderBy(f => f).Select(f => f + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks).ToArray()); }
                    catch { return "?"; }
                };
                string filesBefore = snap(); List<string> steps = new List<string>(); System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                XResult live = XRay.Scan(null, delegate(string st) { lock (steps) steps.Add(st); });
                sw.Stop();
                Check("x-ray: the real scan only reads, reports all five steps and ends within a minute",
                      live != null && live.Score >= 0 && live.Score <= 100 && steps.Distinct().Count() == 5 && sw.Elapsed.TotalSeconds < 60 && snap() == filesBefore
                      && live.Items.All(i => i.Fact.Length > 0 && (i.Who == "free" || i.Who == "plus" || i.Who == "premium" || i.Who == "you")),
                      steps.Count + " steps, " + sw.Elapsed.TotalSeconds.ToString("0") + " s, score " + (live == null ? -1 : live.Score) + ", " + (live == null ? 0 : live.Items.Count) + " found");
                string repLive = XRay.Report(live, null, "Free", 0);
                Check("x-ray: the report of this PC names neither the PC nor a folder nor an address", live.On >= 0 && repLive.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0
                      && !repLive.Contains("\\") && !repLive.Contains("@") && !System.Text.RegularExpressions.Regex.IsMatch(repLive, @"\d+\.\d+\.\d+\.\d+"), repLive.Length + " characters, " + live.On + " on");
            });
            Guard("plan page", delegate { PlanTest.Run(Check); });
            Guard("one app", delegate { PlanTest.OneApp(Check); });
            Guard("locked", delegate {
                // 4.0: the Free library shows the paid settings locked, read from the public catalog (names only)
                List<LockedCat> lc = new List<LockedCat>(); List<LockedItem> li = new List<LockedItem>(), lp = new List<LockedItem>();
                Locked.Parse("window.CATALOG = {\"cats\":[{\"key\":\"apps\",\"tier\":0,\"title\":\"A\"},{\"key\":\"net\",\"tier\":2,\"icon\":\"net\",\"title\":\"Network\",\"short\":\"Net\",\"sub\":\"s\"}],"
                    + "\"items\":[{\"cat\":\"apps\",\"tier\":0,\"free\":true,\"t\":\"Free one\",\"d\":\"d.\"},{\"cat\":\"net\",\"tier\":2,\"free\":false,\"rec\":true,\"t\":\"Paid one\",\"d\":\"d.\"}],"
                    + "\"pages\":[{\"tier\":1,\"note\":\"risky\",\"t\":\"On a page\",\"d\":\"d.\"},{\"tier\":0,\"t\":\"No plan\",\"d\":\"d.\"}]};", lc, li, lp);
                List<LockedCat> ec = new List<LockedCat>(); List<LockedItem> ei = new List<LockedItem>(); Locked.Parse("", ec, ei, ei);
                Check("locked: only what a paid plan adds is read from the catalog", lc.Count == 1 && lc[0].Key == "net" && lc[0].Icon == "net" && li.Count == 1
                      && li[0].Title == "Paid one" && li[0].Rec && Locked.Plan(li[0].Tier) == "Premium" && Locked.Plan(1) == "Plus" && ec.Count == 0 && ei.Count == 0
                      && lp.Count == 1 && lp[0].Title == "On a page" && lp[0].Note == "risky" && lp[0].Tier == 1, null);
                Check("locked: the public catalog is built in, and none of its locked names is a Free setting",
                      Locked.Items.Count > 100 && Locked.Cats.Count >= 5 && Locked.Items.All(i => i.Tier >= 1 && i.Title.Length > 0)
                      && !Locked.Items.Any(i => Catalog.Items.Any(t => t.Title == i.Title)), Locked.Items.Count + " items, " + Locked.Cats.Count + " categories");
                Check("locked: free and locked settings together are every setting of the full app",
                      Locked.Pages.Count == 30 - Edition.FreeTweaks.Length && !Locked.Pages.Any(i => Tweaks.All.Any(t => t.Title == i.Title)) && Tweaks.Live.Count + Catalog.Items.Count() + Locked.Items.Count + Locked.Pages.Count == 260,
                      Tweaks.Live.Count + " + " + Catalog.Items.Count() + " free, " + Locked.Items.Count + " + " + Locked.Pages.Count + " locked");
            });
            Guard("every registry setting switches on and back", delegate {
                // 4.0: the engine itself on every setting that only writes registry values, copied into the test key (the real
                // addresses are never written): switch on, check, switch off, and every value is exactly as before. Half the
                // values exist beforehand (another value of the same kind), half do not, so both ways of undoing are covered.
                string sbx = TestKey + @"\Sandbox";
                List<string> bad = new List<string>(); int n = 0, k = 0;
                foreach (Tweak real in Tweaks.Everything.Where(x => x.Regs.Count > 0 && x.Apply == null && x.Revert == null).ToList()) {
                    Tweak t = new Tweak("sbx_" + real.Id, "x", real.Title, "d", false, false);
                    foreach (RegOp r in real.Regs) t.Regs.Add(new RegOp("HKCU", sbx + "\\" + r.Hive + "\\" + r.Path, r.Name, r.Val, r.Kind));
                    List<string> before = new List<string>();
                    foreach (RegOp r in t.Regs) {
                        if ((k++ & 1) == 0) {
                            if (r.Kind == RegistryValueKind.DWord) Reg.Set(r.Hive, r.Path, r.Name, Convert.ToInt32(r.Val) ^ 1, r.Kind);
                            else if (r.Kind == RegistryValueKind.String) Reg.Set(r.Hive, r.Path, r.Name, Convert.ToString(r.Val) + "_before", r.Kind);
                        }
                        before.Add(Reg.Read(r.Hive, r.Path, r.Name));
                    }
                    try {
                        t.Enable();
                        bool on = t.IsOn() && t.Holds() == true;
                        t.Disable();
                        bool same = !t.IsOn();
                        for (int i = 0; i < t.Regs.Count; i++) if (Reg.Read(t.Regs[i].Hive, t.Regs[i].Path, t.Regs[i].Name) != before[i]) same = false;
                        if (!on || !same) bad.Add(real.Id);
                    } catch (Exception ex) { bad.Add(real.Id + " (" + ex.Message + ")"); }
                    n++;
                }
                try { Registry.CurrentUser.DeleteSubKeyTree(sbx, false); } catch { }
                Check("every registry setting switches on and back exactly (" + n + " settings, in a test key)", n >= 20 && bad.Count == 0 && Interrupted.Open().Count == 0,
                      bad.Count + " failed: " + string.Join("; ", bad.Take(8).ToArray()));
            });
            Guard("profiles", delegate {
                Hw h = new Hw(); h.Laptop = true;
                Profile bal = Profiles.Balanced(h); string err;
                Profile back = Profiles.FromJson(Profiles.ToJson(bal), out err);
                Check("profile JSON round trip", back != null && back.Name == "Balanced" && back.Ids.Count == bal.Ids.Count, err);
                Check("balanced profile skips the power plan on laptops", !bal.Ids.Contains("power"), null);
                string e1, e2, e3, e4;
                bool bad = Profiles.FromJson("{}", out e1) == null
                    && Profiles.FromJson("{\"format\":\"believertweaks-profile\",\"version\":2,\"name\":\"x\",\"tweaks\":[]}", out e2) == null
                    && Profiles.FromJson("{\"format\":\"believertweaks-profile\",\"version\":1,\"name\":\"x\",\"tweaks\":[\"evil\"]}", out e3) == null
                    && Profiles.FromJson("not json", out e4) == null;
                Check("invalid profiles are rejected", bad, null);
                Hw desk = new Hw(); Profile perf = Profiles.Performance(desk);
                Check("profiles never include retired tweaks or Memory Integrity", !perf.Ids.Contains("vbs") && perf.Ids.All(id => !Tweaks.All.First(t => t.Id == id).Hidden), null);
            });
            Guard("tweak catalog", delegate {
                RegOp flags = new RegOp("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "506", RegistryValueKind.String);
                Check("accessibility shortcuts preserve unrelated flags", Tweak.Desired(flags, "135").Equals("131") && Tweak.Desired(flags, "131").Equals("131"), null);
                Check("every tweak id is unique", Tweaks.All.Select(t => t.Id).Distinct().Count() == Tweaks.All.Count, null);
                {
                    List<CoreInfo> hy = new List<CoreInfo>(); for (int i = 0; i < 8; i++) hy.Add(new CoreInfo { Mask = 3UL << (2 * i), Eff = 1 }); for (int i = 0; i < 16; i++) hy.Add(new CoreInfo { Mask = 1UL << (16 + i), Eff = 0 });
                    CpuSplit sh = CpuSplit.Plan(hy, null);
                    Check("cores: a hybrid CPU keeps the P-cores for the game, background apps go to the E-cores", sh.Kind == "hybrid" && sh.Game == 0xFFFFUL && sh.Background == 0xFFFF0000UL && sh.Text.Contains("8 P-cores and 16 E-cores"), sh.Text);
                    List<CoreInfo> same = new List<CoreInfo>(); for (int i = 0; i < 16; i++) same.Add(new CoreInfo { Mask = 3UL << (2 * i), Eff = 0 });
                    CpuSplit sx = CpuSplit.Plan(same, new List<L3Info> { new L3Info { Mask = 0xFFFF0000UL, Size = 32L << 20 }, new L3Info { Mask = 0xFFFFUL, Size = 96L << 20 } });
                    Check("cores: on an X3D CPU the game keeps the 3D V-Cache die", sx.Kind == "x3d" && sx.Game == 0xFFFFUL && sx.Background == 0xFFFF0000UL, sx.Text);
                    CpuSplit sc = CpuSplit.Plan(same, new List<L3Info> { new L3Info { Mask = 0xFFFF0000UL, Size = 32L << 20 }, new L3Info { Mask = 0xFFFFUL, Size = 32L << 20 } });
                    CpuSplit su = CpuSplit.Plan(same.Take(6).ToList(), new List<L3Info> { new L3Info { Mask = 0xFFFUL, Size = 16L << 20 } });
                    Check("cores: two equal dies keep the first; one kind of core moves nothing", sc.Kind == "ccd" && sc.Game == 0xFFFFUL && su.Kind == "uniform" && !su.Useful && !CpuSplit.Plan(null, null).Useful, su.Text);
                    CpuSplit me = CpuSplit.Get();
                    Check("cores: this PC's layout is read", me.Kind != "unknown" && (!me.Useful || (me.Game & me.Background) == 0), me.Kind + ": " + me.Text);
                }
            });
            Guard("undo", delegate {
                string f = Path.Combine(tmp, "atomic.txt"); Store.Save(f, new Dictionary<string, string> { { "a", "1" } }); Store.Save(f, new Dictionary<string, string> { { "a", "2" }, { "b", "x\ty" } });
                Dictionary<string, string> l = Store.Load(f);
                Check("storage: saved in one step, the version before is kept", l["a"] == "2" && l["b"] == "x\ty" && File.Exists(f + ".bak") && Store.Load(f + ".bak")["a"] == "1" && !File.Exists(f + ".new"), null);
                string keepB = Store.BackupFile; Store.BackupFile = f; File.Delete(f);
                bool fromBak = Store.Load(f).ContainsKey("a"); Store.BackupFile = keepB;
                Check("storage: lost originals come back from the copy", fromBak, null);
                Dictionary<string, string> b = new Dictionary<string, string>();
                Func<string, string, string> enc = delegate(string kind, string v) { return "1\t" + kind + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(v)); };
                b[@"HKCU|Software\T|Num"] = enc("DWord", "-1"); b[@"HKLM|SOFTWARE\T|Text"] = enc("String", "C:\\a \"b\""); b[@"HKCU|Software\T|Gone"] = "0\t\t"; b["power"] = "guid";
                int n, o; string rg = Rescue.RegFile(b, out n, out o);
                Check("rescue file: numbers, text, deleted values, and what it can't hold", n == 3 && o == 1 && rg.StartsWith("Windows Registry Editor Version 5.00\r\n") && rg.Contains("[HKEY_CURRENT_USER\\Software\\T]") && rg.Contains("\"Num\"=dword:ffffffff") && rg.Contains("\"Text\"=\"C:\\\\a \\\"b\\\"\"") && rg.Contains("\"Gone\"=-"), rg);
                Func<string, string, string, JournalEntry> je = delegate(string t, string id, string st) { JournalEntry e = new JournalEntry(); e.Time = "2026-01-01 " + t; e.Tweak = id; e.State = st; return e; };
                List<string> lb = Rescue.LastBatch(new List<JournalEntry> { je("10:00:00", "old", "ok"), je("12:00:00", "a", "ok"), je("12:10:00", "off", "ok"), je("12:12:00", "b", "ok"), je("12:13:00", "b", "ok") }, delegate(string id) { return id != "off"; });
                Check("legacy undo offers one setting", lb.SequenceEqual(new string[] { "b" }), string.Join(",", lb.ToArray()));
                var ops = new List<JournalEntry> { je("12:00:00", "a", "ok"), je("12:00:00", "b", "ok"), je("12:00:00", "c", "ok"), je("12:00:00", "a", "ok") };
                ops[0].Operation = "first"; ops[1].Operation = ops[2].Operation = "second"; ops[3].Operation = "repair";
                Check("undo selects the last profile only", Rescue.LastBatch(ops, x => true).SequenceEqual(new string[] { "c", "b" }), null);
                // Roadmap 03: two profiles on real values (the test key). Undoing the second keeps the first and what was on before it.
                Tweak p0 = new Tweak("selftest_p0", "x", "t", "d", false, false).Dw("HKCU", TestKey, "P0", 1);
                Tweak p1 = new Tweak("selftest_p1", "x", "t", "d", false, false).Dw("HKCU", TestKey, "P1", 1);
                Tweak p2 = new Tweak("selftest_p2", "x", "t", "d", false, false).Dw("HKCU", TestKey, "P2", 1);
                Tweak[] ps = { p0, p1, p2 };
                Func<string, bool> onNow = delegate(string id) { return Store.Load(Store.StateFile).ContainsKey(id); };
                Reg.Set("HKCU", TestKey, "P2", 5, RegistryValueKind.DWord);
                p0.Enable();                                           // switched on by itself, before both profiles
                string first = Guid.NewGuid().ToString("N"), second = Guid.NewGuid().ToString("N");
                p1.Enable(first);
                Reg.Set("HKCU", TestKey, "P0", 0, RegistryValueKind.DWord);  // p0 was reset by Windows: the second profile repairs it
                p0.Enable(second); p2.Enable(second);
                List<string> undo2 = Rescue.LastBatch(Journal.All(), onNow);
                foreach (string id in undo2) ps.First(t => t.Id == id).Disable();
                Check("undo of the second profile keeps the first one and what was on before", undo2.SequenceEqual(new string[] { "selftest_p2" })
                    && p0.IsOn() && p1.IsOn() && !p2.IsOn() && Reg.Read("HKCU", TestKey, "P0") == "1" && Reg.Read("HKCU", TestKey, "P1") == "1" && Reg.Read("HKCU", TestKey, "P2") == "5",
                    string.Join(",", undo2.ToArray()));
                List<string> undo1 = Rescue.LastBatch(Journal.All(), onNow);
                Check("the undo after that is the first profile", undo1.SequenceEqual(new string[] { "selftest_p1" }), string.Join(",", undo1.ToArray()));
                // Checking never rewrites the journal: two checks in a row see the same drift until the value is fixed.
                string jf = Path.Combine(Store.Dir, "journal.log"), jBefore = File.ReadAllText(jf);
                Func<int> drift = delegate { int n2; return MainForm.CountDrift(Journal.All().Where(e => e.Tweak.StartsWith("selftest_p")).ToList(), Reg.Read, out n2); };
                Reg.Set("HKCU", TestKey, "P1", 3, RegistryValueKind.DWord);
                int d1 = drift(), d2 = drift(); bool untouched = File.ReadAllText(jf) == jBefore;
                Reg.Set("HKCU", TestKey, "P1", 1, RegistryValueKind.DWord); int d3 = drift();
                Check("two checks in a row see one drift until it is fixed", d1 == 1 && d2 == 1 && untouched && d3 == 0, d1 + ", " + d2 + ", " + d3);
                p0.Disable(); p1.Disable();
                Check("both profiles undone: the values from before are back", Reg.Read("HKCU", TestKey, "P0") == null && Reg.Read("HKCU", TestKey, "P1") == null && Reg.Read("HKCU", TestKey, "P2") == "5" && !ps.Any(t => t.IsOn()), null);
                // A journal line from before 3.3 (7 fields, no operation) still reads.
                File.AppendAllText(jf, "legacyid\t2026-01-01 10:00:00\tselftest_old\tHKCU|x|z\t<absent>\t1\tok\r\n");
                JournalEntry old = Journal.All().Last();
                Check("an old journal without operations is read", old.Id == "legacyid" && old.Tweak == "selftest_old" && old.Operation == "" && old.State == "ok" && old.New == "1", null);
                Tweak u = new Tweak("selftest_u", "x", "t", "d", false, false).Dw("HKCU", TestKey, "U", 1); u.Enable();
                bool saved = Rescue.Unsaved(new[] { u }).Count == 0; u.Disable();
                Check("undo: a switched-on tweak has its original saved", saved, null);
                Reg.Set("HKCU", TestKey + @"\Sub", "x", 1, RegistryValueKind.DWord); Reg.DropIfEmpty("HKCU", TestKey + @"\Sub"); bool kept = Reg.Read("HKCU", TestKey + @"\Sub", "x") == "1";
                using (RegistryKey rk = Reg.Base("HKCU")) using (RegistryKey k = rk.OpenSubKey(TestKey + @"\Sub", true)) k.DeleteValue("x");
                Reg.DropIfEmpty("HKCU", TestKey + @"\Sub"); bool gone; using (RegistryKey rk = Reg.Base("HKCU")) using (RegistryKey k = rk.OpenSubKey(TestKey + @"\Sub")) gone = k == null;
                Check("registry: only an empty key is removed", kept && gone, null);
                Check("power plan: two-die X3D CPUs stay on Balanced, others don't care", Sys.TwoDieX3D("AMD Ryzen 9 7950X3D 16-Core Processor") && Sys.TwoDieX3D("AMD Ryzen 9 9900X3D 12-Core Processor") && Sys.TwoDieX3D("AMD Ryzen 9 7945HX3D 16-Core Processor") && Sys.TwoDieX3D("AMD Ryzen 9 9955HX3D 16-Core Processor") && !Sys.TwoDieX3D("AMD Ryzen 9 9955HX 16-Core Processor") && !Sys.TwoDieX3D("AMD Ryzen 7 7800X3D 8-Core Processor") && !Sys.TwoDieX3D("AMD Ryzen 5 8400F 6-Core Processor") && !Sys.TwoDieX3D(null), null);
            });
            Guard("verdict", delegate {
                string profile = MainForm.BenchProfile(new string[] { "a", "b" });
                Check("benchmark identifies settings, independent of order", profile == MainForm.BenchProfile(new string[] { "b", "a" })
                    && profile != MainForm.BenchProfile(new string[] { "b", "c" }), "profile identity");
                Func<double, double, double, double[]> r = delegate(double tw, double fps, double low) { return new double[] { tw, fps, low }; };
                FpsVerdict up = FpsVerdict.Of(new List<double[]> { r(0, 200, 120), r(0, 202, 122), r(0, 198, 118), r(9, 220, 140), r(9, 222, 141), r(9, 219, 139) });
                FpsVerdict noise = FpsVerdict.Of(new List<double[]> { r(0, 200, 120), r(0, 215, 110), r(0, 190, 130), r(9, 206, 121), r(9, 198, 128), r(9, 214, 115) });
                FpsVerdict down = FpsVerdict.Of(new List<double[]> { r(0, 200, 120), r(0, 202, 121), r(0, 201, 119), r(9, 180, 119), r(9, 181, 121), r(9, 182, 120) });
                FpsVerdict few = FpsVerdict.Of(new List<double[]> { r(0, 200, 120), r(9, 300, 200) });
                Check("verdict: a clear gain, a clear loss and plain noise are told apart", up.Ready && up.FpsWay == 1 && up.LowWay == 1 && down.FpsWay == -1 && down.LowWay == 0 && noise.Ready && noise.FpsWay == 0 && noise.LowWay == 0, up.Title + ", " + down.Title + ", " + noise.Title);
                Check("verdict: one run on each side is not enough", !few.Ready && few.Title == "Did it help?" && FpsVerdict.Of(new List<double[]>()).Same, few.Text);
                // 3.3.3: the report shows the spread between runs, and the "before" side alone while the "after" runs are missing
                FpsVerdict half = FpsVerdict.Of(new List<double[]> { new double[] { 0, 200, 120, 80 }, new double[] { 0, 204, 124, 84 } });
                Check("report: spread between runs and the before side alone", Math.Abs(up.FpsSd0 - 2) < 0.01 && up.FpsSpread >= up.FpsSd0 && !up.HasTiny
                    && half.Same && half.Before == 2 && Math.Abs(half.Fps0 - 202) < 0.01 && half.HasTiny && Math.Abs(half.Tiny0 - 82) < 0.01, up.FpsSd0 + ", " + half.Fps0 + ", " + half.Tiny0);
            });
            Guard("games of the benchmark", delegate {
                List<PlayGame> three = PlayGame.Choices(new[] { PlayGame.From("RallySeason", "Rally Season") }, null, false), more = PlayGame.Choices(new[] { PlayGame.From("RallySeason", "Rally, Season"), PlayGame.From("CS2", "Counter-Strike 2") }, new[] { PlayGame.From("", ""), PlayGame.From("oldgame", "Old Game") }, true);
                Check("benchmark: Fortnite, VALORANT and Counter-Strike 2 are always there, other games come after them, none twice", string.Join(",", three.Select(g => g.Id).ToArray()) == ",valorant-win64-shipping,cs2" && string.Join("|", more.Select(g => g.Name).ToArray()) == "Fortnite|VALORANT|Counter-Strike 2|Rally  Season|Old Game", string.Join("|", more.Select(g => g.Name).ToArray()));
                Check("benchmark: the name of a game never breaks the list of runs or a file name", PlayGame.IdOf("FortniteClient-Win64-Shipping") == "" && PlayGame.IdOf("VALORANT-Win64-Shipping") == PlayGame.Valorant.Id && PlayGame.IdOf("a,b|c:d") == "a_b_c_d" && MainForm.BenchFramesFor(new string((char)65, 64), 60, "").EndsWith("AAAA_60.txt") && MainForm.BenchFramesFor(new string((char)65, 64), 60, "cs2").EndsWith("AAAA_60_cs2.txt"), PlayGame.IdOf("a,b|c:d"));
                string csv = Path.Combine(Store.Dir, "benchmark.csv"), was = File.Exists(csv) ? File.ReadAllText(csv) : null, set = MainForm.BenchProfile(new[] { "x" });
                try {
                    File.WriteAllText(csv, "2026-12-01T12:00:00,150.0,90.0,60.0,11.10,2,9000,3,60," + set + "\r\n");  // a run saved before there was a choice
                    foreach (string id in new[] { "", "cs2", "", "cs2" }) { MainForm.BenchRun b = new MainForm.BenchRun(); b.Profile = set; b.When = new DateTime(2026, 12, 2); b.Fps = id == "" ? 151 : 300; b.Low1 = 91; b.Secs = 60; b.Game = id; b.GameName = id == "" ? "Fortnite" : "Counter-Strike 2"; MainForm.BenchAdd(b); }
                    List<MainForm.BenchRun> l = MainForm.BenchLoad(), same = MainForm.Comparable(l);
                    Check("benchmark: every run keeps its game, old runs are Fortnite, and only runs of one game are compared", l.Count == 5 && l.Count(r => r.Game == "") == 3 && l[2].GameName == "Counter-Strike 2" && same.Count == 2 && same.All(r => r.Game == "cs2") && MainForm.Comparable(l.Take(4).ToList()).Count == 3, l.Count + ", " + same.Count);
                } finally { if (was == null) File.Delete(csv); else File.WriteAllText(csv, was); }
                System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess();
                Check("benchmark: sees whether the game still runs without opening it", PlayGame.StillRuns(me.ProcessName, me.Id) && !PlayGame.StillRuns(me.ProcessName, -1) && !PlayGame.StillRuns("no_such_game_12345", me.Id), null);
                int sc = XRay.Scale(); Check("report: the display scale is read", sc >= 100 && sc <= 500, sc + "%");
                List<string> scenes = three.Concat(more).Select(g => g.Scene).ToList();
                Check("benchmark: the text of every game fits under the title", scenes.All(s => TextRenderer.MeasureText(s, Theme.Small, new System.Drawing.Size(440, 0), TextFormatFlags.WordBreak).Height <= 36 + 4), scenes.OrderByDescending(s => s.Length).First());
            });
            Guard("measured tweak", delegate {
                // 3.3.3: what one tweak did on this PC, from the Benchmark history (Verdict.cs, TweakProof)
                string pA = MainForm.BenchProfile(new[] { "x" }), pB = MainForm.BenchProfile(new[] { "x", "t1" }), pC = MainForm.BenchProfile(new[] { "x", "t1", "t2", "t3" });
                string pE = MainForm.BenchProfile(new[] { "x", "y" }), pF = MainForm.BenchProfile(new[] { "x", "y", "t1" });
                Dictionary<string, HashSet<string>> ids = new Dictionary<string, HashSet<string>> {
                    { pA, new HashSet<string> { "x" } }, { pB, new HashSet<string> { "x", "t1" } }, { pC, new HashSet<string> { "x", "t1", "t2", "t3" } },
                    { pE, new HashSet<string> { "x", "y" } }, { pF, new HashSet<string> { "x", "y", "t1" } } };
                DateTime t0 = new DateTime(2026, 12, 1, 12, 0, 0); int n = 0;
                Func<string, double, double, MainForm.BenchRun> run = delegate(string p, double fps, double low) {
                    MainForm.BenchRun b = new MainForm.BenchRun(); b.Profile = p; b.When = t0.AddMinutes(n++); b.Fps = fps; b.Low1 = low; b.Low01 = low * 0.6; b.Secs = 60; return b;
                };
                List<MainForm.BenchRun> solo = new List<MainForm.BenchRun> { run(pA, 200, 120), run(pA, 202, 122), run(pA, 198, 118), run(pB, 220, 140), run(pB, 222, 141), run(pB, 219, 139) };
                TweakProof ps = MainForm.ProofOf("t1", solo, ids);
                Check("measured: a tweak switched on alone between 3 and 3 runs is proven", ps != null && ps.Others == 0 && ps.V.Ready && ps.V.FpsWay == 1 && ps.Pill == "PROVEN +10% FPS" && ps.Tint == Theme.Good && MainForm.ProofOf("x", solo, ids) == null, ps == null ? "none" : ps.Pill);
                List<MainForm.BenchRun> group = new List<MainForm.BenchRun> { run(pA, 200, 120), run(pA, 202, 122), run(pA, 198, 118), run(pC, 220, 140), run(pC, 222, 141), run(pC, 219, 139) };
                TweakProof pg = MainForm.ProofOf("t2", group, ids);
                Check("measured: switched on together with others it is the group's result", pg != null && pg.Others == 2 && pg.Pill.StartsWith("GROUP ") && pg.Text.Contains("2 other settings"), pg == null ? "none" : pg.Pill);
                List<MainForm.BenchRun> noise = new List<MainForm.BenchRun> { run(pA, 200, 120), run(pA, 215, 110), run(pA, 190, 130), run(pB, 206, 121), run(pB, 198, 128), run(pB, 214, 115) };
                List<MainForm.BenchRun> wait = new List<MainForm.BenchRun> { run(pA, 200, 120), run(pA, 202, 122), run(pA, 198, 118), run(pB, 220, 140) };
                TweakProof pn = MainForm.ProofOf("t1", noise, ids), pw = MainForm.ProofOf("t1", wait, ids);
                Check("measured: noise is no clear gain, one run after is still measuring", pn != null && pn.Pill == "NO CLEAR GAIN" && pw != null && pw.Pill == "MEASURING 1/3" && pw.Tint == Theme.Ice && pw.Text.Contains("2 more"), (pn == null ? "none" : pn.Pill) + ", " + (pw == null ? "none" : pw.Pill));
                List<MainForm.BenchRun> again = new List<MainForm.BenchRun> { run(pA, 200, 120), run(pA, 202, 122), run(pA, 198, 118), run(pB, 220, 140), run(pB, 222, 141), run(pB, 219, 139),
                    run(pE, 200, 120), run(pE, 202, 122), run(pE, 198, 118), run(pF, 201, 121), run(pF, 203, 121), run(pF, 199, 119) };
                TweakProof pl = MainForm.ProofOf("t1", again, ids);
                ids.Remove(pB); TweakProof pm = MainForm.ProofOf("t1", solo, ids);
                Check("measured: the latest off-then-on test counts; runs without saved settings give nothing", pl != null && pl.Pill == "NO CLEAR GAIN" && pl.Others == 0 && pm == null, pl == null ? "none" : pl.Pill);
                List<MainForm.BenchRun> mixed = new List<MainForm.BenchRun> { run(pA, 200, 120), run(pA, 202, 122), run(pA, 198, 118), run(pB, 320, 240), run(pB, 322, 241), run(pB, 319, 239) }; foreach (MainForm.BenchRun x in mixed.Skip(3)) x.Game = "cs2";
                ids[pB] = new HashSet<string> { "x", "t1" }; Check("measured: runs of two games are never a before and an after", MainForm.ProofOf("t1", mixed, ids) == null, null); ids.Remove(pB);
                // the badge splits the change from the word, and the bars show both sides with the change
                List<CompareRows.Row> rows = CompareRows.Of(ps.V, false), all3 = CompareRows.Of(ps.V, true), none = CompareRows.Of(FpsVerdict.Of(new List<double[]>()), true);
                Check("measured: badge and before/after bars", ps.Main == "+10% FPS" && ps.Tag == "PROVEN" && ps.Trend == 1 && pg.Tag == "WITH OTHERS" && pn.Main == "" && pn.Tag == "NO CLEAR GAIN" && pn.Trend == 0
                    && rows.Count == 3 && rows[0].HasA && rows[0].HasB && rows[0].Delta == "+10%" && rows[0].Tint == Theme.Good && all3.Count == 3 && none.Count == 3 && !none[0].HasA,
                    ps.Main + "|" + ps.Tag + "|" + rows.Count + "|" + (rows.Count > 0 ? rows[0].Delta : ""));
                // the settings of each set of runs are saved once and read back
                string pq = MainForm.BenchProfile(new[] { "q1", "q2" });
                MainForm.BenchIdsSave(pq, new[] { "q1", "q2" }); MainForm.BenchIdsSave(pq, new[] { "q1", "q2" });
                Dictionary<string, HashSet<string>> back = MainForm.BenchIdsLoad();
                Check("measured: the tweaks of each set of runs are saved once", back.ContainsKey(pq) && back[pq].SetEquals(new[] { "q1", "q2" }) && File.ReadAllLines(MainForm.BenchIdsFile).Length == 1, null);
                // the request for a review: after a week, for two weeks at most, never again once answered
            {
                DateTime t = new DateTime(2026, 3, 20);
                Check("review request: only after a week, two weeks at most, once",
                    !MainForm.ReviewDue("2026-03-14", "", "0", t) && MainForm.ReviewDue("2026-03-13", "", "0", t) && MainForm.ReviewDue("2026-01-01", "2026-03-07", "0", t)
                    && !MainForm.ReviewDue("2026-01-01", "2026-03-06", "0", t) && !MainForm.ReviewDue("2026-01-01", "", "1", t) && !MainForm.ReviewDue("", "", "0", t) && !MainForm.ReviewDue("yesterday", "", "0", t), "");
                Check("review request: only when the server takes stars from this account, never while a game runs",
                    MainForm.ReviewFits(true, false) && !MainForm.ReviewFits(true, true) && !MainForm.ReviewFits(false, false), "");
                Dictionary<string, object> only = RateWindow.Pack5(5, "  ", "Kot", true), said = RateWindow.Pack5(2, " Bad. ", " Kot ", false);
                Check("stars: without words no name and no permission is sent, words are never shared unasked",
                    only.Count == 2 && (string)only["stars"] == "5" && (string)only["text"] == "" && (string)said["text"] == "Bad." && (string)said["name"] == "Kot" && (string)said["share"] == "" && (string)RateWindow.Pack5(2, "x", "", true)["share"] == "1", "");
                using (RateWindow rw = new RateWindow("Kot", delegate(Dictionary<string, object> d) { return null; })) {
                    bool shut = !rw.Go.Enabled && rw.Go.Text == "Send"; rw.Stars.Value = 9; bool five = rw.Stars.Value == 5 && rw.Go.Enabled; rw.Words.Text = "Good"; bool post = rw.Go.Text == "Post" && rw.Quiet.Enabled; rw.Words.Text = " ";
                    Check("stars: the window has round corners, also after it grew", rw.Region != null && !rw.Region.IsVisible(1, 1) && !rw.Region.IsVisible(rw.Width - 2, rw.Height - 2) && rw.Region.IsVisible(rw.Width / 2, rw.Height - 2), "");
                    Check("stars: nothing can be sent without them, and Post is only there with words", shut && five && post && rw.Go.Text == "Send" && rw.Height < 340, shut + " " + five + " " + post + " " + rw.Height);
                }
                ApiResult link = new ApiResult { Status = 400 }; link.Json["error"] = "no_links";
                Check("stars: an answer of the server is told in plain words", RateWindow.Why(new ApiResult { Status = 200 }) == null && RateWindow.Why(link).StartsWith("Links") && RateWindow.Why(new ApiResult()).StartsWith("No connection"), "");
                Check("review request: the first day is the oldest change, or today",
                    MainForm.FirstDay(new List<JournalEntry>(), t) == "2026-03-20"
                    && MainForm.FirstDay(new List<JournalEntry> { new JournalEntry { Time = "2026-02-02 10:00:00" }, new JournalEntry { Time = "2026-01-05 09:00:00" }, new JournalEntry { Time = "x" }, new JournalEntry() }, t) == "2026-01-05", "");
                string ad = Path.Combine(Path.GetTempPath(), "bt-aim-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(ad);
                try {
                    bool noAim = AimApp.InFolder(ad) == null; File.WriteAllText(Path.Combine(ad, "BelieverAim.exe"), "x");
                    Check("Believer Aim: only an installed one is opened", noAim && AimApp.InFolder(ad) != null && AimApp.InFolder("aim") == null && AimApp.InFolder(null) == null, "");
                } finally { Directory.Delete(ad, true); }
            }
            // the Home coach explains every step it can show
                string bad = string.Join(", ", MainForm.CoachKeys.Where(k => { string w = MainForm.CoachText(k); return w == null || !w.EndsWith(".") || w.Length > 130; }).ToArray());
                Check("coach: every step says why it matters, in a short sentence", bad.Length == 0, bad);
                // 3.3.3 look: Poppins is built into the exe (it must survive the obfuscator) and the headings use it
                {   // low screens: the window fits, and the buttons of the setup never leave it
                    System.Drawing.Size lap = MainForm.Fit(new System.Drawing.Size(1240, 800), new System.Drawing.Size(1280, 672)), tiny = MainForm.Fit(new System.Drawing.Size(1240, 800), new System.Drawing.Size(1097, 569)), wide = MainForm.Fit(new System.Drawing.Size(1240, 800), new System.Drawing.Size(1920, 1032));
                    Check("window: a laptop with 1080 lines at 150% or 175% shows all of it", lap.Height == 672 && tiny.Height == 569 && tiny.Width <= 1097 && wide.Width == 1240 && wide.Height == 800, lap + ", " + tiny + ", " + wide);
                    using (LowPanel lp = new LowPanel()) {
                        lp.SetBounds(0, 0, 760, LowPanel.Full); Panel body = new Panel(), next = new Panel(); body.SetBounds(0, 0, 760, 500); next.SetBounds(580, LowPanel.Foot, 180, 44); lp.Controls.Add(body); lp.Controls.Add(next); bool same = next.Top == LowPanel.Foot && body.Top == 0 && lp.Range == 0;
                        lp.Height = LowPanel.HeightFor(568); bool low = next.Bottom <= lp.Height && lp.Range > 0; lp.Pos = 9999; bool end = body.Bottom <= next.Top && next.Bottom <= lp.Height; lp.Height = LowPanel.Full; Check("setup: on a low screen the buttons stay in sight and the rest scrolls", same && low && end && next.Top == LowPanel.Foot && body.Top == 0, same + ", " + low + ", " + end + ", " + next.Top + ", " + body.Top);
                    }
                }
                Check("look: the Poppins font is built in and every text uses it, with the line height of a text font", Fonts.Loaded == Fonts.Files.Length && Fonts.Has && Theme.Head.Name.StartsWith("Poppins") && Theme.Body.Name.StartsWith("Poppins") && Theme.Body.Height <= Math.Ceiling(Theme.Body.SizeInPoints * 96 / 72 * 1.3) + 1,
                    Fonts.Loaded + " | " + Theme.Head.Name + " | " + Theme.Body.Name);
                IconChip big = IconChip.For("BENCHMARK", Theme.Dim), risky = IconChip.For("RISKY", Theme.Bad), tag = IconChip.For("NVIDIA", Theme.Dim);
                Check("look: card chips say in words what their drawing means", big.Glyph == "bars" && big.Word == "" && !string.IsNullOrEmpty(big.AccessibleName) && risky.Word == "RISKY" && risky.Glyph == "warn" && tag.Word == "NVIDIA" && tag.Glyph == "",
                    big.Glyph + "|" + risky.Word + "|" + tag.Word);
                big.Dispose(); risky.Dispose(); tag.Dispose();
            });
            Guard("license", delegate {
                using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048)) {
                    string xml = rsa.ToXmlString(false);
                    string payload = "{\"dev\":\"d\",\"plan\":\"pro\",\"exp\":1,\"iat\":1,\"pro_until\":1,\"features\":[\"apply_tweaks\"]}";
                    byte[] pb = Encoding.UTF8.GetBytes(payload);
                    string p64 = Convert.ToBase64String(pb), s64 = Convert.ToBase64String(rsa.SignData(pb, "SHA256"));
                    Check("signed permit verifies", License.VerifyWith(xml, p64, s64), null);
                    string url = "https://example.com/download/Setup.exe";
                    string hash = new string('a', 64);
                    byte[] message = Encoding.UTF8.GetBytes("believer-update-v1\nfree\n4.0\n" + hash + "\n" + url);
                    string sig = Convert.ToBase64String(rsa.SignData(message, "SHA256"));
                    Check("signed update binds the edition, version, hash and URL",
                        Upd.VerifyUpdate("free", "4.0", hash, url, sig, xml)
                        && !Upd.VerifyUpdate("pro", "4.0", hash, url, sig, xml)
                        && !Upd.VerifyUpdate("free", "4.1", hash, url, sig, xml)
                        && !Upd.VerifyUpdate("free", "4.0", new string('b', 64), url, sig, xml)
                        && !Upd.VerifyUpdate("free", "4.0", hash, url + "?changed", sig, xml)
                        && !Upd.VerifyUpdate("free", "4.0", hash, url, "", xml), null);
                    string tam = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload.Replace("\"pro\"", "\"max\"")));
                    Check("tampered permit is rejected", !License.VerifyWith(xml, tam, s64), null);
                    // Roadmap 05: the answer of /api/version as the app reads it. Only a signed one may be installed by the app itself.
                    using (RSACryptoServiceProvider other = new RSACryptoServiceProvider(2048)) {
                        Dictionary<string, object> resp = new Dictionary<string, object> { { "latest", "4.0" }, { "sha256", hash }, { "url", url }, { "update_signature", sig } };
                        string okSha = Upd.TrustedSha(resp, "free", xml);
                        resp["update_signature"] = ""; string noSig = Upd.TrustedSha(resp, "free", xml);
                        resp["update_signature"] = Convert.ToBase64String(other.SignData(message, "SHA256")); string otherKey = Upd.TrustedSha(resp, "free", xml);
                        resp["update_signature"] = sig; resp["url"] = "https://example.net/download/Setup.exe"; string moved = Upd.TrustedSha(resp, "free", xml);
                        resp["url"] = url; resp["sha256"] = new string('c', 64); string swapped = Upd.TrustedSha(resp, "free", xml);
                        Check("update: without our server's signature the app never installs it by itself", okSha == hash && Upd.CanInstall(url, okSha)
                            && noSig == "" && otherKey == "" && moved == "" && swapped == "" && !Upd.CanInstall(url, noSig), null);
                        // 4.0 unlock in place: Free installs the full app only from an answer our server signed for the Pro edition
                        string proSig = Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes("believer-update-v1\npro\n4.0\n" + hash + "\n" + url), "SHA256"));
                        Dictionary<string, object> pr = new Dictionary<string, object> { { "latest", "4.0" }, { "sha256", hash }, { "url", url }, { "update_signature", proSig } };
                        string uu, us, uv;
                        bool proOk = Unlock.Offer(pr, xml, out uu, out us, out uv) && us == hash && uv == "4.0" && uu == url;
                        pr["update_signature"] = sig; bool freeSig = Unlock.Offer(pr, xml, out uu, out us, out uv);  // signed for Free, not Pro
                        pr["update_signature"] = proSig; pr["sha256"] = new string('d', 64); bool swappedPro = Unlock.Offer(pr, xml, out uu, out us, out uv);
                        pr["sha256"] = hash; pr["url"] = "http://example.com/download/Setup.exe"; bool plain = Unlock.Offer(pr, xml, out uu, out us, out uv);
                        Check("unlock: Free installs the full app only when our server signed it for Pro, over https", proOk && !freeSig && !swappedPro && !plain, null);
                    }
                }
                long now = 1000000;
                Check("pro while the permit and paid period are valid", License.Effective("pro", now + 100, now + 100, now - 10, now, now - 5) == "pro", null);
                Check("free after the permit expires", License.Effective("pro", now + 100, now - 1, now - 10, now, now - 5) == "free", null);
                Check("free after the paid period ends", License.Effective("pro", now - 1, now + 100, now - 10, now, now - 5) == "free", null);
                Check("clock rollback is detected", License.Effective("pro", now + 10000, now + 10000, now - 10, now, now + 7200) == "free", null);
            });
            Guard("benchmark", delegate {
                List<double> fr = new List<double>();
                for (int i = 0; i < 990; i++) fr.Add(5.0);      // 200 FPS
                for (int i = 0; i < 10; i++) fr.Add(20.0);      // 10 slow frames = 1 %
                Meas m = Lab.FromFrames(fr);
                Check("P99 excludes the slowest 10 of 1000 frames", m.P99 == 5.0, m.Summary());
                Check("benchmark statistics (avg, 1% low, stutters)", m.Ok && Math.Abs(m.Fps - 1000.0 * 1000 / 5150) < 0.01 && Math.Abs(m.Low1 - 50) < 0.01 && m.Stutters == 10, m.Summary());
                Check("too short benchmark is rejected", !Lab.FromFrames(new List<double> { 5, 5, 5 }).Ok, null);
            });
            Guard("library", delegate {
                // Static checks of the library data, plus read-only probes of this PC (nothing is changed).
                List<Tweak> lib = Catalog.Items;
                Check("library: ids are unique and differ from the main tweaks", lib.Select(t => t.Id).Distinct().Count() == lib.Count && !lib.Any(t => Tweaks.All.Any(m => m.Id == t.Id)), null);
                HashSet<string> mainKeys = new HashSet<string>(Tweaks.All.SelectMany(t => t.Regs).Select(r => (r.Hive + "|" + r.Path + "|" + r.Name).ToLowerInvariant()));
                List<string> clash = new List<string>();
                foreach (Tweak t in lib) foreach (RegOp r in t.Regs) if (mainKeys.Contains((r.Hive + "|" + r.Path + "|" + r.Name).ToLowerInvariant())) clash.Add(t.Id + ": " + r.Name);
                Check("library: never writes a value a main tweak writes", clash.Count == 0, string.Join(", ", clash.ToArray()));
                List<string> dup = lib.SelectMany(t => t.Regs.Select(r => (r.Hive + "|" + r.Path + "|" + r.Name).ToLowerInvariant())).GroupBy(k => k).Where(gr => gr.Count() > 1).Select(gr => gr.Key).ToList();
                Check("library: no two items write the same value", dup.Count == 0, string.Join(", ", dup.ToArray()));
                Check("library: every item has a known category, a tag and a description", lib.All(t => Catalog.Cat(t.Cat) != null && !string.IsNullOrEmpty(t.Tag) && t.Desc.EndsWith(".") && t.Title.Length > 0 && t.Title.Length <= 60),
                    string.Join(", ", lib.Where(t => Catalog.Cat(t.Cat) == null || string.IsNullOrEmpty(t.Tag) || !t.Desc.EndsWith(".") || t.Title.Length > 60).Select(t => t.Id).ToArray()));
                Check("library: registry paths are well formed", lib.SelectMany(t => t.Regs).All(r => (r.Hive == "HKLM" || r.Hive == "HKCU") && !r.Path.StartsWith("\\") && !r.Path.EndsWith("\\") && r.Name.Length > 0), null);
                Check("library: every item can be undone", lib.All(t => t.Regs.Count > 0 || (t.Apply != null && t.Revert != null && t.Check != null)), null);
                Check("library: nothing in it is risky or lowers security", lib.All(t => t.Risk == null && !t.Insecure), null);
                Check("library: the Free app has only Free items", lib.All(t => t.Tier == Catalog.Free) && Catalog.Cats.All(c => c.Tier == Catalog.Free), null);
                Check("library: built-in apps are never in the Recommended list", !MainForm.LibIn("best").Any(t => t.Cat == "apps") && MainForm.LibIn("best").Count > 10, null);
                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew(); int avail = 0;
                foreach (Tweak t in lib) if (t.WhyNot() == null) avail++;
                Check("library: checking the whole library on this PC takes under 15 s", sw.ElapsedMilliseconds < 15000, avail + " of " + lib.Count + " can change here, " + sw.ElapsedMilliseconds + " ms");
            });
            Guard("updates", delegate {
                Check("update check compares versions numerically", Upd.Newer("1.10.0", "1.9.2") && Upd.Newer("1.6", "1.5.9") && !Upd.Newer("1.6.0", "1.6") && !Upd.Newer("1.5.0", "1.6.0"), null);
                DateTime d0 = new DateTime(2027, 1, 5, 21, 0, 0); string seen = UpdNews.Seen("4.1.0", d0);
                Check("update page: opens once per version, again after three days", UpdNews.Offer("4.1.0", "", d0) && !UpdNews.Offer("4.1.0", seen, d0.AddDays(2)) && UpdNews.Offer("4.1.0", seen, d0.AddDays(3)) && UpdNews.Offer("4.2.0", seen, d0) && UpdNews.Offer("4.1.0", "4.1.0|x", d0) && !UpdNews.Offer("", "", d0) && !UpdNews.Offer("<b>", "", d0), seen);
                List<string> nl = UpdNews.Lines("Fixes for version 4.1 of the app. New page!  Third line.\r\n- fourth\n\n" + new string('x', 300) + "\n1\n2\n3\n4\n5");
                Check("update page: notes become short lines, eight at most", nl.Count == 8 && nl[0] == "Fixes for version 4.1 of the app." && nl[1] == "New page!" && nl[3] == "fourth" && nl[4].Length == 160 && UpdNews.Lines(null).Count == 0, string.Join(" / ", nl.ToArray()));
                Check("update page: says what is there", UpdNews.Head("4.1.0", "4.0.0", true, false, false)[0] == "Believer Tweaks 4.1.0 is here" && UpdNews.Head("4.1.0", "4.0.0", true, true, false)[1].Contains("no longer supported") && UpdNews.Head("4.0.0", "4.0.0", false, false, false)[0] == "You have the newest version" && UpdNews.Head(null, "4.0.0", false, false, false)[1] == "Not checked yet.", null);
                Check("update check ignores junk versions", !Upd.Newer("", "1.0") && !Upd.Newer("2.0<x>", "1.0") && !Upd.Newer("abc", "1.0"), null);
                {
                    string h64 = new string('a', 64);
                    Check("one-click update only for an https .exe with a SHA-256 from the server", Upd.CanInstall("https://x.com/download/Setup-2.7.0.exe", h64)
                        && !Upd.CanInstall("http://x.com/Setup.exe", h64) && !Upd.CanInstall("https://x.com/Setup.zip", h64) && !Upd.CanInstall("https://x.com/Setup.exe", "")
                        && !Upd.CanInstall("https://x.com/Setup.exe", "zz" + h64.Substring(2)) && !Upd.CanInstall("https://x.com/a%20b.exe", h64), null);
                    string uf = Path.Combine(tmp, "bt_selftest_upd.exe"); string ue;
                    File.WriteAllBytes(uf, System.Text.Encoding.ASCII.GetBytes("MZ fake installer"));
                    string good; using (FileStream fs = File.OpenRead(uf)) good = Upd.Sha256(fs);
                    FileStream held = Upd.OpenVerified(uf, good.ToUpperInvariant(), out ue);
                    bool locked = false; if (held != null) { try { File.WriteAllText(uf, "swap"); } catch (IOException) { locked = true; } held.Dispose(); }
                    FileStream bad = Upd.OpenVerified(uf, h64, out ue);
                    Check("update: the installer must match the server's SHA-256 and cannot be swapped before it runs", held != null && locked && bad == null && ue != null && !File.Exists(uf), ue);
                    try { File.Delete(uf); } catch { }
                    // installers left in the temp folder: only old folders with our exact name, and only our own files in them
                    string ct = Path.Combine(tmp, "temp"), g32 = "BelieverTweaks-update-" + new string('a', 31), setup = "BelieverTweaks-Pro-Setup-9.9.9.exe"; DateTime later = DateTime.UtcNow.AddMinutes(11);
                    foreach (string d in new[] { g32 + "1", g32 + "2", g32 + "xyz", "Other-update-1" }) { Directory.CreateDirectory(Path.Combine(ct, d)); File.WriteAllText(Path.Combine(ct, d, setup), "x"); }
                    File.WriteAllText(Path.Combine(ct, g32 + "2", "mine.txt"), "keep");
                    int young = Upd.CleanOld(ct, DateTime.UtcNow), gone = Upd.CleanOld(ct, later);
                    Check("update: old installers leave the temp folder, nothing else does", young == 0 && gone == 1 && !Directory.Exists(Path.Combine(ct, g32 + "1")) && File.Exists(Path.Combine(ct, g32 + "2", "mine.txt"))
                        && File.Exists(Path.Combine(ct, g32 + "xyz", setup)) && File.Exists(Path.Combine(ct, "Other-update-1", setup)) && Upd.CleanOld(Path.Combine(tmp, "no such folder"), later) == 0, "young " + young + ", gone " + gone);
                }
                {
                    System.Security.AccessControl.DirectorySecurity ds = AdminFolder.Rules(); bool only = ds.AreAccessRulesProtected; int full = 0;
                    foreach (System.Security.AccessControl.FileSystemAccessRule ar in ds.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier))) {
                        if (ar.IdentityReference.Value == "S-1-5-32-544" || ar.IdentityReference.Value == "S-1-5-18") full++; else only = false;
                    }
                    string af = AdminFolder.Make("bt_selftest_folder_"); bool made = Directory.Exists(af), held = !AdminFolder.Elevated || Directory.GetAccessControl(af).AreAccessRulesProtected;
                    try { Directory.Delete(af); } catch { }
                    Check("update and task files: only administrators can write to their folder", only && full == 2 && made && held && !Directory.Exists(af), "rules " + full + ", made " + made + ", held " + held);
                }
                Check("only https links are opened", !MainForm.OpenUrl("http://example.com") && !MainForm.OpenUrl("file:///C:/x.exe") && !MainForm.OpenUrl("https://ex\"ample.com"), null);
                Check("free plan: valid permit only, clock not turned back", License.PermitOk(2000, 1000, 1500, 1500) && !License.PermitOk(1400, 1000, 1500, 1500) && !License.PermitOk(20000, 1000, 1500, 9000), null);
            });
            Guard("pc check", delegate {
                Check("PC check: 60 Hz on a 144 Hz monitor is found, 59 vs 60 Hz is not", PcCheck.HzLow(60, 144) && !PcCheck.HzLow(59, 60) && !PcCheck.HzLow(144, 144) && !PcCheck.HzLow(0, 60), null);
                Check("PC check: memory speed read from part numbers",
                    PcCheck.RatedFromPart("CMK16GX4M2B3200C16", 26) == 3200 && PcCheck.RatedFromPart("F4-3600C16D-16GVKC", 26) == 3600 && PcCheck.RatedFromPart("F5-6000J3038F16G", 34) == 6000
                    && PcCheck.RatedFromPart("KF432C16BB/8", 26) == 3200 && PcCheck.RatedFromPart("KF560C36BBE-16", 34) == 6000 && PcCheck.RatedFromPart("M378A1K43CB2-CTD", 26) == 0, null);
                Check("PC check: XMP off is a problem, XMP on is fine, laptops are only a tip",
                    PcCheck.RamVerdict(26, 2133, 2133, "CMK16GX4M2B3200C16", false).Level == Finding.Bad
                    && PcCheck.RamVerdict(26, 1600, 3200, "", false).Level == Finding.Ok      // clock reported, not MT/s: 1600 x 2 = 3200
                    && PcCheck.RamVerdict(26, 3200, 2133, "CMK16GX4M2B3200C16", false).Level == Finding.Ok
                    && PcCheck.RamVerdict(26, 2400, 2400, "", false).Level == Finding.Info
                    && PcCheck.RamVerdict(34, 4800, 4800, "CMK32GX5M2B6000C36", true).Level == Finding.Info, null);
                Check("this PC: the slot of a memory stick comes from the BIOS names, unclear names show no slots",
                    PcParts.SlotOf("BANK 1", "DIMM_A2") == 1 && PcParts.SlotOf("", "DIMM_B2") == 3 && PcParts.SlotOf("P0 CHANNEL B", "DIMM 1") == 3 && PcParts.SlotOf("P0 CHANNEL A", "DIMM 0") == 0
                    && PcParts.SlotOf("BANK 0", "Controller1-ChannelA-DIMM1") == 3 && PcParts.SlotOf("BANK 2", "ChannelB-DIMM0") == 2 && PcParts.SlotOf("BANK 0", "DIMM1") == -1 && PcParts.SlotOf(null, null) == -1
                    && string.Join("", PcParts.SlotMap(4, new List<int> { 1, 3 })) == "FalseTrueFalseTrue" && string.Join("", PcParts.SlotMap(2, new List<int> { 1, 3 })) == "TrueTrue"
                    && PcParts.SlotMap(4, new List<int> { 1, 1 }) == null && PcParts.SlotMap(4, new List<int> { -1, 3 }) == null && PcParts.SlotMap(24, new List<int> { 1 }) == null, null);
                Check("this PC: names, sizes and speeds as printed on the parts",
                    PcParts.Short("AMD Ryzen 5 8400F 6-Core Processor") == "Ryzen 5 8400F" && PcParts.Short("NVIDIA GeForce RTX 4060") == "GeForce RTX 4060" && PcParts.DriveSize(1000204886016) == "1 TB" && PcParts.DriveSize(512110190592) == "512 GB" && PcParts.DriveSize(2000398934016) == "2 TB"
                    && PcParts.Mts(34, 3000) == 3000 && PcParts.Mts(34, 2400) == 4800 && PcParts.Mts(26, 1600) == 3200 && PcParts.IsCard("NVIDIA GeForce RTX 4060") && PcParts.IsCard("AMD Radeon RX 6600") && PcParts.IsCard("Intel(R) Arc(TM) A750 Graphics")
                    && !PcParts.IsCard("Intel(R) UHD Graphics 770") && !PcParts.IsCard("AMD Radeon(TM) Graphics") && !PcParts.IsCard("Microsoft Basic Display Adapter") && !PcParts.IsCard("AMD Radeon 780M Graphics"), null);
                Check("the menu shows every page exactly once", MainForm.MenuHasAllPages(), null);
                {   // Resources: only known addresses over https, and every tool of Windows is really there
                    string[] makers = { "www.nvidia.com", "www.amd.com", "www.intel.com", "www.wagnardsoft.com", "www.monitortests.com", "www.msi.com", "www.hwinfo.com", "www.cpuid.com", "www.resplendence.com", "crystalmark.info", "learn.microsoft.com" };
                    ResItem[] all = ResPlaces.Shortcuts.Concat(ResPlaces.Downloads).Concat(ResPlaces.Guides).Concat(ResPlaces.Us).ToArray();
                    Check("resources: downloads lead only to the makers' own pages", ResPlaces.Downloads.All(r => Uri.IsWellFormedUriString(r.Target, UriKind.Absolute) && r.Target.StartsWith("https://") && makers.Contains(new Uri(r.Target).Host)), null);
                    Check("resources: guides lead to our website", ResPlaces.Guides.Length == 8 && ResPlaces.Guides.All(r => r.Target.StartsWith(ResPlaces.Site + "guides/") && r.Target.EndsWith(".html")), null);
                    Check("resources: every tool of Windows exists", ResPlaces.Shortcuts.All(ResPlaces.Exists), string.Join(", ", ResPlaces.Shortcuts.Where(r => !ResPlaces.Exists(r)).Select(r => r.Id).ToArray()));
                    Check("resources: tools start by their full path", ResPlaces.Shortcuts.Where(r => r.Target != "bios" && r.Target.IndexOf(':') < 0).All(r => System.IO.Path.IsPathRooted(ResPlaces.Start(r).FileName) && System.IO.File.Exists(ResPlaces.Start(r).FileName)), null);
                    Check("resources: every entry has a name, a line and its own id", all.All(r => r.Title.Length > 0 && r.Title.Length <= 60 && r.Sub.EndsWith(".")) && all.Select(r => r.Id).Distinct().Count() == all.Length, null);
                }
                DateTime now = new DateTime(2026, 12, 10);
                Check("PC check: missing and old graphics drivers",
                    PcCheck.DriverVerdict("Microsoft Basic Display Adapter", null, now).Level == Finding.Bad
                    && PcCheck.DriverVerdict("NVIDIA GeForce RTX 4060", new DateTime(2025, 1, 5), now).Level == Finding.Warn
                    && PcCheck.DriverVerdict("NVIDIA GeForce RTX 4060", new DateTime(2026, 11, 1), now).Level == Finding.Ok, null);
                Check("PC check: integrated and discrete graphics told apart",
                    PcCheck.Discrete("NVIDIA GeForce RTX 4060 Ti") && PcCheck.Discrete("AMD Radeon RX 7800 XT") && PcCheck.Integrated("Intel(R) UHD Graphics 770")
                    && PcCheck.Integrated("AMD Radeon(TM) Graphics") && !PcCheck.Integrated("AMD Radeon RX 6600") && !PcCheck.Discrete("Intel(R) Iris(R) Xe Graphics"), null);
                Check("PC check: monitor in the motherboard only on desktops with a graphics card",
                    PcCheck.CableInMotherboard(false, "Intel(R) UHD Graphics 770", new[] { "Intel(R) UHD Graphics 770", "NVIDIA GeForce RTX 4060" })
                    && !PcCheck.CableInMotherboard(true, "Intel(R) UHD Graphics 770", new[] { "Intel(R) UHD Graphics 770", "NVIDIA GeForce RTX 4060" })
                    && !PcCheck.CableInMotherboard(false, "NVIDIA GeForce RTX 4060", new[] { "Intel(R) UHD Graphics 770", "NVIDIA GeForce RTX 4060" })
                    && !PcCheck.CableInMotherboard(false, "Intel(R) UHD Graphics 770", new[] { "Intel(R) UHD Graphics 770" }), null);
                Check("PC check: disk space levels",
                    PcCheck.DiskVerdict("C:", 3, 500).Level == Finding.Bad && PcCheck.DiskVerdict("C:", 12, 500).Level == Finding.Warn && PcCheck.DiskVerdict("C:", 200, 500).Level == Finding.Ok, null);
                BiosWatch.Test(Check);
                DnsPick.Test(Check);
                List<Finding> live = PcCheck.Run(null);
                Check("PC check runs on this PC (read only) and finds the monitor and memory", live.Any(f => f.Id == "hz") && live.Any(f => f.Id == "ram"), string.Join(", ", live.Select(f => f.Id).ToArray()));
                foreach (Finding f in live) log.AppendLine("      " + new[] { "ok  ", "tip ", "WARN", "BAD " }[f.Level] + " " + f.Title + ": " + f.Text);
            });
            Guard("fortnite settings", delegate {
                string sample = "[/Script/FortniteGame.FortGameUserSettings]\r\nFrameRateLimit=0.000000\r\nbUseVSync=True\r\nbMotionBlur=True\r\nResolutionSizeX=1920\r\n\r\n" +
                                "[ScalabilityGroups]\r\nsg.ResolutionQuality=75.000000\r\nsg.ViewDistanceQuality=1\r\nsg.ShadowQuality=3\r\nsg.TextureQuality=3\r\n\r\n";
                string t = FnConfig.Set(sample, FnConfig.Gus, "bUseVSync", "False");
                t = FnConfig.Set(t, FnConfig.Scal, "sg.FoliageQuality", "0");
                t = FnConfig.Set(t, FnConfig.Rhi, "PreferredRHI", "dx11");
                Check("Fortnite settings: change a value, add a missing key and a missing section",
                    FnConfig.Get(t, FnConfig.Gus, "bUseVSync") == "False" && FnConfig.Get(t, FnConfig.Scal, "sg.FoliageQuality") == "0" && FnConfig.Get(t, FnConfig.Rhi, "PreferredRHI") == "dx11"
                    && FnConfig.Get(t, FnConfig.Gus, "ResolutionSizeX") == "1920" && FnConfig.Get(t, FnConfig.Gus, "sg.FoliageQuality") == null && t.Contains("\r\n") && !t.Replace("\r\n", "").Contains("\n"), null);
                Check("Fortnite settings: FPS limit follows the monitor",
                    FnConfig.CapFor(60) == 60 && FnConfig.CapFor(59) == 60 && FnConfig.CapFor(144) == 144 && FnConfig.CapFor(170) == 165 && FnConfig.CapFor(180) == 180 && FnConfig.CapFor(240) == 240 && FnConfig.CapFor(500) == 0 && FnConfig.CapFor(0) == 0, null);
                Check("Fortnite settings: preset picked by graphics card",
                    FnConfig.Recommend("NVIDIA GeForce RTX 4060 Ti", false) == "maxfps" && FnConfig.Recommend("NVIDIA GeForce RTX 4070 SUPER", false) == "balanced" && FnConfig.Recommend("NVIDIA GeForce RTX 3080", false) == "balanced"
                    && FnConfig.Recommend("NVIDIA GeForce GTX 1660 SUPER", false) == "maxfps" && FnConfig.Recommend("AMD Radeon RX 6600", false) == "maxfps" && FnConfig.Recommend("AMD Radeon RX 7800 XT", false) == "balanced"
                    && FnConfig.Recommend("AMD Radeon RX 9070 XT", false) == "balanced" && FnConfig.Recommend("AMD Radeon RX 9060 XT", false) == "maxfps" && FnConfig.Recommend("Intel(R) UHD Graphics 770", false) == "maxfps"
                    && FnConfig.Recommend("NVIDIA GeForce RTX 4080 Laptop GPU", true) == "maxfps", null);
                int z; List<string[]> d = FnConfig.Describe(FnConfig.ApplyText(sample, FnConfig.MaxFps(144), out z));
                Check("Fortnite settings: Max FPS preset reads back as Performance, 144 FPS, no V-Sync, 100%",
                    d[0][1] == "Performance" && d[1][1] == "144 FPS" && d[2][1] == "Off" && d[3][1] == "Off" && d[4][1] == "100%" && d[5][1] == "Far" && d[6][1] == "Off", string.Join(", ", d.Select(x => x[0] + "=" + x[1]).ToArray()));

                // apply and restore on a copy (UTF-16 with BOM, read-only, like a locked real file); the real game file is not touched
                string oldIni = FnConfig.IniPath, ini = Path.Combine(tmp, "GameUserSettings.ini");
                File.WriteAllText(ini, sample, new UnicodeEncoding(false, true)); File.SetAttributes(ini, FileAttributes.ReadOnly);
                byte[] orig = File.ReadAllBytes(ini);
                FnConfig.IniPath = ini;
                try {
                    if (FnConfig.Running()) { Check("Fortnite settings apply/restore (skipped: Fortnite is running)", true, null); return; }
                    int n = FnConfig.Apply(FnConfig.MaxFps(144));
                    byte[] after = File.ReadAllBytes(ini);
                    bool applied = n > 5 && FnConfig.HasBackup && after[0] == 0xFF && after[1] == 0xFE && FnConfig.Describe(FnConfig.Read())[0][1] == "Performance"
                        && (File.GetAttributes(ini) & FileAttributes.ReadOnly) != 0 && Journal.All().Any(e => e.Tweak == "fortnite" && e.State == "ok");
                    bool again = FnConfig.Apply(FnConfig.MaxFps(144)) == 0;
                    FnConfig.Restore();
                    bool back = File.ReadAllBytes(ini).SequenceEqual(orig) && !FnConfig.HasBackup && (File.GetAttributes(ini) & FileAttributes.ReadOnly) != 0;
                    Check("Fortnite settings: apply keeps encoding and read-only, journals it; restore gives back the exact file", applied && again && back, "applied " + applied + ", again " + again + ", back " + back);
                } finally { FnConfig.IniPath = oldIni; try { File.SetAttributes(ini, FileAttributes.Normal); } catch { } }
            });
            Guard("after a Fortnite update", delegate {
                DateTime day = new DateTime(2026, 12, 17, 13, 0, 0); FnFacts f = new FnFacts { Found = true, IniFound = true, Updated = day, Own = 4 }; f.Set["Rendering mode"] = "DirectX 12"; f.Set["V-Sync"] = "On"; f.Set["FPS limit"] = "-";
                string now = "", old = ""; Dictionary<string, string> b = FnUpdate.Before(f, ref now, ref old); Check("Fortnite update: the first look only remembers", b == null && now.Contains("V-Sync:On") && old == "" && FnUpdate.Judge(f, b, day).Any(l => l.Id == "settings" && l.Text.StartsWith("Remembered")), now);
                f.Set["V-Sync"] = "Off"; b = FnUpdate.Before(f, ref now, ref old); Check("Fortnite update: a change by hand between two updates is no finding", b == null && now.Contains("V-Sync:Off"), now + " / " + old);
                f.Updated = day.AddDays(9); f.Set["V-Sync"] = "On"; f.Set["Rendering mode"] = "Performance"; b = FnUpdate.Before(f, ref now, ref old); FnUpdate.Before(f, ref now, ref old);
                List<FnLine> r = FnUpdate.Judge(f, b, f.Updated.AddDays(1)); FnLine set = r.First(l => l.Id == "settings");
                Check("Fortnite update: names what is different from before", set.Level == Finding.Warn && set.Text == "Rendering mode was DirectX 12, is Performance; V-Sync was Off, is On", set.Text);
                Check("Fortnite update: fresh = play first; no cache advice in Performance mode", r[0].Level == Finding.Info && r[0].Title.Contains("yesterday, 26 December") && r.First(l => l.Id == "shader").Act == "", r[0].Title);
                f.Set["Rendering mode"] = "DirectX 12"; f.ReadOnly = true; f.Lost.AddRange(new[] { "A", "B", "C", "D" }); r = FnUpdate.Judge(f, b, f.Updated.AddDays(20));
                Check("Fortnite update: DirectX 12 can clear the cache, read-only and lost settings are told, old changes are not", r.First(l => l.Id == "shader").Act == "clear" && r.First(l => l.Id == "file").Act == "file" && r.First(l => l.Id == "own").Text.EndsWith("and 1 more") && r.First(l => l.Id == "settings").Level == Finding.Ok, string.Join(",", r.Select(l => l.Id + l.Level).ToArray()));
                Check("Fortnite update: every line fits its row and ends with a full stop", r.Concat(FnUpdate.Judge(f, null, f.Updated)).All(l => l.Title.Length < 60 && (l.Id == "own" || l.Text.Length < 90 && l.Text.EndsWith(".") || l.Id == "settings")), null);
                Check("Fortnite update: Home names it three days, once", FnUpdate.Due(f, "", f.Updated.AddDays(3)) && !FnUpdate.Due(f, "", f.Updated.AddDays(4)) && !FnUpdate.Due(f, f.Updated.Ticks.ToString(), f.Updated) && !FnUpdate.Due(new FnFacts(), "", day), null);
                Check("Fortnite update: without the game it says nothing", FnUpdate.Judge(new FnFacts(), null, day).Count == 0, null);
                string local = Path.Combine(tmp, @"fnup\Local"); string[] made = { @"Local\NVIDIA\DXCache", @"LocalLow\NVIDIA\PerDriverVersion\DXCache", @"Local\AMD\DxCache", @"Local\AMD\DxcCache", @"LocalLow\Intel\ShaderCache" }; foreach (string m in made) Directory.CreateDirectory(Path.Combine(tmp, "fnup", m));
                List<string> pl = FnUpdate.ShaderPlaces(local); Check("shader cache: the folders of NVIDIA, AMD and Intel are all found, nothing that is not there", pl.Count == 6 && made.All(m => pl.Contains(Path.Combine(tmp, "fnup", m))) && pl[0].EndsWith("D3DSCache"), string.Join(" ", pl.ToArray()));
                Check("shader cache: a test run deletes nothing", FnUpdate.ClearShaders(delegate { }).StartsWith("!Test run"), null);
                FnFacts live = FnUpdate.Read(); Check("Fortnite update: reads this PC", !live.Found || live.Updated.Year > 2016, null);
            });
            Guard("undo keeps every value type", delegate {
                string key = TestKey + @"\Types"; byte[] bin = { 1, 0, 255 }; string[] list = { "a b", "c" };
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key)) { k.SetValue("bin", bin, RegistryValueKind.Binary); k.SetValue("list", list, RegistryValueKind.MultiString); k.SetValue("exp", "%SystemRoot%\\x", RegistryValueKind.ExpandString); k.SetValue("big", 5000000000L, RegistryValueKind.QWord); k.SetValue("neg", -1, RegistryValueKind.DWord); }
                string[] names = { "bin", "list", "exp", "big", "neg", "none" };
                foreach (string v in names) { Reg.Save("HKCU", key, v); Reg.Set("HKCU", key, v, 7, RegistryValueKind.DWord); }
                int values, other; string reg = Rescue.RegFile(Store.Load(Store.BackupFile).Where(b => b.Key.Contains(@"\Types|")).ToDictionary(b => b.Key, b => b.Value), out values, out other);
                foreach (string v in names) Reg.Restore("HKCU", key, v);
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) {
                    object ex = k.GetValue("exp", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    Check("undo puts back binary, list, %variable%, 64-bit and missing values exactly", ((byte[])k.GetValue("bin")).SequenceEqual(bin) && ((string[])k.GetValue("list")).SequenceEqual(list) && (string)ex == "%SystemRoot%\\x"
                        && k.GetValueKind("exp") == RegistryValueKind.ExpandString && (long)k.GetValue("big") == 5000000000L && (int)k.GetValue("neg") == -1 && k.GetValue("none") == null, null);
                }
                Check("the rescue file holds every value type", values == 6 && other == 0 && reg.Contains("\"bin\"=hex:01,00,ff") && reg.Contains("\"list\"=hex(7):61,00,20,00,62,00,00,00,63,00,00,00,00,00") && reg.Contains("\"none\"=-"), values + " values, " + other + " left out");
            });
            Guard("in use here", delegate {
                Func<string, UseFact> was = InUse.Fake; List<string> gone = InUse.Known.Where(k => Tweaks.Get(k) == null).ToList(); bool strict = Edition.IsFree;
                Check("in use: every fact belongs to a setting of the app", !strict || gone.Count == 0, string.Join(", ", gone.ToArray()));
                Tweak one = new Tweak("zz_one", "x", "One", "d", false, false), two = new Tweak("zz_two", "x", "Two", "d", false, false);
                Check("in use: a test run never reads this PC", InUse.Of(Tweaks.Get("keys")) == null && InUse.Of(null) == null, null);
                try {
                    InUse.Fake = delegate(string id) { return id == "zz_two" ? new UseFact("You have it.", "It stops.") : null; };
                    string left; List<Tweak> go = InUse.Split(new List<Tweak> { one, two }, out left); string none; int all = InUse.Split(new List<Tweak> { one }, out none).Count;
                    Check("in use: many at once leaves out what this PC uses and says why", go.Count == 1 && go[0] == one && left.Contains("Two: You have it.") && !left.Contains("One:") && all == 1 && none == "", left);
                } finally { InUse.Fake = was; }
                DateTime d = new DateTime(2027, 1, 20);
                Check("in use: languages, keys, lights and clips", InUse.Languages(1) == null && InUse.Languages(2).Here == "You have 2 keyboard layouts." && InUse.Keys_(false, false, false) == null && InUse.Keys_(true, false, true).Here == "Sticky Keys and Toggle Keys are on right now." && InUse.Lights(0) == null
                    && InUse.Clips(null, false, d) == null && InUse.Clips(d.AddDays(-90), false, d) == null && InUse.Clips(new DateTime(2027, 1, 5), false, d).Here == "Your last Game Bar clip is from 5 January." && InUse.Clips(null, true, d) != null, null);
            });
            Guard("sign-in task", delegate {
                System.Xml.XmlDocument x = new System.Xml.XmlDocument(); x.LoadXml(AutoStart.TaskXml(@"D:\My & <Apps>\a.exe", @"PC\Us&er").Replace("encoding=\"UTF-16\"", "")); string inner = x.InnerText;
                Check("start with Windows: the task is valid and keeps special characters", inner.Contains(@"D:\My & <Apps>\a.exe") && inner.Contains("--tray") && inner.Contains("HighestAvailable") && inner.Contains(@"PC\Us&er"), null);
                Check("a second copy never takes the sign-in start from the installed app", SignInTask.MayTake(null) && SignInTask.MayTake(Application.ExecutablePath) && SignInTask.MayTake(@"Z:\gone\a.exe") && !SignInTask.MayTake(Path.Combine(Environment.SystemDirectory, "cmd.exe")), null);
                System.Xml.XmlDocument nx = new System.Xml.XmlDocument(); nx.LoadXml(UpdWatch.TaskXml(@"D:\My & <Apps>\a.exe", @"PC\Us&er").Replace("encoding=\"UTF-16\"", ""));
                Check("notice about new versions: the task is valid, starts late and ends by itself", nx.InnerText.Contains("--news") && nx.InnerText.Contains(@"D:\My & <Apps>\a.exe") && nx.InnerText.Contains("PT1M") && nx.InnerText.Contains("PT1H") && UpdWatch.TaskName == Edition.Name + " update notice", null);
                DateTime nd = new DateTime(2027, 1, 5); Check("notice: only for a newer version, quiet for three days after an answer", UpdWatch.Due("4.1.0", "4.0.0", "", nd) && !UpdWatch.Due("4.0.0", "4.0.0", "", nd) && !UpdWatch.Due("4.1.0", "4.0.0", UpdNews.Seen("4.1.0", nd), nd.AddDays(2)) && UpdWatch.Due("4.1.0", "4.0.0", UpdNews.Seen("4.1.0", nd), nd.AddDays(3)) && !UpdWatch.Due("x", "4.0.0", "", nd), null);
                string open = Path.Combine(tmp, "open.exe"); File.WriteAllText(open, "x");
                Check("notice: made by itself only where nobody but an administrator can change the program", UpdWatch.Safe(Path.Combine(Environment.SystemDirectory, "cmd.exe")) && !UpdWatch.Safe(open) && !UpdWatch.Safe(@"Z:\gone\a.exe"), null);
                string wasAuto = Settings.Get("autostart_exe", ""), wasNote = Settings.Get("upd_note", ""); Settings.Set("upd_note", ""); Settings.Set("autostart_exe", "x"); bool byStart = UpdWatch.On; Settings.Set("upd_note", "0"); bool offStays = !UpdWatch.On; Settings.Set("autostart_exe", ""); Settings.Set("upd_note", "1"); bool byHand = UpdWatch.On;
                Check("notice: on with the start of the app, on by hand, and off stays off", byStart && offStays && byHand, null); Settings.Set("autostart_exe", wasAuto); Settings.Set("upd_note", wasNote);
                string wasSeen = Settings.Get("upd_note_seen", ""); int went = 0; UpdateNote un = new UpdateNote("9.9.0"); System.Drawing.Rectangle wa = Screen.PrimaryScreen.WorkingArea; Check("notice: in the middle of the main screen", Math.Abs(un.Left + un.Width / 2 - wa.Left - wa.Width / 2) <= 1 && Math.Abs(un.Top + un.Height / 2 - wa.Top - wa.Height / 2) <= 1, un.Bounds.ToString()); un.Location = new System.Drawing.Point(-3000, 100); un.Go = delegate { went++; }; un.Show(); un.Update_.PerformClick(); bool shut = un.IsDisposed || !un.Visible;
                Check("notice: Update opens the app once and the window goes", went == 1 && shut && Settings.Get("upd_note_seen", "").StartsWith("9.9.0|"), went + " " + shut); Settings.Set("upd_note_seen", wasSeen);
                un = new UpdateNote("9.9.0"); un.Location = new System.Drawing.Point(-3000, 100); un.Show(); for (int i = 0; i < 59; i++) un.Tick(false); bool stays = un.Visible; un.Tick(true); for (int i = 0; i < 14; i++) un.Tick(false); stays = stays && un.Visible; un.Tick(false);
                Check("notice: goes away after a minute, waits while the mouse is on it, and asks again next time", stays && !un.Visible && Settings.Get("upd_note_seen", "") == wasSeen, null);
                Check("test runs never change sign-in tasks", SignInTask.DevRun && SignInTask.Set("BelieverTweaksSelfTest", "<x/>") != null && !SignInTask.Exists("BelieverTweaksSelfTest"), null);
            });
            Guard("undo marks", delegate {
                // The files for undo can be changed by any program of the user. A policy key of the user stands for everything only an administrator may write.
                string pol = TestKey + @"\Policies\Marks", all = TestKey + @"\Free"; Func<string, string, string> line = (kind, data) => "1\t" + kind + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(data));
                Action<string, string> plant = delegate(string k, string v) { var m = Store.Load(Store.BackupFile); m[k] = v; Store.Save(Store.BackupFile, m); };
                Func<Action, bool> doubt = delegate(Action a) { try { a(); return false; } catch (UndoDoubt) { return true; } };
                RegistryHive hive = UndoSeals.Hive; string root = UndoSeals.Root; Func<string, bool> ask = UndoSeals.Ask; Dictionary<string, string> before = Store.Load(Store.BackupFile);
                Tweak t = new Tweak("zz_marks", "x", "Made-up marks", "Test.", false, false).Dw("HKCU", pol, "Own", 1);
                try {
                    UndoSeals.Hive = RegistryHive.CurrentUser; UndoSeals.Root = TestKey + @"\Seals"; UndoSeals.Ask = null; Store.Save(Store.BackupFile, new Dictionary<string, string>());
                    plant("HKCU|" + pol + "|Old", line("DWord", "5")); plant("HKLM|SOFTWARE\\Evil|Run", line("String", "bad.exe")); Tweaks.All.Add(new Tweak("zz_marks_old", "x", "Made-up old", "Test.", false, false).Dw("HKCU", pol, "Old", 1));
                    UndoSeals.First();
                    Check("undo marks: values of an older version still go back, if the app has a setting for them", UndoSeals.Fine("HKCU|" + pol + "|Old", line("DWord", "5")) && !UndoSeals.Fine("HKCU|" + pol + "|Old", line("DWord", "6")) && !UndoSeals.Fine("HKLM|SOFTWARE\\Evil|Run", line("String", "bad.exe")), null);
                    plant("HKCU|" + pol + "|Late", line("DWord", "5")); UndoSeals.First();
                    Check("undo marks: only the first start trusts what is there", !UndoSeals.Fine("HKCU|" + pol + "|Late", line("DWord", "5")), null);

                    Reg.Set("HKCU", pol, "Own", 3, RegistryValueKind.DWord); t.Enable(); bool on = Reg.Read("HKCU", pol, "Own") == "1"; t.Disable();
                    Check("undo marks: a value the app saved goes back without a question", on && Reg.Read("HKCU", pol, "Own") == "3" && !t.IsOn(), Reg.Read("HKCU", pol, "Own"));

                    t.Enable(); plant("HKCU|" + pol + "|Own", line("DWord", "77")); bool stopped = doubt(t.Disable);
                    Check("undo marks: a changed value is not put back by itself and nothing is lost", stopped && Reg.Read("HKCU", pol, "Own") == "1" && t.IsOn() && Store.Load(Store.BackupFile).ContainsKey("HKCU|" + pol + "|Own"), Reg.Read("HKCU", pol, "Own"));
                    string said = null; int times = 0; UndoSeals.Ask = delegate(string s) { said = s; times++; return false; }; bool no = doubt(t.Disable) && Reg.Read("HKCU", pol, "Own") == "1" && times == 1;
                    UndoSeals.Ask = delegate(string s) { times++; return true; }; t.Disable();
                    Check("undo marks: the question shows address and value, No keeps it, Yes puts it back", no && times == 2 && said.Contains(pol + "\\Own: 77") && said.Contains("Made-up marks") && Reg.Read("HKCU", pol, "Own") == "77" && !t.IsOn(), said);

                    // a switch-on "cut short" that never was: files made by another program, worked off at the start without a click
                    UndoSeals.Ask = null; plant("HKCU|" + pol + "|Start", line("DWord", "9")); Interrupted.Begin("zz_never", "op1"); Journal.Add("zz_never", "HKCU|" + pol + "|Start", null, "1", "pending", "op1");
                    Interrupted.Report = null; Interrupted.Finish(); Check("undo marks: made-up files change nothing at the start", Reg.Read("HKCU", pol, "Start") == null && Interrupted.Report != null, Reg.Read("HKCU", pol, "Start")); Interrupted.End("zz_never"); Interrupted.Report = null;

                    plant("HKCU|" + all + "|A", line("DWord", "4")); Reg.Restore("HKCU", all, "A"); Check("undo marks: the user's own values need no mark", Reg.Read("HKCU", all, "A") == "4", null);
                    foreach (string k in new[] { "hyperv", "boot_nx", "dns_7" }) plant(k, "off} x"); Func<string, string> rule = k => k + UndoSeals.Fine(k, "off} x"); Check("undo marks: start options and DNS need one too", rule("hyperv") == "hypervFalse" && rule("boot_nx") == "boot_nxFalse" && rule("dns_7") == "dns_7False", null);
                    Check("undo marks: a start option is one plain word", Leftovers.BootWord("AlwaysOff") && Leftovers.BootWord("") && !Leftovers.BootWord("1 testsigning on") && !Leftovers.BootWord("1\n"), null);

                    List<string> open = UndoSeals.Rules().GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)).Cast<System.Security.AccessControl.RegistryAccessRule>().Select(r => r.IdentityReference.Value).OrderBy(x => x).ToList();
                    Check("undo marks: only administrators and Windows can write them", open.SequenceEqual(new[] { "S-1-5-18", "S-1-5-32-544" }) && UndoSeals.Rules().AreAccessRulesProtected && UndoSeals.Rules().GetOwner(typeof(System.Security.Principal.SecurityIdentifier)).Value == "S-1-5-32-544", string.Join(", ", open.ToArray()));
                    UndoSeals.Clear(); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(TestKey + @"\Seals")) Check("undo marks: nothing is left after the uninstaller", k == null, null);
                    UndoSeals.Hive = RegistryHive.LocalMachine; UndoSeals.Root = @"SOFTWARE\BelieverTweaksSelfTest"; UndoSeals.Seal("HKLM|a|b", "0\t\t");
                    using (RegistryKey m = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (RegistryKey k = m.OpenSubKey(UndoSeals.Root)) Check("undo marks: a test run keeps them in memory", k == null && UndoSeals.Fine("HKLM|a|b", "0\t\t"), null);
                } finally {
                    UndoSeals.Hive = RegistryHive.CurrentUser; UndoSeals.Root = TestKey + @"\Seals"; try { UndoSeals.Clear(); } catch { }
                    UndoSeals.Hive = hive; UndoSeals.Root = root; UndoSeals.Ask = ask; Tweaks.All.RemoveAll(x => x.Id == "zz_marks_old"); Store.Save(Store.BackupFile, before);
                    var s = Store.Load(Store.StateFile); if (s.Remove("zz_marks")) Store.Save(Store.StateFile, s);
                }
            });
            Guard("leftovers", delegate {
                Dictionary<string, string> b = Leftovers.ParseBoot("Windows Boot Loader\r\n-------------------\r\nidentifier              {current}\r\ndescription             Windows 11\r\nuseplatformclock        Yes\r\nnx                      OptIn\r\n");
                Check("leftovers: start options are read", b["useplatformclock"] == "Yes" && b["NX"] == "OptIn" && b["description"] == "Windows 11", null);
                List<Leftover> l = Leftovers.All; Check("leftovers: ids are unique and every text is complete", l.Select(x => x.Fix.Id).Distinct().Count() == l.Count && l.All(x => x.Fix.Title.Length <= 60 && x.Why.EndsWith(".")), null);
                foreach (Leftover x in l) x.Now(); Check("leftovers: looking changes nothing", !l.Any(x => x.Fix.IsOn()), null);
                List<Leftover> t = new List<Leftover>(); Leftovers.Add(t, "selftest", "Test", "Test.", "HKCU", TestKey, "Odd", 100, RegistryValueKind.DWord, v => v == "16" ? "16 of 100" : null);
                Reg.Set("HKCU", TestKey, "Odd", 16, RegistryValueKind.DWord); bool found = t[0].Now() == "16 of 100"; t[0].Fix.Enable(); string good = Reg.Read("HKCU", TestKey, "Odd"); bool clean = t[0].Now() == null; t[0].Fix.Disable();
                Check("leftovers: a repair sets the standard and undo puts the old value back", found && clean && good == "100" && Reg.Read("HKCU", TestKey, "Odd") == "16", good);
                List<Leftover> t2 = new List<Leftover>(); Leftovers.Add(t2, "selftest2", "Test", "Test.", "HKCU", TestKey, "Extra", null, RegistryValueKind.DWord, v => v == "0" ? "off" : null);
                Reg.Set("HKCU", TestKey, "Extra", 0, RegistryValueKind.DWord); t2[0].Fix.Enable(); bool gone = Reg.Read("HKCU", TestKey, "Extra") == null; t2[0].Fix.Disable();
                Check("leftovers: a value Windows does not have is removed, and undo brings it back", gone && Reg.Read("HKCU", TestKey, "Extra") == "0", null);
                Check("fixes: percentages are read from tool output", Fix.Percent("[=====   62.3%") == 62 && Fix.Percent("Verification 7% complete.") == -1 && Fix.Percent("Verification 100 %") == 100 && Fix.Percent("no") == -1, null);
                // where Fortnite is, and undo after it moved
                string fnA = Path.Combine(tmp, "FnEmpty"), fnB = Path.Combine(tmp, "FnHere"), fnX = Path.Combine(fnB, @"FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe"); Directory.CreateDirectory(fnA); Directory.CreateDirectory(Path.GetDirectoryName(fnX)); File.WriteAllText(fnX, "x");
                Check("Fortnite: the first folder that has the game counts, broken entries don't matter", Sys.FnIn(new[] { null, "", "bad|<path>", fnA, fnB, @"C:\nowhere" }) == fnX && Sys.FnIn(new[] { fnA }) == null, Sys.FnIn(new[] { fnA, fnB }));
                Check("Fortnite: the list of the older launcher is still read", Sys.FnInList("{\"InstallationList\":[{\"InstallLocation\":\"E:\\\\Other\",\"AppName\":\"Sugar\"},{\"InstallLocation\":\"D:\\\\Games\\\\Fortnite\",\"NamespaceId\":\"fn\",\"AppName\":\"Fortnite\"}]}") == @"D:\Games\Fortnite" && Sys.FnInList("{}") == null, null);
                string fnK = TestKey + @"\Fn", fn1 = @"C:\Old\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe", fn2 = @"D:\New\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe", fn3 = @"D:\Other\Game.exe";
                Reg.Set("HKCU", fnK, fn2, "~ RUNASADMIN", RegistryValueKind.String); foreach (string e in new[] { fn1, fn2, fn3 }) { Reg.Save("HKCU", fnK, e); Reg.Set("HKCU", fnK, e, "~ OURS", RegistryValueKind.String); }
                Sys.FnBack(fnK); Check("Fortnite: undo finds every saved place, also after the game moved, and no other game", Reg.Read("HKCU", fnK, fn1) == null && Reg.Read("HKCU", fnK, fn2) == "~ RUNASADMIN" && Reg.Read("HKCU", fnK, fn3) == "~ OURS", Reg.Read("HKCU", fnK, fn2)); Reg.Restore("HKCU", fnK, fn3);
            });
            // 3.3.3: Game Mode's service pause, with fake services only (no real service is queried, stopped or started)
            Guard("game mode services", delegate {
                Func<string, int> oState = GmServices.State; Func<string, bool> oDis = GmServices.Disabled; Action<string> oStop = GmServices.Stop, oStart = GmServices.Start; bool oReal = GmServices.Real;
                Dictionary<string, int> st = new Dictionary<string, int>(); HashSet<string> dis = new HashSet<string>(); List<string> calls = new List<string>();
                try {
                    GmServices.State = n => st.ContainsKey(n) ? st[n] : 0; GmServices.Disabled = n => dis.Contains(n);
                    GmServices.Stop = n => { calls.Add("stop " + n); st[n] = 1; }; GmServices.Start = n => { calls.Add("start " + n); st[n] = 4; };
                    // a test run with the real hooks does nothing at all
                    GmServices.Real = true; st["WSearch"] = 4; List<string> none = GmServices.Pause();
                    Check("game mode services: a test run never touches services", none.Count == 0 && calls.Count == 0 && !File.Exists(GmServices.FilePath), string.Join(",", calls.ToArray()));
                    GmServices.Real = false;
                    Check("game mode services: never Windows Update, Defender or downloads", GmServices.All.Length == 3 && !GmServices.All.Any(s => new[] { "wuauserv", "WinDefend", "BITS", "UsoSvc", "DoSvc", "mpssvc" }.Contains(s.Name)), null);
                    // only running, not disabled ones stop; the list is saved
                    st["WSearch"] = 4; st["SysMain"] = 1; st["DiagTrack"] = 4; dis.Add("DiagTrack");
                    List<string> p = GmServices.Pause();
                    Check("game mode services: only a running, enabled service is paused, and it is saved first", p.SequenceEqual(new[] { "WSearch" }) && calls.SequenceEqual(new[] { "stop WSearch" }) && GmServices.Saved().SequenceEqual(new[] { "WSearch" }), string.Join(",", calls.ToArray()));
                    List<string> b = GmServices.Resume();
                    Check("game mode services: after the game it starts again, and only that one", b.SequenceEqual(new[] { "WSearch" }) && calls.Last() == "start WSearch" && st["SysMain"] == 1 && !File.Exists(GmServices.FilePath), string.Join(",", calls.ToArray()));
                    // switched off or already running meanwhile: left as it is
                    calls.Clear(); GmServices.Pause(); dis.Add("WSearch"); b = GmServices.Resume();
                    Check("game mode services: a service disabled during the game stays off", b.Count == 0 && !calls.Contains("start WSearch"), string.Join(",", calls.ToArray()));
                    dis.Remove("WSearch"); st["WSearch"] = 4; calls.Clear(); GmServices.Pause(); st["WSearch"] = 4; b = GmServices.Resume();
                    Check("game mode services: one Windows started again by itself is not started twice", b.Count == 0 && calls.SequenceEqual(new[] { "stop WSearch" }), string.Join(",", calls.ToArray()));
                    // after a crash the saved list brings it back; names that are not ours are ignored
                    st["WSearch"] = 1; File.WriteAllLines(GmServices.FilePath, new[] { "WSearch", "Spooler", "wuauserv" }); calls.Clear(); b = GmServices.Resume();
                    Check("game mode services: after a crash only our services come back", b.SequenceEqual(new[] { "WSearch" }) && calls.SequenceEqual(new[] { "start WSearch" }), string.Join(",", calls.ToArray()));
                } finally { GmServices.State = oState; GmServices.Disabled = oDis; GmServices.Stop = oStop; GmServices.Start = oStart; GmServices.Real = oReal; try { File.Delete(GmServices.FilePath); } catch { } }
            });
            // 3.5 (PowerPlan.cs): the Believer power plan on a made-up PC. Every way to Windows is replaced, so no real plan is touched.
            Guard("power plan", delegate {
                Func<string> oAct = PowerPlan.Active; Func<string, bool> oEx = PowerPlan.Exists; Action<string, string> oCopy = PowerPlan.Copy, oName = PowerPlan.Name; Func<string, string, string, string> oRead = PowerPlan.Read;
                Action<string, string, string, int> oWrite = PowerPlan.Write; Action<string> oSet = PowerPlan.Activate, oDel = PowerPlan.Delete; Func<bool> oBat = PowerPlan.Battery; string oKind = Settings.Get("plan_kind", "basic");
                const string mine = "11111111-2222-3333-4444-555555555555", high = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", cpu = "54533251-82be-4824-96c1-47b60b740d00|", min = cpu + "893dee8e-2bef-41e0-89c6-b55d0929964c", max = cpu + "bc5038f7-23e0-4960-96da-33abaf5935ec", epp = cpu + "36687f9e-e3a5-4dbf-b1dc-15eb381c6863";
                Dictionary<string, Dictionary<string, string>> pc = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase); string active = mine, broken = null; int copies = 0; bool laptop = false;
                Action fresh = delegate {
                    pc.Clear(); pc[mine] = new Dictionary<string, string> { { min, "5" }, { max, "99" }, { epp, "50" } }; pc[PowerPlan.Balanced] = new Dictionary<string, string> { { min, "5" } }; pc[high] = new Dictionary<string, string> { { min, "100" } };
                    active = mine; broken = null; copies = 0; laptop = false; Dictionary<string, string> m = Store.Load(Store.BackupFile); m.Remove("power"); m.Remove("power_set"); m.Remove("power_kind"); m.Remove("power_ver"); Store.Save(Store.BackupFile, m); Settings.Set("plan_kind", "basic");
                };
                Func<string, string> saved = delegate(string k) { string v; return Store.Load(Store.BackupFile).TryGetValue(k, out v) ? v : null; };
                Func<bool> untouched = delegate { return pc[mine].Count == 3 && pc[mine][min] == "5" && pc[mine][max] == "99" && pc[mine][epp] == "50"; };
                Func<bool> clean = delegate { return active == mine && !pc.ContainsKey(PowerPlan.Ours) && saved("power") == null && saved("power_set") == null && untouched(); };
                try {
                    PowerPlan.Active = delegate { return active; }; PowerPlan.Exists = delegate(string id) { return pc.ContainsKey(id); }; PowerPlan.Battery = delegate { return laptop; }; PowerPlan.Name = delegate { };
                    PowerPlan.Copy = delegate(string from, string to) { copies++; if (broken != "copy") pc[to] = new Dictionary<string, string>(pc[from]); };
                    PowerPlan.Read = delegate(string id, string sub, string set) { string v; return pc[id].TryGetValue(sub + "|" + set, out v) ? v : null; };
                    PowerPlan.Write = delegate(string id, string sub, string set, int v) { if (broken == "write") throw new Exception("made-up failure"); pc[id][sub + "|" + set] = v.ToString(); };
                    PowerPlan.Activate = delegate(string id) { if (broken != "activate") active = id; }; PowerPlan.Delete = delegate(string id) { pc.Remove(id); };

                    fresh(); PowerPlan.On();
                    Check("power plan: a copy is used and the user's own plan is not changed", active == PowerPlan.Ours && untouched() && saved("power") == mine && saved("power_set") == PowerPlan.Ours, active);
                    Check("power plan: the copy gets the values, and a setting this PC lacks is left out", pc[PowerPlan.Ours][min] == "100" && pc[PowerPlan.Ours][max] == "100" && pc[PowerPlan.Ours][epp] == "0" && pc[PowerPlan.Ours].Count == 3, null);
                    bool held = PowerPlan.Holds(); active = PowerPlan.Balanced; bool lost = !PowerPlan.Holds(); PowerPlan.On();
                    Check("power plan: a switch by Windows is noticed and repaired without a new copy", held && lost && active == PowerPlan.Ours && copies == 1 && saved("power") == mine, "copies " + copies);
                    PowerPlan.Off(); Check("power plan: switching off brings the own plan back and deletes the copy", clean(), active);
                    foreach (string how in new[] { "copy", "write", "activate" }) { fresh(); broken = how; bool threw = false; try { PowerPlan.On(); } catch { threw = true; } Check("power plan: nothing stays behind when it fails (" + how + ")", threw && clean(), active); }
                    string epp1 = epp.Substring(0, epp.Length - 1) + "4", min1 = min.Substring(0, min.Length - 1) + "d";
                    fresh(); pc[mine][epp1] = "50"; PowerPlan.On(); Check("power plan: P-cores and E-cores both get the values", pc[PowerPlan.Ours][epp] == "0" && pc[PowerPlan.Ours][epp1] == "0" && pc[mine][epp1] == "50", null);
                    Dictionary<string, string> tm = Store.Load(Store.BackupFile); tm.Remove("power_ver"); Store.Save(Store.BackupFile, tm); pc[PowerPlan.Ours][epp1] = "50"; pc[PowerPlan.Ours][min1] = "5"; pc[PowerPlan.Ours][min] = "20"; PowerPlan.TopUp(); bool topped = pc[PowerPlan.Ours][epp1] == "0" && pc[PowerPlan.Ours][min1] == "5" && saved("power_ver") == "3";
                    pc[PowerPlan.Ours][epp1] = "50"; PowerPlan.TopUp(); Check("power plan: a copy made by 3.5.0 gets the missing values once, changes by hand stay", topped && pc[PowerPlan.Ours][epp1] == "50" && pc[mine][epp1] == "50", null);
                    fresh(); laptop = true; PowerPlan.On(); Check("power plan: a laptop keeps its own minimum processor state", pc[PowerPlan.Ours][min] == "5" && pc[PowerPlan.Ours][epp] == "0", null);
                    fresh(); active = high; Dictionary<string, string> old = Store.Load(Store.BackupFile); old["power"] = mine; old["power_set"] = high; Store.Save(Store.BackupFile, old);
                    bool oldHolds = PowerPlan.Holds(); PowerPlan.Off(); bool oldBack = active == mine && saved("power") == null && pc.ContainsKey(high);
                    active = high; Store.Save(Store.BackupFile, old); PowerPlan.On(); Check("power plan: a change made by 3.4 is still undone, and moves to the copy", oldHolds && oldBack && active == PowerPlan.Ours && saved("power") == mine && pc[PowerPlan.Ours].ContainsKey(epp), active);
                    pc.Remove(mine); PowerPlan.Off(); Check("power plan: if the own plan is gone, Windows' standard plan comes back", active == PowerPlan.Balanced && !pc.ContainsKey(PowerPlan.Ours), active);
                    fresh(); PowerPlan.On(); string op1 = saved("power_set"); bool alive = PowerPlan.WentWithCopy(op1); PowerPlan.Off(); Check("power plan: a value written into the copy is known to be gone with it", !alive && PowerPlan.WentWithCopy(PowerPlan.Ours) && !PowerPlan.WentWithCopy(mine), null);
                } finally {
                    fresh(); PowerPlan.Active = oAct; PowerPlan.Exists = oEx; PowerPlan.Copy = oCopy; PowerPlan.Name = oName; PowerPlan.Read = oRead; PowerPlan.Write = oWrite; PowerPlan.Activate = oSet; PowerPlan.Delete = oDel; PowerPlan.Battery = oBat; Settings.Set("plan_kind", oKind);
                }
            });
            Guard("network presets", delegate {
                Check("network presets: every setting exists in the app or the pack", NetPreset.All.All(p => p.Ids.Distinct().Count() == p.Ids.Length && p.Ids.All(id => OwnedSet.Find(id) != null)), string.Join(", ", NetPreset.All.SelectMany(p => p.Ids).Where(id => OwnedSet.Find(id) == null).Distinct().ToArray()));
                Func<string, Tweak> oFind = OwnedSet.Find; Dictionary<string, Tweak> fake = new Dictionary<string, Tweak>(); List<string> live = new List<string>(); string stuck = null;
                foreach (string raw in NetPreset.All.SelectMany(p => p.Ids).Distinct()) {
                    string id = raw; fake[id] = new Tweak(id, "system", id, "", false, false).With(delegate { if (id == stuck) throw new Exception("made-up failure"); live.Add(id); }, delegate { live.Remove(id); });
                }
                try {
                    OwnedSet.Find = delegate(string id) { Tweak t; return fake.TryGetValue(id, out t) ? t : null; };
                    Func<NetPreset, List<string>> use = delegate(NetPreset to) {
                        List<Tweak> on = new List<Tweak>(), off = new List<Tweak>(), skip = new List<Tweak>();
                        NetPreset.Diff(to, delegate(Tweak t) { return true; }, on, off, skip); return NetPreset.Owned.Switch(on, off, null);
                    };
                    bool plan = License.Has(Edition.IsFree ? "tweaks_basic" : "apply_tweaks"); if (!plan) return;  // without a plan nothing can be switched on: the gate has its own checks
                    fake["wifi"].Enable(); NetPreset stable = NetPreset.All[0];
                    use(stable); bool f1 = stable.Ids.All(live.Contains) && live.Count == 2; use(null); Check("network presets: off puts back only what the preset switched on", f1 && live.Count == 1 && live[0] == "wifi" && NetPreset.Owned.Ids.Count == 0, string.Join(",", live.ToArray()));
                    stuck = "delivery"; List<string> no = use(stable); Check("network presets: a setting that fails is named and not remembered", no.Count == 1 && NetPreset.Owned.Ids.Count == 0, no.Count + " errors"); stuck = null;
                } finally { foreach (Tweak t in fake.Values) { try { if (t.IsOn()) t.Disable(); } catch { } } OwnedSet.Find = oFind; Settings.Set("net_preset_on", ""); }
            });
            Guard("cleanup", delegate {
                string d = Path.Combine(tmp, "junk"); Directory.CreateDirectory(Path.Combine(d, "sub"));
                File.WriteAllText(Path.Combine(d, "a.txt"), "12345"); File.WriteAllText(Path.Combine(Path.Combine(d, "sub"), "b.txt"), "123");
                long freed = Sys.DeleteContents(d);
                string keep = Path.Combine(tmp, "keep"), j = Path.Combine(d, "link"); Directory.CreateDirectory(keep); File.WriteAllText(Path.Combine(keep, "mine.txt"), "mine");
                Sys.Run("cmd.exe", "/c mklink /J \"" + j + "\" \"" + keep + "\""); bool linked = File.Exists(Path.Combine(j, "mine.txt")); long size = Sys.DirSize(d); Sys.DeleteContents(d);
                Check("cleanup never follows a link into another folder", linked && size == 0 && File.Exists(Path.Combine(keep, "mine.txt")), "linked " + linked + ", size " + size); try { Directory.Delete(j); } catch { }
                Check("sizes read well", Sys.Mb(0).StartsWith("0 ") && Sys.Mb(82837504).StartsWith("79 ") && Sys.Mb(1503238553).EndsWith(" GB"), Sys.Mb(82837504) + ", " + Sys.Mb(1503238553));
                Check("startup: the program file is found in any launch command", StartItem.ExeOf("\"C:\\Program Files\\A\\a.exe\" --min") == "C:\\Program Files\\A\\a.exe" && StartItem.ExeOf("C:\\Program Files\\B\\b.exe -s") == "C:\\Program Files\\B\\b.exe" && StartItem.ExeOf("C:\\c.exe") == "C:\\c.exe" && StartItem.ExeOf(null) == "" && !new StartItem("HKCU", "x", "x.exe").Missing, null);
                Check("startup: no entries without a name", Sys.Startup().All(s => s.Name.Length > 0 && s.Cmd.Length > 0), null);
                Check("cleanup deletes files and counts bytes", freed == 8 && Directory.GetFileSystemEntries(d).Length == 0, "freed " + freed);
            });
        } finally {
            Store.Dir = oldDir; Store.BackupFile = oldB; Store.StateFile = oldS; Settings.ClearCache();
            try { Registry.CurrentUser.DeleteSubKeyTree(TestKey, false); } catch { }
            try { Directory.Delete(tmp, true); } catch { }
        }
        string text = "Believer Tweaks self-test: " + pass + " passed, " + fail + " failed\r\n\r\n" + log;
        try { File.WriteAllText(string.IsNullOrEmpty(Out) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BelieverTweaks_selftest.txt") : Out, text); } catch { }
        MessageBox.Show(text, "Believer Tweaks self-test", MessageBoxButtons.OK, fail == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }
}
