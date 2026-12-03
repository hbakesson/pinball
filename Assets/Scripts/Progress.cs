using System;
using System.Collections.Generic;
using UnityEngine;

public enum Stat { Ramps, Bumpers, Spins, SkillShots, Multiballs, Overdrives, Combos3, LanesComplete, TargetBanks, ExtraBalls, Jackpots, Orbits, GameScore, GamesPlayed }

// Meta-progression: XP + levels, three rolling missions, a daily challenge with streaks, and
// level-gated cosmetics (table themes, ball skins). All persisted in PlayerPrefs ("P_" keys).
public static class Progress
{
    // ---------------- definitions ----------------

    public struct MissionDef
    {
        public string text; public Stat stat; public int target; public int xp; public bool perGame; public int minLevel;
        public MissionDef(string text, Stat stat, int target, int xp, bool perGame = false, int minLevel = 1)
        { this.text = text; this.stat = stat; this.target = target; this.xp = xp; this.perGame = perGame; this.minLevel = minLevel; }
    }

    static readonly MissionDef[] Pool =
    {
        new("HIT {0} RAMPS", Stat.Ramps, 3, 150),
        new("HIT {0} RAMPS IN ONE GAME", Stat.Ramps, 2, 200, perGame: true),
        new("POP BUMPERS {0} TIMES", Stat.Bumpers, 40, 120),
        new("SPIN THE SPINNER {0} TIMES", Stat.Spins, 60, 120),
        new("MAKE {0} SKILL SHOT{s}", Stat.SkillShots, 1, 200),
        new("START MULTIBALL {0} TIME{s}", Stat.Multiballs, 1, 250),
        new("START OVERDRIVE", Stat.Overdrives, 1, 600, minLevel: 3),
        new("GET A x3 COMBO", Stat.Combos3, 1, 250),
        new("COMPLETE THE TOP LANES {0} TIMES", Stat.LanesComplete, 2, 150),
        new("CLEAR THE PINK TARGETS {0} TIMES", Stat.TargetBanks, 2, 150),
        new("SCORE {0} IN ONE GAME", Stat.GameScore, 60000, 250, perGame: true),
        new("EARN AN EXTRA BALL", Stat.ExtraBalls, 1, 300, minLevel: 2),
        new("SCORE {0} JACKPOT{s}", Stat.Jackpots, 2, 300, minLevel: 2),
        new("SHOOT THE LEFT ORBIT {0} TIMES", Stat.Orbits, 3, 150),
        new("PLAY {0} GAMES", Stat.GamesPlayed, 3, 150),
    };

    public struct Theme { public string name; public int level; public Color primary, secondary, props; public int song; }
    public static readonly Theme[] Themes =
    {
        new() { name = "MIDNIGHT", level = 1,  primary = Hex("#22E0FF"), secondary = Hex("#FF3D9A"), props = Hex("#8C5BFF"), song = 0 },
        new() { name = "SUNSET",   level = 3,  primary = Hex("#FF8A3D"), secondary = Hex("#FF3D6E"), props = Hex("#FFC23D"), song = 1 },
        new() { name = "TOXIC",    level = 5,  primary = Hex("#7CFF4A"), secondary = Hex("#B84AFF"), props = Hex("#3DFFC2"), song = 1 },
        new() { name = "GLACIER",  level = 8,  primary = Hex("#BFEFFF"), secondary = Hex("#4A8CFF"), props = Hex("#E0E8FF"), song = 0 },
        new() { name = "ROYAL",    level = 12, primary = Hex("#FFD84A"), secondary = Hex("#C23DFF"), props = Hex("#FF4A7C"), song = 1 },
    };

    public struct BallSkin { public string name; public int level; public Color baseColor, glow, trailA, trailB; public float metal, smooth; }
    public static readonly BallSkin[] Balls =
    {
        new() { name = "CHROME", level = 1,  baseColor = Hex("#D9E2F2"), glow = Hex("#FFD84A"), trailA = Hex("#FFD84A"), trailB = Hex("#FF3D9A"), metal = 1f,  smooth = 0.97f },
        new() { name = "GOLD",   level = 2,  baseColor = Hex("#FFC93D"), glow = Hex("#FFB000"), trailA = Hex("#FFE27A"), trailB = Hex("#FF8A3D"), metal = 1f,  smooth = 0.9f },
        new() { name = "PLASMA", level = 4,  baseColor = Hex("#7FF6FF"), glow = Hex("#22E0FF"), trailA = Hex("#22E0FF"), trailB = Hex("#8C5BFF"), metal = 0.3f, smooth = 0.95f },
        new() { name = "RUBY",   level = 6,  baseColor = Hex("#FF3D6E"), glow = Hex("#FF1F4F"), trailA = Hex("#FF6A8E"), trailB = Hex("#8C1F3D"), metal = 0.6f, smooth = 0.95f },
        new() { name = "VOID",   level = 10, baseColor = Hex("#1A1030"), glow = Hex("#B84AFF"), trailA = Hex("#B84AFF"), trailB = Hex("#22E0FF"), metal = 0.8f, smooth = 0.98f },
    };

