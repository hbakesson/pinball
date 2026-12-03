await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 10, timeoutMs: 20000);
var g = PinballGame.I;
var log = new System.Text.StringBuilder();
if (g.State != GameState.Playing) { g.StartGame(); await Task.Delay(600); }
// 1) Launch and follow until the ball reaches the lower third
g.Launch(26f);
for (int i = 0; i < 20; i++)
{
    await Task.Delay(250);
    var p = g.Ball.position;
    log.Append($"t={(i+1)*0.25f:F2} ({p.x:F2},{p.z:F2}) v={g.Ball.linearVelocity.magnitude:F1} score={g.ScoreValue}\n");
}
// 2) Flipper test: drop ball onto left flipper, flip
g.Ball.position = new Vector3(-1.4f, 0.26f, -6.6f); g.Ball.linearVelocity = Vector3.zero;
await Task.Delay(250);
PinballInput.DebugLeft = true;
await Task.Delay(120);
var v = g.Ball.linearVelocity;
log.Append($"after flip: pos={g.Ball.position} v=({v.x:F1},{v.z:F1}) |v|={v.magnitude:F1}\n");
await Task.Delay(300);
PinballInput.DebugLeft = false;
var p2 = g.Ball.position;
log.Append($"0.4s later: ({p2.x:F2},{p2.z:F2})\n");
return log.ToString();
