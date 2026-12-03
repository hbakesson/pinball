using System.Reflection;
var g = PinballGame.I; var F = BindingFlags.NonPublic | BindingFlags.Instance; var SF = BindingFlags.NonPublic | BindingFlags.Static;
var sb = new System.Text.StringBuilder();
typeof(PinballGame).GetMethod("SetRampLit", F).Invoke(g, new object[] { true });
await Task.Delay(300);
sb.Append($"rampLit -> step={g.CoachStep} '{g.Ui.Coach.text}'\n");
g.OnRampMade(g.Ball); await Task.Delay(1500);
sb.Append($"multiball -> step={g.CoachStep} tutorialDone={Progress.TutorialDone} toast='{g.Ui.Toast.text}'\n");
typeof(PinballGame).GetProperty("ScoreValue").GetSetMethod(true).Invoke(g, new object[] { 420000 });
typeof(PinballGame).GetMethod("EndGame", F).Invoke(g, null);
await Task.Delay(900);
// restore real prefs; UI keeps showing this game's summary
foreach (var line in System.IO.File.ReadAllLines("Temp/prefs_backup.tsv"))
{
    var p = line.Split('\t'); PlayerPrefs.DeleteKey(p[0]);
    if (p[1] == "s") PlayerPrefs.SetString(p[0], p[2]); else if (p[1] == "i") PlayerPrefs.SetInt(p[0], int.Parse(p[2]));
}
PlayerPrefs.Save();
typeof(Progress).GetField("loaded", SF).SetValue(null, false); typeof(Progress).GetField("daily", SF).SetValue(null, null);
typeof(HighScores).GetField("entries", SF).SetValue(null, null);
sb.Append($"restored: P_XP={PlayerPrefs.GetInt("P_XP", -1)} tutorial={PlayerPrefs.GetInt("P_Tutorial", -1)}");
return sb.ToString();