    // ---------------- state ----------------

    public class Mission
    {
        public int def; public int target; public int progress; public int xp; public bool daily;
        public MissionDef Def => Pool[def];
        public bool Done => progress >= target;
        public string Text
        {
            get
            {
                string t = Def.text.Replace("{s}", target == 1 ? "" : "S");
                return string.Format(t, Def.stat == Stat.GameScore ? target.ToString("N0") : target.ToString());
            }
        }
        public string ProgressText => Def.stat == Stat.GameScore ? $"{Math.Min(progress, target) / 1000}K / {target / 1000}K" : $"{Math.Min(progress, target)} / {target}";
    }

    public const int Slots = 3;
    static Mission[] active;
    static Mission daily;
    static readonly Dictionary<Stat, int> gameStats = new();
    static bool loaded;

    public static event Action<Mission> MissionCompleted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { loaded = false; active = null; daily = null; MissionCompleted = null; gameStats.Clear(); }

    public static int XP { get => PlayerPrefs.GetInt("P_XP", 0); private set => PlayerPrefs.SetInt("P_XP", value); }
    public static int Level => LevelFor(XP);
    public static int Streak => PlayerPrefs.GetInt("P_Streak", 0);
    public static bool TutorialDone { get => PlayerPrefs.GetInt("P_Tutorial", 0) == 1; set { PlayerPrefs.SetInt("P_Tutorial", value ? 1 : 0); PlayerPrefs.Save(); } }

    public static int ThemeIndex { get => Mathf.Clamp(PlayerPrefs.GetInt("P_Theme", 0), 0, Themes.Length - 1); set => PlayerPrefs.SetInt("P_Theme", value); }
    public static int BallIndex { get => Mathf.Clamp(PlayerPrefs.GetInt("P_Ball", 0), 0, Balls.Length - 1); set => PlayerPrefs.SetInt("P_Ball", value); }

    // XP needed to go from level n to n+1.
    public static int XpForNext(int level) => 600 + 300 * (level - 1);

    public static int LevelFor(int xp)
    {
        int lvl = 1;
        while (xp >= XpForNext(lvl)) { xp -= XpForNext(lvl); lvl++; }
        return lvl;
    }

    // Progress within the current level: (into, needed).
    public static (int into, int need) LevelProgress()
    {
        int xp = XP, lvl = 1;
        while (xp >= XpForNext(lvl)) { xp -= XpForNext(lvl); lvl++; }
        return (xp, XpForNext(lvl));
    }

    public static IReadOnlyList<Mission> Active { get { Load(); return active; } }
    public static Mission Daily { get { Load(); RollDailyIfNeeded(); return daily; } }

    // ---------------- game hooks ----------------

    public static void BeginGame()
    {
        Load();
        RollDailyIfNeeded();
        gameStats.Clear();
        foreach (var m in AllMissions()) if (m.Def.perGame && !m.Done) m.progress = 0;
    }

    public static void Add(Stat s, int n = 1)
    {
        Load();
        gameStats[s] = (gameStats.TryGetValue(s, out int v) ? v : 0) + n;
        foreach (var m in AllMissions())
        {
            if (m.Done || m.Def.stat != s) continue;
            m.progress = m.Def.perGame ? gameStats[s] : m.progress + n;
            if (m.Done) Complete(m);
        }
    }

    // For "in one game" maxima like score.
    public static void SetMax(Stat s, int value)
    {
        Load();
        if (gameStats.TryGetValue(s, out int v) && v >= value) return;
        gameStats[s] = value;
        foreach (var m in AllMissions())
        {
            if (m.Done || m.Def.stat != s) continue;
            m.progress = Math.Max(m.progress, value);
            if (m.Done) Complete(m);
        }
    }

    public struct GameSummary
    {
        public int scoreXp, missionXp, levelBefore, levelAfter;
        public List<string> completed, unlocked;
    }

    static int levelAtStart, missionXpThisGame;
    static readonly List<string> completedThisGame = new();

    public static void MarkGameStart() { Load(); levelAtStart = Level; missionXpThisGame = 0; completedThisGame.Clear(); }

