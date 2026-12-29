// The games the Benchmark can measure: Fortnite, VALORANT and Counter-Strike 2 in every edition, with Plus and Premium also the
// games of the Games page. A run belongs to one game, and runs of two games are never compared with each other.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

class PlayGame {
    // Id marks the saved runs. It is empty for Fortnite, like in the runs from before there was a choice.
    public string Id = "", Name = "", Proc = "", Scene = "";
    public bool Fn { get { return Id.Length == 0; } }

    const string End = ", press Start and switch to the game. A sound marks the start and the end.";
    public static readonly PlayGame Fortnite = new PlayGame { Name = "Fortnite", Proc = "FortniteClient-Win64-Shipping", Scene = "Open the same replay or Creative island each time" + End };
    public static readonly PlayGame Valorant = new PlayGame { Id = "valorant-win64-shipping", Name = "VALORANT", Proc = "VALORANT-Win64-Shipping", Scene = "Do the same round in The Range each time" + End };
    public static readonly PlayGame Cs2 = new PlayGame { Id = "cs2", Name = "Counter-Strike 2", Proc = "cs2", Scene = "Walk the same way on the same map against bots each time" + End };
    static readonly PlayGame[] Known = { Fortnite, Valorant, Cs2 };

    // The name of the program as it is kept in the list of runs and in file names.
    public static string IdOf(string proc) {
        string s = (proc ?? "").Trim().ToLowerInvariant(); if (s == Fortnite.Proc.ToLowerInvariant()) return "";
        char[] bad = Path.GetInvalidFileNameChars(); s = new string(s.Select(c => c == ',' || c == ';' || c == '|' || Array.IndexOf(bad, c) >= 0 ? '_' : c).ToArray());
        return s.Length > 60 ? s.Substring(0, 60) : s;
    }
    static string Plain(string name) { return new string((name ?? "").Select(c => c == ',' || c == '|' || char.IsControl(c) ? ' ' : c).ToArray()).Trim(); }

    public static PlayGame From(string proc, string name) {
        string id = IdOf(proc); PlayGame k = Known.FirstOrDefault(g => g.Id == id); if (k != null) return k;
        name = Plain(name); return new PlayGame { Id = id, Name = name.Length > 0 ? name : proc, Proc = proc, Scene = "Do the same thing in the same place each time" + End };
    }
    public static bool IsFn(string id) { return string.IsNullOrEmpty(id); }

    // What the list on the Benchmark page offers. own: the games of the Games page. A game that is gone from there stays as long as it has runs.
    public static List<PlayGame> Choices(IEnumerable<PlayGame> own, IEnumerable<PlayGame> measured, bool all) {
        List<PlayGame> r = new List<PlayGame>(Known); if (!all) return r;
        foreach (PlayGame g in (own ?? new PlayGame[0]).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Concat(measured ?? new PlayGame[0])) if (g.Id.Length > 0 && !r.Any(x => x.Id == g.Id)) r.Add(g);
        return r;
    }

    // Whether that program still runs, from the list Windows keeps. Process.HasExited would open the game's process, and that one is not ours to open.
    public static bool StillRuns(string proc, int id) {
        bool r = false; foreach (Process p in Process.GetProcessesByName(proc)) { if (p.Id == id) r = true; p.Dispose(); }
        return r;
    }

    // Riot's games run behind Vanguard, which guards their process. Game Mode leaves that process alone and only moves the programs around it.
    public static bool HandsOff(string proc) { string n = (proc ?? "").ToLowerInvariant(); return n == Valorant.Id || n == "league of legends"; }
}
