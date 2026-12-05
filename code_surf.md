# Code surf: Pinpall

## Executive overview (for the CTO)

**What it is.** Pinpall is a polished neon 3D pinball game for **macOS and Apple TV**. It has a
full game loop: multiball, a wizard mode, a top-10 high score table, levels, missions, a daily
challenge, unlockable cosmetics, and a first-game tutorial. It can be played with a keyboard, an
Xbox controller, or the Siri Remote.

**How it's built.**

- **Unity 6** with the URP render pipeline. The only extra packages are Cinemachine (cameras),
  the Input System, and TextMesh Pro.
- **About 4,700 lines of C#** in 24 files, plus about 1,300 lines of editor tooling and automated
  play tests.
- **No art or audio assets.** The table, textures, materials, UI, music, and sound effects are
  all generated in code at startup.

| Area | Status |
|---|---|
| **Platforms** | macOS (standalone app) and Apple TV. The Apple TV build has its own lower-power render profile |
| **App size (Apple TV)** | ~60 MB, down from 144 MB after removing unused packages, stripping symbols, and dropping Top Shelf art |
| **Backend / network** | None. Fully offline. Scores and progress are stored locally on the device |
| **Analytics / ads / IAP** | None |
| **Deployment** | A scripted Xcode build and weekly auto-install on the Apple TV (personal developer profile). Not on the App Store |
| **Testing** | Automated play-test scripts drive the running game through the Unity Editor CLI. No unit tests and no CI |

**Architecture in one paragraph.** One central component, `PinballGame`, builds the world at
startup and owns all game state and rules. Table pieces (bumpers, flippers, targets, ramp) are
small physics sensors that report events to it. Presentation (UI, particles, camera, the "wow"
effects), audio, input, and persistence are separate modules that it drives. This keeps the rules
in one place and makes behaviour easy to follow and tune. The trade-off is one large class (about
1,460 lines).

**Key technical choices.**

- **Procedural everything.** It gives a tiny asset footprint and a consistent look from one
  colour palette, and the whole game is diffable in Git. The trade-off is that art changes need
  code changes.
- **240 Hz physics** on every platform for a tight ball feel. The Apple TV profile saves GPU
  instead: lower render scale and cheaper reflections and post-effects.
- **Adaptive music** built from four synthesized stems, mixed live to match the game state.

**Risks and next steps.**

1. **No CI or unit tests.** The play-test scripts exist but are run by hand. Running them in CI
   would catch regressions.
2. **`PinballGame` is large.** Splitting it into rules, ball management, and progression UI
   would make the code easier to work on as the game grows.
3. **App Store readiness.** It would need a paid developer account, Top Shelf artwork (removed to
   save size), and privacy and age-rating metadata.
4. **Local-only progress.** Scores and progress don't sync across devices. iCloud or Game Center
   would be the natural next step.

---

A guided tour of the codebase, from the big picture down to the details. Read it top to bottom
the first time. Later, jump to the section you need.

Pinpall is a neon 3D pinball game in Unity 6 (URP). It runs on macOS and Apple TV. Almost
everything is made in code: the table, materials, textures, music, sound effects, and UI. The
scene `Assets/Scenes/Pinball.unity` holds a single GameObject with one component, `PinballGame`.
That component builds the rest of the world when the game starts.

About 4,700 lines of game code live in `Assets/Scripts/` (24 files). About 1,300 lines of
editor tooling live in `AgentScripts/`.

---

## 1. The big picture

