using System.Reflection;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 30, timeoutMs: 30000);
var g = PinballGame.I;
var sb = new System.Text.StringBuilder();
var F = BindingFlags.NonPublic | BindingFlags.Instance;
string[] keys = { "HS0","HS1","HS2","HS3","HS4","HS5","HS6","HS7","HS8","HS9","HSLast" };
var backup = keys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null);
int backupBest = PlayerPrefs.GetInt("HighScore", 0);
Gamepad pad = null;
try
{
    foreach (var k in keys) PlayerPrefs.DeleteKey(k);
    PlayerPrefs.SetInt("HighScore", 0);
    typeof(HighScores).GetField("entries", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);

    // ---------------- OVERDRIVE ----------------
    g.StartGame(); await Task.Delay(800);
    typeof(PinballGame).GetField("multiballsPlayed", F).SetValue(g, 2);
    sb.Append($"ready={g.OverdriveReady}\n");
    typeof(PinballGame).GetMethod("SetRampLit", F).Invoke(g, new object[] { true });
    g.OnRampMade(g.Ball);
    await Task.Delay(3500);
    sb.Append($"overdrive={g.Overdrive} balls={g.ActiveBalls} left={g.OverdriveSecondsLeft:F0}s mood={Music.I.Current} goal='{g.Ui.GoalText.text}'\n");
    var bumperGlow = g.Table.Root.GetComponentsInChildren<Glow>().First(x => x.lamp != null);
    sb.Append($"gold glow={bumperGlow.color == Palette.Accent}\n");
    int s0 = g.ScoreValue; g.Score(1000, Vector3.zero, Palette.Primary, 0f);
    sb.Append($"score x3: +{g.ScoreValue - s0} (mult {g.Multiplier})\n");
    var rb = g.ActiveBallList.First(b => !b.isKinematic);
    s0 = g.ScoreValue; g.OnRampMade(rb);
    sb.Append($"super jackpot: +{g.ScoreValue - s0}\n");
    var victim = g.ActiveBallList.First(b => !b.isKinematic);
    victim.position = new Vector3(0.9f, 0.26f, -9.6f); victim.linearVelocity = Vector3.zero;
    await Task.Delay(1500);
    sb.Append($"drain during overdrive -> balls={g.ActiveBalls} ballNo={g.BallNumber}\n");
    typeof(PinballGame).GetField("overdriveUntil", F).SetValue(g, Time.time);
    await Task.Delay(400);
    sb.Append($"after timer: overdrive={g.Overdrive} glowRestored={bumperGlow.color != Palette.Accent} msg='{g.Ui.MessageText.text}' mood={Music.I.Current}\n");

    // ---------------- INITIALS: gamepad ----------------
    pad = (Gamepad)InputSystem.AddDevice(InputSystem.ListLayouts().FirstOrDefault(l => l.StartsWith("XboxGamepadMacOS")) ?? "Gamepad");
    pad.MakeCurrent();
    async Task Tap(UnityEngine.InputSystem.Controls.ButtonControl c)
    {
        using (StateEvent.From(pad, out var ev)) { c.WriteValueIntoEvent(1f, ev); InputSystem.QueueEvent(ev); }
        await Task.Delay(100);
        using (StateEvent.From(pad, out var ev)) { c.WriteValueIntoEvent(0f, ev); InputSystem.QueueEvent(ev); }
        await Task.Delay(100);
    }
    typeof(PinballGame).GetProperty("ScoreValue").GetSetMethod(true).Invoke(g, new object[] { 250000 });
    typeof(PinballGame).GetMethod("EndGame", F).Invoke(g, null);
    await Task.Delay(300);
    sb.Append($"END entering={g.EnteringInitials} label='{g.Ui.EndNewBest.text}' entry='{g.Ui.EndEntry.text}'\n");
    await Tap(pad.dpad.up); await Tap(pad.dpad.up);       // A -> C
    await Tap(pad.dpad.right); await Tap(pad.dpad.down);  // A -> Z
    await Tap(pad.buttonSouth);                           // move to slot 3
    await Tap(pad.buttonSouth);                           // confirm
    await Task.Delay(200);
    sb.Append($"pad entry -> entering={g.EnteringInitials} table0={HighScores.All[0].initials}:{HighScores.All[0].score} state={g.State}\n");

    // ---------------- INITIALS: keyboard typing ----------------
    InputSystem.RemoveDevice(pad); pad = null;
    g.StartGame(); await Task.Delay(800);
    typeof(PinballGame).GetProperty("ScoreValue").GetSetMethod(true).Invoke(g, new object[] { 120000 });
    typeof(PinballGame).GetMethod("EndGame", F).Invoke(g, null);
    await Task.Delay(300);
    foreach (var ch in "joe") { InputSystem.QueueTextEvent(Keyboard.current, ch); await Task.Delay(120); }
    await Task.Delay(300);
    sb.Append($"typed entry -> entering={g.EnteringInitials} rows={HighScores.All.Count} row1={(HighScores.All.Count > 1 ? HighScores.All[1].initials : "-")}\n");
    sb.Append("BOARD:\n" + System.Text.RegularExpressions.Regex.Replace(g.Ui.EndBoard.text, "<.*?>", "") + "\n");
    sb.Append($"prefs HS0='{PlayerPrefs.GetString("HS0")}' HS1='{PlayerPrefs.GetString("HS1")}'\n");
}
finally
{
    if (pad != null) InputSystem.RemoveDevice(pad);
    foreach (var kv in backup) { if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key); else PlayerPrefs.SetString(kv.Key, kv.Value); }
    PlayerPrefs.SetInt("HighScore", backupBest); PlayerPrefs.Save();
    typeof(HighScores).GetField("entries", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);
}
return sb.ToString();
