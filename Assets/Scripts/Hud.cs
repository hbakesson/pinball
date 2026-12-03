using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Builds and drives all UI: gameplay HUD, title, pause/settings, game over, fades and flashes.
// ScreenSpaceCamera canvas so the HUD shows up in every capture path.
public class Hud : MonoBehaviour
{
    public TextMeshProUGUI ScoreText, BallText, MultText, MessageText, GoalText;
    public RectTransform PowerFill;
    public GameObject HudRoot, TitleRoot, PauseRoot, EndRoot;
    public TextMeshProUGUI TitleBest, PausePrompt, EndScore, EndBest, EndNewBest, EndBanner;
    public TextMeshProUGUI[] PauseItems;
    public TextMeshProUGUI TitleBoard, EndBoard, EndEntry, TitleProgress, TitleProgressHead, EndProgress, EndProgressHead, TitleTheme, TitleBall, TitleUnlock, Toast, Coach;
    Coroutine toastCo;
    readonly System.Collections.Generic.Queue<(string, Color)> toasts = new();
    TextMeshProUGUI titlePrompt, endPrompt, titleHelp;
    bool entryPrompts;
    Image fade, flash;
    Coroutine messageCo;

    public void Build(Camera cam)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        // Overlay keeps the HUD crisp: film grain, fringing and bloom only touch the 3D scene.
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // ---- Gameplay HUD ----
        HudRoot = Panel("HUD", transform);
        var scoreLabel = Text(HudRoot.transform, "SCORE", 30, Palette.WithAlpha(Palette.Light, 0.7f), new Vector2(0.04f, 0.94f), TextAlignmentOptions.TopLeft);
        scoreLabel.characterSpacing = 12f;
        ScoreText = Text(HudRoot.transform, "0", 84, Palette.Accent, new Vector2(0.04f, 0.905f), TextAlignmentOptions.TopLeft);
        BallText = Text(HudRoot.transform, "BALL 1", 40, Palette.Light, new Vector2(0.96f, 0.94f), TextAlignmentOptions.TopRight);
        BallText.characterSpacing = 10f;
        MultText = Text(HudRoot.transform, "x1", 64, Palette.Secondary, new Vector2(0.96f, 0.89f), TextAlignmentOptions.TopRight);
        MessageText = Text(HudRoot.transform, "", 96, Palette.Accent, new Vector2(0.5f, 0.62f), TextAlignmentOptions.Center);
        MessageText.characterSpacing = 8f;
        MessageText.gameObject.SetActive(false);

        // Goal hint: always tells the player what to aim for next.
        GoalText = Text(HudRoot.transform, "", 30, Palette.WithAlpha(Palette.Light, 0.85f), new Vector2(0.5f, 0.045f), TextAlignmentOptions.Center);
        GoalText.characterSpacing = 10f;
        Toast = Text(HudRoot.transform, "", 32, Palette.Accent, new Vector2(0.5f, 0.86f), TextAlignmentOptions.Center);
        Toast.characterSpacing = 8f;
        Toast.gameObject.SetActive(false);
        Coach = Text(HudRoot.transform, "", 40, Palette.Light, new Vector2(0.5f, 0.3f), TextAlignmentOptions.Center);
        Coach.characterSpacing = 8f;
        Coach.outlineWidth = 0.3f;

