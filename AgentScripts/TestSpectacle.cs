await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Spectacle.I != null && Time.frameCount > 30, timeoutMs: 30000);
var g = PinballGame.I;
var sp = Spectacle.I;
var log = new System.Text.StringBuilder();
g.StartGame(); await Task.Delay(1500);
var b = g.Ball;
var cam = Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>();

// 1) Bumper ring
b.isKinematic = false;
b.position = new Vector3(-1.0f, 0.26f, 1.2f); b.linearVelocity = new Vector3(-0.6f, 0f, 13f);
int maxRings = 0;
for (int i = 0; i < 20; i++) { await Task.Delay(50); maxRings = Mathf.Max(maxRings, sp.RingCount); }
log.Append($"bumper: rings seen={maxRings}\n");

// 2) Drop bank -> real Moment(0.35) path, lights ramp
foreach (var z in new[] { -0.45f, 0.4f, 1.25f })
{
    b.position = new Vector3(2.4f, 0.26f, z); b.linearVelocity = new Vector3(10f, 0f, 0f);
    await Task.Delay(300);
}
log.Append($"bank: rampLit={g.RampLit} waves={sp.WaveCount} ts={Time.timeScale:F2}\n");
await Task.Delay(1500);

// 3) Ramp -> multiball -> Moment(0.8): sample time scale + fov
b.isKinematic = false;
b.position = new Vector3(-2.95f, 0.26f, -1.6f); b.linearVelocity = new Vector3(0f, 0f, 20f);
float minTs = 1f, minFov = 99f; bool slow = false;
for (int i = 0; i < 40; i++)
{
    await Task.Delay(40);
    minTs = Mathf.Min(minTs, Time.timeScale); minFov = Mathf.Min(minFov, cam.Lens.FieldOfView); slow |= sp.InSlowMo;
}
log.Append($"multiball={g.Multiball} minTimeScale={minTs:F2} minFov={minFov:F1} slowSeen={slow}\n");
await Task.Delay(1500);
log.Append($"after: ts={Time.timeScale:F2} fov={cam.Lens.FieldOfView:F1} slow={sp.InSlowMo}\n");

// 4) Pause in the middle of a slow-mo, then resume: time must come back to 1
sp.Moment(Vector3.zero, Palette.Accent, 1f);
await Task.Delay(200);
g.Pause(); await Task.Delay(300);
log.Append($"paused mid-slowmo: ts={Time.timeScale:F2} slow={sp.InSlowMo}\n");
g.Resume(); await Task.Delay(300);
log.Append($"resumed: ts={Time.timeScale:F2}\n");

// 5) Capture an overdrive-sized moment at its peak
sp.Moment(new Vector3(0f, 0f, 3f), Palette.Accent, 1f);
await Task.Delay(120);
log.Append($"capture moment: rings={sp.RingCount} ts={Time.timeScale:F2}\n");
return log.ToString();
