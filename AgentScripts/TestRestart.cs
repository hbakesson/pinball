await Wait.Until(() => PinballGame.I != null && Time.frameCount > 10, timeoutMs: 20000);
var g = PinballGame.I;
g.StartGame(); await Task.Delay(500);
g.Launch(28f); await Task.Delay(2500);
foreach (var r in g.Table.Rollovers) g.OnRollover(r);
int s1 = g.ScoreValue, m1 = g.Multiplier;
g.Pause(); await Task.Delay(100);
g.StartGame(); // restart from pause
await Task.Delay(900);
return $"before restart score={s1} mult={m1} | after: state={g.State} score={g.ScoreValue} mult={g.Multiplier} ball#={g.BallNumber} ts={Time.timeScale} lit={g.Table.Rollovers.FindAll(r=>r.lit).Count} inLane={g.BallInLane}";
