await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 30, timeoutMs: 30000);
var g = PinballGame.I;
var sb = new System.Text.StringBuilder();
g.StartGame(); await Task.Delay(800);
sb.Append($"goal(lane)='{g.Ui.GoalText.text}' skillArmed={g.SkillShotArmed} lane={g.SkillLane}\n");

// 1) Center post: drop straight down the middle, flippers resting
var b = g.Ball;
int drains0 = g.BallNumber;
b.position = new Vector3(0f, 0.26f, -6.0f); b.linearVelocity = new Vector3(0f, 0f, -4f);
await Task.Delay(1500);
sb.Append($"center drop: ballPos=({b.position.x:F2},{b.position.z:F2}) ball#={g.BallNumber} active={b.gameObject.activeSelf}\n");

// 2) Skill shot: re-serve, launch, then the flashing lane registers
var serve = typeof(PinballGame).GetMethod("ServeBall", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
serve.Invoke(g, null); await Task.Delay(400);
int lane = g.SkillLane;
g.Launch(30f);
int s0 = g.ScoreValue;
g.OnRollover(g.Table.Rollovers[lane]);
sb.Append($"skill shot lane={lane}: score {s0}->{g.ScoreValue} armedAfter={g.SkillShotArmed}\n");

// 3) Combo: two orbit shots in quick succession
s0 = g.ScoreValue;
g.OnOrbitShot(new Vector3(-4.3f, 0.3f, 1.2f)); await Task.Delay(500);
g.OnOrbitShot(new Vector3(-4.3f, 0.3f, 1.2f));
sb.Append($"combo={g.Combo} score {s0}->{g.ScoreValue}\n");

// 4) Extra ball at the threshold
typeof(PinballGame).GetProperty("ScoreValue").GetSetMethod(true).Invoke(g, new object[] { 76000 });
await Task.Delay(200);
sb.Append($"extraBalls={g.ExtraBalls} hud='{g.Ui.BallText.text}'\n");

// 5) Shoot again: drain with save off
await Task.Delay(500);
var saveField = typeof(PinballGame).GetField("ballSaveUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
saveField.SetValue(g, -1f);
int bn = g.BallNumber;
b = g.Ball; b.position = new Vector3(0.9f, 0.26f, -9.6f); b.linearVelocity = Vector3.zero;
await Task.Delay(2200);
sb.Append($"after drain: ball# {bn}->{g.BallNumber} extra={g.ExtraBalls} state={g.State}\n");
await Task.Delay(2500);
sb.Append($"goal(play)='{g.Ui.GoalText.text}'\n");
return sb.ToString();
