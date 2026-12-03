using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Local top-10 table with 3-letter initials, persisted in PlayerPrefs ("HS0".."HS9" = "ABC|12345").
public static class HighScores
{
    public const int Count = 10;
    public struct Entry { public string initials; public int score; }

    static List<Entry> entries;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => entries = null;

    public static IReadOnlyList<Entry> All { get { Load(); return entries; } }
    public static int Best { get { Load(); return entries.Count > 0 ? entries[0].score : 0; } }

    // Rank (0-based) a score would take, or -1 if it doesn't make the table.
    public static int RankFor(int score)
    {
        Load();
        if (score <= 0) return -1;
        for (int i = 0; i < entries.Count; i++) if (score > entries[i].score) return i;
        return entries.Count < Count ? entries.Count : -1;
    }

    public static int Insert(string initials, int score)
    {
        int rank = RankFor(score);
        if (rank < 0) return -1;
        entries.Insert(rank, new Entry { initials = Clean(initials), score = score });
        if (entries.Count > Count) entries.RemoveAt(entries.Count - 1);
        Save();
        return rank;
    }

    public static string LastInitials
    {
        get => PlayerPrefs.GetString("HSLast", "AAA");
        set => PlayerPrefs.SetString("HSLast", Clean(value));
    }

    // Rich-text table for TMP; highlight = rank to emphasise (-1 none), cursor shows live entry.
    public static string Format(int highlight = -1, string liveInitials = null, int liveScore = 0)
    {
        Load();
        var rows = new List<Entry>(entries);
        if (liveInitials != null && highlight >= 0)
        {
            rows.Insert(highlight, new Entry { initials = liveInitials, score = liveScore });
            if (rows.Count > Count) rows.RemoveAt(rows.Count - 1);
        }
        var sb = new StringBuilder();
        string gold = ColorUtility.ToHtmlStringRGB(Palette.Accent);
        string dim = ColorUtility.ToHtmlStringRGB(Palette.WithAlpha(Palette.Light, 1f) * 0.75f);
        for (int i = 0; i < Count; i++)
        {
            string line = i < rows.Count
                ? $"{i + 1,2}  {rows[i].initials}  {rows[i].score,11:N0}"
                : $"{i + 1,2}  ---  {"-",11}";
            sb.Append(i == highlight ? $"<color=#{gold}>{line}</color>" : $"<color=#{dim}>{line}</color>");
            if (i < Count - 1) sb.Append('\n');
        }
        return sb.ToString();
    }

    static void Load()
    {
        if (entries != null) return;
        entries = new List<Entry>();
        for (int i = 0; i < Count; i++)
        {
            string s = PlayerPrefs.GetString("HS" + i, "");
            int bar = s.IndexOf('|');
            if (bar < 0 || !int.TryParse(s.Substring(bar + 1), out int sc)) continue;
            entries.Add(new Entry { initials = Clean(s.Substring(0, bar)), score = sc });
        }
        entries.Sort((a, b) => b.score.CompareTo(a.score));

        // Migrate the old single best score.
        int legacy = PlayerPrefs.GetInt("HighScore", 0);
        if (legacy > 0 && entries.Count == 0)
        {
            entries.Add(new Entry { initials = "YOU", score = legacy });
            Save();
        }
    }

    static void Save()
    {
        for (int i = 0; i < Count; i++)
            if (i < entries.Count) PlayerPrefs.SetString("HS" + i, entries[i].initials + "|" + entries[i].score);
            else PlayerPrefs.DeleteKey("HS" + i);
        PlayerPrefs.SetInt("HighScore", Best);
        PlayerPrefs.Save();
    }

    static string Clean(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in (s ?? "").ToUpperInvariant()) if (c >= 'A' && c <= 'Z') sb.Append(c);
        while (sb.Length < 3) sb.Append('A');
        return sb.ToString(0, 3);
    }
}
