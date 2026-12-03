var g = PinballGame.I;
var b = g.Ball;
await Wait.Until(() => !b.isKinematic, timeoutMs: 5000);
b.position = new Vector3(-2.95f, 0.26f, -1.6f); b.linearVelocity = new Vector3(0f, 0f, 20f);
await Task.Delay(2600);
var log = $"multiball={g.Multiball} active={g.ActiveBalls} rampLit={g.RampLit}\n";
// jackpot: send one ball up the ramp during multiball
var mb = g.ActiveBallList[0];
await Wait.Until(() => !mb.isKinematic, timeoutMs: 5000);
int s0 = g.ScoreValue;
mb.position = new Vector3(-2.95f, 0.26f, -1.6f); mb.linearVelocity = new Vector3(0f, 0f, 20f);
await Task.Delay(500);
log += $"jackpot score {s0}->{g.ScoreValue}, particles={g.Effects.ParticleCount}";
return log;
