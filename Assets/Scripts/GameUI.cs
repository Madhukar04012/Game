using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Multi-touch safe button: locks the pointerId on PointerDown and releases only on PointerUp/OnDisable,
// so sliding a thumb slightly off the button never drops steering or throttle mid-corner.
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public bool Held { get; private set; }
    public System.Action onPress;
    public Image img;
    public Color baseColor;
    int activePointer = int.MinValue;

    void Awake() { img = GetComponent<Image>(); baseColor = img.color; }

    public void OnPointerDown(PointerEventData e)
    {
        if (Held) return;
        Held = true;
        activePointer = e.pointerId;
        img.color = new Color(Mathf.Min(1f, baseColor.r + 0.14f), Mathf.Min(1f, baseColor.g + 0.14f), Mathf.Min(1f, baseColor.b + 0.14f), Mathf.Min(1f, baseColor.a + 0.35f));
        transform.localScale = Vector3.one * 0.94f;
        onPress?.Invoke();
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId == activePointer) Release();
    }

    void OnDisable() => Release();

    public void Release()
    {
        Held = false;
        activePointer = int.MinValue;
        if (img) img.color = baseColor;
        transform.localScale = Vector3.one;
    }

    public void SetColor(Color c) { baseColor = c; if (img) img.color = c; }
}

// Full-screen transparent drag surface for 360-degree Car Show orbit.
public class DragSurface : MonoBehaviour, IDragHandler
{
    public System.Action<Vector2> onDrag;
    public void OnDrag(PointerEventData e) => onDrag?.Invoke(e.delta);
}

// Click-safe menu/card button: fires only on a clean tap (IPointerClickHandler),
// so dragging inside a ScrollRect never accidentally triggers a button.
public class TapButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public System.Action onClick;
    public Image img;
    public Color baseColor;

    void Awake() { img = GetComponent<Image>(); if (img) baseColor = img.color; }

    public void OnPointerDown(PointerEventData e)
    {
        if (img) img.color = new Color(Mathf.Min(1f, baseColor.r + 0.14f), Mathf.Min(1f, baseColor.g + 0.14f), Mathf.Min(1f, baseColor.b + 0.14f), Mathf.Min(1f, baseColor.a + 0.3f));
        transform.localScale = Vector3.one * 0.95f;
    }

    public void OnPointerUp(PointerEventData e) => ResetVisual();
    void OnDisable() => ResetVisual();

    public void OnPointerClick(PointerEventData e)
    {
        ResetVisual();
        onClick?.Invoke();
    }

    void ResetVisual()
    {
        if (img) img.color = baseColor;
        transform.localScale = Vector3.one;
    }

    public void SetColor(Color c) { baseColor = c; if (img) img.color = c; }
}

// Safe-area HUD, direct Start screen, 3D Car Show, 1-tap first-run Control Picker,
// Pause menu, 60-car Class-filtered Dealership & Garage, and Settings stack.
public class GameUI : MonoBehaviour
{
    public RaceManager race;
    public TierManager tiers;

    RectTransform safeRoot;
    Rect lastSafe;
    Vector2Int lastScreen;

    GameObject hudLayer, titleScreen, loadingScreen, showroomScreen, controlPicker, menu, garage, settings, eventActionsRow;
    GameObject carsTab, upgradeTab;
    HoldButton left, right, gas, brake, hand, nitro;
    Text speedText, gearText, statusText, flashText, tierText, carText, creditsText;
    Text titleCarText, titleCreditsText, titleEnvText, titleRecordsText, showCarText, showSpecText, showAngleText, showTimeText;
    Text loadTitleText, loadStatusText, loadTipText;
    RectTransform nitroFill, rpmFill, loadFill, mapRt;
    RectTransform titleSpdBar, titleGrpBar, titleN2oBar;
    bool mapExpanded;
    Font font;
    bool lastNitro;
    int lastSpeedKmh = -1, lastGear = -99, lastCredits = -1;
    string lastStatus = "", lastFlash = "", lastTier = "", lastCarName = "";
    float localToastTime;
    string localToast = "";
    float loadTimer, loadDuration;
    System.Action loadDone;
    System.Action pendingAfterControlPick;

    readonly List<(TapButton btn, System.Func<bool> selected)> menuOptions = new();
    readonly List<(TapButton btn, int index)> carCards = new();
    readonly List<(TapButton btn, string cls)> classTabs = new();
    readonly List<TapButton> paintSwatches = new();
    readonly List<TapButton> showSwatches = new();
    string activeClassFilter = "ALL";
    bool showingCarsTab = true;
    int showAngleIdx, showTimeIdx;
    bool showroomFromMenu, showroomFromGarage, garageFromTitle, settingsFromTitle;

    static Sprite roundedSprite, bevelButtonSprite, pedalSprite, pillSprite, circleSprite, scrimSprite;

    static readonly Color Pad = new(0.14f, 0.17f, 0.23f, 0.85f);
    static readonly Color HudPad = new(0.08f, 0.11f, 0.17f, 0.68f);
    static readonly Color PanelBg = new(0.05f, 0.07f, 0.11f, 0.95f);
    static readonly Color CardBg = new(0.10f, 0.13f, 0.20f, 0.90f);
    static readonly Color RimColor = new(1f, 1f, 1f, 0.18f);
    static readonly Color AccentGreen = new(0.14f, 0.78f, 0.34f, 0.96f);
    static readonly Color AccentBlue = new(0.14f, 0.52f, 0.94f, 0.96f);
    static readonly Color AccentAmber = new(0.95f, 0.64f, 0.10f, 0.96f);
    static readonly Color AccentRed = new(0.86f, 0.20f, 0.20f, 0.94f);

    CarController Car => World.I ? World.I.Car : null;
    ChaseCamera Chase => FindAnyObjectByType<ChaseCamera>();

