await Wait.Until(() => PinballGame.I != null && Time.frameCount > 10, timeoutMs: 20000);
var g = PinballGame.I;
var log = new System.Text.StringBuilder();
g.StartGame(); await Task.Delay(500);
var b = g.Ball;

// 1) Ramp: fire up the ramp entrance
b.position = new Vector3(-2.95f, 0.26f, -1.6f); b.linearVelocity = new Vector3(0f, 0f, 20f);
int s0 = g.ScoreValue;
for (int i = 0; i < 14; i++) { await Task.Delay(150); var p = b.position; log.Append($"ramp t={(i+1)*0.15f:F2} ({p.x:F2},{p.y:F2},{p.z:F2}) kin={b.isKinematic}\n"); }
log.Append($"ramp score {s0}->{g.ScoreValue}\n");
await Task.Delay(800);

// 2) Spinner: fire up the left orbit
b.isKinematic = false;
b.position = new Vector3(-4.35f, 0.26f, -0.5f); b.linearVelocity = new Vector3(0f, 0f, 18f);
s0 = g.ScoreValue;
await Task.Delay(1500);
log.Append($"spinner score {s0}->{g.ScoreValue}\n");

// 3) Drop targets: hit each one
s0 = g.ScoreValue;
foreach (var z in new[] { -0.45f, 0.4f, 1.25f })
{
    b.position = new Vector3(2.4f, 0.26f, z); b.linearVelocity = new Vector3(10f, 0f, 0f);
    await Task.Delay(300);
}
int down = 0; foreach (var t in g.Table.DropTargets) if (t.Down) down++;
log.Append($"targets down={down} rampLit={g.RampLit} score {s0}->{g.ScoreValue}\n");
return log.ToString();
