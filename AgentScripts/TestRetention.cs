using System.Reflection;
await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 30, timeoutMs: 30000);
var g = PinballGame.I; var F = BindingFlags.NonPublic | BindingFlags.Instance; var SF = BindingFlags.NonPublic | BindingFlags.Static;
var sb = new System.Text.StringBuilder();
var keys = new System.Collections.Generic.List<string> { "P_XP","P_Streak","P_StreakDate","P_Tutorial","P_Theme","P_Ball","P_M0","P_M1","P_M2","P_D","P_DailyDate","HSLast","HighScore" };
for (int i = 0; i < 10; i++) keys.Add("HS" + i);
var bS = keys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k, null) : null);
var bI = keys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? (int?)PlayerPrefs.GetInt(k, int.MinValue) : null);
void ResetProgress() { typeof(Progress).GetField("loaded", SF).SetValue(null, false); typeof(Progress).GetField("daily", SF).SetValue(null, null); }
try
{
    // Music: both tracks rendered?
    await Wait.Until(() => Music.I.Ready, timeoutMs: 30000);
    await Task.Delay(3000);
    var clips = (AudioClip[][])typeof(Music).GetField("clips", F).GetValue(Music.I);
    sb.Append($"music: playing={Music.I.SongName} tracksReady={clips.Count(c => c != null)}/2 renderMs={Music.I.RenderMs}\n");

    // Fresh player
    foreach (var k in keys) if (k.StartsWith("P_")) PlayerPrefs.DeleteKey(k);
    ResetProgress();
    sb.Append($"fresh: level={Progress.Level} missions=[{string.Join(" | ", Progress.Active.Select(m => m.Text + " " + m.ProgressText))}] daily='{Progress.Daily.Text}'\n");

    // Tutorial coach
    g.StartGame(); await Task.Delay(900);
    sb.Append($"coach0: step={g.CoachStep} '{g.Ui.Coach.text}'\n");
    g.Launch(30f); await Task.Delay(600);
    sb.Append($"coach1: step={g.CoachStep} '{g.Ui.Coach.text}'\n");
    for (int i = 0; i < 4; i++) g.OnFlipperPressed(i % 2 == 0);
    await Task.Delay(200);
    sb.Append($"coach2: step={g.CoachStep} '{g.Ui.Coach.text}'\n");
    foreach (var t in g.Table.DropTargets) g.OnDropTarget(t, Vector3.zero);
    await Task.Delay(300);
    sb.Append($"coach3: step={g.CoachStep} '{g.Ui.Coach.text}'\n");

    // Missions: force a 'hit ramps' style completion via direct events
    var m0 = Progress.Active[0];
    int xp0 = Progress.XP;
    for (int i = 0; i < m0.target && !m0.Done; i++)
    {
        if (m0.Def.stat == Stat.GameScore) Progress.SetMax(Stat.GameScore, m0.target);
        else Progress.Add(m0.Def.stat);
    }
    await Task.Delay(500);
    sb.Append($"mission '{m0.Text}': done={m0.Done} xp {xp0}->{Progress.XP} toast='{g.Ui.Toast.text}'\n");

    // Ramp into multiball finishes the coach
    g.OnRampMade(g.Ball); await Task.Delay(1500);
    sb.Append($"coach after multiball: step={g.CoachStep} tutorialDone={Progress.TutorialDone}\n");

    // End game summary with a level-up worth of score
    typeof(PinballGame).GetProperty("ScoreValue").GetSetMethod(true).Invoke(g, new object[] { 900000 });
    typeof(PinballGame).GetMethod("EndGame", F).Invoke(g, null);
    await Task.Delay(500);
    sb.Append($"END level={Progress.Level} head='{g.Ui.EndProgressHead.text}'\nSUMMARY:\n" + System.Text.RegularExpressions.Regex.Replace(g.Ui.EndProgress.text, "<.*?>", "") + "\n");
    sb.Append($"mission slot0 replaced: '{Progress.Active[0].Text}'\n");

    // Cosmetics: now unlocked; cycle theme + ball on title
    typeof(PinballGame).GetMethod("CancelEntry", F).Invoke(g, null);
    g.QuitToTitle(); await Task.Delay(1500);
    typeof(PinballGame).GetMethod("UpdateTitleSelect", F); // exists
    Progress.ThemeIndex = 1; Progress.BallIndex = 1;
    typeof(PinballGame).GetMethod("ApplyLook", F).Invoke(g, new object[] { false });
    typeof(PinballGame).GetMethod("ApplyBallSkin", F).Invoke(g, null);
    Music.I.SetSong(Progress.Themes[1].song);
    typeof(PinballGame).GetMethod("RefreshTitle", F).Invoke(g, null);
    await Task.Delay(1500);
    var bumper = g.Table.Root.GetComponentsInChildren<Glow>().First(x => x.lamp != null);
    sb.Append($"theme={Progress.Themes[1].name} glow={ColorUtility.ToHtmlStringRGB(bumper.color)} ball={ColorUtility.ToHtmlStringRGB(g.Ball.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor"))} song={Music.I.SongName} {Music.I.Describe()}\n");
    sb.Append($"title theme='{System.Text.RegularExpressions.Regex.Replace(g.Ui.TitleTheme.text, "<.*?>", "")}' unlock='{g.Ui.TitleUnlock.text}'\n");
}
finally
{
    foreach (var k in keys)
    {
        PlayerPrefs.DeleteKey(k);
        if (bS[k] != null && bS[k] != "") PlayerPrefs.SetString(k, bS[k]);
        else if (bI[k].HasValue && bI[k].Value != int.MinValue) PlayerPrefs.SetInt(k, bI[k].Value);
    }
    PlayerPrefs.Save();
    ResetProgress();
    typeof(HighScores).GetField("entries", SF).SetValue(null, null);
}
return sb.ToString();
