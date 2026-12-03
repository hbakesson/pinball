var g = PinballGame.I;
g.StartGame();
await Task.Delay(800);
var log = new System.Text.StringBuilder();
log.Append($"state={g.State} inLane={g.BallInLane} ball={g.Ball.position}\n");
g.Launch(26f);
for (int i = 0; i < 24; i++)
{
    await Task.Delay(250);
    var p = g.Ball.position;
    log.Append($"t={(i+1)*0.25f:F2} pos=({p.x:F2},{p.y:F2},{p.z:F2}) v={g.Ball.linearVelocity.magnitude:F1} score={g.ScoreValue} ball#={g.BallNumber}\n");
}
return log.ToString();
