// Free app only. 4.0: unlock in place. After paying, the full app installs itself over this one from inside the app, without
// a download in the browser. The server gives this signed-in account a link that works for one hour and signs the edition
// ("pro"), the version, the SHA-256 and the link with the release key: the same check as an automatic update (Updates.cs).
// The installer is held open while it is checked, runs silently, removes Free and opens Pro. Changes, journal, backups and the
// sign-in stay: both apps use the same %APPDATA%\BelieverTweaks folder. While the checkout is open in the browser, the app
// looks for the new plan every 30 seconds for 20 minutes and then offers the install.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;

static class Unlock {
    // The full app's installer may be installed by this app only when our server signed it for the Pro edition.
    public static bool Offer(Dictionary<string, object> json, string key, out string url, out string sha, out string ver) {
        url = Api.S(json, "url"); ver = Api.S(json, "latest");
        sha = Upd.TrustedSha(json, "pro", key);
        return sha != "" && Upd.CanInstall(url, sha) && Upd.Parse(ver) != null;
    }
}

partial class MainForm {
    System.Windows.Forms.Timer unlockPoll; DateTime unlockUntil; bool unlockBusy, unlockAsked;

    // A locked card, X-Ray row or chip: the Pro page; with a plan already on this account, the install right away.
    void OpenUnlock(string plan) {
        GoTo(Array.IndexOf(navKeys, "pro"));
        if (License.Has("apply_tweaks")) { UnlockNow(); return; }
        SetStatus("This is in " + plan + ". Press Get " + plan + ": after paying, the full app installs right here.");
    }

    // Get Plus, Get Premium: the plans in the browser, then this app waits for the plan to arrive.
    void BuyAndWait(string kind) {
        OpenBillingPage(kind, "Finish the payment in the browser. This app looks for the new plan by itself and then offers the install.");
        if (!Api.Configured || (Api.Access == null && Api.Refresh == null)) return;  // signed out: the page asks for Discord first
        unlockUntil = DateTime.UtcNow.AddMinutes(20); unlockAsked = false;
        if (unlockPoll == null) {
            unlockPoll = new System.Windows.Forms.Timer(); unlockPoll.Interval = 30000;
            unlockPoll.Tick += delegate { UnlockPollTick(); };
        }
        unlockPoll.Stop(); unlockPoll.Start();
    }

    void UnlockPollTick() {
        if (DateTime.UtcNow > unlockUntil) { unlockPoll.Stop(); return; }
        if (unlockBusy || updInstalling) return;
        unlockBusy = true;
        Bg(delegate { try { return License.Sync(); } catch { return null; } }, delegate(string ignored) {
            unlockBusy = false;
            if (!License.Has("apply_tweaks") || unlockAsked) return;
            unlockPoll.Stop(); unlockAsked = true;
            UpdateEdition(); RefreshAccountView(); RefreshToggles();
            UnlockNow();
        });
    }

    // "I paid: install here": checks the plan, asks the server for the signed installer, then asks before installing.
    void UnlockNow() {
        if (NeedServer()) return;
        if (updInstalling || unlockBusy) { SetStatus("Believer Tweaks Pro is already on its way. Wait a moment."); return; }
        if (Api.Access == null && Api.Refresh == null) {
            GoTo(Array.IndexOf(navKeys, "account")); SetStatus("Sign in with the Discord account that has your plan first."); return;
        }
        unlockBusy = true; SetStatus("Checking your plan...");
        string url = null, sha = null, ver = null;
        Bg(delegate {
            try { License.Sync(); } catch { }  // a plan bought a minute ago
            if (!License.Has("apply_tweaks")) return "!This Discord account has no Plus or Premium plan yet. If you just paid, wait a minute and press the button again.";
            ApiResult r = Api.Call("GET", "/api/version?app=pro", null, true);
            if (!r.Ok) return "!" + (r.Status == 0 ? "No connection to the server. Try again later." : Api.Explain(r));
            if (!Unlock.Offer(r.Json, License.PublicKeyXml, out url, out sha, out ver))
                return "!The server sent no signed installer, so nothing was installed. Try again in a minute, or use \"Download in the browser\".";
            return null;
        }, delegate(string err) {
            unlockBusy = false;
            UpdateEdition(); RefreshAccountView();
            if (err != null) { SetStatus(err.Substring(1)); return; }
            string text = "Your plan is active. Install Believer Tweaks Pro " + ver + " now?\r\n\r\n" +
                          "The app downloads the full app, checks that our server signed it, installs it in place of Free and opens it (about a minute). " +
                          "Your changes, backups, settings and sign-in stay.";
            if (Msg.Show(this, text, "Believer Tweaks Pro", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) {
                SetStatus("Your plan is active. Press \"I paid: install Pro here\" on the Get Pro page when you are ready."); return;
            }
            UnlockInstall(url, sha, ver);
        });
    }

    void UnlockInstall(string url, string sha, string ver) {
        updInstalling = true; SetStatus("Downloading Believer Tweaks Pro " + ver + "...");
        Thread t = new Thread(delegate() {
            string err = null, file = null;
            try {
                file = Upd.Download(url, delegate(int pc) {
                    if (pc >= 0) try { BeginInvoke((MethodInvoker)delegate { SetStatus("Downloading Believer Tweaks Pro " + ver + ": " + pc + "%"); }); } catch { }
                });
            } catch (Exception ex) { err = "The download failed: " + ex.Message; }
            try {
                BeginInvoke((MethodInvoker)delegate {
                    // checked while held open, then /S /run. This app stays until the installer, with Pro in place, asks it to close.
                    if (err == null) err = RunInstaller(file, sha, "Pro " + ver, delegate(int code) {
                        if (code == 0) { Quit(); return; }  // Pro is in, but this copy is not the installed one, so nobody asked it to close
                        UnlockFailed("Believer Tweaks Pro could not be installed (code " + code + ").", "Believer Tweaks Free is still here and works as before.", file);
                    });
                    if (err != null) UnlockFailed(err, "Nothing was changed.", file);
                });
            } catch { }
        });
        t.IsBackground = true; t.Start();
    }

    void UnlockFailed(string err, string calm, string file) {
        updInstalling = false;
        if (file != null) { try { Directory.Delete(Path.GetDirectoryName(file), true); } catch { } }
        SetStatus(err);
        if (Msg.Show(this, err + "\r\n\r\n" + calm + " Download Believer Tweaks Pro in the browser instead?", "Believer Tweaks Pro", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            OpenProDownload();
    }
}
