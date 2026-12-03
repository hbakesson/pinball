using System.Collections;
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
    public float ballSaveSeconds = 6f;
    public Vector3 gravity = new(0f, -20f, -7.5f);

    [Header("Scoring")]
    public int rolloverPoints = 500;
    public int laneCompleteBonus = 5000;
    public int maxMultiplier = 5;

    public GameState State { get; private set; } = GameState.Title;
    public int ScoreValue { get; private set; }
    public int BallNumber { get; private set; }
    public int Multiplier { get; private set; } = 1;
    public int HighScore { get; private set; }
    public Rigidbody Ball { get; private set; }
    public TableBuilder Table { get; private set; }
    public Hud Ui { get; private set; }
    public Fx Effects { get; private set; }

    float displayedScore;
    float ballSaveUntil = -1f;
    bool ballSaveArmed, ballLive, draining;
    float stillTimer;
    int pauseIndex;
    Transform focus;
    CinemachineCamera gameCam, titleCam;
    CinemachineImpulseSource impulse;
    Glow shootAgainLamp;
    float titleOrbit;
    Camera mainCam;

    // Fast Enter Play Mode keeps statics alive between sessions; reset them explicitly.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        I = null;
        PinballInput.DebugLeft = PinballInput.DebugRight = PinballInput.DebugPlunger = false;
    }

    void Awake()
    {
        I = this;
        Application.targetFrameRate = 120;
        Time.fixedDeltaTime = 1f / 240f;
        Physics.gravity = gravity;
        Physics.defaultMaxDepenetrationVelocity = 6f;
        HighScore = PlayerPrefs.GetInt("HighScore", 0);

        BuildLighting();
        BuildCamera();
        BuildPostFx();

        gameObject.AddComponent<Sfx>();

        Table = new TableBuilder();
        Table.Build(transform);
        foreach (var g in FindObjectsByType<Glow>(FindObjectsSortMode.None))
            if (g.name == "ShootAgainLamp") shootAgainLamp = g;

        BuildBall();

        Effects = new GameObject("Fx").AddComponent<Fx>();
        Effects.transform.SetParent(transform, false);
        Effects.Build(mainCam);

        Ui = new GameObject("UI").AddComponent<Hud>();
        Ui.transform.SetParent(transform, false);
        Ui.Build(mainCam);
    }

    IEnumerator Start()
    {
        EnterTitle();
        yield return Ui.FadeIn(0.6f);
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
        ca.contrast.Override(10f);
        vol.sharedProfile = profile;
    }

    void BuildBall()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Ball";
        go.tag = "Player";
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * 0.5f;
        go.GetComponent<Renderer>().sharedMaterial = TableBuilder.NewLit(Palette.Light, 0.95f, 0.9f, Palette.Accent * 0.35f);
        go.GetComponent<Collider>().sharedMaterial = new PhysicsMaterial("Ball")
        {
            bounciness = 0.3f, dynamicFriction = 0.05f, staticFriction = 0.05f,
            bounceCombine = PhysicsMaterialCombine.Average, frictionCombine = PhysicsMaterialCombine.Minimum,
        };

        Ball = go.AddComponent<Rigidbody>();
        Ball.mass = 0.1f;
        Ball.linearDamping = 0.05f;
        Ball.angularDamping = 0.1f;
        Ball.interpolation = RigidbodyInterpolation.Interpolate;
        Ball.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Ball.maxLinearVelocity = 34f;

        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.18f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = AnimationCurve.EaseInOut(0f, 0.35f, 1f, 0f);
        trail.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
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

        ParkBall();
    }

    // ---------------- state machine ----------------

    void EnterTitle()
    {
        Time.timeScale = 1f;
        State = GameState.Title;
        titleCam.Priority = 20;
        Ui.TitleBest.text = $"BEST  {HighScore:N0}";
        Ui.Show(State);
        ParkBall();
    }

    public void StartGame()
    {
        StartCoroutine(StartGameRoutine());
    }

    IEnumerator StartGameRoutine()
    {
        Time.timeScale = 1f;
        Sfx.I.Play(Sfx.I.Click, 0.7f, 0f);
        bool faded = State != GameState.Title;
        if (faded) yield return Ui.FadeOut();
        ScoreValue = 0;
        displayedScore = 0f;
        Multiplier = 1;
        BallNumber = 1;
        foreach (var r in Table.Rollovers) r.SetLit(false);
        titleCam.Priority = 0;
        State = GameState.Playing;
        Ui.Show(State);
        RefreshHud();
        ServeBall();
        if (faded) yield return Ui.FadeIn();
    }

    void ServeBall()
    {
        ParkBall();
        ballLive = true;
        draining = false;
        ballSaveArmed = true;
        ballSaveUntil = -1f;
        Ui.Message($"BALL {BallNumber}", Palette.Light, 0.6f);
    }

    void ParkBall()
    {
        if (!Ball) return;
        Ball.linearVelocity = Vector3.zero;
        Ball.angularVelocity = Vector3.zero;
        Ball.position = TableBuilder.BallSpawn;
        Ball.transform.position = TableBuilder.BallSpawn;
        var trail = Ball.GetComponent<TrailRenderer>();
        if (trail) trail.Clear();
        Ball.gameObject.SetActive(true);
    }

    public bool BallInLane => Ball && Ball.position.x > 4.25f && Ball.position.z < -8.2f;

    public void Launch(float speed)
    {
        if (State != GameState.Playing || !BallInLane || Ball.linearVelocity.magnitude > 1.5f) return;
        Ball.linearVelocity = new Vector3(0f, 0f, speed);
        Sfx.I.Play(Sfx.I.Launch, 0.8f, 0.05f, Mathf.Lerp(0.8f, 1.2f, Mathf.InverseLerp(12f, 30f, speed)));
        if (ballSaveArmed)
        {
            ballSaveArmed = false;
            ballSaveUntil = Time.time + ballSaveSeconds;
        }
    }

    public void OnDrain()
    {
        if (State != GameState.Playing || draining || !ballLive) return;
        if (Time.time < ballSaveUntil)
        {
            ballSaveUntil = -1f;
            ballSaveArmed = true;
            Sfx.I.Play(Sfx.I.Saved, 0.9f, 0f);
            Ui.Message("BALL SAVED", Palette.Primary);
            Ui.Flash(Palette.Primary, 0.25f, 0.2f);
            ParkBall();
            return;
        }
        StartCoroutine(DrainRoutine());
    }

    IEnumerator DrainRoutine()
    {
        draining = true;
        ballLive = false;
        Sfx.I.Play(Sfx.I.Drain, 1f, 0f);
        Ui.Message("BALL LOST", Palette.Secondary, 0.8f);
        impulse.GenerateImpulse(new Vector3(0f, -0.25f, 0f));
        yield return new WaitForSeconds(1.6f);
        if (State != GameState.Playing) yield break;
        BallNumber++;
        if (BallNumber > ballsPerGame) EndGame();
        else { RefreshHud(); ServeBall(); }
    }

    void EndGame()
    {
        State = GameState.Ended;
        bool best = ScoreValue > HighScore;
        if (best)
        {
            HighScore = ScoreValue;
            PlayerPrefs.SetInt("HighScore", HighScore);
            PlayerPrefs.Save();
        }
        Ball.gameObject.SetActive(false);
        Ui.Show(State);
        Ui.EndScore.text = ScoreValue.ToString("N0");
        Ui.EndBest.text = $"BEST  {HighScore:N0}";
        Ui.EndNewBest.gameObject.SetActive(best);
        Ui.Flash(best ? Palette.Accent : Palette.Secondary, 0.5f, 0.15f);
        Sfx.I.Play(Sfx.I.Sting, 0.9f, 0f, best ? 1f : 0.75f);
        StartCoroutine(Ui.PopBanner(Ui.EndBanner.rectTransform));
        if (best) Effects.Confetti(new Vector3(0f, 0.5f, 0f), 60);
        titleCam.Priority = 20;
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
        pauseIndex = 0;
        Sfx.I.Play(Sfx.I.Click, 0.7f, 0f);
        Ui.Show(State);
        RefreshPause();
    }

    public void Resume()
    {
        if (State != GameState.Paused) return;
        State = GameState.Playing;
        Time.timeScale = 1f;
        Ui.Show(State);
    }

    public void QuitToTitle() => StartCoroutine(QuitRoutine());

    IEnumerator QuitRoutine()
    {
        yield return Ui.FadeOut();
        EnterTitle();
        yield return Ui.FadeIn();
    }

    // ---------------- per-frame ----------------

    void Update()
    {
        switch (State)
        {
            case GameState.Title:
                if (PinballInput.StartPressed) StartGame();
                break;
            case GameState.Playing:
                if (PinballInput.PausePressed) Pause();
                break;
            case GameState.Paused:
                UpdatePauseMenu();
                break;
            case GameState.Ended:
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
    }

    void FixedUpdate()
    {
        if (State != GameState.Playing || !ballLive || draining || !Ball.gameObject.activeSelf) return;

        // Escaped the table somehow: re-serve without penalty.
        var p = Ball.position;
        if (p.y < -1f || p.y > 2f || Mathf.Abs(p.x) > 6f || p.z < -11.5f || p.z > 11f) { ParkBall(); return; }

        // Stuck detection (outside the plunger lane): nudge.
        if (!BallInLane && Ball.linearVelocity.sqrMagnitude < 0.01f)
        {
            stillTimer += Time.fixedDeltaTime;
            if (stillTimer > 3f)
            {
                stillTimer = 0f;
                Ball.linearVelocity = new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(2f, 4f));
                impulse.GenerateImpulse(new Vector3(0.2f, 0f, 0f));
            }
        }
        else stillTimer = 0f;
    }

    void LateUpdate()
    {
        if (Ball && Ball.gameObject.activeSelf && State == GameState.Playing)
        {
            float z = Mathf.Clamp(-1.5f + Ball.position.z * 0.3f, -4.2f, 2.2f);
            focus.position = new Vector3(-0.3f, 0f, z);
        }

        titleOrbit += Time.unscaledDeltaTime * 5f;
        float a = (titleOrbit % 360f) * Mathf.Deg2Rad;
        var center = new Vector3(0f, 0f, 0.5f);
        titleCam.transform.position = center + new Vector3(Mathf.Sin(a) * 17f, 9.5f, -Mathf.Cos(a) * 17f);
        titleCam.transform.rotation = Quaternion.LookRotation(center + Vector3.up * 0.8f - titleCam.transform.position);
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
        int gained = points * Multiplier;
        ScoreValue += gained;
        Effects.Burst(at, color, 10);
        Effects.FloatText("+" + gained.ToString("N0"), at, color);
        if (shake > 0f) impulse.GenerateImpulse(new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized * shake);
        Ui.Punch(Ui.ScoreText.rectTransform, 0.06f);
    }

    public void OnRollover(Rollover r)
    {
        if (State != GameState.Playing) return;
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
        impulse.GenerateImpulse(new Vector3(0f, 0.3f, 0f));
        Ui.Punch(Ui.MultText.rectTransform, 0.4f);
        foreach (var x in Table.Rollovers) x.SetLit(false);
        RefreshHud();
    }

    public void OnFlipperPressed(bool left)
    {
        // Lane change: rotate the lit rollover pattern with the flippers.
        var rs = Table.Rollovers;
        if (rs.Count < 2) return;
        bool[] lit = new bool[rs.Count];
        for (int i = 0; i < rs.Count; i++) lit[i] = rs[i].lit;
        for (int i = 0; i < rs.Count; i++)
            rs[i].SetLit(left ? lit[(i + 1) % rs.Count] : lit[(i - 1 + rs.Count) % rs.Count]);
    }

    void RefreshHud()
    {
        Ui.BallText.text = $"BALL {Mathf.Min(BallNumber, ballsPerGame)} / {ballsPerGame}";
        Ui.MultText.text = $"x{Multiplier}";
    }
}