    public static GameSummary EndGame(int score)
    {
        Add(Stat.GamesPlayed);
        SetMax(Stat.GameScore, score);
        int scoreXp = Mathf.Clamp(score / 500, 10, 2000);
        XP += scoreXp;
        int after = Level;
        var unlocked = new List<string>();
        foreach (var t in Themes) if (t.level > levelAtStart && t.level <= after) unlocked.Add(t.name + " THEME");
        foreach (var b in Balls) if (b.level > levelAtStart && b.level <= after) unlocked.Add(b.name + " BALL");
        // Replace finished missions for next time.
        for (int i = 0; i < Slots; i++) if (active[i].Done) active[i] = Roll(i);
        Save();
        return new GameSummary
        {
            scoreXp = scoreXp, missionXp = missionXpThisGame, levelBefore = levelAtStart, levelAfter = after,
            completed = new List<string>(completedThisGame), unlocked = unlocked,
        };
    }

    // ---------------- internals ----------------

    static IEnumerable<Mission> AllMissions()
    {
        foreach (var m in active) yield return m;
        if (daily != null) yield return daily;
    }

    static void Complete(Mission m)
    {
        int bonus = m.daily ? m.xp * (1 + Math.Min(Streak, 6) / 3) : m.xp;
        XP += bonus;
        missionXpThisGame += bonus;
        completedThisGame.Add(m.Text);
        if (m.daily)
        {
            string today = Today, last = PlayerPrefs.GetString("P_StreakDate", "");
            int streak = last == Yesterday ? Streak + 1 : last == today ? Streak : 1;
            PlayerPrefs.SetInt("P_Streak", streak);
            PlayerPrefs.SetString("P_StreakDate", today);
        }
        Save();
        MissionCompleted?.Invoke(m);
    }

    static string Today => DateTime.Now.ToString("yyyy-MM-dd");
    static string Yesterday => DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");

    static void RollDailyIfNeeded()
    {
        if (daily != null && PlayerPrefs.GetString("P_DailyDate", "") == Today) return;
        // Deterministic per date: everyone gets the same challenge on the same day.
        var rng = new System.Random(Today.GetHashCode() & 0x7fffffff ^ 0x5eed);
        var options = new List<int>();
        for (int i = 0; i < Pool.Length; i++)
            if (Pool[i].stat != Stat.GamesPlayed && Pool[i].stat != Stat.Overdrives && Pool[i].minLevel <= Level) options.Add(i);
        int d = options[rng.Next(options.Count)];
        daily = Make(d, 2f, true);
        PlayerPrefs.SetString("P_DailyDate", Today);
        Save();
    }

    static Mission Make(int def, float scale, bool isDaily)
    {
        var d = Pool[def];
        float lv = 1f + (Level - 1) * 0.2f;
        int target = d.target == 1 && !isDaily ? 1 : Nice(d.target * lv * scale);
        if (d.target == 1 && isDaily) target = 2;
        return new Mission { def = def, target = Math.Max(1, target), progress = 0, xp = Nice(d.xp * lv * (isDaily ? 3f : 1f)), daily = isDaily };
    }

    static Mission Roll(int slot)
    {
        var used = new HashSet<int>();
        for (int i = 0; i < Slots; i++) if (i != slot && active[i] != null) used.Add(active[i].def);
        var options = new List<int>();
        for (int i = 0; i < Pool.Length; i++) if (!used.Contains(i) && Pool[i].minLevel <= Level) options.Add(i);
        return Make(options[UnityEngine.Random.Range(0, options.Count)], 1f, false);
    }

    static int Nice(float v)
    {
        if (v >= 10000) return Mathf.RoundToInt(v / 5000f) * 5000;
        if (v >= 100) return Mathf.RoundToInt(v / 10f) * 10;
        return Mathf.Max(1, Mathf.RoundToInt(v));
    }

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        active = new Mission[Slots];
        for (int i = 0; i < Slots; i++) active[i] = Parse(PlayerPrefs.GetString("P_M" + i, ""), false);
        for (int i = 0; i < Slots; i++) if (active[i] == null) active[i] = Roll(i);
        if (PlayerPrefs.GetString("P_DailyDate", "") == Today) daily = Parse(PlayerPrefs.GetString("P_D", ""), true);
        Save();
    }

    static Mission Parse(string s, bool isDaily)
    {
        var p = s.Split('|');
        if (p.Length != 4 || !int.TryParse(p[0], out int d) || d < 0 || d >= Pool.Length) return null;
        int.TryParse(p[1], out int prog); int.TryParse(p[2], out int tgt); int.TryParse(p[3], out int xp);
        return new Mission { def = d, progress = prog, target = Math.Max(1, tgt), xp = xp, daily = isDaily };
    }

    static string Ser(Mission m) => m == null ? "" : $"{m.def}|{m.progress}|{m.target}|{m.xp}";

    static void Save()
    {
        for (int i = 0; i < Slots; i++) PlayerPrefs.SetString("P_M" + i, Ser(active[i]));
        PlayerPrefs.SetString("P_D", Ser(daily));
        PlayerPrefs.Save();
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
}
