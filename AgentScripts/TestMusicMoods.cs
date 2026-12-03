var g = PinballGame.I; var m = Music.I;
var sb = new System.Text.StringBuilder();
async Task Snap(string label, int ms) { await Task.Delay(ms); sb.Append(label + ": " + m.Describe() + "\n"); }
await Snap("title", 200);
g.StartGame(); await Snap("play", 2000);
g.Pause(); await Snap("paused", 1200);
g.Resume(); await Snap("resumed", 1500);
// light ramp + shoot it for multiball
foreach (var t in g.Table.DropTargets) g.OnDropTarget(t, Vector3.zero);
foreach (var t in g.Table.DropTargets) { }
var bk = typeof(PinballGame).GetMethod("SetRampLit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
bk.Invoke(g, new object[] { true });
g.OnRampMade(g.Ball); await Snap("multiball", 2500);
// lose all balls
for (int i = 0; i < 6 && g.State == GameState.Playing; i++)
{
    foreach (var b in g.ActiveBallList.ToArray()) { if (!b.isKinematic) { b.position = new Vector3(0f, 0.26f, -9.5f); b.linearVelocity = Vector3.zero; } }
    await Task.Delay(400);
    if (i == 0) sb.Append("after first drains: " + m.Describe() + "\n");
}
await Snap("final " + g.State, 2500);
return sb.ToString();
