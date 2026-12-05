using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum GameState { Title, Playing, Paused, Ended }

// The single scene component. Builds the table, camera, lighting, post FX, audio and UI at startup,
// then runs the Title -> Playing <-> Paused -> Ended loop.
public class PinballGame : MonoBehaviour
{
    public static PinballGame I { get; private set; }

    [Header("Rules")]
    public int ballsPerGame = 3;
    public float ballSaveSeconds = 10f;
    public float multiballSaveSeconds = 10f;
    public int maxBalls = 3;

    [Header("Physics feel")]
    public Vector3 gravity = new(0f, -24f, -8f);     // weighty, with a little more reaction time
    public float flipperSpeed = 3200f;                // degrees per second
    public float bumperKick = 15f;
    public float slingKick = 12f;
    public float ballMaxSpeed = 40f;
    public float plungerMax = 33f;
    public float nudgeStrength = 2.6f;
    public float nudgeCooldown = 0.6f;

    [Header("Scoring")]
    public int rolloverPoints = 500;
    public int laneCompleteBonus = 5000;
    public int rampPoints = 2500;
    public int jackpotPoints = 25000;
    public int dropBankBonus = 3000;
    public int maxMultiplier = 5;
    public int skillShotPoints = 15000;
    public int comboPoints = 2500;
    public float comboWindow = 4f;
    public int[] extraBallAt = { 75000, 200000, 400000 };
    public int milestoneEvery = 50000;                  // banner + confetti + lamp flood each time
    [Header("Overdrive (wizard mode)")]
    public int overdriveAfterMultiballs = 2;
    public float overdriveSeconds = 30f;
    public int overdriveScoreMultiplier = 3;
    public int superJackpotPoints = 100000;

    public GameState State { get; private set; } = GameState.Title;
    public int ScoreValue { get; private set; }
    public int BallNumber { get; private set; }
    public int Multiplier { get; private set; } = 1;
    public int HighScore { get; private set; }
    public TableBuilder Table { get; private set; }
    public Hud Ui { get; private set; }
    public Fx Effects { get; private set; }
    public bool RampLit { get; private set; }
    public bool Multiball => active.Count > 1 || multiballStarting;
    public int ActiveBalls => active.Count;
    public IReadOnlyList<Rigidbody> ActiveBallList => active;

    // Primary ball (first in play) — kept for tools and tests.
    public Rigidbody Ball => active.Count > 0 ? active[0] : balls.Count > 0 ? balls[0] : null;

    readonly List<Rigidbody> balls = new();
    readonly List<Rigidbody> active = new();
    readonly Dictionary<Rigidbody, float> stillTimers = new();
    float displayedScore;
    float ballSaveUntil = -1f;
    bool ballSaveArmed, draining, multiballStarting;
    float lastNudge = -10f;
    // skill shot / combos / extra balls / goal hint
    int skillLane;
    bool skillArmed;
    float skillUntil = -1f;
    int combo;
    float lastShotTime = -10f;
    int extraBalls, nextExtra;
    string lastGoal;
    public int Combo => combo;
    public int ExtraBalls => extraBalls;
    public bool SkillShotArmed => skillArmed;
    public int SkillLane => skillLane;

    // Overdrive: wizard mode unlocked by playing multiballs.
    int multiballsPlayed;
    bool overdrive;
    int nextMilestone = 50000;
    float overdriveUntil;
    int overdriveTotal;
    Glow[] tintGlows;
    Color[] tintGlowColors, tintLampColors;
    public bool Overdrive => overdrive;
    public bool OverdriveReady => !overdrive && multiballsPlayed >= overdriveAfterMultiballs;
    public int MultiballsPlayed => multiballsPlayed;
    public float OverdriveSecondsLeft => overdrive ? Mathf.Max(0f, overdriveUntil - Time.time) : 0f;

    // High-score initials entry (game-over screen).
    bool entering;
    int entryRank, entryPos;
    readonly char[] entryChars = new char[3];
    public bool EnteringInitials => entering;

    // Tutorial coach (first game only).
    int coachStep = -1, coachFlips;
    float coachSince;
    int lastProgressScore;
    public int CoachStep => coachStep;
    Color[] baseGlowColors, baseLampColors;
    int pauseIndex;
    Transform focus;
    CinemachineCamera gameCam, titleCam;
    CinemachineImpulseSource impulse;
    Glow shootAgainLamp;
    float titleOrbit;
    Camera mainCam;
    VolumeProfile postProfile;