```mermaid
flowchart TD
    subgraph Core
        PG[PinballGame<br/>state machine + rules + scoring]
        IN[PinballInput<br/>keyboard / gamepad / Siri Remote]
    end
    subgraph World
        TB[TableBuilder<br/>geometry, colliders, lamps]
        PT[ProceduralTextures]
        PAL[Palette<br/>art bible colours]
        PARTS[Table parts<br/>Flipper, Plunger, PopBumper, Slingshot,<br/>Spinner, DropTarget, Rollover, RampTop, Drain]
        GL[Glow<br/>emissive lamps]
    end
    subgraph Presentation
        HUD[Hud<br/>all UI]
        FX[Fx<br/>sparks, confetti, score popups]
        SP[Spectacle<br/>hit-stop, slow-mo, shockwaves, post-FX punch]
        LS[LampShow<br/>neon chase, heat, colour floods]
        CM[Cinemachine cameras + post-FX volume]
    end
    subgraph Audio
        MU[Music<br/>adaptive stems]
        CO[Composer<br/>offline synth]
        SFX[Sfx<br/>synth SFX + volume settings]
    end
    subgraph Persistence
        PR[Progress<br/>XP, missions, daily, cosmetics]
        HS[HighScores<br/>top 10]
    end

    PG -->|builds| TB
    TB --> PT
    TB --> PARTS
    TB --> GL
    PARTS -->|events: OnRollover, OnDrain, Score...| PG
    IN --> PG
    IN --> PARTS
    PG --> HUD
    PG --> FX
    PG --> SP
    PG --> MU
    MU --> CO
    PG --> SFX
    PARTS --> SFX
    PG --> PR
    PG --> HS
    PAL -.-> TB & HUD & FX & SP
```

Key ideas:

- **One owner.** `PinballGame` is a singleton (`PinballGame.I`). It creates every other system,
  owns the game state, and holds all the rules. Other scripts don't talk to each other directly.
  They report to `PinballGame`, and it decides what happens.
- **Table parts are dumb sensors.** A bumper or rollover handles its own physics reaction (kick,
  flash, sound). It then calls one hook on `PinballGame`, such as `Score`, `OnRollover`, or
  `OnRampMade`. All rules and scoring live in one place.
- **Everything is generated.** There are no prefabs, models, image files, or audio files. The
  only assets are two material templates in `Assets/Resources/`, which keep the URP shader
  variants in player builds, plus the TextMesh Pro font.
- **One palette.** `Palette.cs` is the art bible ("Midnight Arcade"). Every colour comes from it.
  Table themes recolour the table at runtime by mapping the palette roles to new colours.

---

## 2. Boot sequence

What happens when the scene loads (`PinballGame.Awake`, then `Start`):

