using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 30, timeoutMs: 30000);
var g = PinballGame.I;
var sb = new System.Text.StringBuilder();
// Prefer the real Xbox layout if this platform registers one.
string layout = InputSystem.ListLayouts().FirstOrDefault(l => l.StartsWith("XboxGamepadMacOS")) ?? "Gamepad";
var pad = (Gamepad)InputSystem.AddDevice(layout);
pad.MakeCurrent();
var held = new System.Collections.Generic.Dictionary<UnityEngine.InputSystem.Controls.AxisControl, float>();
void Flush()
{
    using (StateEvent.From(pad, out var ev))
    {
        foreach (var kv in held) kv.Key.WriteValueIntoEvent(kv.Value, ev);
        InputSystem.QueueEvent(ev);
    }
}
async Task Set(UnityEngine.InputSystem.Controls.AxisControl c, float v) { held[c] = v; Flush(); await Task.Delay(120); }
async Task Release() { foreach (var k in held.Keys.ToList()) held[k] = 0f; Flush(); held.Clear(); await Task.Delay(120); }
sb.Append($"bgBehavior={InputSystem.settings.backgroundBehavior} editorInput={InputSystem.settings.editorInputBehaviorInPlayMode} focused={Application.isFocused}\n");
try
{
    sb.Append($"layout={layout} current={Gamepad.current == pad}\n");
    await Set(pad.buttonSouth,1); await Release();
    await Task.Delay(300);
    sb.Append($"A on title -> state={g.State} usingPad={PinballInput.UsingGamepad} goal='{g.Ui.GoalText.text}'\n");

    await Set(pad.rightTrigger,1);
    bool rt = PinballInput.Right;
    await Release(); await Set(pad.leftShoulder,1);
    bool lb = PinballInput.Left;
    await Release();
    sb.Append($"RT->right={rt} LB->left={lb} released={!PinballInput.Left && !PinballInput.Right}\n");

    await Set(pad.buttonSouth,1);
    bool plunger = PinballInput.Plunger;
    await Task.Delay(700);
    await Release(); await Task.Delay(1200);
    sb.Append($"hold A -> plunger={plunger}, after release ball z={g.Ball.position.z:F1} v={g.Ball.linearVelocity.magnitude:F1}\n");

    await Set(pad.startButton,1); await Release();
    sb.Append($"Menu -> state={g.State} timeScale={Time.timeScale} pausePrompt='{g.Ui.PausePrompt.text}'\n");
    await Set(pad.dpad.down,1); await Release();
    await Set(pad.buttonEast,1); await Release();
    sb.Append($"B -> state={g.State}\n");
}
finally { InputSystem.RemoveDevice(pad); PinballInput.StopRumble(); }
return sb.ToString();
