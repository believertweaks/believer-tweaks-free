// Two apps from one source: Believer Tweaks Free (built with /define:FREE) and Believer Tweaks Pro.
// The Free build compiles none of the Pro features: Pro-only files are wrapped in "#if !FREE", and the Pro tweaks are not in its catalog.
// Both share one data folder (%AppData%\BelieverTweaks): the change journal, the sign-in and the settings, so either app can revert.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

static class Edition {
    public static readonly bool IsFree = true;
    public const string Name = "Believer Tweaks Free", Shown = Name, Badge = "FREE", Id = "free";
    // Name is the name of the tasks in Windows since 3.1 and stays; people see Shown.
    // The only tweaks in the Free app. Everything else is Plus or Premium; Game Mode for Fortnite is in every edition.
    public static readonly string[] FreeTweaks = { "mouse", "keys", "power", "gamemode", "dvr", "bgapps", "fso", "gpupref", "winopt", "hags", "delivery", "wifi" };  // 3.5: the last two for the network preset
}

partial class MainForm {
    static string TweakIcon(Tweak t) {
        if (t.Cat != null) { CatDef cd = Catalog.Cat(t.Cat); return CatIcon(t.Title, cd != null ? cd.Icon : "system"); }
        switch (t.Id) { case "power": return "boost"; case "dvr": return "diag"; case "dns": case "delivery": return "analyzer"; case "visual": return "profiles"; case "gpupref": return "system"; case "gamemode": return "fortnite"; case "vbs": case "mitig": return "check"; case "hyperv": return "system"; case "idle": return "boost"; case "winopt": return "game"; case "hags": return "system"; case "throttle": return "boost";
            case "park": return "profiles"; case "msi": return "diag"; case "memcomp": return "memory"; case "faststart": return "startup"; case "nvpower": case "nvlatency": case "nvshader": case "nvrefresh": return "gpu"; case "ifeo": return "fortnite"; case "fso": return "game"; }
        switch (t.Group) { case "input": return "input"; case "net": return "net"; case "fn": return "fortnite"; default: return "system"; }
    }

    // Free app: its own tweaks need the free plan (signed in). Pro app: every tweak needs a Pro plan. Reverting is never locked.
    internal static bool CanApply(Tweak t) { return License.Has(Edition.IsFree ? "tweaks_basic" : "apply_tweaks") && (t.Tier < 2 || License.IsPremium); }

    // Tint of the icon tile: the quiet blue of all icons. Red only for risky tweaks.
    static Color TweakTint(Tweak t) {
        if (t.Risk != null) return Theme.Bad;
        return Theme.Ice;
    }
    // Library cards: an icon for what the setting is about, otherwise the icon of its group.
    static readonly string[,] WordIcons = {
        { "lock screen", "lock" }, { "notif", "bell" }, { "widget", "news" }, { "news", "news" }, { "copilot", "spark" }, { "recall", "spark" }, { " ai", "spark" }, { "search", "search" }, { "location", "pin" }, { "find my", "pin" },
        { "update", "refresh" }, { "sound", "sound" }, { "speech", "sound" }, { "voice", "sound" }, { "typing", "input" }, { "keyboard", "input" }, { "mouse", "input" }, { "clipboard", "tasks" }, { "history", "backups" }, { "print", "tasks" },
        { "explorer", "folder" }, { "file", "folder" }, { "folder", "folder" }, { "disk", "disk" }, { "drive", "disk" }, { "onedrive", "disk" }, { "xbox", "gamemode" }, { "game", "gamemode" }, { "camera", "eye" }, { "account", "account" },
        { "usb", "boost" }, { "wi-fi", "net" }, { "taskbar", "dock" }, { "start", "profiles" }, { "menu", "profiles" }, { "apps", "profiles" }
    };
    static string CatIcon(string title, string group) {
        string s = " " + title.ToLowerInvariant(); for (int i = 0; i < WordIcons.GetLength(0); i++) if (s.Contains(WordIcons[i, 0])) return WordIcons[i, 1];
        return group;
    }}

// Label whose text is centred vertically (one or two lines), used for card titles next to an icon.
class VLabel : Label {
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
