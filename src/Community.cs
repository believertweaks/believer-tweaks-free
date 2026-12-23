// Link to our Discord community, shown to everyone: in the top bar, on the sign-in screen and in Account.
// The server sends the invite (FN_DISCORD_INVITE) in /api/version; it is cached so the link also shows offline.
// Only Discord invite links are kept, and the link only appears once the server has one.
using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class MainForm {
    NavBtn navDiscord; Label gateDiscord;

    internal static bool IsInvite(string s) {
        return s != null && Regex.IsMatch(s, @"\Ahttps://(discord\.gg|discord\.com/invite)/[A-Za-z0-9-]{2,32}\z");
    }

    internal static string DiscordInvite { get { string s = Settings.Get("discord_invite", ""); return IsInvite(s) ? s : ""; } }

    // The value the server sent; an empty one removes the link (the server no longer has an invite).
    void SetInvite(string inv) {
        if (!IsInvite(inv)) inv = "";
        if (inv != Settings.Get("discord_invite", "")) Settings.Set("discord_invite", inv);
        ShowInvite();
    }

    void ShowInvite() {
        bool on = DiscordInvite.Length > 0;
        if (navDiscord != null) navDiscord.Visible = on;
        if (gateDiscord != null) gateDiscord.Visible = on;
    }

    void BuildDiscordNav(Control side) {
        navDiscord = new NavBtn("discord", "Join our Discord"); navDiscord.IconColor = DiscordBlue; navDiscord.Compact = true;
        navDiscord.SetBounds(WinW - SideW - 116 - 8 - 40, 11, 40, 34); navDiscord.Visible = false;
        if (navTip != null) navTip.SetToolTip(navDiscord, "Join our Discord");
        navDiscord.Click += delegate { OpenInvite(); };
        side.Controls.Add(navDiscord);
        ShowInvite();
    }

    void OpenInvite() {
        string inv = DiscordInvite;
        if (inv.Length == 0 && lastMe != null && lastMe.Ok) inv = Api.S(lastMe.Json, "discord_invite");
        if (!IsInvite(inv)) { SetStatus("The Discord link is not available yet. Try again later."); return; }
        if (OpenUrl(inv)) SetStatus("Opened our Discord in your browser.");
        else SetStatus("Could not open the browser. Open this address yourself: " + inv);
    }
}
