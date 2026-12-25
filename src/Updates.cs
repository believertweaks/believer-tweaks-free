// Update check: asks the license server (/api/version) for the newest version a few seconds after start and every 6 hours.
// Nothing is downloaded by itself: a newer version shows the page "Update" (UpdatePage.cs) and a badge. When the user presses "Update now", the
// installer is downloaded over https, its SHA-256 must equal the one the server reports, and it runs silently
// ("/S /run": it closes this app, installs over it and opens the new version). Without a hash from the server the
// download page opens in the browser instead. The app keeps working on an old version; reverting always works.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// A folder for files that this app, as administrator, starts or hands to Windows. Programs without administrator rights can write to
// the user's %TEMP%, so they could put a file next to an installer or change a task before Windows reads it. Here they can't.
static class AdminFolder {
    public static string Root { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"); } }
    public static bool Elevated { get { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator); } }
    // Only administrators and Windows itself, nothing taken over from the folder above.
    public static DirectorySecurity Rules() {
        DirectorySecurity s = new DirectorySecurity(); s.SetAccessRuleProtection(true, false);
        SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null); s.SetOwner(admins);
        foreach (SecurityIdentifier who in new[] { admins, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            s.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        return s;
    }
    // The rules are there from the moment the folder exists. Without administrator rights (a developer run) it is a plain folder in %TEMP%.
    public static string Make(string prefix) {
        string name = prefix + Guid.NewGuid().ToString("N"), dir = Path.Combine(Elevated ? Root : Path.GetTempPath(), name);
        if (Elevated) Directory.CreateDirectory(dir, Rules()); else Directory.CreateDirectory(dir);
        return dir;
    }
}

static class Upd {
    public static Version Parse(string s) {
        try { Version v = new Version((s ?? "").Trim()); return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); } catch { return null; }
    }
    // true when 'latest' is a valid version newer than 'current'
    public static bool Newer(string latest, string current) {
        Version a = Parse(latest), b = Parse(current);
        return a != null && b != null && a > b;
    }

    // One-click update only for an https link to an .exe with a well-formed SHA-256 from the server.
    public static bool CanInstall(string url, string sha) {
        Uri u;
        return !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps && u.UserInfo.Length == 0
            && Regex.IsMatch(Path.GetFileName(u.AbsolutePath), @"^[A-Za-z0-9._-]+\.exe$") && Regex.IsMatch(sha ?? "", "^[0-9a-fA-F]{64}\\z");
    }

