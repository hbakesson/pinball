var g = PinballGame.I;
g.Ball.position = new Vector3(0f, 0.26f, 0f); g.Ball.linearVelocity = Vector3.zero;
int m0 = g.Multiplier;
foreach (var r in g.Table.Rollovers) g.OnRollover(r);
await Task.Delay(260);
return $"mult {m0} -> {g.Multiplier}, score={g.ScoreValue}, particles={g.Effects.ParticleCount}";
