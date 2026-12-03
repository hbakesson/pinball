var g = PinballGame.I; var m = Music.I;
var sb = new System.Text.StringBuilder();
await Task.Delay(9000); // let the multiball save expire
for (int i = 0; i < 12 && g.State == GameState.Playing; i++)
{
    bool any = false;
    foreach (var b in g.ActiveBallList.ToArray()) if (!b.isKinematic && b.gameObject.activeSelf) { b.position = new Vector3(0f, 0.26f, -9.5f); b.linearVelocity = Vector3.zero; any = true; }
    await Task.Delay(500);
    if (any && sb.Length < 400) sb.Append($"drain{i}: balls={g.ActiveBalls} ball#={g.BallNumber} {m.Describe()}\n");
    await Task.Delay(1400);
}
await Task.Delay(2000);
sb.Append($"END state={g.State}: {m.Describe()}");
return sb.ToString();