    // Fast Enter Play Mode keeps statics alive between sessions; reset them explicitly.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        I = null;
        PinballInput.DebugLeft = PinballInput.DebugRight = PinballInput.DebugPlunger = PinballInput.DebugNudge = false;
    }

    // Apple TV (and anything else flagged low-power) gets a lighter render profile; see ApplyDeviceProfile.
    // Settable from tools to preview the profile in the Editor.
    public static bool LowPowerDevice = Application.platform == RuntimePlatform.tvOS;

    void Awake()
    {
        I = this;
        Application.targetFrameRate = LowPowerDevice ? 60 : 120;
        Time.fixedDeltaTime = 1f / 240f;
        // After a hitch, don't run dozens of 240 Hz steps to catch up (that is a visible stall).
        Time.maximumDeltaTime = 1f / 15f;
        Physics.gravity = gravity;
        Physics.defaultMaxDepenetrationVelocity = 6f;
        HighScore = HighScores.Best;

        BuildLighting();
        BuildCamera();
        BuildPostFx();

        gameObject.AddComponent<Sfx>();
        gameObject.AddComponent<Music>();
        QualitySettings.realtimeReflectionProbes = true;

        Table = new TableBuilder();
        Table.Build(transform);
        ApplyPhysicsFeel();
        foreach (var g in FindObjectsByType<Glow>(FindObjectsSortMode.None))
            if (g.name == "ShootAgainLamp") shootAgainLamp = g;

        for (int i = 0; i < maxBalls; i++) balls.Add(CreateBall(i));
        BuildReflections();

        Effects = new GameObject("Fx").AddComponent<Fx>();
        Effects.transform.SetParent(transform, false);
        Effects.Build(mainCam);
        gameObject.AddComponent<Spectacle>().Init(postProfile, gameCam, Table.Root);
        gameObject.AddComponent<LampShow>().Init(Table);

        Ui = new GameObject("UI").AddComponent<Hud>();
        Ui.transform.SetParent(transform, false);
        Ui.Build(mainCam);
        if (LowPowerDevice) ApplyDeviceProfile();
    }

    // Apple TV profile: 60 fps, ~1440p internal resolution, cheaper reflections and post FX.
    // Physics stays at 240 Hz (the ball feel depends on it, and it is cheap).
    void ApplyDeviceProfile()
    {
        QualitySettings.vSyncCount = 1;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = Mathf.Clamp(1440f / Mathf.Max(1, Screen.height), 0.5f, 1f);
            urp.shadowDistance = 30f;
            urp.msaaSampleCount = 1;
        }
        var data = mainCam.GetComponent<UniversalAdditionalCameraData>();
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        if (probe)
        {
            probe.resolution = 128;
            CancelInvoke(nameof(RefreshReflections));
            InvokeRepeating(nameof(RefreshReflections), 0.2f, 0.5f);
        }
        if (postProfile.TryGet(out DepthOfField dof)) dof.active = false;
        if (postProfile.TryGet(out FilmGrain grain)) grain.active = false;
        if (postProfile.TryGet(out Bloom bloom)) bloom.highQualityFiltering.Override(false);
    }

    IEnumerator Start()
    {
        ApplyLook();
        ApplyBallSkin();
        Progress.MissionCompleted += OnMissionCompleted;
        EnterTitle();
        yield return Ui.FadeIn(0.6f);
    }

    void ApplyPhysicsFeel()
    {
        Physics.gravity = gravity;
        foreach (var f in GetComponentsInChildren<Flipper>()) f.speed = flipperSpeed;
        foreach (var b in GetComponentsInChildren<PopBumper>()) b.kick = bumperKick;
        foreach (var s in GetComponentsInChildren<Slingshot>()) s.kick = slingKick;
        if (Table.Plunger) Table.Plunger.maxSpeed = plungerMax;
        foreach (var b in balls) b.maxLinearVelocity = ballMaxSpeed;
    }

    // ---------------- setup ----------------

    void BuildLighting()
    {
        var lightGo = new GameObject("Key Light");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.rotation = Quaternion.Euler(60f, -25f, 0f);
        var key = lightGo.AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = Palette.KeyLight;
        key.intensity = 0.6f;
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.8f;

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.AmbientSky;
        RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
        RenderSettings.ambientGroundColor = Palette.AmbientGround;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = Palette.Shadow;
        RenderSettings.fogDensity = 0.012f;

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            urp.shadowDistance = 45f;
    }

    void BuildCamera()
    {
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.SetParent(transform, false);
        mainCam = camGo.AddComponent<Camera>();
        mainCam.clearFlags = CameraClearFlags.SolidColor;
        mainCam.backgroundColor = Palette.Shadow;
        mainCam.nearClipPlane = 0.1f;
        mainCam.farClipPlane = 200f;
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camGo.AddComponent<AudioListener>();
        var brain = camGo.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.2f);

        focus = new GameObject("CameraFocus").transform;
        focus.SetParent(transform, false);
        focus.position = new Vector3(-0.3f, 0f, -1.5f);

        // Gameplay rig: high, angled down the table, gently tracking the ball along its length.
        gameCam = new GameObject("CM Gameplay").AddComponent<CinemachineCamera>();
        gameCam.transform.SetParent(transform, false);
        gameCam.Follow = focus;
        gameCam.LookAt = focus;
        gameCam.Lens.FieldOfView = 52f;
        gameCam.Priority = 10;
        var follow = gameCam.gameObject.AddComponent<CinemachineFollow>();
        follow.FollowOffset = new Vector3(0f, 15.5f, -11.5f);
        var ts = follow.TrackerSettings;
        ts.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
        ts.PositionDamping = new Vector3(0.4f, 0.4f, 0.8f);
        follow.TrackerSettings = ts;
        var aim = gameCam.gameObject.AddComponent<CinemachineRotationComposer>();
        aim.Damping = new Vector2(0.5f, 0.5f);
        gameCam.gameObject.AddComponent<CinemachineImpulseListener>();

        // Title rig: slow orbit around the cabinet (transform driven in LateUpdate).
        titleCam = new GameObject("CM Title").AddComponent<CinemachineCamera>();
        titleCam.transform.SetParent(transform, false);
        titleCam.Lens.FieldOfView = 45f;
        titleCam.Priority = 0;

        impulse = gameObject.AddComponent<CinemachineImpulseSource>();
        impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
        impulse.ImpulseDefinition.ImpulseDuration = 0.15f;
    }

    void BuildPostFx()
    {
        var go = new GameObject("PostFX");
        go.transform.SetParent(transform, false);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var tm = profile.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.Neutral);
        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(0.8f);
        bloom.threshold.Override(0.9f);
        bloom.scatter.Override(0.72f);
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.18f);
        vig.color.Override(Palette.Shadow);
        var ca = profile.Add<ColorAdjustments>(true);
        ca.saturation.Override(15f);
        ca.contrast.Override(12f);
        bloom.dirtTexture.Override(ProceduralTextures.LensDirt);
        bloom.dirtIntensity.Override(2.5f);
        bloom.highQualityFiltering.Override(true);
        var smh = profile.Add<ShadowsMidtonesHighlights>(true);
        smh.shadows.Override(new Vector4(0.92f, 0.95f, 1.12f, -0.02f));   // indigo-cool shadows
        smh.highlights.Override(new Vector4(1.06f, 1.0f, 0.95f, 0f));     // warm highlights
        var grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.18f);
        grain.response.Override(0.85f);
        var chroma = profile.Add<ChromaticAberration>(true);
        chroma.intensity.Override(0.05f);
        var dof = profile.Add<DepthOfField>(true);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(26f);
        dof.gaussianEnd.Override(55f);
        dof.gaussianMaxRadius.Override(1.2f);
        dof.highQualitySampling.Override(true);
        vol.sharedProfile = profile;
        postProfile = profile;
    }

    // Real-time box-projected reflection probe over the table: neon reflects in the glossy playfield
    // and in the chrome balls. Re-rendered a few times a second, time-sliced.
    ReflectionProbe probe;
    void BuildReflections()
    {
        var go = new GameObject("TableReflections");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, 1.2f, 0f);
        probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.resolution = 256;
        probe.hdr = true;
        probe.boxProjection = true;
        probe.size = new Vector3(14f, 6f, 24f);
        probe.nearClipPlane = 0.05f;
        probe.farClipPlane = 60f;
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = Palette.Shadow;
        probe.intensity = 1.1f;
        InvokeRepeating(nameof(RefreshReflections), 0.2f, 0.25f);
    }

    [UnityEngine.Scripting.Preserve] void RefreshReflections() { if (probe) probe.RenderProbe(); }

    Rigidbody CreateBall(int index)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Ball" + index;
        go.tag = "Player";
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * 0.5f;
        go.GetComponent<Renderer>().sharedMaterial = TableBuilder.NewLit(Palette.Light, 0.97f, 1f, Palette.Accent * 0.12f);
        go.GetComponent<Collider>().sharedMaterial = new PhysicsMaterial("Ball")
        {
            bounciness = 0.3f, dynamicFriction = 0.05f, staticFriction = 0.05f,
            bounceCombine = PhysicsMaterialCombine.Average, frictionCombine = PhysicsMaterialCombine.Minimum,
        };

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.1f;
        rb.linearDamping = 0.04f;
        rb.angularDamping = 0.1f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxLinearVelocity = ballMaxSpeed;

        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.18f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = AnimationCurve.EaseInOut(0f, 0.35f, 1f, 0f);
        trail.sharedMaterial = TableBuilder.NewParticleMaterial();
        trail.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Palette.Accent, 0f), new GradientColorKey(Palette.Secondary, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) },
        };

        var lightGo = new GameObject("BallLight");
        lightGo.transform.SetParent(go.transform, false);
        var pl = lightGo.AddComponent<Light>();
        pl.type = LightType.Point;
        pl.color = Palette.Accent;
        pl.range = 2.6f;
        pl.intensity = 2.5f;
        pl.shadows = LightShadows.None;

        go.SetActive(false);
        return rb;
    }

    // ---------------- state machine ----------------

    void EnterTitle()
    {
        Spectacle.I?.CancelTime();
        Time.timeScale = 1f;
        State = GameState.Title;
        titleCam.Priority = 20;
        Music.I?.SetMood(Music.Mood.Title);
        HighScore = HighScores.Best;
        Ui.TitleBest.text = $"BEST  {HighScore:N0}";
        Ui.TitleBoard.text = Hud.Mono(HighScores.Format());
        RefreshTitle();
        Ui.Show(State);
        ResetBalls();
        ParkBall(balls[0]);
    }

    public void StartGame() => StartCoroutine(StartGameRoutine());

    IEnumerator StartGameRoutine()
    {
        Spectacle.I?.CancelTime();
        Time.timeScale = 1f;
        Sfx.I.Play(Sfx.I.Click, 0.7f, 0f);
        bool faded = State != GameState.Title;
        if (faded) yield return Ui.FadeOut();
        StopCoroutineSafe();
        ScoreValue = 0;
        displayedScore = 0f;
        Multiplier = 1;
        BallNumber = 1;
        combo = 0;
        lastShotTime = -10f;
        extraBalls = 0;
        nextExtra = 0;
        nextMilestone = milestoneEvery;
        multiballsPlayed = 0;
        EndOverdrive(silent: true);
        CancelEntry();
        Progress.BeginGame();
        Progress.MarkGameStart();
        lastProgressScore = 0;
        coachStep = Progress.TutorialDone ? -1 : 0;
        coachFlips = 0;
        coachSince = Time.time;
        SetRampLit(false);
        foreach (var r in Table.Rollovers) r.SetLit(false);
        foreach (var t in Table.DropTargets) t.Raise();
        titleCam.Priority = 0;
        State = GameState.Playing;
        SetMultiballMusic(false);
        Ui.Show(State);
        RefreshHud();
        ServeBall();
        if (faded) yield return Ui.FadeIn();
    }

    void StopCoroutineSafe()
    {
        multiballStarting = false;
        draining = false;
    }

    void ResetBalls()
    {
        foreach (var b in balls)
        {
            if (b.isKinematic) b.isKinematic = false;
            b.gameObject.SetActive(false);
        }
        active.Clear();
        stillTimers.Clear();
    }

    void ServeBall()
    {
        ResetBalls();
        var b = balls[0];
        ParkBall(b);
        active.Add(b);
        draining = false;
        ballSaveArmed = true;
        ballSaveUntil = -1f;
        ArmSkillShot();
        Ui.Message($"BALL {BallNumber}", Palette.Light, 0.6f);
    }

    void ParkBall(Rigidbody b)
    {
        if (!b) return;
        b.gameObject.SetActive(true);
        if (b.isKinematic) b.isKinematic = false;
        b.linearVelocity = Vector3.zero;
        b.angularVelocity = Vector3.zero;
        b.position = TableBuilder.BallSpawn;
        b.transform.position = TableBuilder.BallSpawn;
        var trail = b.GetComponent<TrailRenderer>();
        if (trail) trail.Clear();
    }

    static bool InLane(Rigidbody b) => b && b.gameObject.activeSelf && b.position.x > 4.25f && b.position.z < -8.2f;
    public bool BallInLane => InLane(Ball);

    public void Launch(float speed)
    {
        if (State != GameState.Playing) return;
        foreach (var b in active)
        {
            if (!InLane(b) || b.linearVelocity.magnitude > 1.5f) continue;
            b.linearVelocity = new Vector3(0f, 0f, speed);
            Sfx.I.Play(Sfx.I.Launch, 0.8f, 0.05f, Mathf.Lerp(0.8f, 1.2f, Mathf.InverseLerp(24f, plungerMax, speed)));
            if (ballSaveArmed)
            {
                ballSaveArmed = false;
                ballSaveUntil = Time.time + (coachStep >= 0 ? 20f : ballSaveSeconds);
            }
            if (skillArmed && skillUntil < 0f) skillUntil = Time.time + 5f;
            return;
        }
    }

    void Milestone(int reached)
    {
        var c = Palette.Neon[(reached / Mathf.Max(1, milestoneEvery)) % Palette.Neon.Length];
        var at = Ball ? Ball.position : new Vector3(0f, 0.5f, 0f);
        Sfx.I.Play(Sfx.I.Sting, 0.7f, 0f, 1.1f);
        Ui.Message(reached.ToString("N0") + "!", c, 1f);
        Effects.Confetti(at, 35);
        Spectacle.I.Moment(at, c, 0.4f);
        LampShow.I?.Burst(c, 1f);
    }

    public void OnDrain(Rigidbody b)
    {
        if (State != GameState.Playing || draining || !active.Contains(b)) return;

        if (Time.time < ballSaveUntil)
        {
            Sfx.I.Play(Sfx.I.Saved, 0.9f, 0f);
            Ui.Message("BALL SAVED", Palette.Primary, 0.8f);
            Ui.Flash(Palette.Primary, 0.25f, 0.2f);
            if (Multiball || overdrive)
            {
                StartCoroutine(AutoLaunch(b, 0.3f));
            }
            else
            {
                ballSaveUntil = -1f;
                ballSaveArmed = true;
                ParkBall(b);
            }
            return;
        }

        if (active.Count > 1)
        {
            // One of several balls lost: keep playing.
            active.Remove(b);
            b.gameObject.SetActive(false);
            Sfx.I.Play(Sfx.I.Drain, 0.6f, 0f, 1.2f);
            if (active.Count == 1 && !multiballStarting)
            {
                SetMultiballMusic(false);
                SetRampLit(false);
                Ui.Message("MULTIBALL OVER", Palette.Secondary, 0.9f);
            }
            return;
        }

        StartCoroutine(DrainRoutine(b));
    }

    IEnumerator DrainRoutine(Rigidbody b)
    {
        draining = true;
        active.Remove(b);
        b.gameObject.SetActive(false);
        Sfx.I.Play(Sfx.I.Drain, 1f, 0f);
        Ui.Message("BALL LOST", Palette.Secondary, 0.8f);
        Shake(new Vector3(0f, -0.25f, 0f));
        EndOverdrive(silent: true);
        SetMultiballMusic(false);
        Music.I?.Dip();
        yield return new WaitForSeconds(1.6f);
        if (State != GameState.Playing) yield break;
        if (extraBalls > 0)
        {
            extraBalls--;
            Ui.Message("SHOOT AGAIN", Palette.Accent, 1f);
            Sfx.I.Play(Sfx.I.Saved, 1f, 0f);
            RefreshHud();
            ServeBall();
            yield break;
        }
        BallNumber++;
        if (BallNumber > ballsPerGame) EndGame();
        else { RefreshHud(); ServeBall(); }
    }

    void EndGame()
    {
        State = GameState.Ended;
        EndOverdrive(silent: true);
        int rank = HighScores.RankFor(ScoreValue);
        bool best = rank == 0;
        HighScore = best ? ScoreValue : HighScores.Best;
        ResetBalls();
        EndSkillShot();
        PinballInput.StopRumble();
        Music.I?.SetMood(Music.Mood.Ended);
        Ui.Show(State);
        Ui.EndScore.text = ScoreValue.ToString("N0");
        Ui.EndBest.text = $"BEST  {HighScore:N0}";
        Ui.EndNewBest.text = "NEW HIGH SCORE";
        Ui.EndNewBest.gameObject.SetActive(best);
        ShowSummary(Progress.EndGame(ScoreValue));
        if (rank >= 0) BeginEntry(rank);
        else Ui.EndBoard.text = Hud.Mono(HighScores.Format());
        Ui.Flash(best ? Palette.Accent : Palette.Secondary, 0.5f, 0.15f);
        Sfx.I.Play(Sfx.I.Sting, 0.9f, 0f, best ? 1f : 0.75f);
        StartCoroutine(Ui.PopBanner(Ui.EndBanner.rectTransform));
        if (best) Effects.Confetti(new Vector3(0f, 0.5f, 0f), 60);
        if (best) Spectacle.I.Moment(new Vector3(0f, 0.5f, 0f), Palette.Accent, 0.7f);
        titleCam.Priority = 20;
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
        PinballInput.StopRumble();
        pauseIndex = 0;
        Music.I?.SetMood(Music.Mood.Paused);
        Sfx.I.Play(Sfx.I.Click, 0.7f, 0f);
        Ui.Show(State);
        RefreshPause();
    }

    public void Resume()
    {
        if (State != GameState.Paused) return;
        State = GameState.Playing;
        Time.timeScale = 1f;
        SetMultiballMusic(Multiball);
        Ui.Show(State);
    }

    public void QuitToTitle() => StartCoroutine(QuitRoutine());

    IEnumerator QuitRoutine()
    {
        yield return Ui.FadeOut();
        EnterTitle();
        yield return Ui.FadeIn();
    }

    // Camera shake + controller rumble from one call, sized by the impulse strength.
    void Shake(Vector3 v)
    {
        impulse.GenerateImpulse(v);
        float m = v.magnitude;
        PinballInput.Rumble(Mathf.Clamp01(m * 1.6f), Mathf.Clamp01(m * 2.2f), 0.08f + m * 0.35f);
    }

    void OnDisable() => PinballInput.StopRumble();
    void OnDestroy() => Progress.MissionCompleted -= OnMissionCompleted;
    void OnApplicationQuit() => PinballInput.StopRumble();
    void OnApplicationFocus(bool focus) { if (!focus) PinballInput.StopRumble(); }

    // ---------------- per-frame ----------------

    void Update()
    {
        PinballInput.Tick();
        switch (State)
        {
            case GameState.Title:
                if (PinballInput.StartPressed) StartGame();
                else UpdateTitleSelect();
                break;
            case GameState.Playing:
                if (PinballInput.PausePressed) Pause();
                else if (PinballInput.NudgePressed) Nudge();
                break;
            case GameState.Paused:
                UpdatePauseMenu();
                break;
            case GameState.Ended:
                if (entering) { UpdateEntry(); break; }
                if (PinballInput.StartPressed) StartGame();
                else if (PinballInput.BackPressed) QuitToTitle();
                break;
        }

        // Score counts up, never snaps.
        if (displayedScore < ScoreValue)
        {
            displayedScore = Mathf.MoveTowards(displayedScore, ScoreValue, Mathf.Max(60f, (ScoreValue - displayedScore) * 8f) * Time.unscaledDeltaTime);
            Ui.ScoreText.text = Mathf.RoundToInt(displayedScore).ToString("N0");
        }
        else if (State == GameState.Playing) Ui.ScoreText.text = ScoreValue.ToString("N0");

        if (Table.Plunger) Ui.PowerFill.localScale = new Vector3(1f, Table.Plunger.Charge, 1f);
        if (shootAgainLamp) shootAgainLamp.SetIdle(Time.time < ballSaveUntil ? (Mathf.PingPong(Time.time * 4f, 1f) * 3f + 0.5f) : 0.25f);
        UpdateGuidance();
        if (Table.RampLamp) Table.RampLamp.SetIdle(RampLit || Multiball ? Mathf.PingPong(Time.time * (Multiball ? 6f : 3f), 1f) * 4f + 0.4f : 0.2f);
    }

    void FixedUpdate()
    {
        if (State != GameState.Playing || draining) return;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var b = active[i];
            if (!b.gameObject.activeSelf || b.isKinematic) continue;

            // Escaped the table somehow: re-serve without penalty.
            var p = b.position;
            if (p.y < -1f || p.y > 2.5f || Mathf.Abs(p.x) > 6f || p.z < -11.5f || p.z > 11f)
            {
                if (Multiball) StartCoroutine(AutoLaunch(b, 0.2f)); else ParkBall(b);
                continue;
            }

            // Stuck detection (outside the plunger lane): nudge.
            stillTimers.TryGetValue(b, out float still);
            if (!InLane(b) && b.linearVelocity.sqrMagnitude < 0.01f)
            {
                still += Time.fixedDeltaTime;
                if (still > 3f)
                {
                    still = 0f;
                    b.linearVelocity = new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(2f, 4f));
                    Shake(new Vector3(0.2f, 0f, 0f));
                }
            }
            else still = 0f;
            stillTimers[b] = still;
        }

        // Multiball: balls waiting in the lane launch themselves.
        if (Multiball)
            foreach (var b in active)
                if (InLane(b) && b.linearVelocity.sqrMagnitude < 0.05f && !multiballStarting)
                    b.linearVelocity = new Vector3(0f, 0f, Random.Range(26f, 30f));
    }

    void LateUpdate()
    {
        if (State == GameState.Playing && active.Count > 0)
        {
            // Track the ball closest to the flippers — that's the one the player has to save.
            float minZ = float.MaxValue;
            foreach (var b in active) if (b.gameObject.activeSelf) minZ = Mathf.Min(minZ, b.position.z);
            float z = Mathf.Clamp(-1.5f + minZ * 0.3f, -4.2f, 2.2f);
            focus.position = new Vector3(-0.3f, 0f, z);
        }

        titleOrbit += Time.unscaledDeltaTime * 5f;
        float a = (titleOrbit % 360f) * Mathf.Deg2Rad;
        var center = new Vector3(0f, 0f, 0.5f);
        titleCam.transform.position = center + new Vector3(Mathf.Sin(a) * 17f, 9.5f, -Mathf.Cos(a) * 17f);
        titleCam.transform.rotation = Quaternion.LookRotation(center + Vector3.up * 0.8f - titleCam.transform.position);
    }

    void Nudge()
    {
        if (Time.time - lastNudge < nudgeCooldown) return;
        lastNudge = Time.time;
        foreach (var b in active)
            if (b.gameObject.activeSelf && !b.isKinematic && !InLane(b))
                b.linearVelocity += new Vector3(Random.Range(-0.6f, 0.6f), 0f, 1f) * nudgeStrength;
        Sfx.I.Play(Sfx.I.Nudge, 0.8f);
        Shake(new Vector3(0f, 0f, 0.45f));
    }

    void UpdatePauseMenu()
    {
        if (PinballInput.BackPressed) { Resume(); return; }
        if (PinballInput.UpPressed) { pauseIndex = (pauseIndex + 4) % 5; Sfx.I.Play(Sfx.I.Click, 0.5f); }
        if (PinballInput.DownPressed) { pauseIndex = (pauseIndex + 1) % 5; Sfx.I.Play(Sfx.I.Click, 0.5f); }
        int dir = (PinballInput.RightPressed ? 1 : 0) - (PinballInput.LeftPressed ? 1 : 0);
        if (dir != 0)
        {
            if (pauseIndex == 1) Sfx.MusicGain += dir * 0.1f;
            if (pauseIndex == 2) { Sfx.SfxGain += dir * 0.1f; Sfx.I.Play(Sfx.I.Rollover, 0.8f); }
        }
        if (PinballInput.ConfirmPressed)
        {
            Sfx.I.Play(Sfx.I.Click, 0.7f, 0f);
            switch (pauseIndex)
            {
                case 0: Resume(); return;
                case 3: StartGame(); return;
                case 4: QuitToTitle(); return;
            }
        }
        RefreshPause();
    }

    void RefreshPause()
    {
        string[] labels =
        {
            "RESUME",
            $"MUSIC   {Bar(Sfx.MusicGain)}",
            $"SFX   {Bar(Sfx.SfxGain)}",
            "RESTART",
            "QUIT TO TITLE",
        };
        for (int i = 0; i < labels.Length; i++)
        {
            bool sel = i == pauseIndex;
            Ui.PauseItems[i].text = sel ? $"> {labels[i]} <" : labels[i];
            Ui.PauseItems[i].color = sel ? Palette.Accent : Palette.WithAlpha(Palette.Light, 0.7f);
        }
    }

    static string Bar(float v)
    {
        int n = Mathf.RoundToInt(v * 10f);
        return new string('|', n) + "<color=#2B2F66>" + new string('|', 10 - n) + "</color>";
    }

    // ---------------- scoring hooks ----------------

    public void Score(int points, Vector3 at, Color color, float shake)
    {
        if (State != GameState.Playing) return;
        int gained = points * Multiplier * (overdrive ? overdriveScoreMultiplier : 1);
        if (overdrive) { overdriveTotal += gained; color = Palette.Accent; }
        ScoreValue += gained;
        Effects.Burst(at, color, 10);
        Effects.FloatText("+" + gained.ToString("N0"), at, color);
        if (shake > 0f) Shake(new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized * shake);
        Ui.Punch(Ui.ScoreText.rectTransform, 0.06f);
        LampShow.I?.AddHeat();
    }

    // For rapid small scores (spinner): no popups, just the counter.
    public void ScoreQuiet(int points)
    {
        if (State != GameState.Playing) return;
        ScoreValue += points * Multiplier;
    }

    public void OnRollover(Rollover r)
    {
        if (State != GameState.Playing) return;
        if (skillArmed && skillUntil > 0f)
        {
            bool hit = r.index == skillLane && Time.time < skillUntil;
            EndSkillShot();
            if (hit)
            {
                Progress.Add(Stat.SkillShots);
                ScoreValue += skillShotPoints * Multiplier;
                Sfx.I.Play(Sfx.I.Jackpot, 1f, 0f, 1.1f);
                Ui.Flash(Palette.Accent, 0.6f, 0.12f);
                Ui.Message($"SKILL SHOT  {skillShotPoints * Multiplier:N0}", Palette.Accent, 1.2f);
                Effects.Confetti(r.transform.position, 40);
                Spectacle.I.Moment(r.transform.position, Palette.Accent, 0.6f);
            }
        }
        if (!r.lit)
        {
            r.SetLit(true);
            Sfx.I.Play(Sfx.I.Rollover, 0.9f);
            Score(rolloverPoints, r.transform.position, Palette.Accent, 0f);
        }
        else
        {
            Sfx.I.Play(Sfx.I.Rollover, 0.5f, 0.02f, 0.8f);
            Score(rolloverPoints / 5, r.transform.position, Palette.Accent, 0f);
        }

        foreach (var x in Table.Rollovers) if (!x.lit) return;
        LanesComplete();
    }

    void LanesComplete()
    {
        Multiplier = Mathf.Min(maxMultiplier, Multiplier + 1);
        int bonus = laneCompleteBonus * Multiplier;
        ScoreValue += bonus;
        Ui.Flash(Palette.Accent, 0.6f, 0.1f);
        Sfx.I.Play(Sfx.I.Sting, 1f, 0f);
        Ui.Message($"MULTIPLIER  x{Multiplier}", Palette.Accent, 1.2f);
        Effects.Confetti(new Vector3(0f, 0.4f, 7.85f));
        Spectacle.I.Moment(new Vector3(0f, 0.4f, 7.85f), Palette.Accent, 0.35f);
        Shake(new Vector3(0f, 0.3f, 0f));
        Ui.Punch(Ui.MultText.rectTransform, 0.4f);
        foreach (var x in Table.Rollovers) x.SetLit(false);
        RefreshHud();
        Progress.Add(Stat.LanesComplete);
    }

    public void OnFlipperPressed(bool left)
    {
        coachFlips++;
        PinballInput.Rumble(0f, 0.18f, 0.05f);
        if (skillArmed && skillUntil < 0f)
        {
            int n = Table.Rollovers.Count;
            skillLane = (skillLane + (left ? n - 1 : 1)) % n;
        }
        // Lane change: rotate the lit rollover pattern with the flippers.
        var rs = Table.Rollovers;
        if (rs.Count < 2) return;
        bool[] lit = new bool[rs.Count];
        for (int i = 0; i < rs.Count; i++) lit[i] = rs[i].lit;
        for (int i = 0; i < rs.Count; i++)
            rs[i].SetLit(left ? lit[(i + 1) % rs.Count] : lit[(i - 1 + rs.Count) % rs.Count]);
    }

    public void OnDropTarget(DropTarget t, Vector3 at)
    {
        if (State != GameState.Playing) return;
        Score(t.points, at, Palette.Secondary, 0.04f);
        foreach (var x in Table.DropTargets) if (!x.Down) return;
        StartCoroutine(DropBankComplete());
    }

    IEnumerator DropBankComplete()
    {
        RegisterShot(new Vector3(3.3f, 0.5f, 0.4f));
        Progress.Add(Stat.TargetBanks);
        ScoreValue += dropBankBonus * Multiplier;
        Sfx.I.Play(Sfx.I.Sting, 0.9f, 0f, 1.12f);
        Ui.Flash(Palette.Secondary, 0.4f, 0.1f);
        Spectacle.I.Moment(new Vector3(3.3f, 0.5f, 0.4f), Palette.Secondary, 0.35f);
        if (!Multiball)
        {
            SetRampLit(true);
            Ui.Message(OverdriveReady ? "OVERDRIVE READY" : "RAMP LIT", Palette.Accent, 1.0f);
        }
        else Ui.Message($"+{dropBankBonus * Multiplier:N0}", Palette.Secondary, 0.7f);
        yield return new WaitForSeconds(1.2f);
        foreach (var x in Table.DropTargets) x.Raise();
    }

    void SetRampLit(bool on) => RampLit = on;

    public void OnRampMade(Rigidbody b)
    {
        if (State != GameState.Playing || !active.Contains(b)) return;
        StartCoroutine(HabitrailRide(b));
        RegisterShot(b.position);
        Progress.Add(Stat.Ramps);

        if (overdrive)
        {
            int pts = superJackpotPoints * Multiplier;
            ScoreValue += pts;
            overdriveTotal += pts;
            Progress.Add(Stat.Jackpots);
            Sfx.I.Play(Sfx.I.Jackpot, 1f, 0f, 1.2f);
            Ui.Flash(Palette.Accent, 0.8f, 0.2f);
            Ui.Message($"SUPER JACKPOT  {pts:N0}", Palette.Accent, 1.3f);
            Effects.Confetti(b.position, 90);
            Spectacle.I.Moment(b.position, Palette.Accent, 0.9f);
            Shake(new Vector3(0f, 0.55f, 0f));
        }
        else if (Multiball)
        {
            ScoreValue += jackpotPoints * Multiplier;
            Progress.Add(Stat.Jackpots);
            Sfx.I.Play(Sfx.I.Jackpot, 1f, 0f);
            Ui.Flash(Palette.Accent, 0.7f, 0.15f);
            Ui.Message($"JACKPOT  {jackpotPoints * Multiplier:N0}", Palette.Accent, 1.2f);
            Effects.Confetti(b.position, 50);
            Spectacle.I.Moment(b.position, Palette.Accent, 0.65f);
            Shake(new Vector3(0f, 0.4f, 0f));
        }
        else if (RampLit)
        {
            StartCoroutine(StartMultiball(b, OverdriveReady));
        }
        else
        {
            Sfx.I.Play(Sfx.I.Rollover, 1f, 0f, 0.7f);
            Score(rampPoints, b.position, Palette.Primary, 0.05f);
            Ui.Message("RAMP", Palette.Primary, 0.5f);
        }
    }

    IEnumerator HabitrailRide(Rigidbody b)
    {
        var path = Table.HabitrailPath;
        b.linearVelocity = Vector3.zero;
        b.angularVelocity = Vector3.zero;
        b.isKinematic = true;
        const float speed = 9f;
        for (int i = 0; i < path.Length - 1; i++)
        {
            var a = path[i]; var c = path[i + 1];
            float d = Vector3.Distance(a, c) / speed;
            for (float t = 0f; t < d; t += Time.fixedDeltaTime)
            {
                if (!b.gameObject.activeSelf) yield break;
                b.MovePosition(Vector3.Lerp(a, c, t / d));
                yield return new WaitForFixedUpdate();
            }
        }
        if (!b.gameObject.activeSelf) yield break;
        b.isKinematic = false;
        var last = path[^1] - path[^2];
        b.linearVelocity = last.normalized * 5f;
    }

    IEnumerator StartMultiball(Rigidbody rampBall, bool overdriveMode = false)
    {
        multiballStarting = true;
        SetRampLit(false);
        if (overdriveMode)
        {
            overdrive = true;
            overdriveTotal = 0;
            overdriveUntil = Time.time + overdriveSeconds;
            multiballsPlayed = 0;
            Progress.Add(Stat.Overdrives);
            SetOverdriveLook(true);
            Sfx.I.Play(Sfx.I.Jackpot, 1f, 0f, 0.75f);
            Ui.Flash(Palette.Accent, 0.9f, 0.4f);
            Ui.Message("OVERDRIVE", Palette.Accent, 1.8f);
            Effects.Confetti(rampBall.position, 120);
            Spectacle.I.Moment(rampBall.position, Palette.Accent, 1f);
            Shake(new Vector3(0f, 0.7f, 0f));
        }
        else
        {
            multiballsPlayed++;
            Progress.Add(Stat.Multiballs);
            Sfx.I.Play(Sfx.I.Jackpot, 1f, 0f, 0.9f);
            Ui.Flash(Palette.Accent, 0.7f, 0.2f);
            Ui.Message("MULTIBALL", Palette.Accent, 1.4f);
            Effects.Confetti(rampBall.position, 60);
            Spectacle.I.Moment(rampBall.position, Palette.Accent, 0.8f);
            Shake(new Vector3(0f, 0.5f, 0f));
        }
        SetMultiballMusic(true);
        ballSaveUntil = overdriveMode ? overdriveUntil : Time.time + multiballSaveSeconds;
        ballSaveArmed = false;

        foreach (var b in balls)
        {
            if (active.Contains(b)) continue;
            yield return new WaitForSeconds(0.7f);
            if (State != GameState.Playing) break;
            active.Add(b);
            yield return AutoLaunch(b, 0.1f);
        }
        multiballStarting = false;
    }

    IEnumerator AutoLaunch(Rigidbody b, float delay)
    {
        ParkBall(b);
        yield return new WaitForSeconds(delay);
        if (State == GameState.Playing && b.gameObject.activeSelf && InLane(b))
        {
            b.linearVelocity = new Vector3(0f, 0f, Random.Range(26f, 30f));
            Sfx.I.Play(Sfx.I.Launch, 0.7f);
        }
    }

    void SetMultiballMusic(bool on) =>
        Music.I?.SetMood(overdrive ? Music.Mood.Overdrive : on ? Music.Mood.Multiball : Music.Mood.Play);

    void EndOverdrive(bool silent = false)
    {
        if (!overdrive) return;
        overdrive = false;
        SetOverdriveLook(false);
        if (silent) return;
        ballSaveUntil = Time.time + 3f;   // short grace as the lights come back
        Sfx.I.Play(Sfx.I.Sting, 1f, 0f, 1.1f);
        Ui.Flash(Palette.Accent, 0.5f, 0.3f);
        Ui.Message($"OVERDRIVE TOTAL  {overdriveTotal:N0}", Palette.Accent, 2f);
        SetMultiballMusic(Multiball);
    }

    // Table lighting = theme colours, or all gold during overdrive.
    void SetOverdriveLook(bool on) => ApplyLook(flash: on);

    void ApplyLook(bool flash = false)
    {
        if (Table == null || !Table.Root) return;
        if (tintGlows == null)
        {
            tintGlows = Table.Root.GetComponentsInChildren<Glow>(true);
            baseGlowColors = new Color[tintGlows.Length];
            baseLampColors = new Color[tintGlows.Length];
            for (int i = 0; i < tintGlows.Length; i++)
            {
                baseGlowColors[i] = tintGlows[i].color;
                baseLampColors[i] = tintGlows[i].lamp ? tintGlows[i].lamp.color : Color.white;
            }
        }
        var th = Progress.Themes[Progress.ThemeIndex];
        for (int i = 0; i < tintGlows.Length; i++)
        {
            var g = tintGlows[i];
            if (!g) continue;
            g.color = overdrive ? Palette.Accent : ThemeMap(baseGlowColors[i], th);
            if (g.lamp) g.lamp.color = overdrive ? Palette.Accent : ThemeMap(baseLampColors[i], th);
            if (flash) g.Flash(0.1f);
        }
    }

    // Swap the art-bible neon roles (primary / secondary / props) for the theme's, keeping intensity.
    static Color ThemeMap(Color c, Progress.Theme th)
    {
        Color Norm(Color x) { float m = Mathf.Max(0.0001f, Mathf.Max(x.r, Mathf.Max(x.g, x.b))); return new Color(x.r / m, x.g / m, x.b / m); }
        bool Near(Color a, Color b) { var na = Norm(a); var nb = Norm(b); return Mathf.Abs(na.r - nb.r) + Mathf.Abs(na.g - nb.g) + Mathf.Abs(na.b - nb.b) < 0.12f; }
        Color Scale(Color target) { float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); var n = Norm(target); return new Color(n.r * m, n.g * m, n.b * m, c.a); }
        if (Near(c, Palette.Primary)) return Scale(th.primary);
        if (Near(c, Palette.Secondary)) return Scale(th.secondary);
        if (Near(c, Palette.Props)) return Scale(th.props);
        return c;
    }

    void ApplyBallSkin()
    {
        var sk = Progress.Balls[Progress.BallIndex];
        foreach (var b in balls)
        {
            var m = b.GetComponent<Renderer>().sharedMaterial;
            m.SetColor("_BaseColor", sk.baseColor);
            m.SetFloat("_Metallic", sk.metal);
            m.SetFloat("_Smoothness", sk.smooth);
            m.SetColor("_EmissionColor", sk.glow * 0.15f);
            var tr = b.GetComponent<TrailRenderer>();
            if (tr) tr.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(sk.trailA, 0f), new GradientColorKey(sk.trailB, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            var l = b.GetComponentInChildren<Light>();
            if (l) l.color = sk.glow;
        }
    }

    // ---------------- title: cosmetics + player panel ----------------

    void UpdateTitleSelect()
    {
        int dt = (PinballInput.RightPressed ? 1 : 0) - (PinballInput.LeftPressed ? 1 : 0);
        int db = (PinballInput.UpPressed ? 1 : 0) - (PinballInput.DownPressed ? 1 : 0);
        if (dt == 0 && db == 0) return;
        int lvl = Progress.Level;
        if (dt != 0)
        {
            int i = Progress.ThemeIndex;
            do i = (i + dt + Progress.Themes.Length) % Progress.Themes.Length; while (Progress.Themes[i].level > lvl);
            Progress.ThemeIndex = i;
            ApplyLook(flash: true);
            Music.I?.SetSong(Progress.Themes[i].song);
        }
        if (db != 0)
        {
            int i = Progress.BallIndex;
            do i = (i + db + Progress.Balls.Length) % Progress.Balls.Length; while (Progress.Balls[i].level > lvl);
            Progress.BallIndex = i;
            ApplyBallSkin();
        }
        PlayerPrefs.Save();
        Sfx.I.Play(Sfx.I.Click, 0.6f);
        RefreshTitle();
    }

    void RefreshTitle()
    {
        int lvl = Progress.Level;
        var th = Progress.Themes[Progress.ThemeIndex];
        var bs = Progress.Balls[Progress.BallIndex];
        string pad = PinballInput.UsingGamepad ? "LB / RB" : "LEFT / RIGHT";
        string pad2 = PinballInput.UsingGamepad ? "UP / DOWN" : "UP / DOWN";
        Ui.TitleTheme.text = $"<color=#{Hex(Palette.WithAlpha(Palette.Light, 1f))}88>THEME</color>   <  {th.name}  >";
        Ui.TitleTheme.color = th.primary;
        Ui.TitleBall.text = $"<color=#{Hex(Palette.Light)}88>BALL</color>   <  {bs.name}  >";
        Ui.TitleBall.color = bs.glow;
        string next = null; int nextLvl = int.MaxValue;
        foreach (var t in Progress.Themes) if (t.level > lvl && t.level < nextLvl) { nextLvl = t.level; next = t.name + " THEME"; }
        foreach (var b in Progress.Balls) if (b.level > lvl && b.level < nextLvl) { nextLvl = b.level; next = b.name + " BALL"; }
        Ui.TitleUnlock.text = $"{pad}  THEME     {pad2}  BALL" + (next != null ? $"\nNEXT UNLOCK: {next} AT LEVEL {nextLvl}" : "");
        Ui.TitleProgressHead.text = $"LEVEL {lvl}";
        Ui.TitleProgress.text = PlayerPanel();
    }

    static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    static string XpBar(float t, int width = 18)
    {
        int n = Mathf.RoundToInt(Mathf.Clamp01(t) * width);
        return $"<color=#{Hex(Palette.Accent)}>{new string('|', n)}</color><color=#{Hex(Palette.Rails)}>{new string('|', width - n)}</color>";
    }

    string PlayerPanel()
    {
        var (into, need) = Progress.LevelProgress();
        string dim = Hex(Palette.Light * 0.7f), sec = Hex(Palette.Secondary), pri = Hex(Palette.Primary), ok = Hex(Palette.Accent);
        var sb = new System.Text.StringBuilder();
        sb.Append($"<mspace=0.5em>{XpBar(into / (float)need)}</mspace>  <color=#{dim}>{into}/{need} XP</color>\n\n");
        sb.Append($"<color=#{sec}>MISSIONS</color>\n");
        foreach (var m in Progress.Active)
            sb.Append(m.Done ? $"<color=#{ok}>DONE  {m.Text}</color>\n" : $"{m.Text}\n<color=#{dim}>   {m.ProgressText}   +{m.xp} XP</color>\n");
        var d = Progress.Daily;
        sb.Append($"\n<color=#{pri}>DAILY CHALLENGE</color>" + (Progress.Streak > 1 ? $"  <color=#{ok}>STREAK {Progress.Streak}</color>" : "") + "\n");
        sb.Append(d.Done ? $"<color=#{ok}>DONE  {d.Text}</color>\n<color=#{dim}>   NEW CHALLENGE TOMORROW</color>" : $"{d.Text}\n<color=#{dim}>   {d.ProgressText}   +{d.xp} XP</color>");
        return sb.ToString();
    }

    void ShowSummary(Progress.GameSummary sum)
    {
        string dim = Hex(Palette.Light * 0.7f), ok = Hex(Palette.Accent), sec = Hex(Palette.Secondary);
        var sb = new System.Text.StringBuilder();
        sb.Append($"SCORE  <color=#{ok}>+{sum.scoreXp} XP</color>\n");
        if (sum.missionXp > 0) sb.Append($"MISSIONS  <color=#{ok}>+{sum.missionXp} XP</color>\n");
        foreach (var c in sum.completed) sb.Append($"<color=#{dim}>   {c}</color>\n");
        if (sum.levelAfter > sum.levelBefore) sb.Append($"\n<color=#{ok}>LEVEL UP!  {sum.levelBefore} > {sum.levelAfter}</color>\n");
        foreach (var u in sum.unlocked) sb.Append($"<color=#{sec}>UNLOCKED  {u}</color>\n");
        sb.Append("\n" + PlayerPanel());
        Ui.EndProgressHead.text = $"LEVEL {sum.levelAfter}";
        Ui.EndProgress.text = sb.ToString();
        if (sum.levelAfter > sum.levelBefore)
        {
            Sfx.I.Play(Sfx.I.Jackpot, 0.9f, 0f, 1.05f);
            StartCoroutine(Ui.PopBanner(Ui.EndProgressHead.rectTransform));
        }
    }

    void OnMissionCompleted(Progress.Mission m)
    {
        if (State != GameState.Playing) return;
        Ui.ShowToast($"{(m.daily ? "DAILY CHALLENGE" : "MISSION")} COMPLETE  -  {m.Text}  +{m.xp} XP", m.daily ? Palette.Primary : Palette.Accent);
        Sfx.I.Play(Sfx.I.Saved, 0.9f, 0f, 1.15f);
    }

    // ---------------- first-game coach ----------------

    void UpdateCoach()
    {
        if (coachStep < 0) { Ui.SetCoach(null); return; }
        float t = Time.time - coachSince;
        void Next() { coachStep++; coachSince = Time.time; coachFlips = 0; }
        string text = null;
        switch (coachStep)
        {
            case 0:
                text = $"HOLD {Hud.LaunchKey} TO PULL THE PLUNGER  -  LET GO TO LAUNCH";
                if (!BallInLane) Next();
                break;
            case 1:
                text = $"PRESS {Hud.FlipKeys} TO FLIP";
                if (coachFlips >= 4 || t > 14f) Next();
                break;
            case 2:
                text = "HIT THE 3 PINK TARGETS ON THE RIGHT TO LIGHT THE RAMP";
                if (RampLit || Multiball || t > 30f) Next();
                break;
            case 3:
                text = RampLit ? "THE RAMP IS LIT!  SHOOT THE BLUE RAMP ON THE LEFT FOR MULTIBALL" : "SHOOT THE BLUE RAMP ON THE LEFT";
                if (Multiball || t > 30f) Next();
                break;
            default:
                coachStep = -1;
                Progress.TutorialDone = true;
                Ui.ShowToast("TUTORIAL COMPLETE  -  CHECK YOUR MISSIONS ON THE TITLE SCREEN", Palette.Primary);
                break;
        }
        Ui.SetCoach(text);
    }

    // ---------------- initials entry ----------------

    void BeginEntry(int rank)
    {
        entering = true;
        entryRank = rank;
        entryPos = 0;
        HighScores.LastInitials.CopyTo(0, entryChars, 0, 3);
        PinballInput.TextEntry = true;
        Ui.EndNewBest.text = rank == 0 ? "NEW HIGH SCORE!  ENTER INITIALS" : $"#{rank + 1} ON THE TABLE!  ENTER INITIALS";
        Ui.EndNewBest.gameObject.SetActive(true);
        Ui.EndEntry.gameObject.SetActive(true);
        Ui.SetEntryPrompts(true);
        RefreshEntry();
    }

    void UpdateEntry()
    {
        bool changed = false;
        while (PinballInput.TryTypedLetter(out char c))
        {
            entryChars[entryPos] = c;
            Sfx.I.Play(Sfx.I.Click, 0.5f);
            if (entryPos == 2) { FinishEntry(); return; }
            entryPos++;
            changed = true;
        }
        if (PinballInput.EntryDonePressed) { FinishEntry(); return; }
        if (PinballInput.UpPressed || PinballInput.DownPressed)
        {
            int d = PinballInput.UpPressed ? 1 : -1;
            entryChars[entryPos] = (char)('A' + ((entryChars[entryPos] - 'A' + d + 26) % 26));
            Sfx.I.Play(Sfx.I.Click, 0.4f);
            changed = true;
        }
        if (PinballInput.ErasePressed || PinballInput.LeftPressed)
        {
            if (entryPos > 0) { entryPos--; changed = true; Sfx.I.Play(Sfx.I.Click, 0.4f, 0f, 0.8f); }
        }
        else if (PinballInput.RightPressed || PinballInput.ConfirmPressed)
        {
            if (entryPos == 2 && PinballInput.ConfirmPressed) { FinishEntry(); return; }
            if (entryPos < 2) { entryPos++; changed = true; Sfx.I.Play(Sfx.I.Click, 0.5f); }
        }
        if (changed) RefreshEntry();
        else if (Time.frameCount % 15 == 0) RefreshEntry();   // cursor blink
    }

    void RefreshEntry()
    {
        bool on = Mathf.Repeat(Time.unscaledTime, 0.7f) < 0.45f;
        string sec = ColorUtility.ToHtmlStringRGB(Palette.Secondary);
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 3; i++)
            sb.Append(i == entryPos ? $"<u><color=#{(on ? sec : ColorUtility.ToHtmlStringRGB(Palette.Accent))}>{entryChars[i]}</color></u>" : entryChars[i].ToString());
        Ui.EndEntry.text = sb.ToString();
        Ui.EndBoard.text = Hud.Mono(HighScores.Format(entryRank, new string(entryChars), ScoreValue));
    }

    void FinishEntry()
    {
        string ini = new string(entryChars);
        int rank = HighScores.Insert(ini, ScoreValue);
        HighScores.LastInitials = ini;
        HighScore = HighScores.Best;
        Ui.EndBest.text = $"BEST  {HighScore:N0}";
        CancelEntry();
        Ui.EndNewBest.text = rank == 0 ? "NEW HIGH SCORE" : $"#{rank + 1}  {ini}";
        Ui.EndNewBest.gameObject.SetActive(true);
        Ui.EndBoard.text = Hud.Mono(HighScores.Format(rank));
        Sfx.I.Play(Sfx.I.Saved, 1f, 0f);
        Ui.Flash(Palette.Accent, 0.35f, 0.15f);
    }

    void CancelEntry()
    {
        entering = false;
        PinballInput.TextEntry = false;
        if (Ui && Ui.EndEntry) Ui.EndEntry.gameObject.SetActive(false);
        Ui?.SetEntryPrompts(false);
    }

    public void OnOrbitShot(Vector3 at)
    {
        if (State != GameState.Playing) return;
        Score(1000, at, Palette.Primary, 0.02f);
        RegisterShot(at);
        Progress.Add(Stat.Orbits);
    }

    // Combos: major shots (ramp, orbit, target bank) chained within the window.
    void RegisterShot(Vector3 at)
    {
        if (State != GameState.Playing) return;
        combo = Time.time - lastShotTime <= comboWindow ? combo + 1 : 1;
        lastShotTime = Time.time;
        if (combo == 3) Progress.Add(Stat.Combos3);
        if (combo >= 2)
        {
            int pts = comboPoints * combo * Multiplier;
            ScoreValue += pts;
            Sfx.I.Play(Sfx.I.Sting, 0.8f, 0f, 1f + 0.06f * Mathf.Min(combo, 6));
            Ui.Message($"COMBO x{combo}  +{pts:N0}", Palette.Primary, 0.9f);
            Effects.Burst(at, Palette.Primary, 24, 4f);
            Spectacle.I.Moment(at, Palette.Primary, Mathf.Min(0.2f + 0.1f * combo, 0.6f));
        }
    }

    void ArmSkillShot()
    {
        skillArmed = true;
        skillUntil = -1f;
        skillLane = Random.Range(0, Table.Rollovers.Count);
    }

    void EndSkillShot()
    {
        skillArmed = false;
        foreach (var r in Table.Rollovers) r.SetLit(r.lit);   // restore normal lamp states
    }

    void UpdateGuidance()
    {
        if (State != GameState.Playing) return;
        if (overdrive && Time.time >= overdriveUntil) EndOverdrive();
        if (ScoreValue != lastProgressScore) { lastProgressScore = ScoreValue; Progress.SetMax(Stat.GameScore, ScoreValue); }
        UpdateCoach();

        // Skill shot: the chosen lane blinks until the window closes.
        if (skillArmed)
        {
            if (skillUntil > 0f && Time.time > skillUntil) EndSkillShot();
            else
                for (int i = 0; i < Table.Rollovers.Count; i++)
                {
                    var r = Table.Rollovers[i];
                    if (i == skillLane) r.glow.SetIdle(Mathf.PingPong(Time.time * 5f, 1f) * 5f);
                    else r.SetLit(r.lit);
                }
        }

        // Target lamps: blink while the bank is the current goal, off once a target is down.
        int down = 0;
        for (int i = 0; i < Table.DropTargets.Count; i++)
        {
            bool isDown = Table.DropTargets[i].Down;
            if (isDown) down++;
            if (i < Table.TargetLamps.Count)
                Table.TargetLamps[i].SetIdle(isDown ? 0.15f : (!RampLit && !Multiball ? 0.6f + Mathf.PingPong(Time.time * 2.5f, 1f) * 2.2f : 0.8f));
        }

        // Extra ball thresholds
        bool extraNow = false;
        if (nextExtra < extraBallAt.Length && ScoreValue >= extraBallAt[nextExtra])
        {
            extraNow = true;
            nextExtra++;
            extraBalls++;
            Progress.Add(Stat.ExtraBalls);
            Sfx.I.Play(Sfx.I.Jackpot, 1f, 0f, 0.85f);
            Ui.Flash(Palette.Accent, 0.6f, 0.15f);
            Ui.Message("EXTRA BALL", Palette.Accent, 1.4f);
            Spectacle.I.Moment(Ball ? Ball.position : Vector3.zero, Palette.Accent, 0.55f);
            RefreshHud();
        }

        // Score milestones: a colourful beat every milestoneEvery points (quiet if an extra ball just landed).
        if (ScoreValue >= nextMilestone)
        {
            int reached = nextMilestone;
            while (ScoreValue >= nextMilestone) nextMilestone += milestoneEvery;
            if (!extraNow) Milestone(reached);
        }

        // Goal hint: one clear next step.
        string goal;
        if (BallInLane && Ball.linearVelocity.sqrMagnitude < 1f && !Multiball)
            goal = skillArmed ? $"HOLD {Hud.LaunchKey} TO LAUNCH  -  AIM FOR THE FLASHING LANE (FLIPPERS MOVE IT)" : $"HOLD {Hud.LaunchKey} TO LAUNCH";
        else if (overdrive) goal = $"OVERDRIVE  {Mathf.CeilToInt(OverdriveSecondsLeft)}   EVERYTHING x{overdriveScoreMultiplier}  -  RAMP = SUPER JACKPOT";
        else if (Multiball) goal = "MULTIBALL!  SHOOT THE RAMP FOR JACKPOTS";
        else if (RampLit) goal = OverdriveReady ? "SHOOT THE LIT RAMP TO START OVERDRIVE" : "SHOOT THE LIT RAMP TO START MULTIBALL";
        else if (Mathf.FloorToInt(Time.time / 5f) % 3 == 2)
        {
            int left = overdriveAfterMultiballs - multiballsPlayed;
            goal = OverdriveReady
                ? $"OVERDRIVE READY  -  KNOCK DOWN THE TARGETS, THEN SHOOT THE RAMP   {down} / {Table.DropTargets.Count}"
                : $"PLAY {left} MORE MULTIBALL{(left == 1 ? "" : "S")} TO UNLOCK OVERDRIVE";
        }
        else if (Mathf.FloorToInt(Time.time / 5f) % 3 == 0)
            goal = $"KNOCK DOWN THE PINK TARGETS TO LIGHT THE RAMP   {down} / {Table.DropTargets.Count}";
        else
        {
            int lit = 0; foreach (var r in Table.Rollovers) if (r.lit) lit++;
            goal = Multiplier < maxMultiplier
                ? $"LIGHT ALL TOP LANES FOR x{Multiplier + 1}   {lit} / {Table.Rollovers.Count}"
                : "CHAIN RAMP AND ORBIT SHOTS FOR COMBOS";
        }
        if (goal != lastGoal) { lastGoal = goal; Ui.GoalText.text = goal; }
    }

    void RefreshHud()
    {
        Ui.BallText.text = extraBalls > 0
            ? $"BALL {Mathf.Min(BallNumber, ballsPerGame)} / {ballsPerGame}  +{extraBalls}"
            : $"BALL {Mathf.Min(BallNumber, ballsPerGame)} / {ballsPerGame}";
        Ui.MultText.text = $"x{Multiplier}";
    }
}