1. **Global settings.** Frame rate (120, or 60 on Apple TV), physics at **240 Hz**
   (`fixedDeltaTime = 1/240`, `maximumDeltaTime = 1/15` so a hitch can't trigger a long catch-up stall), and tilted gravity `(0, -24, -8)`. The −Z part rolls the ball
   towards the flippers. The game also loads the best score.
2. **`BuildLighting`** adds one dim, cool directional key light, trilight ambient, and
   exponential fog. There is no skybox.
3. **`BuildCamera`** adds the main camera with a `CinemachineBrain`, plus two virtual cameras:
   - *CM Gameplay*: high and angled down the table. It follows a `focus` point that slides along
     the table towards the ball closest to the flippers (`LateUpdate`).
   - *CM Title*: slowly orbits the cabinet. Switching between them is done by priority, with a
     1.2 s ease-in-out blend.
   - A `CinemachineImpulseSource` for camera shake.
4. **`BuildPostFx`** creates one global URP volume: neutral tonemapping, bloom with procedural
   lens dirt, vignette, colour grading, split toning, film grain, chromatic aberration, and depth
   of field.
5. **Audio.** Adds the `Sfx` and `Music` components. `Music` starts rendering the songs on a
   worker thread right away.
6. **`TableBuilder.Build`** builds the whole table (section 3). `ApplyPhysicsFeel` then pushes the
   tuning values from the Inspector into the parts.
7. **Balls.** Creates three ball rigidbodies (the maximum for multiball). Each one is a chrome
   sphere with a trail and a point light. They start inactive.
8. **`BuildReflections`** adds a real-time, box-projected reflection probe over the table. It is
   re-rendered by script every 0.25 s and time-sliced per face, so the neon shows in the glossy
   playfield and the chrome balls.
9. **Effects and UI.** Creates `Fx`, then `Spectacle`, then `Hud`.
10. **Apple TV profile** (`ApplyDeviceProfile`, only when `LowPowerDevice`): vsync at 60 fps,
    render scale for about 1440p, shorter shadow distance, no MSAA, FXAA instead of SMAA, a
    128 px reflection probe refreshed every 0.5 s, and no depth of field or film grain. Physics
    stays at 240 Hz because the ball feel depends on it.
11. **`Start`** applies the chosen theme and ball skin, subscribes to mission completions, enters
    the Title state, and fades in.

---

## 3. The world: `TableBuilder`

`TableBuilder` is a plain C# class, not a MonoBehaviour. It builds the table under one root
transform.

**Table space:** the playfield surface is at `y = 0`. It spans `x ∈ [-5, 5]` and
`z ∈ [-10.3, 10]`. The player end (flippers and drain) is at **−Z**. The plunger lane is
`x ∈ [4.2, 5]`, and the ball spawns at `(4.64, 0.26, -9.6)`.

Build order and what each step adds:

| Step | Adds |
|---|---|
| `BuildCabinet` | Playfield, carbon-fibre cabinet body, rails with glow strips, chrome lockdown bar, side art, and a backbox with marquee |
| `BuildPlayfieldSurface` | A quad with the procedural playfield art. The line work doubles as an emission map. Also a printed logo |
| `BuildArcadeRoom` | A dim, fogged back wall with neon tubes and silhouettes of neighbouring cabinets, so the table stays the hero |
| `BuildPlayfieldArt` | Inlay rings, chevrons, and the "shoot again" lamp |
| `BuildWalls` | Outer walls and the top arc (22 segments) as polylines with rounded joints, so the ball never catches on a seam |
| `BuildSlingshots` | Two triangular kickers above the flippers, with inlanes that feed the flippers |
| `BuildBumpers` | Pop bumper cluster |
| `BuildTopLanes` | Rollover lanes at the top |
| `BuildFlippers` | Two flippers (custom extruded meshes) with kinematic rigidbodies |
| `BuildCenterPost` | An easy-mode post that blocks drains straight down the middle |
| `BuildPlungerAndDrain` | Plunger rod and the drain trigger |
| `BuildRamp` | A raised left ramp. A trigger at the top (`RampTop`) hands the ball to a scripted **habitrail** ride back to the left inlane (`HabitrailPath`) |
| `BuildSpinner` | Spinner in the left orbit lane |
| `BuildDropTargets` | Bank of three targets on the right, each with an insert lamp in front |
| `BuildGlass` | The glass over the table |

Helpers worth knowing:

- **`Box`, `Cyl`, `Segment`, `SlopedBox`, `Polyline`, `Tube`** create primitives. Purely visual
  pieces lose their collider. Cylinders swap the default capsule collider for an accurate mesh
  collider.
- **`Prism` and `FlipperMesh`** extrude convex 2D outlines into flat-shaded meshes.
- **`NewLit`, `NewTextured`, and `NewParticleMaterial`** clone the templates in `Resources/`.
  Cloning (instead of `new Material(shader)`) makes sure player builds keep the shader variants
  for emission, normal maps, and particles.
- **`AddGlow` and `AddGlowShared`** attach a `Glow` driver to an emissive material. Rail caps
  share one driver per material, which keeps them cheap.

`ProceduralTextures` paints every texture at startup and caches it lazily: the playfield art
(1024×2048 with nebula FBM, a synthwave grid, radar rings, a sunburst, and stars), plus its glow
map, brushed metal and carbon fibre with normal maps, a soft particle dot, a shockwave ring, and
the bloom lens dirt.

---

## 4. Table parts: physics sensors

Each part is a small MonoBehaviour that `TableBuilder` attaches. They share one pattern: react
physically, flash the lamp, play a sound, then call `PinballGame`.

| Part | Trigger | Physics | Reports |
|---|---|---|---|
| `Flipper` | `PinballInput.Left/Right` in `FixedUpdate` | Rotates a kinematic rigidbody with `MoveRotation` at `speed` °/s between the rest and active angles | `OnFlipperPressed(left)` on press |
| `Plunger` | Hold `PinballInput.Plunger` | Charges 0→1 over 0.6 s and pulls the rod back. On release, the launch speed is lerped between min (24, enough to clear the lane even on a tap) and max | `Launch(speed)` |
| `PopBumper` | `OnCollisionEnter` | Pushes the ball radially with at least `kick` and damps the tangential part | `Score(100)`, plus `Spectacle.Ring` and `Progress.Add(Bumpers)` |
| `Slingshot` | `OnCollisionEnter` | Kicks along `kickDir`, but only when the ball hits the inner face | `Score(10)` and a ring |
| `Spinner` | `OnTriggerEnter` | Spin speed is proportional to the ball's Z speed and decays with friction | `ScoreQuiet(50)` per half turn. `OnOrbitShot` if the ball went fast up the orbit |
| `DropTarget` | `OnCollisionEnter` | Sinks into the playfield and turns off its collider. `Raise()` brings it back | `OnDropTarget` |
| `Rollover` | `OnTriggerEnter` | None (it is a lamp you lit or didn't) | `OnRollover` |
| `RampTop` | `OnTriggerEnter` | None | `OnRampMade` |
| `Drain` | `OnTriggerEnter` | None | `OnDrain` |

`Glow` is the shared lamp driver. It has an idle level and a `Flash()` peak that decays
exponentially, with an optional small scale "pop" and an optional real `Light` that follows the
level. The game drives lamps by changing `idle`, for example to blink the lit ramp or the
skill-shot lane.

---

## 5. Core loop: `PinballGame`

### State machine

```mermaid
stateDiagram-v2
    [*] --> Title
    Title --> Playing: Start
    Playing --> Paused: Pause
    Paused --> Playing: Resume
    Paused --> Playing: Restart
    Paused --> Title: Quit
    Playing --> Ended: last ball drained
    Ended --> Playing: Start
    Ended --> Title: Back
```

`Update` calls `PinballInput.Tick()` and then handles the current state:

- **Title:** Start begins a game. Left/right changes the table theme (and its song), and up/down
  changes the ball skin. Both are gated by player level.
- **Playing:** pause and nudge. Nudge has a cooldown, kicks every free ball up-table, and shakes.
- **Paused:** `timeScale = 0`. A five-item menu: Resume, Music volume, SFX volume, Restart, and
  Quit.
- **Ended:** high-score initials entry if the score made the top 10, then start again or back.

On every frame it also: counts the displayed score up towards the real score (it never snaps),
updates the plunger power bar and the lamp blinks, and runs `UpdateGuidance` (section 5.4).

`FixedUpdate` watches each active ball:

- A ball that leaves the table bounds gets served again without penalty.
- A ball that sits still for 3 s outside the lane gets a random push.
- During multiball, balls resting in the plunger lane launch themselves.

### Ball lifecycle

`ServeBall` parks ball 0 in the lane and arms **ball save** and the **skill shot**. `Launch`
starts the ball save timer (10 s, or 20 s in the tutorial) and opens a 5 s skill-shot window.
`OnDrain` decides in this order:

1. **Ball save active?** Save the ball. Relaunch it automatically during multiball or overdrive,
   otherwise park it again.
2. **More balls in play?** Remove this one. When one is left, multiball ends.
3. **Last ball:** `DrainRoutine` turns overdrive off, dips the music, and waits 1.6 s. Then it
   either uses an extra ball ("SHOOT AGAIN"), serves the next ball, or calls `EndGame`.

`EndGame` ranks the score, shows the summary (XP, missions, level up, unlocks), and starts
initials entry if the score made the table.

### Rules and scoring

Every point goes through `Score` (with a popup and a burst) or `ScoreQuiet` (spinner). Both
multiply by `Multiplier` (1–5), and by 3 during overdrive.

| Feature | How it works |
|---|---|
| **Top lanes** | Rolling over a lane lights it. Flippers rotate the lit pattern ("lane change"). When all are lit, the multiplier goes up by 1 and you get a bonus |
| **Skill shot** | A random lane blinks at serve, and the flippers move it. Hit it within 5 s of launch for 15,000 |
| **Drop targets** | Knocking down all three gives a bonus, counts as a combo shot, and **lights the ramp** |
| **Ramp** | Unlit: 2,500 points. Lit: **multiball**. During multiball: **jackpot** (25,000). During overdrive: **super jackpot** (100,000). Each ramp shot triggers the habitrail ride |
| **Multiball** | Every spare ball is fed into the lane and launched. 10 s ball save. Different music |
| **Overdrive** (wizard mode) | Unlocked after 2 multiballs. The next lit ramp starts it instead of multiball: 30 s, every score ×3, all lamps gold, music pitched up, and ball save for the whole mode. At the end it shows the overdrive total |
| **Combos** | Ramp, orbit, and target-bank shots within 4 s of each other chain into a combo, which gives `2500 × combo × multiplier` |
| **Extra balls** | At 75k, 200k, and 400k |
| **Milestones** | Every 50,000 (`milestoneEvery`): a banner in the next neon colour, confetti, a tier-0.4 moment, and a lamp flood. Skipped on the frame an extra ball lands |
| **Orbit** | A fast pass through the spinner lane gives 1,000 and counts as a combo shot |

Big events call `Spectacle.I.Moment(position, colour, tier)`. The tier, from about 0.3 for lanes
to 1.0 for overdrive, scales how big the moment feels (section 6).

### Guidance and tutorial

The game always tells the player one clear next goal. `UpdateGuidance`:

- Shows a **goal line** at the bottom of the HUD that depends on the state: launch, lit ramp,
  multiball, or overdrive countdown. Otherwise it cycles every 5 s between "targets", "lanes",
  and "overdrive progress".
- Blinks the target lamps while the bank is the current goal.
- Runs the **first-game coach** (`UpdateCoach`) with four steps: plunger, flip, targets, ramp.
  When it finishes it sets `Progress.TutorialDone`.
- Grants extra balls and records the game score for missions.

Button names in prompts follow the last device used (`Hud.LaunchKey`, `Hud.FlipKeys`): SPACE, A,
or CLICK.

---

## 6. Presentation

### `Hud`: all UI

One Screen Space Overlay canvas, so film grain, chromatic aberration, and bloom touch only the 3D
scene and text stays crisp. It is built in code with TextMesh Pro.

- **Gameplay:** score, ball count, multiplier, centre messages, goal line, and plunger power bar.
- **Title:** best score, the top-10 table on the right, the player panel on the left (level, XP
  bar, missions, daily challenge), and the theme and ball pickers.
- **Pause, Game over:** a summary, the board, and initials entry.
- **Overlays:** fade, flash, queued toasts (mission complete), and coach text.
- **Helpers:** `Message`, `Flash`, `Punch`, `PopBanner`. All of them tween with **unscaled** time
  through `Ease.Tween`, so they still animate during pause and slow-mo.

### `Fx`: pooled feedback

Pooled particle systems and text, with no `Instantiate` or `Destroy` per event: spark `Burst`,
`Confetti`, `FloatText` score popups, and slowly drifting dust motes in the light above the
table.

### `Spectacle`: the "wow" layer

One manager, so effects never fight each other:

- **`Ring`** draws a flat shockwave on the playfield. Small hits use it (bumpers, slingshots).
- **`Moment(tier)`** is for big events. It adds:
  - **Hit-stop:** only at tier ≥ 0.75; `timeScale` drops to 0.05 for 40–50 ms.
  - **Slow-mo:** only at tier ≥ 0.9; it holds 0.5× and then eases back to 1× over ≤ 0.5 s.
  - **Player input wins:** any flipper press calls `PlayerActed`, which ends the effect and restores 1×, because time effects slow the flippers too.
  - **Post-FX punch:** bloom, chromatic aberration, and lens distortion pulse, then decay.
  - **Camera FOV kick.**
  - **Shockwave rings,** with a second delayed ring at tier ≥ 0.75.
  - **Light wave:** at tier ≥ 0.3, a ripple of lamp flashes spreads across the table from the
    hit point.
- **Ball trails:** the faster the ball, the longer and wider its trail and the brighter its halo.
- **Who owns time:** pause owns `timeScale`. If the state leaves Playing during a slow-mo,
  `Spectacle` aborts. `CancelTime()` is called on title and game start.

### `LampShow`: colour life

Drives a tint layer on the **decorative** lamps only (`TableBuilder.AmbientGlows`), never the
gameplay lamps (lanes, targets, ramp), so guidance stays readable. Colours come from
`Palette.Neon`, a loop of six art-bible neons (`Palette.NeonAt(t)`), and each lamp's place in the
chase comes from its position on the table.

| State | Look |
|---|---|
| Title | Slow neon sweep up the table (attract) |
| Play | Gentle drift; strength grows with the multiplier and **heat** (each `Score` adds heat, which decays) |
| Multiball | Fast, full-strength chase |
| Overdrive | Off, so the all-gold look shows |

`Spectacle.Moment` calls `LampShow.Burst(colour)`, so every big moment floods the table with its
colour. **Rainbow bumpers:** each pop-bumper hit steps to the next neon colour
(`NextBumperColor`), and the cap flash (`Glow.FlashTint`), ring and score popup all match.
`Glow` keeps the theme colour and layers `tint`/`tintAmount` and a self-fading flash tint on top,
preserving brightness.

### Look and themes

`ApplyLook` saves the original colour of every `Glow` once. It then remaps them through
`ThemeMap`, which recognises the palette roles Primary, Secondary, and Props by hue, swaps in the
theme's colours, and keeps the brightness. During overdrive every lamp turns gold (`Accent`).
`ApplyBallSkin` sets the ball material, trail gradient, and light colour from `Progress.Balls`.

---

## 7. Audio: everything is synthesized

### `Composer`: offline synth

Pure C# with no Unity API, so it can run on a worker thread. It renders a 16-bar loop as **four
sample-locked stereo stems**: drums, bass, harmony (supersaw pad, plus an arpeggio in the verse
and chord stabs in the chorus), and lead.

- **Songs are data:** tempo, a 4-note chord voicing and bass root per bar, and a melody. There are
  two: *Neon Ricochet* (A minor, 118 BPM) and *Chrome Horizon* (D minor, 126 BPM).
- **Pop form inside the loop:** bars 0–7 are the verse (a syncopated call-and-response hook).
  Bar 7 builds with a snare roll and a noise riser, and its last beat drops out kick, bass and
  stabs. Bars 8–15 are the chorus: an impact boom and crash, syncopated chord stabs, a held sub
  under bouncing octave bass, open hats, and the hook doubled an octave up. Section rules live in
  `IsChorus`/`InDropGap`.
- **Lead:** a "vocal chop" synth: detuned saws through three formant band-passes that cycle
  through sung vowels (ah/oh/ee/ay), with a pitch scoop into each note and delayed vibrato.
- **Drums:** punchy four-on-the-floor kick, layered clap with a short plate, swung 16th hats,
  woodblock perc, and triplet hat rolls at phrase ends.
- **Effects:** sidechain-style pump, ping-pong delay, and a Freeverb-style reverb. Both delay and
  reverb run two passes, so the tails wrap seamlessly around the loop.
- **Mix:** each stem is brought to a target loudness, then everything is normalised together.

### `Music`: adaptive soundtrack

Four looping `AudioSource`s are started with `PlayScheduled` at the same DSP time, which keeps
them sample-locked. Each **mood** sets target levels for the stems:

| Mood | Drums | Bass | Harmony | Lead | Extra |
|---|---|---|---|---|---|
| Title | 0 | 0.35 | 1 | 0 | |
| Play | 1 | 1 | 0.85 | 0.45 | |
| Multiball | 1 | 1 | 1 | 1 | |
| Overdrive | 1 | 1 | 1 | 1 | pitch 1.06 |
| Paused | (keeps the mix) | | | | low-pass at 700 Hz |
| Ended | 0 | 0 | 0.9 | 0.6 | |

`Dip()` sweeps the low-pass down to 500 Hz and back when a ball is lost. Changing the theme
changes the song: the old one fades out, the stems switch together, and the new one fades in.
The theme's song renders first, and the rest render one after another in the background.

### `Sfx`: sound effects plus volume settings

Thirteen clips are synthesized in `Awake` from small wave functions: bumper, sling, flipper,
rollover, launch, drain, sting, saved, click, target, spin, nudge, and jackpot. They play through
a round-robin pool of 12 sources with slight pitch variation. `Sfx.MusicGain` and `Sfx.SfxGain`
are stored in PlayerPrefs and are the pause-menu volume settings. Controller rumble is scaled by
the SFX volume too.

---

## 8. Input: `PinballInput`

A static class and the only place that reads devices (Input System). It exposes **intent**, not
keys: `Left`, `Right`, `Plunger`, `NudgePressed`, `StartPressed`, `PausePressed`, `BackPressed`,
the directions, and `ConfirmPressed`.

- **Keyboard and Xbox layout gamepad.** See the README for the full mapping.
- **Siri Remote (tvOS).** `ApplyRemoteMode` reports absolute touch positions while playing, so
  resting your thumb on the left or right half holds that flipper. In menus it reports relative
  swipes. Menu exits to the Home screen only from the title.
- **Device tracking.** `UsingGamepad` and `UsingRemote` follow the last device touched. The
  `DeviceChanged` event updates the on-screen prompts.
- **Text entry.** While entering initials, `TextEntry` turns off WASD and Space as menu keys and
  collects typed letters.
- **Rumble:** `Rumble(low, high, seconds)` and `StopRumble()`. Rumble stops when the game
  pauses, quits, or loses focus.
- **`Debug*` flags** let tools and tests press buttons from the CLI.

---

## 9. Persistence and meta progression

All of it lives in `PlayerPrefs`.

**`HighScores`:** a local top 10 stored as `HS0`…`HS9` = `"ABC|12345"`. It has `RankFor`,
`Insert`, the last initials used, and `Format`, which builds a rich-text table with highlighting
and the live entry cursor. It also migrates the old single best score.

**`Progress`** (`P_` keys):

- **XP and levels.** Going from level n to n+1 takes `600 + 300·(n−1)` XP. Score and missions
  give XP.
- **Missions.** There are always three active missions drawn from a pool of 15. Examples: "hit 3
  ramps", "start overdrive" (level 3 and up), and "score 60,000 in one game". Some count over all
  games and some count within one game (`perGame`). Finished missions are replaced at game end.
- **Daily challenge.** It is chosen deterministically from the date (everyone gets the same one),
  and there is a streak counter.
- **Cosmetics.** Five table themes (MIDNIGHT, SUNSET, TOXIC, GLACIER, ROYAL) and five ball skins
  (CHROME, GOLD, PLASMA, RUBY, VOID). Each unlocks at a set level.
- **Hooks.** The game calls `Add(Stat)` from parts and rules, plus `SetMax(GameScore)`,
  `BeginGame`, `MarkGameStart`, and `EndGame(score)`. `EndGame` returns a `GameSummary` for the
  game-over screen. The `MissionCompleted` event shows a toast during play.

---

## 10. Small utilities

- **`Palette`:** the art bible. Ink playfield, indigo rails, cyan Primary, pink Secondary,
  violet Props, gold Accent, and steel-white Light.
- **`Ease`:** `OutCubic`, `OutBack`, `OutElastic`, and the coroutine `Tween`, which uses unscaled
  time by default.
- **Static reset.** Several classes have a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`
  `ResetStatics()`. With Fast Enter Play Mode, statics survive between play sessions in the
  Editor, so they are reset explicitly.

---

## 11. Following one event end to end

What happens when the ball hits a pop bumper:

1. PhysX calls `PopBumper.OnCollisionEnter`.
2. The bumper sets the ball's velocity to a radial kick and calls `Glow.Flash()` (the lamp peaks
   and pops).
3. `Spectacle.Ring` draws a cyan shockwave on the playfield, and `Sfx.Play(Bumper)` plays the
   synthesized thump.
4. `PinballGame.Score(100, ...)` multiplies the points by the multiplier (and by 3 in overdrive),
   adds them to `ScoreValue`, and then:
   - calls `Fx.Burst` (sparks) and `Fx.FloatText` ("+100")
   - shakes, which sends both a Cinemachine impulse and controller rumble
   - calls `Hud.Punch` on the score text
5. `Progress.Add(Stat.Bumpers)` may complete a mission. That fires a toast and a sound.
6. Over the next frames, `Update` counts the displayed score up to the new value.

Bigger events, such as a ramp shot while the ramp is lit, follow the same path. In addition they
start coroutines (`StartMultiball`, `HabitrailRide`), change the music mood, and call
`Spectacle.Moment` for hit-stop, slow-mo, and a light wave.

---

## 12. Tooling: `AgentScripts/` and `Tools/`

`AgentScripts/` sits outside `Assets/`, so it is not compiled into the game. The scripts run in
the Editor through the `com.unity.pipeline` CLI, for example
`unity command script eval --file AgentScripts/X.cs`.

| Group | Scripts | What they do |
|---|---|---|
| Setup | `SetupScene`, `MakeMaterials` | Create the one-component scene and the material templates in `Resources/` |
| Builds | `BuildMac`, `BuildTvOS` | Build `Builds/Pinpall.app`, or export the Xcode project to `atv_build/`. `BuildTvOS` also sets the bundle id, signing, and Managed Stripping High. After any tvOS build, `Assets/Editor/TvOSXcodeFixes.cs` patches the Xcode project to clear its warnings (opaque Top Shelf placeholders, IL2CPP libc++/libtool noise, run-script phase, UnityFramework deprecations, recommended-settings prompt) |
| App icon | `RenderTvOSArt` (Play mode), `AssignTvOSArt` (Edit mode) | Render the layered tvOS icon from the live table, then assign it |
| Play tests | `Test*` (Flow, Gameplay, Features, Multiball, ScoresWizard, Retention, Spectacle, Gamepad, Music…) | Drive the running game through the `Debug*` input flags and the public state, then check the results |
| Debugging | `Trace*`, `Show*`, `Scan`, `DbgTex`, `AnalyzeMusic`, `RetA/RetB` | One-off probes and screenshot setups |

`Tools/daily-deploy.sh` builds `atv_build/` with `xcodebuild` (symbols stripped) and installs the
app on the Apple TV with `devicectl`. `Tools/install-daily-deploy.sh` schedules it with launchd
once a week, so a free developer profile never expires. For build steps and app-size rules, see
the README.

---

## 13. Where to start for common changes

| You want to… | Look at |
|---|---|
| Tune the physics feel | The `[Header("Physics feel")]` fields on `PinballGame`, `ApplyPhysicsFeel`, and the ball's `PhysicsMaterial` in `CreateBall` |
| Change scoring or rules | `[Header("Scoring")]` and the scoring hooks section of `PinballGame` |
| Add a table feature | Build it in `TableBuilder`, write a small part script that calls a new hook on `PinballGame`, and add a `Stat` if missions should count it |
| Add a mission, theme, or ball | The `Pool`, `Themes`, and `Balls` arrays in `Progress` |
| Change colours | `Palette` (the art bible). Avoid colour literals |
| Change the music | The song data in `Composer` (chords, roots, melody) and the mood mixes in `Music` |
| Change the UI | `Hud.Build`, and the texts that `PinballGame` fills in (`RefreshTitle`, `PlayerPanel`, `ShowSummary`) |
| Tune Apple TV performance | `PinballGame.ApplyDeviceProfile` |