    public static bool VerifyUpdate(string edition, string version, string sha, string url, string signature, string key) {
        string message = string.Join("\n", new string[] { "believer-update-v1", edition, version, sha, url });
        return License.VerifyWith(key, Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(message)), signature);
    }

    // The SHA-256 the app may install from by itself: only when the server signed this edition, version, hash and link.
    // Otherwise "": the update can then only be opened in the browser.
    public static string TrustedSha(Dictionary<string, object> json, string edition, string key) {
        string sha = Api.S(json, "sha256");
        if (sha == "" || !VerifyUpdate(edition, Api.S(json, "latest"), sha, Api.S(json, "url"), Api.S(json, "update_signature"), key)) return "";
        return sha;
    }

    public static string Sha256(Stream s) {
        using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
    }

    // Downloads the installer into a fresh folder that only administrators can write to. progress gets 0-100.
    public static string Download(string url, Action<int> progress) {
        string dir = AdminFolder.Make("BelieverTweaks-update-");
        string file = Path.Combine(dir, Path.GetFileName(new Uri(url).AbsolutePath));
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(url); rq.Timeout = 30000; rq.ReadWriteTimeout = 30000; rq.UserAgent = "BelieverTweaks/" + AppInfo.Version;
        rq.AllowAutoRedirect = false;
        try {
            using (HttpWebResponse rs = (HttpWebResponse)rq.GetResponse()) {
                if (rs.StatusCode != HttpStatusCode.OK || rs.ContentLength > 64L * 1024 * 1024)
                    throw new IOException("Unexpected installer response.");
                SaveDownload(rs, file, progress);
            }
        } catch { try { Directory.Delete(dir, true); } catch { } throw; }  // a failed download leaves nothing behind
        return file;
    }

    static void SaveDownload(HttpWebResponse rs, string file, Action<int> progress) {
        using (Stream src = rs.GetResponseStream())
        using (FileStream dst = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
            long total = rs.ContentLength, got = 0; byte[] buf = new byte[65536]; int n, last = -1;
            while ((n = src.Read(buf, 0, buf.Length)) > 0) {
                dst.Write(buf, 0, n); got += n;
                if (got > 64L * 1024 * 1024) throw new IOException("The download is far bigger than an installer.");
                int pc = total > 0 ? (int)(got * 100 / total) : -1;
                if (pc != last && progress != null) { last = pc; progress(pc); }
            }
        }
    }

    // The installer closes the app that downloaded it, so its folder stays: the next app removes the ones older than
    // ten minutes. Only folders with exactly our name, never a link, and in them only our own installers.
    public static int CleanOld(string temp, DateTime nowUtc) {
        int n = 0;
        try {
            foreach (string d in Directory.GetDirectories(temp, "BelieverTweaks-update-*")) {
                try {
                    DirectoryInfo i = new DirectoryInfo(d);
                    if (!Regex.IsMatch(i.Name, "^BelieverTweaks-update-[0-9a-f]{32}\\z") || (i.Attributes & FileAttributes.ReparsePoint) != 0 || nowUtc - i.LastWriteTimeUtc < TimeSpan.FromMinutes(10)) continue;
                    foreach (FileInfo f in i.GetFiles()) if (Regex.IsMatch(f.Name, @"^BelieverTweaks-[A-Za-z0-9.-]+\.exe\z")) f.Delete();
                    i.Delete(false); n++;  // with anything else inside, the folder stays
                } catch (IOException) { } catch (UnauthorizedAccessException) { }  // still in use: next time
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return n;
    }

    // Opens the file so that nobody can change or replace it (read sharing only) and checks it: an .exe with exactly
    // the expected SHA-256. The caller starts it while this stream is still open, then closes the stream.
    public static FileStream OpenVerified(string file, string sha, out string error) {
        error = null;
        FileStream fs = null;
        try {
            fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            int a = fs.ReadByte(), b = fs.ReadByte(); fs.Position = 0;
            if (a != 'M' || b != 'Z') error = "The download is not an installer.";
            else if (!string.Equals(Sha256(fs), sha, StringComparison.OrdinalIgnoreCase)) error = "The download does not match the version on our server (it may be damaged).";
        } catch (Exception ex) { error = ex.Message; }
        if (error != null) { if (fs != null) fs.Dispose(); try { File.Delete(file); } catch { } return null; }
        return fs;
    }
}

partial class MainForm {
    Label lblUpdate; System.Windows.Forms.Timer updTimer; string updLatest, updUrl, updNotes, updDiscord, updSha, updPage; bool updBusy, updOld, updInstalling;

    // The full app's installer is not public: the server gives it, as a link that works for one hour, only to an app signed in
    // with Plus or Premium. So this edition asks signed in; without a plan the answer is the download page (sign-in in the browser).
    static ApiResult AskVersion() {
        bool signed = !Edition.IsFree && Api.Access != null;
        ApiResult r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, signed);
        if (signed && r.Status == 401) r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, false);  // signed out meanwhile
        // Older servers can still offer a browser download.
        if (r.Ok && Api.S(r.Json, "sha256") != "") r.Json["sha256"] = Upd.TrustedSha(r.Json, Edition.Id, License.PublicKeyXml);
        return r;
    }

    void ScheduleUpdateCheck() {
        if (!License.Enforced) return;  // DEV build without a server: nothing to ask
        updTimer = new System.Windows.Forms.Timer(); updTimer.Interval = 8000;
        updTimer.Tick += delegate { updTimer.Interval = 6 * 3600 * 1000; CheckUpdates(false); };
        updTimer.Start();
    }

    void CheckUpdates(bool manual) {
        if (!Api.Configured) { if (manual) SetStatus("The update check needs the Believer Tweaks server. This is a developer build without one."); return; }
        if (updBusy) return; updBusy = true;
        if (manual) SetStatus("Checking for updates...");
        Bg(delegate {
            if (!SignInTask.DevRun) { Upd.CleanOld(Path.GetTempPath(), DateTime.UtcNow); Upd.CleanOld(AdminFolder.Root, DateTime.UtcNow); }
            ApiResult r = AskVersion();
            if (!r.Ok) return r.Status == 0 ? "!No connection to the server. Try again later." : "!" + Api.Explain(r);
            updLatest = Api.S(r.Json, "latest"); updUrl = Api.S(r.Json, "url"); updNotes = Api.S(r.Json, "notes"); updSha = Api.S(r.Json, "sha256");
            updPage = Api.S(r.Json, Edition.IsFree ? "free_url" : "pro_url");
            updOld = Upd.Newer(Api.S(r.Json, "min_supported"), AppInfo.Version);
            updDiscord = Api.S(r.Json, "discord");
            return null;
        }, delegate(string err) {
            updBusy = false;
            if (err != null) { if (manual) SetStatus(err.Substring(1)); return; }
            SetInvite(updDiscord);
            bool newer = Upd.Newer(updLatest, AppInfo.Version);
            lblUpdate.Visible = newer; if (newer) lblUpdate.Text = "UPDATE " + updLatest;
            UpdFound(newer);
            if (!newer) { if (manual) SetStatus("You have the latest version (" + AppInfo.Version + ")."); return; }
            if (manual || upWanted) { upWanted = false; ShowUpdate(); return; }
            SetStatus("Believer Tweaks " + updLatest + " is available. Open Update in the menu to install it."); UpdOffer(); UpdTrayNote();
        });
    }

    void InstallUpdate() {
        string url = updUrl, sha = updSha, ver = updLatest;
        updInstalling = upRun = true; upPct = 0; upErr = ""; lblUpdate.Text = "UPDATING..."; UpShow();
        SetStatus("Downloading Believer Tweaks " + ver + "...");
        Thread t = new Thread(delegate() {
            string err = null, file = null;
            try {
                // the link from the last check may be hours old (it works for one hour): a fresh one for the same version
                ApiResult r = Edition.IsFree ? null : AskVersion();
                if (!Edition.IsFree) {
                    if (r == null || !r.Ok || Api.S(r.Json, "latest") != ver ||
                        !Upd.CanInstall(Api.S(r.Json, "url"), Api.S(r.Json, "sha256")))
                        throw new IOException("Could not confirm the signed update. Check for updates again.");
                    url = Api.S(r.Json, "url"); sha = Api.S(r.Json, "sha256");
                }
                file = Upd.Download(url, delegate(int pc) {
                    if (pc >= 0) try { BeginInvoke((MethodInvoker)delegate { SetStatus("Downloading Believer Tweaks " + ver + ": " + pc + "%"); upPct = pc; UpShow(); }); } catch { }
                });
            } catch (Exception ex) { err = "The download failed: " + ex.Message; }
            try {
                BeginInvoke((MethodInvoker)delegate {
                    if (err == null) err = RunInstaller(file, sha, ver);
                    if (err == null) return;
                    updInstalling = upRun = false; lblUpdate.Text = "UPDATE " + ver; upErr = err; SetStatus(err);
                    ShowUpdate();  // says what went wrong and offers the browser
                });
            } catch { }
        });
        t.IsBackground = true; t.Start();
    }

    // Checks the downloaded installer and runs it silently; it waits for this app to close, installs, and opens the new version.
    // With "ended" this app stays open until the installer itself asks it to close (Free -> Pro: Pro is put in place first, Free is
    // removed last). An installer that stops with an error is then reported instead of leaving no app on the screen.
    string RunInstaller(string file, string sha, string ver, Action<int> ended = null) {
        string err; Process p;
        FileStream hold = Upd.OpenVerified(file, sha, out err);
        if (hold == null) return err;
        try {
            SetStatus("Installing Believer Tweaks " + ver + ". The app closes and opens again by itself.");
            ProcessStartInfo psi = new ProcessStartInfo(file, "/S /run"); psi.UseShellExecute = false; psi.WorkingDirectory = Path.GetDirectoryName(file);
            p = Process.Start(psi);
        } catch (Exception ex) { return "The installer could not start: " + ex.Message; }
        finally { hold.Dispose(); }
        if (ended != null) {
            Thread w = new Thread(delegate() {
                int code = -1; try { p.WaitForExit(); code = p.ExitCode; } catch { }
                try { BeginInvoke((MethodInvoker)delegate { ended(code); }); } catch { }  // closed meanwhile, as it should be
            });
            w.IsBackground = true; w.Start(); return null;
        }
        System.Windows.Forms.Timer quit = new System.Windows.Forms.Timer(); quit.Interval = 600;
        quit.Tick += delegate { quit.Stop(); Quit(); };  // a normal close: Game Mode and Boost-Ups put everything back first
        quit.Start();
        return null;
    }

    // The app runs as administrator; asking explorer.exe to open the link starts the browser as the normal user instead
    // of an elevated browser. Only https links are opened.
    internal static bool OpenUrl(string url) {
        if (string.IsNullOrEmpty(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || !Uri.IsWellFormedUriString(url, UriKind.Absolute) || url.IndexOf('"') >= 0) return false;
        try { Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + url + "\""); return true; }
        catch { try { Process.Start(url); return true; } catch { return false; } }
    }
}
