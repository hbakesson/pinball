var g = PinballGame.I;
var log = "";
for (int i = 0; i < 4 && g.State == GameState.Playing; i++)
{
    g.Ball.position = new Vector3(0f, 0.26f, -9.5f); g.Ball.linearVelocity = Vector3.zero;
    await Task.Delay(2000);
    log += $"drain{i}: state={g.State} ball#={g.BallNumber}; ";
}
await Task.Delay(300);
return log + $" final={g.State} score={g.ScoreValue} best={g.HighScore}";
