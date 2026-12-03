var g = PinballGame.I;
if (g.State != GameState.Playing) { g.StartGame(); await Task.Delay(600); }
var b = g.Ball;
b.isKinematic = false;
b.position = TableBuilder.BallSpawn; b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero;
await Task.Delay(400);
var log = $"inLane={g.BallInLane} v0={b.linearVelocity.magnitude:F2} pos={b.position}\n";
g.Launch(30f);
for (int i = 0; i < 16; i++) { await Task.Delay(50); var p = b.position; var v = b.linearVelocity; log += $"{(i+1)*0.05f:F2}s z={p.z:F2} y={p.y:F2} vz={v.z:F1} vy={v.y:F1} w={b.angularVelocity.magnitude:F0}\n"; }
return log;