        // Plunger power meter (scaled bar, no sprite needed)
        var meterBg = Rect(HudRoot.transform, "PowerBg", new Vector2(0.955f, 0.12f), new Vector2(26, 260), new Vector2(0.5f, 0f));
        meterBg.gameObject.AddComponent<Image>().color = Palette.WithAlpha(Palette.Rails, 0.8f);
        PowerFill = Rect(meterBg, "PowerFill", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
        PowerFill.anchorMin = new Vector2(0f, 0f); PowerFill.anchorMax = new Vector2(1f, 1f);
        PowerFill.offsetMin = new Vector2(4, 4); PowerFill.offsetMax = new Vector2(-4, -4);
        PowerFill.gameObject.AddComponent<Image>().color = Palette.Secondary;
        PowerFill.localScale = new Vector3(1f, 0f, 1f);
        var pl = Text(HudRoot.transform, "POWER", 22, Palette.WithAlpha(Palette.Light, 0.6f), new Vector2(0.955f, 0.095f), TextAlignmentOptions.Center);
        pl.characterSpacing = 10f;

        // ---- Title ----
        TitleRoot = Panel("Title", transform);
        var tScrim = Rect(TitleRoot.transform, "Scrim", new Vector2(0.5f, 0.42f), new Vector2(3000, 640), new Vector2(0.5f, 0.5f));
        tScrim.gameObject.AddComponent<Image>().color = Palette.WithAlpha(Palette.Shadow, 0.55f);
        var title = Text(TitleRoot.transform, "PINPALL", 150, Palette.Accent, new Vector2(0.5f, 0.64f), TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold | FontStyles.Italic;
        title.characterSpacing = 14f;
        title.outlineColor = Palette.Secondary;
        title.outlineWidth = 0.22f;
        titlePrompt = Text(TitleRoot.transform, "PRESS SPACE TO PLAY", 40, Palette.WithAlpha(Palette.Light, 0.75f), new Vector2(0.5f, 0.27f), TextAlignmentOptions.Center);
        titlePrompt.characterSpacing = 18f;
        TitleBest = Text(TitleRoot.transform, "BEST 0", 32, Palette.Primary, new Vector2(0.5f, 0.52f), TextAlignmentOptions.Center);
        TitleBest.characterSpacing = 14f;
        var help = titleHelp = Text(TitleRoot.transform, "", 24, Palette.WithAlpha(Palette.Light, 0.5f), new Vector2(0.5f, 0.07f), TextAlignmentOptions.Center);
        help.characterSpacing = 8f;
        TitleBoard = Board(TitleRoot.transform);
        (TitleProgressHead, TitleProgress) = ProgressPanel(TitleRoot.transform);
        TitleTheme = Text(TitleRoot.transform, "", 30, Palette.Light, new Vector2(0.5f, 0.44f), TextAlignmentOptions.Center);
        TitleTheme.characterSpacing = 8f;
        TitleBall = Text(TitleRoot.transform, "", 30, Palette.Light, new Vector2(0.5f, 0.39f), TextAlignmentOptions.Center);
        TitleBall.characterSpacing = 8f;
        TitleUnlock = Text(TitleRoot.transform, "", 20, Palette.WithAlpha(Palette.Light, 0.55f), new Vector2(0.5f, 0.335f), TextAlignmentOptions.Center);
        TitleUnlock.characterSpacing = 6f;

        // ---- Pause / settings ----
        PauseRoot = Panel("Pause", transform);
        var pScrim = Rect(PauseRoot.transform, "Scrim", new Vector2(0.5f, 0.5f), new Vector2(4000, 3000), new Vector2(0.5f, 0.5f));
        pScrim.gameObject.AddComponent<Image>().color = Palette.WithAlpha(Palette.Shadow, 0.88f);
        var pt = Text(PauseRoot.transform, "PAUSED", 120, Palette.Accent, new Vector2(0.5f, 0.74f), TextAlignmentOptions.Center);
        pt.characterSpacing = 16f;
        PauseItems = new TextMeshProUGUI[5];
        for (int i = 0; i < PauseItems.Length; i++)
        {
            PauseItems[i] = Text(PauseRoot.transform, "", 44, Palette.Light, new Vector2(0.5f, 0.56f - i * 0.075f), TextAlignmentOptions.Center);
            PauseItems[i].characterSpacing = 10f;
        }
        PausePrompt = Text(PauseRoot.transform, "UP / DOWN  SELECT     LEFT / RIGHT  ADJUST     ENTER  CONFIRM", 24, Palette.WithAlpha(Palette.Light, 0.5f), new Vector2(0.5f, 0.12f), TextAlignmentOptions.Center);
        PausePrompt.characterSpacing = 8f;

        // ---- Game over ----
        EndRoot = Panel("End", transform);
        var eScrim = Rect(EndRoot.transform, "Scrim", new Vector2(0.5f, 0.5f), new Vector2(4000, 3000), new Vector2(0.5f, 0.5f));
        eScrim.gameObject.AddComponent<Image>().color = Palette.WithAlpha(Palette.Shadow, 0.7f);
        EndBanner = Text(EndRoot.transform, "GAME OVER", 110, Palette.Secondary, new Vector2(0.5f, 0.72f), TextAlignmentOptions.Center);
        EndBanner.characterSpacing = 12f;
        EndScore = Text(EndRoot.transform, "0", 90, Palette.Accent, new Vector2(0.5f, 0.58f), TextAlignmentOptions.Center);
        EndBest = Text(EndRoot.transform, "BEST 0", 32, Palette.Primary, new Vector2(0.5f, 0.49f), TextAlignmentOptions.Center);
        EndBest.characterSpacing = 14f;
        EndNewBest = Text(EndRoot.transform, "NEW HIGH SCORE", 30, Palette.Accent, new Vector2(0.5f, 0.42f), TextAlignmentOptions.Center);
        EndNewBest.characterSpacing = 16f;
        endPrompt = Text(EndRoot.transform, "SPACE  PLAY AGAIN      ESC  TITLE", 28, Palette.WithAlpha(Palette.Light, 0.75f), new Vector2(0.5f, 0.17f), TextAlignmentOptions.Center);
        endPrompt.characterSpacing = 14f;
        EndBoard = Board(EndRoot.transform);
        (EndProgressHead, EndProgress) = ProgressPanel(EndRoot.transform);
        EndEntry = Text(EndRoot.transform, "", 96, Palette.Accent, new Vector2(0.5f, 0.31f), TextAlignmentOptions.Center);
        EndEntry.characterSpacing = 30f;
        EndEntry.gameObject.SetActive(false);
        ApplyPrompts();

        // ---- Overlays ----
        flash = Rect(transform, "Flash", new Vector2(0.5f, 0.5f), new Vector2(4000, 3000), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
        flash.color = Palette.WithAlpha(Palette.Accent, 0f);
        flash.raycastTarget = false;
        fade = Rect(transform, "Fade", new Vector2(0.5f, 0.5f), new Vector2(4000, 3000), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
        fade.color = Palette.WithAlpha(Palette.Shadow, 1f);
        fade.raycastTarget = false;
    }

    public static string LaunchKey => PinballInput.UsingRemote ? "CLICK" : PinballInput.UsingGamepad ? "A" : "SPACE";

    // Prompts follow the last device used (keyboard or Xbox controller).
    // Switch the game-over prompt between "play again" and initials entry.
    public void SetEntryPrompts(bool on) { entryPrompts = on; ApplyPrompts(); }

    void ApplyPrompts()
    {
        bool pad = PinballInput.UsingGamepad, remote = PinballInput.UsingRemote;
        titlePrompt.text = remote ? "CLICK TO PLAY" : pad ? "PRESS A TO PLAY" : "PRESS SPACE TO PLAY";
        titleHelp.text = remote
            ? "FLIPPERS  TOUCH LEFT / RIGHT     PLUNGER  HOLD CLICK     NUDGE  PLAY/PAUSE     PAUSE  MENU"
            : pad
            ? "FLIPPERS  LB / RB  OR  LT / RT     PLUNGER  HOLD A     NUDGE  Y     PAUSE  MENU"
            : "FLIPPERS  SHIFT / Z  / ARROWS     PLUNGER  HOLD SPACE     NUDGE  UP / N     PAUSE  ESC";
        PausePrompt.text = remote
            ? "SWIPE  SELECT / ADJUST     CLICK  CONFIRM     MENU  RESUME"
            : pad
            ? "D-PAD  SELECT / ADJUST     A  CONFIRM     B  RESUME"
            : "UP / DOWN  SELECT     LEFT / RIGHT  ADJUST     ENTER  CONFIRM";
        endPrompt.text = remote
            ? (entryPrompts ? "SWIPE UP / DOWN  LETTER     SWIPE LEFT / RIGHT  MOVE     MENU  OK" : "CLICK  PLAY AGAIN      MENU  TITLE")
            : entryPrompts
            ? (pad ? "UP / DOWN  LETTER     LEFT / RIGHT  MOVE     A  OK" : "TYPE YOUR INITIALS     ARROWS  ADJUST     ENTER  OK")
            : (pad ? "A  PLAY AGAIN      B  TITLE" : "SPACE  PLAY AGAIN      ESC  TITLE");
    }

    void OnEnable() => PinballInput.DeviceChanged += ApplyPrompts;
    void OnDisable() => PinballInput.DeviceChanged -= ApplyPrompts;

    void Update()
    {
        float pulse = 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f));
        if (titlePrompt) titlePrompt.alpha = pulse * 0.75f + 0.1f;
        if (endPrompt) endPrompt.alpha = pulse * 0.75f + 0.1f;
    }

    public void Show(GameState s)
    {
        HudRoot.SetActive(s == GameState.Playing || s == GameState.Paused);
        TitleRoot.SetActive(s == GameState.Title);
        PauseRoot.SetActive(s == GameState.Paused);
        EndRoot.SetActive(s == GameState.Ended);
    }

    public IEnumerator FadeIn(float d = 0.3f) => Ease.Tween(d, t => SetAlpha(fade, 1f - t), Ease.OutCubic);
    public IEnumerator FadeOut(float d = 0.3f) => Ease.Tween(d, t => SetAlpha(fade, t), Ease.OutCubic);

    public void Flash(Color c, float alpha = 0.6f, float d = 0.12f)
    {
        flash.color = Palette.WithAlpha(c, alpha);
        StartCoroutine(Ease.Tween(d, t => SetAlpha(flash, alpha * (1f - t)), Ease.OutCubic));
    }

    public void Message(string text, Color c, float hold = 1.1f)
    {
        if (messageCo != null) StopCoroutine(messageCo);
        messageCo = StartCoroutine(MessageRoutine(text, c, hold));
    }

    IEnumerator MessageRoutine(string text, Color c, float hold)
    {
        MessageText.gameObject.SetActive(true);
        MessageText.text = text;
        MessageText.color = c;
        MessageText.alpha = 1f;
        var tr = MessageText.rectTransform;
        yield return Ease.Tween(0.35f, t => tr.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, t), Ease.OutBack);
        yield return new WaitForSecondsRealtime(hold);
        yield return Ease.Tween(0.2f, t => { tr.localScale = Vector3.one * (1f - t); MessageText.alpha = 1f - t; }, Ease.OutCubic);
        MessageText.gameObject.SetActive(false);
    }

