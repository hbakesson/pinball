using System.Reflection;
var g = PinballGame.I; var F = BindingFlags.NonPublic | BindingFlags.Instance;
var sb = new System.Text.StringBuilder();
sb.Append($"start state={g.State} focused={Application.isFocused}\n");
if (g.State != GameState.Ended)
{
    if (g.State != GameState.Playing) { g.StartGame(); await Task.Delay(800); }
    typeof(PinballGame).GetMethod("EndGame", F).Invoke(g, null); await Task.Delay(300);
}
typeof(PinballGame).GetMethod("CancelEntry", F).Invoke(g, null);
g.QuitToTitle();
for (int i = 0; i < 25; i++) { await Task.Delay(100); sb.Append((int)g.State); }
return sb.ToString();