    static Sprite MakeRounded(int size, int radius, float topShade, float botShade, float rimAlpha, bool bottomLip)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float c = size - 1 - radius;
        for (int y = 0; y < size; y++)
        {
            float vy = y / (float)(size - 1);
            float grad = Mathf.Lerp(botShade, topShade, vy);
            if (bottomLip && y < 5) grad *= 0.72f; // subtle 3D bottom lip
            for (int x = 0; x < size; x++)
            {
                float dx = x < radius ? radius - x : (x > c ? x - c : 0f);
                float dy = y < radius ? radius - y : (y > c ? y - c : 0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius + 0.5f - dist);
                float edge = Mathf.Clamp01(1f - Mathf.Abs(dist - (radius - 1.2f)));
                float col = Mathf.Clamp01(grad + edge * rimAlpha);
                byte b = (byte)Mathf.RoundToInt(col * 255f);
                px[y * size + x] = new Color32(b, b, b, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    static void EnsureSprites()
    {
        if (!roundedSprite) roundedSprite = MakeRounded(64, 16, 0.98f, 0.88f, 0.08f, false);
        if (!bevelButtonSprite) bevelButtonSprite = MakeRounded(96, 18, 1.0f, 0.74f, 0.20f, true);
        if (!pedalSprite) pedalSprite = MakeRounded(96, 24, 0.96f, 0.78f, 0.24f, true);
        if (!pillSprite) pillSprite = MakeRounded(64, 30, 1.0f, 0.82f, 0.16f, false);
        if (!circleSprite)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            float half = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half, dy = y - half;
                    float a = Mathf.Clamp01(half - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            circleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }
        if (!scrimSprite)
        {
            var tex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[32];
            for (int y = 0; y < 32; y++)
            {
                float t = 1f - y / 31f;
                px[y] = new Color32(6, 10, 18, (byte)(t * t * 220));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            scrimSprite = Sprite.Create(tex, new Rect(0, 0, 1, 32), new Vector2(0.5f, 0.5f));
        }
    }

    public void Build()
    {
        EnsureSprites();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.transform.SetParent(transform);
        es.GetComponent<EventSystem>().pixelDragThreshold = 24;

        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform);
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();

        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeRoot = safeGo.GetComponent<RectTransform>();
        safeRoot.SetParent(canvasRt, false);
        safeRoot.anchorMin = Vector2.zero;
        safeRoot.anchorMax = Vector2.one;
        safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        ApplySafeArea();

        BuildHud();
        BuildTitleScreen();
        BuildShowroom();
        BuildControlPicker();
        BuildMenu();
        BuildGarage();
        BuildSettings();
        BuildLoadingScreen();

        ApplyScheme();
        if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
        Garage.CreditsChanged += RefreshAllHeaders;
        if (World.I != null) World.I.CarChanged += CarChanged;
        Application.backButtonLeavesApp = false;
        backAction = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
        backAction.AddBinding("<Gamepad>/select");
        backAction.performed += _ => backPending = true;
        backAction.Enable();

        var args = System.Environment.GetCommandLineArgs();
        bool isAutoTest = System.Array.IndexOf(args, "-autotest") >= 0 || System.Array.IndexOf(args, "-carshow") >= 0;
        if (isAutoTest) ShowTitle(false);
        else
        {
            ShowTitle(true);
            StartLoading("APEX COAST", 1.25f, () => { });
        }
    }

    void ApplySafeArea()
    {
        Rect safe = Screen.safeArea;
        if (Screen.width <= 0 || Screen.height <= 0 || safe.width <= 0 || safe.height <= 0) return;
        if (safe == lastSafe && lastScreen.x == Screen.width && lastScreen.y == Screen.height) return;
        lastSafe = safe;
        lastScreen = new Vector2Int(Screen.width, Screen.height);
        safeRoot.anchorMin = new Vector2(safe.x / Screen.width, safe.y / Screen.height);
        safeRoot.anchorMax = new Vector2((safe.x + safe.width) / Screen.width, (safe.y + safe.height) / Screen.height);
        safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
    }

    void BuildHud()
    {
        hudLayer = new GameObject("HudLayer", typeof(RectTransform));
        var root = Fill(hudLayer, safeRoot);

        left  = Hold(root, "<", new Vector2(0, 0), new Vector2(48, 44), new Vector2(236, 236), new Color(0.55f, 0.72f, 0.95f));
        right = Hold(root, ">", new Vector2(0, 0), new Vector2(310, 44), new Vector2(236, 236), new Color(0.55f, 0.72f, 0.95f));
        gas   = Hold(root, "GAS", new Vector2(1, 0), new Vector2(-48, 44), new Vector2(216, 290), AccentGreen);
        brake = Hold(root, "BRAKE", new Vector2(1, 0), new Vector2(-290, 44), new Vector2(204, 204), AccentRed);
        hand  = Hold(root, "DRIFT", new Vector2(1, 0), new Vector2(-290, 272), new Vector2(204, 146), AccentAmber);
        nitro = Hold(root, "NITRO", new Vector2(1, 0), new Vector2(-48, 360), new Vector2(216, 146), AccentBlue);
        nitro.onPress = () => Haptics.Buzz(30);

        Button(root, "||", new Vector2(1, 1), new Vector2(-34, -28), new Vector2(110, 82), HudPad).onClick = () => ShowMenu(true);
        Button(root, "RESET", new Vector2(1, 1), new Vector2(-160, -28), new Vector2(146, 82), HudPad).onClick = () => Car.Respawn();
        Button(root, "CAM", new Vector2(1, 1), new Vector2(-322, -28), new Vector2(130, 82), HudPad).onClick = () =>
        {
            string view = Chase ? Chase.NextView() : "";
            localToast = $"CAM: {view}";
            localToastTime = 1.2f;
        };
        tierText = Label(root, new Vector2(1, 1), new Vector2(-34, -122), new Vector2(420, 38), 24, TextAnchor.UpperRight);
        tierText.color = new Color(0.85f, 0.90f, 0.96f, 0.78f);

        // Top-left Speedometer + Gear + RPM + Nitro glass card
        var cluster = Card(root, new Vector2(0, 1), new Vector2(34, -24), new Vector2(400, 186), new Color(0.05f, 0.08f, 0.13f, 0.72f));
        speedText = Label(cluster, new Vector2(0, 1), new Vector2(20, -4), new Vector2(270, 92), 78, TextAnchor.UpperLeft);
        gearText = Label(cluster, new Vector2(1, 1), new Vector2(-18, -14), new Vector2(96, 68), 46, TextAnchor.MiddleRight);
        gearText.color = new Color(1f, 0.80f, 0.22f);
        carText = Label(cluster, new Vector2(0, 1), new Vector2(22, -92), new Vector2(356, 32), 23, TextAnchor.UpperLeft);
        carText.color = new Color(0.86f, 0.91f, 0.96f, 0.9f);

        // RPM bar
        var rpmBg = new GameObject("RpmBar", typeof(RectTransform), typeof(Image));
        Place(rpmBg, cluster, new Vector2(0, 0), new Vector2(20, 36), new Vector2(360, 10));
        var rpmBgImg = rpmBg.GetComponent<Image>();
        rpmBgImg.sprite = roundedSprite; rpmBgImg.type = Image.Type.Sliced; rpmBgImg.color = new Color(0f, 0f, 0f, 0.5f); rpmBgImg.raycastTarget = false;
        var rpmGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        rpmFill = Place(rpmGo, rpmBg.GetComponent<RectTransform>(), new Vector2(0, 0.5f), Vector2.zero, new Vector2(360, 10));
        var rpmImg = rpmGo.GetComponent<Image>();
        rpmImg.sprite = roundedSprite; rpmImg.type = Image.Type.Sliced; rpmImg.color = new Color(1f, 0.58f, 0.16f); rpmImg.raycastTarget = false;

        // Nitro bar
        var barBg = new GameObject("NitroBar", typeof(RectTransform), typeof(Image));
        Place(barBg, cluster, new Vector2(0, 0), new Vector2(20, 14), new Vector2(360, 14));
        var bgImg = barBg.GetComponent<Image>();
        bgImg.sprite = roundedSprite; bgImg.type = Image.Type.Sliced; bgImg.color = new Color(0f, 0f, 0f, 0.55f); bgImg.raycastTarget = false;
        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        nitroFill = Place(fill, barBg.GetComponent<RectTransform>(), new Vector2(0, 0.5f), Vector2.zero, new Vector2(360, 14));
        var fillImg = fill.GetComponent<Image>();
        fillImg.sprite = roundedSprite; fillImg.type = Image.Type.Sliced; fillImg.color = new Color(0.24f, 0.72f, 1f); fillImg.raycastTarget = false;

        creditsText = Label(root, new Vector2(0, 1), new Vector2(452, -30), new Vector2(210, 46), 30, TextAnchor.UpperLeft);
        creditsText.color = new Color(1f, 0.82f, 0.25f);

        var statusGo = new GameObject("StatusText", typeof(RectTransform), typeof(Text), typeof(Shadow));
        var statusRt = statusGo.GetComponent<RectTransform>();
        statusRt.SetParent(root, false);
        statusRt.anchorMin = new Vector2(0, 1);
        statusRt.anchorMax = new Vector2(1, 1);
        statusRt.pivot = new Vector2(0.5f, 1);
        statusRt.offsetMin = new Vector2(670, -170);
        statusRt.offsetMax = new Vector2(-470, -20);
        statusText = statusGo.GetComponent<Text>();
        statusText.font = font;
        statusText.fontSize = 28;
        statusText.alignment = TextAnchor.UpperCenter;
        statusText.color = Color.white;
        statusText.supportRichText = true;
        statusText.raycastTarget = false;
        statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
        statusText.verticalOverflow = VerticalWrapMode.Overflow;
        flashText  = Label(root, new Vector2(0.5f, 0.5f), new Vector2(0, 130), new Vector2(1200, 200), 74, TextAnchor.MiddleCenter);
        flashText.color = new Color(1f, 0.9f, 0.2f);

        var map = new GameObject("MiniMap", typeof(RectTransform));
        mapRt = Place(map, root, new Vector2(0, 1), new Vector2(34, -224), new Vector2(280, 280));
        map.AddComponent<MiniMap>().Build(mapRt);
        var mapTap = new GameObject("MiniMapTap", typeof(RectTransform), typeof(Image));
        Fill(mapTap, mapRt);
        mapTap.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
        mapTap.AddComponent<TapButton>().onClick = () =>
        {
            mapExpanded = !mapExpanded;
            mapRt.sizeDelta = mapExpanded ? new Vector2(460, 460) : new Vector2(280, 280);
        };
    }

    // ---- Loading Screen ----

    static readonly string[] LoadTips =
    {
        "TIP: Hold DRIFT into corners to build up to a 5x combo multiplier.",
        "TIP: Deep puddles on wet tarmac reduce grip at high speed.",
        "TIP: Use CAR SHOW in the lobby to spin your car 360° and test paints.",
        "TIP: Drifting refills your Nitro bar faster than cruising.",
        "TIP: Switch between Buttons, Tilt, and Pro pedals anytime in Settings."
    };

    void BuildLoadingScreen()
    {
        loadingScreen = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Image));
        var rt = Fill(loadingScreen, safeRoot.parent.GetComponent<RectTransform>());
        loadingScreen.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 1f);

        var inner = new GameObject("LoadSafe", typeof(RectTransform));
        var innerRt = Fill(inner, rt);

        loadTitleText = Label(innerRt, new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(1200, 110), 78, TextAnchor.MiddleCenter);
        loadTitleText.text = "APEX COAST";

        var sub = Label(innerRt, new Vector2(0.5f, 0.5f), new Vector2(0, 42), new Vector2(1200, 44), 26, TextAnchor.MiddleCenter);
        sub.text = "NEW ZEALAND OPEN-WORLD RACING";
        sub.color = new Color(0.75f, 0.85f, 0.96f, 0.8f);

        var barBg = new GameObject("LoadBarBg", typeof(RectTransform), typeof(Image));
        Place(barBg, innerRt, new Vector2(0.5f, 0.5f), new Vector2(0, -36), new Vector2(760, 18));
        var bgImg = barBg.GetComponent<Image>();
        bgImg.sprite = roundedSprite; bgImg.type = Image.Type.Sliced; bgImg.color = new Color(1f, 1f, 1f, 0.12f); bgImg.raycastTarget = false;

        var fillGo = new GameObject("LoadFill", typeof(RectTransform), typeof(Image));
        loadFill = Place(fillGo, barBg.GetComponent<RectTransform>(), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 18));
        var fImg = fillGo.GetComponent<Image>();
        fImg.sprite = roundedSprite; fImg.type = Image.Type.Sliced; fImg.color = AccentGreen; fImg.raycastTarget = false;

