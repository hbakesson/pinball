var g = PinballGame.I;
int before = g.ScoreValue;
g.Ball.position = new Vector3(-1.5f, 0.26f, 1.0f);
g.Ball.linearVelocity = new Vector3(0.3f, 0f, 12f);
await Task.Delay(180);
return $"score {before} -> {g.ScoreValue}, particles={g.Effects.ParticleCount}, ball={g.Ball.position}";
