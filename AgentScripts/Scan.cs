var bad = new List<string>();
foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
    foreach (var m in r.sharedMaterials) if (m == null || m.name.StartsWith("Default-Material") || m.name.StartsWith("Lit")) bad.Add(r.name + ":" + (m ? m.name : "null"));
var g = PinballGame.I;
g.Ball.position = new Vector3(-1.2f, 0.26f, -6.9f); g.Ball.linearVelocity = Vector3.zero;
await Task.Delay(200);
PinballInput.DebugLeft = true;
await Task.Delay(90);
var v = g.Ball.linearVelocity.magnitude;
return $"renderers flagged={bad.Count} {string.Join(",", bad.Take(5))} skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "none")} flipSpeed={v:F1}";
