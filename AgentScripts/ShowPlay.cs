await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 30, timeoutMs: 30000);
var g = PinballGame.I;
g.StartGame(); await Task.Delay(2200);
// put the ball into the bumpers for a lively frame
g.Ball.position = new Vector3(-1.0f, 0.26f, 1.2f); g.Ball.linearVelocity = new Vector3(-0.6f, 0f, 13f);
await Task.Delay(220);
return $"score={g.ScoreValue}";
