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
- Runs on macOS and Apple TV (Siri Remote or controller)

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

### Siri Remote (Apple TV)

| Action        | Siri Remote                                           |
|---------------|-------------------------------------------------------|
| Flippers      | Rest your thumb on the left / right half of the touch surface |
| Plunger       | Click                                                 |
| Nudge         | Play/Pause                                            |
| Pause / Back  | Menu (exits to the Home screen only from the title)   |
| Menus         | Swipe and click                                       |

## Getting started

1. Install **Unity 6000.6.10f1**. Add macOS and/or tvOS Build Support if you want to make builds.
2. Open this folder in Unity Hub.
3. Open `Assets/Scenes/Pinball.unity` and press Play.

### Building (macOS)

`AgentScripts/BuildMac.cs` contains `BuildMac.Run()`, which configures the player settings and builds `Builds/Pinpall.app`.

### Building (Apple TV)

1. Run `AgentScripts/BuildTvOS.cs` in the Editor (Edit mode, not Play mode), for example
   `unity command --project-path . script eval --file AgentScripts/BuildTvOS.cs`.
   It exports the Xcode project to `atv_build/` (not in Git) and switches the Editor back to macOS.
2. Build and install with `Tools/daily-deploy.sh --now`, or open `atv_build/Unity-iPhone.xcodeproj`,
   pick your team, and Run.

`Tools/install-daily-deploy.sh` sets up a launchd job that rebuilds and reinstalls the app on the
Apple TV once a week, so that a free developer profile never expires. It builds from the existing
`atv_build/`, so export from Unity first when the game has changed.

The app icon is rendered from the live table: `AgentScripts/RenderTvOSArt.cs` (Play mode) writes
the layers to `Assets/AppIcons/`, and `AgentScripts/AssignTvOSArt.cs` (Edit mode) assigns them.

#### App size

The Apple TV app is about 60 MB. These keep it small:

- Only the packages and engine modules the game uses are in `Packages/manifest.json`.
- The tvOS build uses Managed Stripping Level **High** (set by `BuildTvOS.cs`). Methods called only
  by name, such as through `InvokeRepeating`, need `[Preserve]`. Engine components the code never names,
  such as the colliders `CreatePrimitive` adds, must be kept in `Assets/link.xml`.
- `daily-deploy.sh` strips symbols (`DEPLOYMENT_POSTPROCESSING=YES STRIP_INSTALLED_PRODUCT=YES`).
  The symbols are kept in `.dSYM` files next to the app. A plain Run from Xcode skips this and gives
  an app about 18 MB larger.
- There is no Top Shelf artwork (it took about 18 MB). `Assets/Editor/TvOSXcodeFixes.cs` fills Unity's
  transparent placeholders with solid colour after each tvOS build, which costs nothing in size.
  The App Store requires real artwork. The same script also clears the other Xcode warnings
  (see its header comment).
- In Xcode, don't click **Update to recommended settings** on the exported project. It turns on
  User Script Sandboxing and the Module Verifier, which break Unity's IL2CPP script and framework
  headers. `TvOSXcodeFixes.cs` keeps them off and stops the prompt from appearing.

## Project layout

For a guided tour of the code (architecture, game loop, rules, audio, and an executive overview), see [`code_surf.md`](code_surf.md).

```
Assets/
  Scenes/Pinball.unity     main scene
  Scripts/                 all game code
    PinballGame.cs         game loop, modes, scoring
    TableBuilder.cs        procedural table construction
    PinballInput.cs        keyboard, gamepad, and Siri Remote input
    Flipper, Plunger, PopBumper, Slingshot, Spinner,
    DropTarget, Rollover, RampTop, Drain   table parts
    Music.cs, Composer.cs, Sfx.cs          synthesized audio
    Hud.cs                 UI / menus
    HighScores.cs, Progress.cs             persistence, levels, missions
    Fx.cs, Glow.cs, ProceduralTextures.cs, Palette.cs   visuals
    Spectacle.cs, Ease.cs  hit-stop, slow-mo, shockwaves, easing
  AppIcons/                tvOS app icon layers
  Resources/               shared materials
AgentScripts/              editor scripts for scene setup, builds, and automated play tests
Tools/                     weekly Apple TV build and install (launchd)
```
