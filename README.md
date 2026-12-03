# Pinpall

A neon pinball game built in Unity 6 (URP, 3D). The whole table is generated in code: playfield, rails, bumpers, ramp, textures, and materials. The music and sound effects are synthesized at runtime too.

## Features

- A procedurally built table with pop bumpers, slingshots, rollovers, a spinner, drop targets, and a ramp
- Multiball and an **OVERDRIVE** wizard mode
- An adaptive stem soundtrack (*Neon Ricochet*, plus a second track) that follows the action on the table
- Synthesized SFX, particles, glow, reflections, and post-processing
- A top-10 high score table with initials entry
- Player levels, missions, a daily challenge, cosmetics, and a tutorial/coach
- Keyboard and Xbox controller support, with rumble

## Controls

| Action        | Keyboard                       | Xbox controller   |
|---------------|--------------------------------|-------------------|
| Left flipper  | Left Shift / Z / ← / A         | LB / LT           |
| Right flipper | Right Shift / / / → / D        | RB / RT           |
| Plunger (hold)| Space / ↓ / S                  | A / D-pad down    |
| Nudge         | ↑ / W / N                      | Y / X             |
| Pause         | Esc / P                        | Menu              |
| Back          | Esc                            | B                 |
| Menus         | Arrows / WASD, Enter / Space   | D-pad / stick, A  |

## Getting started

1. Install **Unity 6000.6.10f1**. Add macOS Build Support if you want to make builds.
2. Open this folder in Unity Hub.
3. Open `Assets/Scenes/Pinball.unity` and press Play.

### Building (macOS)

`AgentScripts/BuildMac.cs` contains `BuildMac.Run()`, which configures the player settings and builds `Builds/Pinpall.app`.

## Project layout

```
Assets/
  Scenes/Pinball.unity     main scene
  Scripts/                 all game code
    PinballGame.cs         game loop, modes, scoring
    TableBuilder.cs        procedural table construction
    PinballInput.cs        keyboard + gamepad input
    Flipper, Plunger, PopBumper, Slingshot, Spinner,
    DropTarget, Rollover, RampTop, Drain   table parts
    Music.cs, Composer.cs, Sfx.cs          synthesized audio
    Hud.cs                 UI / menus
    HighScores.cs, Progress.cs             persistence, levels, missions
    Fx.cs, Glow.cs, ProceduralTextures.cs, Palette.cs   visuals
  Resources/               shared materials
AgentScripts/              editor scripts for scene setup, builds, and automated play tests
```