        loadStatusText = Label(innerRt, new Vector2(0.5f, 0.5f), new Vector2(0, -82), new Vector2(900, 40), 24, TextAnchor.MiddleCenter);
        loadStatusText.color = new Color(0.85f, 0.90f, 0.96f, 0.85f);

        loadTipText = Label(innerRt, new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(1400, 48), 24, TextAnchor.MiddleCenter);
        loadTipText.color = new Color(1f, 0.82f, 0.28f, 0.9f);

        loadingScreen.SetActive(false);
    }

    void StartLoading(string title, float duration, System.Action onComplete)
    {
        if (!loadingScreen) { onComplete?.Invoke(); return; }
        loadTitleText.text = title;
        loadDuration = Mathf.Max(0.2f, duration);
        loadTimer = 0f;
        loadDone = onComplete;
        loadTipText.text = LoadTips[Random.Range(0, LoadTips.Length)];
        loadFill.sizeDelta = new Vector2(0f, 18f);
        loadStatusText.text = "Loading Harbour & Roads...";
        loadingScreen.SetActive(true);
    }

    // ---- Direct Client Start Lobby (right after Unity splash + loading) ----

    void BuildTitleScreen()
    {
        titleScreen = new GameObject("TitleScreen", typeof(RectTransform));
        var root = Fill(titleScreen, safeRoot);

        var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
        Place(scrim, root, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(2600, 380));
        var sImg = scrim.GetComponent<Image>();
        sImg.sprite = scrimSprite; sImg.raycastTarget = false;

        // Top Lobby Header Bar (stretches cleanly across all aspect ratios)
        var topBar = StretchBar(root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -128), new Vector2(-36, -20), new Color(0.05f, 0.08f, 0.13f, 0.78f));
        Label(topBar, new Vector2(0, 0.5f), new Vector2(28, 8), new Vector2(460, 62), 50, TextAnchor.MiddleLeft).text = "APEX COAST";
        titleEnvText = Label(topBar, new Vector2(0, 0.5f), new Vector2(30, -28), new Vector2(560, 30), 21, TextAnchor.MiddleLeft);
        titleEnvText.color = new Color(0.75f, 0.87f, 0.98f, 0.85f);

        titleRecordsText = Label(topBar, new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(520, 72), 23, TextAnchor.MiddleCenter);
        titleRecordsText.color = new Color(0.88f, 0.93f, 0.98f, 0.88f);

        var crPill = Card(topBar, new Vector2(1, 0.5f), new Vector2(-246, 0), new Vector2(230, 72), CardBg);
        titleCreditsText = Label(crPill, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 56), 28, TextAnchor.MiddleCenter);
        titleCreditsText.color = new Color(1f, 0.82f, 0.25f);

        Button(topBar, "SETTINGS", new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(208, 72), CardBg).onClick = () =>
        {
            ShowSettings(true);
        };

        // Bottom-left active car showcase card + stat bars + CAR SHOW / GARAGE
        var carCard = Card(root, new Vector2(0, 0), new Vector2(48, 36), new Vector2(640, 290), new Color(0.05f, 0.08f, 0.13f, 0.84f));
        titleCarText = Label(carCard, new Vector2(0, 1), new Vector2(26, -16), new Vector2(588, 82), 32, TextAnchor.UpperLeft);
        titleSpdBar = StatBar(carCard, "SPD", 0.5f, new Vector2(26, -110), new Color(0.25f, 0.78f, 1f), 490f);
        titleGrpBar = StatBar(carCard, "GRP", 0.5f, new Vector2(26, -138), new Color(0.30f, 0.90f, 0.45f), 490f);
        titleN2oBar = StatBar(carCard, "N2O", 0.5f, new Vector2(26, -166), new Color(1f, 0.65f, 0.15f), 490f);

        Button(carCard, "CAR SHOW 360°", new Vector2(0, 0), new Vector2(24, 18), new Vector2(284, 70), AccentAmber).onClick = () => ShowCarShow(true, false);
        Button(carCard, "GARAGE (60)", new Vector2(1, 0), new Vector2(-24, 18), new Vector2(284, 70), AccentBlue).onClick = () =>
        {
            ShowGarage(true);
        };

        // Bottom-right Lobby Mode Cards
        var driftBtn = Button(root, "DRIFT ZONE\n<size=20>60s Harbour Combo</size>", new Vector2(1, 0), new Vector2(-416, 174), new Vector2(310, 114), new Color(0.92f, 0.45f, 0.12f, 0.92f));
        driftBtn.GetComponentInChildren<Text>().fontSize = 28;
        driftBtn.onClick = () => StartDrivingWith(() => StartLoading("DRIFT ZONE", 0.6f, () => race.StartDriftDirect()));

        var sprintBtn = Button(root, "SPRINT RACE\n<size=20>vs 3 Rivals • 3,000 CR</size>", new Vector2(1, 0), new Vector2(-416, 36), new Vector2(310, 122), AccentAmber);
        sprintBtn.GetComponentInChildren<Text>().fontSize = 28;
        sprintBtn.onClick = () => StartDrivingWith(() => StartLoading("SPRINT RACE", 0.6f, () => race.StartSprintDirect()));

        var driveBtn = Button(root, "FREE ROAM\n<size=22>Explore New Zealand</size>", new Vector2(1, 0), new Vector2(-48, 36), new Vector2(348, 252), AccentGreen);
        driveBtn.GetComponentInChildren<Text>().fontSize = 36;
        driveBtn.onClick = () => StartDrivingWith(null);

        titleScreen.SetActive(false);
    }

    void StartDrivingWith(System.Action afterStart)
    {
        if (!GameSettings.FirstRunDone)
        {
            pendingAfterControlPick = afterStart;
            titleScreen.SetActive(false);
            controlPicker.SetActive(true);
            return;
        }
        ShowTitle(false);
        afterStart?.Invoke();
    }

    // ---- Interactive 360 Car Show / Showroom ----

    void BuildShowroom()
    {
        showroomScreen = new GameObject("Showroom", typeof(RectTransform));
        var root = Fill(showroomScreen, safeRoot);

        // Fullscreen drag surface behind buttons so user can spin camera 360 anywhere
        var dragGo = new GameObject("DragSurface", typeof(RectTransform), typeof(Image));
        Fill(dragGo, root);
        dragGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        dragGo.AddComponent<DragSurface>().onDrag = delta => { if (Chase) Chase.DragOrbit(delta); };

        // Top spec banner
        var topCard = Card(root, new Vector2(0, 1), new Vector2(40, -28), new Vector2(680, 146), new Color(0.05f, 0.08f, 0.13f, 0.80f));
        showCarText = Label(topCard, new Vector2(0, 1), new Vector2(24, -14), new Vector2(632, 54), 38, TextAnchor.UpperLeft);
        showSpecText = Label(topCard, new Vector2(0, 1), new Vector2(24, -68), new Vector2(632, 66), 24, TextAnchor.UpperLeft);
        showSpecText.color = new Color(0.84f, 0.90f, 0.96f, 0.9f);

        Button(root, "< PREV", new Vector2(1, 1), new Vector2(-440, -32), new Vector2(164, 78), Pad).onClick = () => StepCar(-1);
        Button(root, "NEXT >", new Vector2(1, 1), new Vector2(-260, -32), new Vector2(164, 78), Pad).onClick = () => StepCar(1);
        Button(root, "BACK", new Vector2(1, 1), new Vector2(-40, -32), new Vector2(190, 78), CardBg).onClick = () => ShowCarShow(false, showroomFromMenu);

        // Bottom controls: Angle, Rev, Time, Quick Paint Swatches, Drive Now (stretches cleanly)
        var botCard = StretchBar(root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(36, 26), new Vector2(-36, 170), new Color(0.05f, 0.08f, 0.13f, 0.84f));
        var angleBtn = Button(botCard, "ANGLE: ORBIT", new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(246, 92), CardBg);
        showAngleText = angleBtn.GetComponentInChildren<Text>();
        showAngleText.fontSize = 25;
        angleBtn.onClick = CycleShowroomAngle;

        var revBtn = Button(botCard, "REV ENGINE", new Vector2(0, 0.5f), new Vector2(284, 0), new Vector2(204, 92), AccentRed);
        revBtn.GetComponentInChildren<Text>().fontSize = 25;
        revBtn.onClick = () =>
        {
            var audio = Car ? Car.GetComponent<CarAudio>() : null;
            if (audio) audio.showroomRev = 1f;
            Haptics.Buzz(35);
        };

        var timeBtn = Button(botCard, "TIME: DAY", new Vector2(0, 0.5f), new Vector2(504, 0), new Vector2(204, 92), CardBg);
        showTimeText = timeBtn.GetComponentInChildren<Text>();
        showTimeText.fontSize = 25;
        timeBtn.onClick = CycleShowroomTime;

        for (int p = 0; p < Garage.PaintCount; p++)
        {
            int idx = p;
            var sw = Swatch(botCard, p == 0 ? "F" : "", new Vector2(0, 0.5f), new Vector2(732 + p % 10 * 66, p < 10 ? 30 : -30), 54, Pad);
            sw.onClick = () =>
            {
                Garage.SetPaint(World.I.specs[GameSettings.Car], idx);
                World.I.SpawnCar(GameSettings.Car);
                Haptics.Buzz(20);
                RefreshShowroom();
            };
            showSwatches.Add(sw);
        }

        Button(botCard, "DRIVE NOW", new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(276, 98), AccentGreen).onClick = () =>
        {
            ShowCarShow(false, false);
            StartDrivingWith(null);
        };

        showroomScreen.SetActive(false);
    }

    void StepCar(int delta)
    {
        int n = World.I.specs.Length;
        World.I.SpawnCar(((GameSettings.Car + delta) % n + n) % n);
        Haptics.Buzz(20);
        RefreshShowroom();
    }

    void CycleShowroomAngle()
    {
        showAngleIdx = (showAngleIdx + 1) % 5;
        string[] names = { "ORBIT", "FRONT 3/4", "SIDE", "REAR 3/4", "LOW HERO" };
        float[] yaws = { 32f, 38f, 90f, 142f, 22f };
        float[] pitches = { 14f, 12f, 8f, 15f, 5f };
        float[] dists = { 5.6f, 5.1f, 5.8f, 5.4f, 4.4f };
        showAngleText.text = $"ANGLE: {names[showAngleIdx]}";
        if (Chase) Chase.SetShowroomAngle(yaws[showAngleIdx], pitches[showAngleIdx], dists[showAngleIdx], showAngleIdx == 0);
    }

    void CycleShowroomTime()
    {
        showTimeIdx = (showTimeIdx + 1) % 3;
        string[] names = { "DAY", "SUNSET", "NIGHT" };
        float[] times = { 0.48f, 0.735f, 0.98f };
        showTimeText.text = $"TIME: {names[showTimeIdx]}";
        if (World.I && World.I.DayNight) World.I.DayNight.time = times[showTimeIdx];
    }

    void RefreshShowroom()
    {
        if (!Car) return;
        var sp = Car.spec;
        string drv = sp.rearDriveShare > 0.7f ? "RWD" : sp.rearDriveShare < 0.3f ? "FWD" : "AWD";
        int topKmh = Mathf.RoundToInt(sp.topSpeed * 3.6f);
        showCarText.text = $"{sp.displayName}  <size=24>({GameSettings.Car + 1}/{World.I.specs.Length})</size>";
        showSpecText.text = $"{sp.carClass}  •  {drv}  •  Top {topKmh} km/h  •  {sp.mass:0} kg\nDrag anywhere to spin 360°";
        int activePaint = Garage.PaintOf(sp);
        for (int p = 0; p < showSwatches.Count; p++)
        {
            Color c = Garage.PaintColor(p, sp);
            c.a = p == activePaint ? 1f : 0.6f;
            showSwatches[p].SetColor(c);
            showSwatches[p].transform.localScale = Vector3.one * (p == activePaint ? 1.15f : 0.92f);
        }
    }

    public void ShowCarShow(bool show, bool fromMenu)
    {
        ReleaseAllInputs();
        if (show) showroomFromGarage = garage.activeSelf;
        else if (!fromMenu) showroomFromGarage = false;
        showroomFromMenu = fromMenu;
        if (titleScreen) titleScreen.SetActive(false);
        if (menu) menu.SetActive(false);
        if (garage) garage.SetActive(false);
        if (settings) settings.SetActive(false);
        hudLayer.SetActive(false);
        showroomScreen.SetActive(show);
        Time.timeScale = 0f;
        if (Chase)
        {
            Chase.OrbitMode = show;
            if (show) Chase.SetShowroomAngle(32f, 14f, 5.6f, true);
        }
        if (show)
        {
            showAngleIdx = 0;
            showAngleText.text = "ANGLE: ORBIT";
            RefreshShowroom();
        }
        else if (fromMenu && showroomFromGarage) ShowGarage(true);
        else if (fromMenu) ShowMenu(true);
        else ShowTitle(true);
    }

    void BuildControlPicker()
    {
        controlPicker = new GameObject("ControlPicker", typeof(RectTransform));
        Fill(controlPicker, safeRoot);
        var panel = Card(controlPicker.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 680), PanelBg);

        Label(panel, new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(1300, 70), 50, TextAnchor.UpperCenter).text = "CHOOSE YOUR STEERING";
        var hint = Label(panel, new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(1300, 44), 26, TextAnchor.UpperCenter);
        hint.text = "You can switch schemes anytime in Settings";
        hint.color = new Color(0.8f, 0.85f, 0.92f, 0.8f);

        (ControlScheme scheme, string title, string desc, Color col)[] cards =
        {
            (ControlScheme.Buttons, "BUTTONS\n<size=26>Recommended</size>", "Left & Right touch pads\nAuto-gas on, tap Brake to slow", AccentGreen),
            (ControlScheme.Tilt, "TILT\n<size=26>Motion Steering</size>", "Steer by tilting your phone\nAuto-gas on, thumbs free for Drift", AccentBlue),
            (ControlScheme.Pro, "PRO\n<size=26>Manual Pedals</size>", "Full manual Gas + Brake pedals\nTotal throttle control", CardBg),
        };
        for (int i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            var btn = Button(panel, $"{c.title}\n\n<size=24>{c.desc}</size>", new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 460, -34), new Vector2(420, 380), c.col);
            btn.GetComponentInChildren<Text>().fontSize = 36;
            btn.onClick = () =>
            {
                GameSettings.Scheme = c.scheme;
                GameSettings.FirstRunDone = true;
                ApplyScheme();
                controlPicker.SetActive(false);
                ShowTitle(false);
                pendingAfterControlPick?.Invoke();
                pendingAfterControlPick = null;
            };
        }
        controlPicker.SetActive(false);
    }

    public void ShowTitle(bool show)
    {
        ReleaseAllInputs();
        if (Chase)
        {
            Chase.OrbitMode = show;
            if (show) Chase.SetShowroomAngle(32f, 14f, 5.8f, true);
        }
        titleScreen.SetActive(show);
        showroomScreen.SetActive(false);
        hudLayer.SetActive(!show);
        menu.SetActive(false);
        garage.SetActive(false);
        settings.SetActive(false);
        controlPicker.SetActive(false);
        Time.timeScale = show ? 0f : 1f;
        RefreshAllHeaders();
    }

    void Update()
    {
        ApplySafeArea();
        if (loadingScreen && loadingScreen.activeSelf)
        {
            backPending = false;
            loadTimer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(loadTimer / loadDuration);
            loadFill.sizeDelta = new Vector2(760f * p, 18f);
            loadStatusText.text = p < 0.35f ? "Loading Harbour & Roads..." : p < 0.7f ? "Streaming City & Traffic..." : p < 0.95f ? "Preparing 60-Car Garage..." : "Ready!";
            if (p >= 1f)
            {
                loadingScreen.SetActive(false);
                var cb = loadDone;
                loadDone = null;
                cb?.Invoke();
            }
            return;
        }

        var car = Car;
        if (!car) return;

        if (localToastTime > 0f) localToastTime -= Time.unscaledDeltaTime;

        Keyboard kb = Keyboard.current;
        if (backPending) { backPending = false; HandleBack(); return; }

        if (hudLayer.activeSelf && !menu.activeSelf && !garage.activeSelf && !settings.activeSelf && !controlPicker.activeSelf && !titleScreen.activeSelf && !showroomScreen.activeSelf)
        {
            ControlScheme scheme = GameSettings.Scheme;
            float kbSteer = 0f, kbGas = 0f, kbBrake = 0f;
            bool kbHand = false, kbNitro = false;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbSteer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbSteer += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbGas = 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbBrake = 1f;
                kbHand = kb.spaceKey.isPressed;
                kbNitro = kb.leftShiftKey.isPressed;
                if (kb.rKey.wasPressedThisFrame) car.Respawn();
                if (kb.cKey.wasPressedThisFrame && Chase)
                {
                    string v = Chase.NextView();
                    localToast = $"CAM: {v}";
                    localToastTime = 1.2f;
                }
            }

            float steer = (right.Held ? 1f : 0f) - (left.Held ? 1f : 0f) + kbSteer;
            if (scheme == ControlScheme.Tilt) steer += TiltSteer();
            bool braking = brake.Held || kbBrake > 0f;
            bool autoGas = scheme != ControlScheme.Pro && !braking;

            car.steerInput = Mathf.Clamp(steer, -1f, 1f);
            car.throttleInput = braking ? 0f : Mathf.Max(gas.Held || autoGas ? 1f : 0f, kbGas);
            car.brakeInput = braking ? 1f : 0f;
            car.handbrake = hand.Held || kbHand;
            car.nitroInput = nitro.Held || kbNitro;
            if (car.NitroActive && !lastNitro) Haptics.Buzz(40);
            lastNitro = car.NitroActive;
        }
        else
        {
            car.steerInput = car.throttleInput = car.brakeInput = 0f;
            car.handbrake = car.nitroInput = false;
        }

        if (hudLayer.activeSelf && !race.IsEventActive && Time.timeScale > 0)
            RememberSafeRoad(car);

        int kmh = Mathf.RoundToInt(car.SpeedKmh);
        if (kmh != lastSpeedKmh) { lastSpeedKmh = kmh; speedText.text = $"{kmh} <size=28>km/h</size>"; }
        if (car.Gear != lastGear) { lastGear = car.Gear; gearText.text = car.Gear < 0 ? "R" : $"G{car.Gear}"; }
        rpmFill.sizeDelta = new Vector2(360f * Mathf.Clamp01(car.EngineRev), 10f);
        nitroFill.sizeDelta = new Vector2(360f * car.Nitro, 14f);

        string st = race.Status;
        if (st != lastStatus) { lastStatus = st; statusText.text = st; }

        string fl = localToastTime > 0f ? localToast : race.Flash;
        if (fl != lastFlash) { lastFlash = fl; flashText.text = fl; }

        string tr = $"{tiers.Current}{(tiers.Auto ? " auto" : "")} • {tiers.Fps:0} FPS";
        if (tr != lastTier) { lastTier = tr; tierText.text = tr; }
    }

    void RefreshAllHeaders()
    {
        if (!Car) return;
        var sp = Car.spec;
        int cr = Garage.Credits;
        if (carText && sp.displayName != lastCarName)
        {
            lastCarName = sp.displayName;
            carText.text = $"{sp.displayName}  •  {sp.carClass}";
        }
        if (creditsText && cr != lastCredits)
        {
            lastCredits = cr;
            creditsText.text = $"{cr:N0} CR";
        }
        if (titleCreditsText) titleCreditsText.text = $"{cr:N0} CR";
        if (titleEnvText && World.I && World.I.DayNight && World.I.Weather)
        {
            float t = World.I.DayNight.time;
            string tod = t > 0.68f && t < 0.8f ? "SUNSET" : t > 0.2f && t < 0.32f ? "DAWN" : World.I.DayNight.Darkness > 0.5f ? "NIGHT" : "DAY";
            titleEnvText.text = $"TIDE RUNNERS HQ  •  {tod}  •  {World.I.Weather.Current.ToString().ToUpper()}";
        }
        if (titleRecordsText)
        {
            float bs = PlayerPrefs.GetFloat("bestSprint3", 0f);
            float bd = PlayerPrefs.GetFloat("bestDrift", 0f);
            string sStr = bs > 0f ? $"{(int)(bs / 60f)}:{bs % 60f:00.0}" : "--";
            string dStr = bd > 0f ? $"{bd:0}" : "--";
            titleRecordsText.text = $"BEST SPRINT: {sStr}   •   BEST DRIFT: {dStr}";
        }
        if (titleCarText)
        {
            string drv = sp.rearDriveShare > 0.7f ? "RWD" : sp.rearDriveShare < 0.3f ? "FWD" : "AWD";
            int upg = Garage.Level(sp, 0) + Garage.Level(sp, 1) + Garage.Level(sp, 2);
            titleCarText.text = $"{sp.displayName}\n<size=22>{sp.carClass} • {drv} • {Mathf.RoundToInt(sp.topSpeed * 3.6f)} km/h • {upg}/9 Upgrades</size>";
            if (titleSpdBar) titleSpdBar.sizeDelta = new Vector2(Mathf.Max(18f, 490f * Mathf.InverseLerp(35f, 85f, sp.topSpeed)), 11f);
            if (titleGrpBar) titleGrpBar.sizeDelta = new Vector2(Mathf.Max(18f, 490f * Mathf.InverseLerp(0.85f, 1.35f, (sp.frontGrip + sp.rearGrip) * 0.5f)), 11f);
            if (titleN2oBar) titleN2oBar.sizeDelta = new Vector2(Mathf.Max(18f, 490f * Mathf.InverseLerp(0.2f, 0.9f, sp.nitroBoost)), 11f);
        }
    }

    // Only player-controlled free roam can replace the recovery point. Events own theirs.
    static void RememberSafeRoad(CarController car)
    {
        if (car.WheelsGrounded != 4 || car.Speed < 4f || car.handbrake ||
            Mathf.Abs(car.DriftAngle) > 8 || car.transform.up.y < 0.97f ||
            (car.transform.position - car.respawnPos).sqrMagnitude < 55f * 55f) return;
        Vector3 p = Vector3.zero;
        foreach (var wheel in car.Contacts)
        {
            if (!wheel.on || (wheel.kind != Ground.Asphalt && wheel.kind != Ground.Dirt)) return;
            p += wheel.point * 0.25f;
        }
        if (p.y < Island.SeaY || (p-car.transform.position).sqrMagnitude > 4f) return;
        var ramp = p - Level.RampBase;
        if (Mathf.Abs(ramp.z) < 8 && ramp.x > -12 && ramp.x < Level.RampLength + 10) return;
        car.SetRespawn(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.forward,Vector3.up)));
    }

    InputAction backAction;
    bool backPending;
    void CarChanged(CarController _) => RefreshAllHeaders();
    void OnDestroy()
    {
        backAction?.Dispose();
        Garage.CreditsChanged -= RefreshAllHeaders;
        if (World.I) World.I.CarChanged -= CarChanged;
    }

    void HandleBack()
    {
        if (controlPicker.activeSelf) { pendingAfterControlPick = null; ShowTitle(true); return; }
        if (settings.activeSelf) { ShowSettings(false); return; }
        if (garage.activeSelf) { ShowGarage(false); return; }
        if (showroomScreen.activeSelf) { ShowCarShow(false, showroomFromMenu); return; }
        if (menu.activeSelf) { ShowMenu(false); return; }
        if (!titleScreen.activeSelf && !controlPicker.activeSelf) ShowMenu(true);
    }

    static float TiltSteer()
    {
        var acc = Accelerometer.current;
        if (acc == null) return 0f;
        Vector3 a = acc.acceleration.ReadValue();
        float side = Screen.orientation == ScreenOrientation.LandscapeRight ? a.y : -a.y;
        float s = Mathf.Abs(side) < 0.05f ? 0f : side * 2.5f * GameSettings.TiltSensitivity;
        return Mathf.Clamp(s, -1f, 1f);
    }

    void ApplyScheme()
    {
        ReleaseAllInputs();
        ControlScheme s = GameSettings.Scheme;
        left.gameObject.SetActive(s != ControlScheme.Tilt);
        right.gameObject.SetActive(s != ControlScheme.Tilt);
        gas.gameObject.SetActive(s == ControlScheme.Pro);
    }

    // ---- pause menu ----

    void BuildMenu()
    {
        menu = new GameObject("Menu", typeof(RectTransform));
        Fill(menu, safeRoot);
        var panel = Card(menu.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1520, 700), PanelBg);

        Label(panel, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(1200, 72), 52, TextAnchor.UpperCenter).text = "PAUSED";

        eventActionsRow = new GameObject("EventActions", typeof(RectTransform));
        var er = Place(eventActionsRow, panel, new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(900, 96));
        Button(er, "RESTART EVENT", new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(380, 90), AccentAmber).onClick = () =>
        {
            ShowMenu(false);
            race.RestartEvent();
        };
        Button(er, "EXIT EVENT", new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(380, 90), AccentRed).onClick = () =>
        {
            race.AbortEvent();
            ShowMenu(false);
        };

        Button(panel, "RESUME", new Vector2(0.5f, 0.5f), new Vector2(-525, -24), new Vector2(320, 146), AccentGreen).onClick = () => ShowMenu(false);
        Button(panel, "CAR SHOW", new Vector2(0.5f, 0.5f), new Vector2(-175, -24), new Vector2(320, 146), AccentAmber).onClick = () => ShowCarShow(true, true);
        Button(panel, "GARAGE", new Vector2(0.5f, 0.5f), new Vector2(175, -24), new Vector2(320, 146), AccentBlue).onClick = () => ShowGarage(true);
        Button(panel, "SETTINGS", new Vector2(0.5f, 0.5f), new Vector2(525, -24), new Vector2(320, 146), CardBg).onClick = () => ShowSettings(true);

        var attr = Label(panel, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(1420, 38), 20, TextAnchor.MiddleCenter);
        attr.text = "Land: Mapzen Terrain Tiles (LINZ, NASA SRTM, USGS, NOAA).  Roads: \u00a9 OpenStreetMap contributors.  Photo textures and sky: ambientCG (CC0)";
        attr.color = new Color(0.75f, 0.8f, 0.88f, 0.7f);
        menu.SetActive(false);
    }

    public void ShowMenu(bool show)
    {
        ReleaseAllInputs();
        if (titleScreen) titleScreen.SetActive(false);
        if (showroomScreen) showroomScreen.SetActive(false);
        if (garage) garage.SetActive(false);
        if (settings) settings.SetActive(false);
        if (controlPicker) controlPicker.SetActive(false);
        if (Chase) Chase.OrbitMode = false;
        hudLayer.SetActive(!show);
        menu.SetActive(show);
        Time.timeScale = show ? 0f : 1f;
        if (show && eventActionsRow) eventActionsRow.SetActive(race != null && race.IsEventActive);
    }

    // ---- garage & 60-car dealership ----

    System.Action refreshGarage;

    void BuildGarage()
    {
        garage = new GameObject("Garage", typeof(RectTransform));
        Fill(garage, safeRoot);
        var panel = Card(garage.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1680, 920), PanelBg);

        var title = Label(panel, new Vector2(0, 1), new Vector2(44, -22), new Vector2(940, 88), 40, TextAnchor.MiddleLeft);

        var carsTabBtn = Button(panel, "CARS (60)", new Vector2(1, 1), new Vector2(-362, -24), new Vector2(280, 82), AccentBlue);
        var upgTabBtn  = Button(panel, "UPGRADE & PAINT", new Vector2(1, 1), new Vector2(-44, -24), new Vector2(302, 82), CardBg);
        carsTabBtn.onClick = () => { showingCarsTab = true; refreshGarage(); };
        upgTabBtn.onClick  = () => { showingCarsTab = false; refreshGarage(); };

        carsTab = new GameObject("CarsTab", typeof(RectTransform));
        var ct = Place(carsTab, panel, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1596, 668));

        string[] classes = { "ALL", "D Street", "C Sport", "B Muscle", "A Super", "S Hyper", "Fun" };
        for (int i = 0; i < classes.Length; i++)
        {
            string cls = classes[i];
            var fb = Button(ct, cls, new Vector2(0, 1), new Vector2(i * 228, 0), new Vector2(214, 62), CardBg);
            fb.GetComponentInChildren<Text>().fontSize = 25;
            fb.onClick = () => { activeClassFilter = cls; PopulateCarGrid(); };
            classTabs.Add((fb, cls));
        }

        var scrollGo = new GameObject("CarScroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
        var scrollRt = Place(scrollGo, ct, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1596, 562));
        var scImg = scrollGo.GetComponent<Image>();
        scImg.sprite = roundedSprite; scImg.type = Image.Type.Sliced; scImg.color = new Color(1f, 1f, 1f, 0.04f);
        scrollGo.GetComponent<Mask>().showMaskGraphic = true;
        var sr = scrollGo.GetComponent<ScrollRect>();
        sr.horizontal = false;
        sr.scrollSensitivity = 35f;

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        var contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.SetParent(scrollRt, false);
        contentRt.anchorMin = new Vector2(0, 1);
        contentRt.anchorMax = new Vector2(1, 1);
        contentRt.pivot = new Vector2(0.5f, 1);
        contentRt.sizeDelta = new Vector2(0, 0);
        var grid = contentGo.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(510, 166);
        grid.spacing = new Vector2(18, 16);
        grid.padding = new RectOffset(14, 14, 14, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.content = contentRt;

        for (int i = 0; i < World.I.specs.Length; i++)
        {
            int idx = i;
            var sp = World.I.specs[i];
            string drv = sp.rearDriveShare > 0.7f ? "RWD" : sp.rearDriveShare < 0.3f ? "FWD" : "AWD";
            int topKmh = Mathf.RoundToInt(sp.topSpeed * 3.6f);

            var cardGo = new GameObject(sp.displayName, typeof(RectTransform), typeof(Image));
            var cardRt = Place(cardGo, contentRt, new Vector2(0, 1), Vector2.zero, new Vector2(510, 166));
            var cImg = cardGo.GetComponent<Image>();
            cImg.sprite = bevelButtonSprite; cImg.type = Image.Type.Sliced; cImg.color = CardBg;
            AddRim(cardGo);
            var cSh = cardGo.AddComponent<Shadow>();
            cSh.effectColor = new Color(0f, 0f, 0f, 0.38f);
            cSh.effectDistance = new Vector2(0f, -3f);

            var titleLbl = Label(cardRt, new Vector2(0, 1), new Vector2(18, -8), new Vector2(474, 38), 27, TextAnchor.UpperLeft);
            titleLbl.text = sp.displayName;
            var metaLbl = Label(cardRt, new Vector2(0, 1), new Vector2(18, -42), new Vector2(474, 28), 20, TextAnchor.UpperLeft);
            metaLbl.text = $"{sp.carClass}  •  {drv}  •  {topKmh} km/h";
            metaLbl.color = new Color(0.8f, 0.87f, 0.95f, 0.85f);

            StatBar(cardRt, "SPD", Mathf.InverseLerp(35f, 85f, sp.topSpeed), new Vector2(18, -78), new Color(0.25f, 0.78f, 1f));
            StatBar(cardRt, "GRP", Mathf.InverseLerp(0.85f, 1.35f, (sp.frontGrip + sp.rearGrip) * 0.5f), new Vector2(18, -104), new Color(0.30f, 0.90f, 0.45f));
            StatBar(cardRt, "N2O", Mathf.InverseLerp(0.2f, 0.9f, sp.nitroBoost), new Vector2(18, -130), new Color(1f, 0.65f, 0.15f));

            var cardBtn = cardGo.AddComponent<TapButton>();
            cardBtn.onClick = () =>
            {
                World.I.SpawnCar(idx);
                Haptics.Buzz(25);
                refreshGarage();
            };
            carCards.Add((cardBtn, idx));
        }

        upgradeTab = new GameObject("UpgradeTab", typeof(RectTransform));
        var ut = Place(upgradeTab, panel, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1596, 668));

        string[] partHints = { "+8% Power  •  +4% Top Speed", "+4% Front & Rear Grip", "+15% Nitro Boost" };
        var info = new Text[Garage.Parts.Length];
        var buy = new TapButton[Garage.Parts.Length];
        for (int i = 0; i < Garage.Parts.Length; i++)
        {
            int part = i;
            var rowCard = Card(ut, new Vector2(0.5f, 1), new Vector2(0, -14 - i * 146), new Vector2(1540, 128), CardBg);
            info[i] = Label(rowCard, new Vector2(0, 0.5f), new Vector2(36, 12), new Vector2(920, 64), 38, TextAnchor.MiddleLeft);
            var hintLbl = Label(rowCard, new Vector2(0, 0.5f), new Vector2(36, -28), new Vector2(920, 34), 22, TextAnchor.MiddleLeft);
            hintLbl.text = partHints[i];
            hintLbl.color = new Color(0.75f, 0.84f, 0.94f, 0.8f);
            buy[i] = Button(rowCard, "", new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(400, 92), Pad);
            buy[i].onClick = () =>
            {
                if (!Garage.Buy(World.I.specs[GameSettings.Car], part)) return;
                World.I.SpawnCar(GameSettings.Car);
                Haptics.Buzz(40);
                refreshGarage();
            };
        }

        var paintCard = Card(ut, new Vector2(0.5f, 1), new Vector2(0, -460), new Vector2(1540, 148), CardBg);
        var paintLbl = Label(paintCard, new Vector2(0, 0.5f), new Vector2(36, 0), new Vector2(380, 96), 34, TextAnchor.MiddleLeft);
        for (int p = 0; p < Garage.PaintCount; p++)
        {
            int swatchIdx = p;
            var sw = Swatch(paintCard, p == 0 ? "F" : "", new Vector2(0, 0.5f), new Vector2(436 + p % 10 * 106, p < 10 ? 35 : -35), 62, Pad);
            sw.onClick = () =>
            {
                Garage.SetPaint(World.I.specs[GameSettings.Car], swatchIdx);
                World.I.SpawnCar(GameSettings.Car);
                Haptics.Buzz(20);
                refreshGarage();
            };
            paintSwatches.Add(sw);
        }

        Button(panel, "BACK", new Vector2(0, 0), new Vector2(44, 26), new Vector2(260, 92), CardBg).onClick = () => ShowGarage(false);
        Button(panel, "CAR SHOW", new Vector2(0.5f, 0), new Vector2(160, 26), new Vector2(320, 92), AccentAmber).onClick = () => ShowCarShow(true, true);
        Button(panel, "DRIVE THIS CAR", new Vector2(1, 0), new Vector2(-44, 26), new Vector2(380, 92), AccentGreen).onClick = () =>
        {
            garage.SetActive(false);
            StartDrivingWith(null);
        };

        refreshGarage = () =>
        {
            var spec = World.I.specs[GameSettings.Car];
            title.text = $"GARAGE  •  <color=#FFD140>{Garage.Credits:N0} CR</color>\n<size=26>{spec.displayName} ({spec.carClass})</size>";
            carsTab.SetActive(showingCarsTab);
            upgradeTab.SetActive(!showingCarsTab);
            carsTabBtn.SetColor(showingCarsTab ? AccentBlue : CardBg);
            upgTabBtn.SetColor(!showingCarsTab ? AccentBlue : CardBg);

            if (showingCarsTab) PopulateCarGrid();
            else
            {
                paintLbl.text = $"Paint\n<size=24>{Garage.PaintLabel(spec)}</size>";
                for (int i = 0; i < info.Length; i++)
                {
                    int lvl = Garage.Level(spec, i);
                    bool max = lvl >= Garage.MaxLevel;
                    string pips = new string('●', lvl) + new string('○', Garage.MaxLevel - lvl);
                    info[i].text = $"{Garage.Parts[i]}   {pips}   <size=26>({lvl}/{Garage.MaxLevel})</size>";
                    buy[i].GetComponentInChildren<Text>().text = max ? "MAXED" : $"UPGRADE  {Garage.Cost(lvl):N0} CR";
                    buy[i].SetColor(!max && Garage.Credits >= Garage.Cost(lvl) ? AccentGreen : Pad);
                }
                int activePaint = Garage.PaintOf(spec);
                for (int p = 0; p < paintSwatches.Count; p++)
                {
                    Color c = Garage.PaintColor(p, spec);
                    c.a = p == activePaint ? 1f : 0.6f;
                    paintSwatches[p].SetColor(c);
                    paintSwatches[p].transform.localScale = Vector3.one * (p == activePaint ? 1.12f : 0.95f);
                }
            }
        };
        garage.SetActive(false);
    }

    void PopulateCarGrid()
    {
        foreach (var (btn, cls) in classTabs)
            btn.SetColor(cls == activeClassFilter ? AccentAmber : CardBg);
        foreach (var (card, idx) in carCards)
        {
            var sp = World.I.specs[idx];
            bool match = activeClassFilter == "ALL" || sp.carClass == activeClassFilter;
            card.gameObject.SetActive(match);
            if (match) card.SetColor(idx == GameSettings.Car ? new Color(0.24f, 0.45f, 0.72f, 0.95f) : CardBg);
        }
    }

    public void ShowGarage(bool show)
    {
        if (show && !showroomFromGarage) garageFromTitle = titleScreen.activeSelf;
        showroomFromGarage = false;
        ReleaseAllInputs();
        if (menu) menu.SetActive(false);
        if (titleScreen) titleScreen.SetActive(false);
        if (showroomScreen) showroomScreen.SetActive(false);
        if (settings) settings.SetActive(false);
        hudLayer.SetActive(!show);
        garage.SetActive(show);
        Time.timeScale = show ? 0f : 1f;
        if (show) refreshGarage();
        else if (garageFromTitle) ShowTitle(true);
        else ShowMenu(true);
    }

    // ---- settings ----

    void BuildSettings()
    {
        settings = new GameObject("Settings", typeof(RectTransform));
        Fill(settings, safeRoot);
        var panel = Card(settings.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1540, 860), PanelBg);

        Label(panel, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(1400, 70), 50, TextAnchor.UpperCenter).text = "SETTINGS";

        Row(panel, -134, "Controls", new[] { "Buttons\n<size=22>auto gas</size>", "Tilt\n<size=22>auto gas</size>", "Pro\n<size=22>gas + brake</size>" },
            i => (int)GameSettings.Scheme == i, i => { GameSettings.Scheme = (ControlScheme)i; ApplyScheme(); });
        Row(panel, -264, "Assists", new[] { "On", "Off" }, i => GameSettings.Assists == (i == 0),
            i => { GameSettings.Assists = i == 0; Car.assists = GameSettings.Assists; });
        Row(panel, -394, "Quality", new[] { "Auto", "Lite", "Low", "Mid", "High", "Ultra" },
            i => i == 0 ? tiers.Auto : !tiers.Auto && (int)tiers.Current == i - 1, i => tiers.SetManual(i == 0 ? null : (Tier)(i - 1)));
        Row(panel, -524, "Vibration", new[] { "On", "Off" }, i => GameSettings.Haptics == (i == 0), i => GameSettings.Haptics = i == 0);
        Row(panel, -654, "Tilt Sens", new[] { "0.7x", "1.0x", "1.4x", "1.8x" },
            i => Mathf.Abs(GameSettings.TiltSensitivity - new[] { 0.7f, 1f, 1.4f, 1.8f }[i]) < 0.1f,
            i => GameSettings.TiltSensitivity = new[] { 0.7f, 1f, 1.4f, 1.8f }[i]);

        Button(panel, "BACK", new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(320, 92), CardBg).onClick = () => ShowSettings(false);
        settings.SetActive(false);
    }

    public void ShowSettings(bool show)
    {
        if (show) settingsFromTitle = titleScreen.activeSelf;
        titleScreen.SetActive(false);
        ReleaseAllInputs();
        if (menu) menu.SetActive(false);
        if (garage) garage.SetActive(false);
        if (showroomScreen) showroomScreen.SetActive(false);
        hudLayer.SetActive(!show);
        settings.SetActive(show);
        Time.timeScale = show ? 0f : 1f;
        if (show) RefreshSettings();
        else if (settingsFromTitle) ShowTitle(true);
        else ShowMenu(true);
    }

    void Row(RectTransform panel, float y, string title, string[] options, System.Func<int, bool> isSelected, System.Action<int> choose)
    {
        Label(panel, new Vector2(0, 1), new Vector2(44, y - 20), new Vector2(240, 60), 34, TextAnchor.UpperLeft).text = title;
        float step = options.Length > 4 ? 202f : 236f;
        float width = options.Length > 4 ? 190f : 220f;
        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            var b = Button(panel, options[i], new Vector2(0, 1), new Vector2(290 + i * step, y), new Vector2(width, 98), CardBg);
            b.GetComponentInChildren<Text>().fontSize = 28;
            b.onClick = () => { choose(idx); RefreshSettings(); };
            menuOptions.Add((b, () => isSelected(idx)));
        }
    }

    void RefreshSettings()
    {
        foreach (var (btn, selected) in menuOptions)
            btn.SetColor(selected() ? AccentAmber : CardBg);
    }

    void OnApplicationPause(bool paused)
    {
        ReleaseAllInputs();
        if (!paused) return;
        PlayerPrefs.Save();
        if (isActiveAndEnabled && hudLayer && hudLayer.activeSelf && !loadingScreen.activeSelf)
            ShowMenu(true);
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ReleaseAllInputs();
    }

    void OnDisable() => ReleaseAllInputs();

    void ReleaseAllInputs()
    {
        if (left) left.Release();
        if (right) right.Release();
        if (gas) gas.Release();
        if (brake) brake.Release();
        if (hand) hand.Release();
        if (nitro) nitro.Release();
        var car = Car;
        if (car)
        {
            car.steerInput = car.throttleInput = car.brakeInput = 0f;
            car.handbrake = car.nitroInput = false;
        }
    }

    // ---- UI helpers ----

    RectTransform StretchBar(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        var go = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        var img = go.GetComponent<Image>();
        img.sprite = roundedSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        AddRim(go);
        return rt;
    }

    RectTransform Card(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, anchor, pos, size);
        var img = go.GetComponent<Image>();
        img.sprite = roundedSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        AddRim(go);
        return rt;
    }

    RectTransform StatBar(RectTransform parent, string tag, float norm, Vector2 pos, Color fillCol, float barWidth = 410f)
    {
        var lbl = Label(parent, new Vector2(0, 1), pos, new Vector2(56, 20), 17, TextAnchor.MiddleLeft);
        lbl.text = tag;
        lbl.color = new Color(0.75f, 0.82f, 0.90f, 0.85f);

        var bg = new GameObject("StatBg", typeof(RectTransform), typeof(Image));
        Place(bg, parent, new Vector2(0, 1), pos + new Vector2(58, -4), new Vector2(barWidth, 11));
        var bgImg = bg.GetComponent<Image>();
        bgImg.sprite = roundedSprite; bgImg.type = Image.Type.Sliced; bgImg.color = new Color(0f, 0f, 0f, 0.45f); bgImg.raycastTarget = false;

        var fill = new GameObject("StatFill", typeof(RectTransform), typeof(Image));
        var rt = Place(fill, bg.GetComponent<RectTransform>(), new Vector2(0, 0.5f), Vector2.zero, new Vector2(Mathf.Max(18f, barWidth * Mathf.Clamp01(norm)), 11));
        var fImg = fill.GetComponent<Image>();
        fImg.sprite = roundedSprite; fImg.type = Image.Type.Sliced; fImg.color = fillCol; fImg.raycastTarget = false;
        return rt;
    }

    TapButton Swatch(RectTransform parent, string label, Vector2 anchor, Vector2 pos, float size, Color color)
    {
        var go = new GameObject("Swatch", typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, anchor, pos, new Vector2(size, size));
        var img = go.GetComponent<Image>();
        img.sprite = circleSprite;
        img.color = color;
        AddRim(go);
        if (label.Length > 0)
        {
            var txt = Label(rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), 26, TextAnchor.MiddleCenter);
            txt.text = label;
        }
        return go.AddComponent<TapButton>();
    }

    HoldButton Hold(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color accentColor)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, anchor, pos, size);
        var img = go.GetComponent<Image>();
        img.sprite = pedalSprite;
        img.type = Image.Type.Sliced;
        img.color = new Color(0.08f, 0.11f, 0.16f, 0.66f);
        AddRim(go);

        // Colored bottom indicator bar inside each racing pedal/pad
        var bar = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        var brt = Place(bar, rt, new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(size.x - 36f, 8f));
        var bImg = bar.GetComponent<Image>();
        bImg.sprite = pillSprite; bImg.type = Image.Type.Sliced;
        bImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.95f);
        bImg.raycastTarget = false;

        var txt = Label(rt, new Vector2(0.5f, 0.5f), new Vector2(0, 4), size, label.Length <= 2 ? 54 : 30, TextAnchor.MiddleCenter);
        txt.text = label;
        return go.AddComponent<HoldButton>();
    }

    TapButton Button(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, anchor, pos, size);
        var img = go.GetComponent<Image>();
        img.sprite = size.y <= 76f ? pillSprite : bevelButtonSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        AddRim(go);
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
        sh.effectDistance = new Vector2(0f, -4f);

        // Subtle inner top highlight strip on tall action buttons
        if (size.y >= 90f)
        {
            var hi = new GameObject("Sheen", typeof(RectTransform), typeof(Image));
            Place(hi, rt, new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(size.x - 28f, 4f));
            var hiImg = hi.GetComponent<Image>();
            hiImg.sprite = pillSprite; hiImg.type = Image.Type.Sliced;
            hiImg.color = new Color(1f, 1f, 1f, 0.22f);
            hiImg.raycastTarget = false;
        }

        var txt = Label(rt, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(18f, 8f), 32, TextAnchor.MiddleCenter);
        txt.text = label;
        return go.AddComponent<TapButton>();
    }

    static void AddRim(GameObject go)
    {
        var ol = go.AddComponent<Outline>();
        ol.effectColor = RimColor;
        ol.effectDistance = new Vector2(1.5f, -1.5f);
    }

    Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Shadow));
        Place(go, parent, anchor, pos, size);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = Color.white;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    static RectTransform Fill(GameObject go, RectTransform parent)
    {
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    static RectTransform Place(GameObject go, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }
}