    public IEnumerator PopBanner(RectTransform tr)
    {
        tr.localScale = Vector3.zero;
        yield return Ease.Tween(0.35f, t => tr.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, t), Ease.OutBack);
    }

    public void Punch(RectTransform tr, float amount = 0.12f)
    {
        StartCoroutine(Ease.Tween(0.18f, t => tr.localScale = Vector3.one * (1f + amount * (1f - t)), Ease.OutCubic));
    }

    static void SetAlpha(Image img, float a) { var c = img.color; c.a = a; img.color = c; }

    // ---------- builders ----------
    static GameObject Panel(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt.gameObject;
    }

    static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 size, Vector2 pivot)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
        return rt;
    }

    // Top-10 table at the right edge (the table itself owns the centre of the frame).
    static TextMeshProUGUI Board(Transform parent)
    {
        var bg = Rect(parent, "BoardBg", new Vector2(0.865f, 0.52f), new Vector2(470, 560), new Vector2(0.5f, 0.5f));
        bg.gameObject.AddComponent<Image>().color = Palette.WithAlpha(Palette.Shadow, 0.6f);
        bg.name = "BoardBg";
        var head = Text(parent, "HIGH SCORES", 34, Palette.Secondary, new Vector2(0.865f, 0.74f), TextAlignmentOptions.Center);
        head.characterSpacing = 14f;
        head.name = "BoardHead";
        var t = Text(parent, "", 30, Palette.Light, new Vector2(0.865f, 0.5f), TextAlignmentOptions.Center);
        t.characterSpacing = 0f;
        t.lineSpacing = 18f;
        t.name = "Board";
        return t;
    }

    // Player panel at the left edge: level, XP, missions, daily challenge.
    static (TextMeshProUGUI head, TextMeshProUGUI body) ProgressPanel(Transform parent)
    {
        var bg = Rect(parent, "BoardBgL", new Vector2(0.135f, 0.52f), new Vector2(470, 560), new Vector2(0.5f, 0.5f));
        bg.gameObject.AddComponent<Image>().color = Palette.WithAlpha(Palette.Shadow, 0.6f);
        var head = Text(parent, "LEVEL 1", 34, Palette.Accent, new Vector2(0.135f, 0.74f), TextAlignmentOptions.Center);
        head.characterSpacing = 14f;
        var body = Text(parent, "", 21, Palette.Light, new Vector2(0.135f - 215f / 1920f, 0.70f), TextAlignmentOptions.TopLeft);
        body.characterSpacing = 3f;
        body.lineSpacing = 6f;
        body.rectTransform.sizeDelta = new Vector2(430, 500);
        return (head, body);
    }

    public static string FlipKeys => PinballInput.UsingRemote ? "LEFT / RIGHT ON THE TOUCH SURFACE" : PinballInput.UsingGamepad ? "LB / RB" : "SHIFT  OR  LEFT / RIGHT";

    // Mission-complete style toasts, queued so they never overwrite each other.
    public void ShowToast(string text, Color c)
    {
        toasts.Enqueue((text, c));
        if (toastCo == null) toastCo = StartCoroutine(ToastRoutine());
    }

    IEnumerator ToastRoutine()
    {
        while (toasts.Count > 0)
        {
            var (text, c) = toasts.Dequeue();
            Toast.gameObject.SetActive(true);
            Toast.text = text; Toast.color = c;
            var tr = Toast.rectTransform;
            yield return Ease.Tween(0.3f, t => { tr.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, t); Toast.alpha = t; }, Ease.OutBack);
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Ease.Tween(0.25f, t => Toast.alpha = 1f - t, Ease.OutCubic);
        }
        Toast.gameObject.SetActive(false);
        toastCo = null;
    }

    public void SetCoach(string text)
    {
        if (string.IsNullOrEmpty(text)) { if (Coach.gameObject.activeSelf) Coach.gameObject.SetActive(false); return; }
        if (!Coach.gameObject.activeSelf) Coach.gameObject.SetActive(true);
        if (Coach.text != text) { Coach.text = text; Punch(Coach.rectTransform, 0.1f); }
        Coach.alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
    }

    public static string Mono(string table) => "<mspace=0.6em>" + table + "</mspace>";

    static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, Vector2 anchor, TextAlignmentOptions align)
    {
        var pivot = align switch
        {
            TextAlignmentOptions.TopLeft => new Vector2(0f, 1f),
            TextAlignmentOptions.TopRight => new Vector2(1f, 1f),
            _ => new Vector2(0.5f, 0.5f),
        };
        var rt = Rect(parent, "Text", anchor, new Vector2(1800, size * 1.4f), pivot);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = FontStyles.Bold;
        t.characterSpacing = 4f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        t.outlineWidth = 0.18f;
        t.outlineColor = Palette.Shadow;
        return t;
    }
}
