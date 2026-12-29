// The download links both apps use to send people to the other one.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    // The download pages of both apps come from the server (/api/version: free_url, pro_url); https only.
    void OpenAppDownload(string field, string what) {
        Bg(delegate {
            ApiResult r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, false);
            string u = r.Ok ? Api.S(r.Json, field) : "";
            return u.StartsWith("https://") ? u : "!" + (r.Status == 0 ? "No connection to the server. Try again later." : what + " is not available for download yet. Watch our Discord server.");
        }, delegate(string u) {
            if (u.StartsWith("!")) { SetStatus(u.Substring(1)); return; }
            if (!OpenUrl(u)) SetStatus("Could not open the browser. Open this address yourself: " + u);
        });
    }
    // The full app is only for Plus and Premium: a one-time link (15 minutes) opens its download already signed in; the server
    // sends the installer when this account has a plan, and otherwise shows the plans. Not signed in: the page asks for it.
    void OpenProDownload() {
        if (Api.Access == null) { OpenAppDownload("pro_url", "The full app"); return; }
        Bg(delegate {
            ApiResult r = Api.Call("POST", "/api/billing/link", Body("kind", "download"), true);
            string u = r.Ok ? Api.S(r.Json, "url") : "";
            return u.StartsWith(Api.Base + "/download/pro?") ? u : "";
        }, delegate(string u) {
            if (u.Length == 0) { OpenAppDownload("pro_url", "The full app"); return; }
            if (OpenUrl(u)) SetStatus("The download opens in your browser. It starts when this account has Plus or Premium.");
            else SetStatus("Could not open the browser. Open this address yourself: " + u);
        });
    }
    void OpenFreeDownload() { OpenAppDownload("free_url", "Believer Tweaks Free"); }
}
