using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// A touch button that reports whether a finger is on it (multi-touch safe: each finger is its own pointer).
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool Held { get; private set; }
    public System.Action onPress;
    public Image img;
    public Color baseColor;

    void Awake() { img = GetComponent<Image>(); baseColor = img.color; }

    public void OnPointerDown(PointerEventData e)
    {
        Held = true;
        img.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Min(1f, baseColor.a + 0.35f));
        onPress?.Invoke();
    }

    public void OnPointerUp(PointerEventData e) => Release();
    public void OnPointerExit(PointerEventData e) => Release();
    void OnDisable() => Release();

    void Release() { Held = false; if (img) img.color = baseColor; }

    public void SetColor(Color c) { baseColor = c; img.color = c; }
}

// HUD, on-screen controls (Buttons / Tilt / Pro schemes) and the pause menu.
// Keyboard also works for laptop testing: WASD/arrows, Space drift, Shift nitro, R reset, C camera, Esc menu.
public class GameUI : MonoBehaviour
{
    public RaceManager race;
    public TierManager tiers;

    HoldButton left, right, gas, brake, hand, nitro;
    Text speedText, statusText, flashText, tierText, carText;
    RectTransform nitroFill;
    GameObject menu;
    readonly List<(HoldButton btn, System.Func<bool> selected)> menuOptions = new();
    Font font;
    bool lastNitro;

    static readonly Color Pad = new(1f, 1f, 1f, 0.22f);

    CarController Car => World.I.Car;

    public void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.transform.SetParent(transform);

        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform);
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f; // scale by height so buttons keep thumb size on wide phones
        RectTransform root = canvasGo.GetComponent<RectTransform>();

        left  = Button(root, "<", new Vector2(0, 0), new Vector2(60, 50), new Vector2(240, 240), Pad);
        right = Button(root, ">", new Vector2(0, 0), new Vector2(330, 50), new Vector2(240, 240), Pad);
        gas   = Button(root, "GAS", new Vector2(1, 0), new Vector2(-60, 50), new Vector2(220, 300), new Color(0.2f, 0.9f, 0.3f, 0.3f));
        brake = Button(root, "BRAKE", new Vector2(1, 0), new Vector2(-300, 50), new Vector2(200, 200), new Color(1f, 0.25f, 0.2f, 0.3f));
        hand  = Button(root, "DRIFT", new Vector2(1, 0), new Vector2(-300, 270), new Vector2(200, 150), new Color(1f, 0.6f, 0.1f, 0.3f));
        nitro = Button(root, "NITRO", new Vector2(1, 0), new Vector2(-60, 370), new Vector2(220, 150), new Color(0.2f, 0.6f, 1f, 0.3f));
        nitro.onPress = () => Haptics.Buzz(30);

        Button(root, "RESET", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(170, 90), Pad).onPress = () => Car.Respawn();
        Button(root, "CAM", new Vector2(1, 1), new Vector2(-230, -40), new Vector2(130, 90), Pad).onPress = () => FindAnyObjectByType<ChaseCamera>().NextView();
        Button(root, "MENU", new Vector2(1, 1), new Vector2(-380, -40), new Vector2(170, 90), Pad).onPress = () => ShowMenu(true);
        tierText = Label(root, new Vector2(1, 1), new Vector2(-40, -140), new Vector2(400, 40), 28, TextAnchor.UpperRight);

        speedText  = Label(root, new Vector2(0, 1), new Vector2(40, -30), new Vector2(500, 120), 96, TextAnchor.UpperLeft);
        carText    = Label(root, new Vector2(0, 1), new Vector2(44, -135), new Vector2(500, 40), 30, TextAnchor.UpperLeft);
        statusText = Label(root, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1000, 140), 44, TextAnchor.UpperCenter);
        flashText  = Label(root, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1200, 200), 80, TextAnchor.MiddleCenter);
        flashText.color = new Color(1f, 0.9f, 0.2f);

        // Nitro bar under the speed
        var barBg = new GameObject("NitroBar", typeof(RectTransform), typeof(Image));
        Place(barBg, root, new Vector2(0, 1), new Vector2(44, -185), new Vector2(320, 18)).GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.4f);
        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        nitroFill = Place(fill, barBg.GetComponent<RectTransform>(), new Vector2(0, 0.5f), Vector2.zero, new Vector2(320, 18));
        fill.GetComponent<Image>().color = new Color(0.3f, 0.7f, 1f);

        var map = new GameObject("MiniMap", typeof(RectTransform));
        map.AddComponent<MiniMap>().Build(Place(map, root, new Vector2(0, 1), new Vector2(44, -225), new Vector2(320, 320)));

        BuildMenu(root);
        ApplyScheme();
        if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
    }

    void Update()
    {
        var car = Car;
        if (menu.activeSelf) refreshCarName?.Invoke();
        ControlScheme scheme = GameSettings.Scheme;
        float kbSteer = 0f, kbGas = 0f, kbBrake = 0f;
        bool kbHand = false, kbNitro = false;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbSteer -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbSteer += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbGas = 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbBrake = 1f;
            kbHand = kb.spaceKey.isPressed;
            kbNitro = kb.leftShiftKey.isPressed;
            if (kb.rKey.wasPressedThisFrame) car.Respawn();
            if (kb.cKey.wasPressedThisFrame) FindAnyObjectByType<ChaseCamera>().NextView();
            if (kb.escapeKey.wasPressedThisFrame) ShowMenu(!menu.activeSelf);
        }

        float steer = (right.Held ? 1f : 0f) - (left.Held ? 1f : 0f) + kbSteer;
        if (scheme == ControlScheme.Tilt) steer += TiltSteer();
        bool braking = brake.Held || kbBrake > 0f;
        // Buttons and Tilt use auto-gas: the car drives itself forward unless you brake.
        bool autoGas = scheme != ControlScheme.Pro && !braking;

        car.steerInput = Mathf.Clamp(steer, -1f, 1f);
        car.throttleInput = Mathf.Max(gas.Held || autoGas ? 1f : 0f, kbGas);
        car.brakeInput = braking ? 1f : 0f;
        car.handbrake = hand.Held || kbHand;
        car.nitroInput = nitro.Held || kbNitro;
        if (car.NitroActive && !lastNitro) Haptics.Buzz(40);
        lastNitro = car.NitroActive;

        speedText.text = $"{car.SpeedKmh:0} <size=40>km/h</size>";
        carText.text = $"{car.spec.displayName}  <size=24>{car.spec.carClass}   {Garage.Credits} CR</size>";
        nitroFill.sizeDelta = new Vector2(320f * car.Nitro, 18f);
        statusText.text = race.Status;
        flashText.text = race.Flash;
        tierText.text = $"{tiers.Current}{(tiers.Auto ? " auto" : "")}  {tiers.Fps:0} FPS";
    }

    // Tilt the phone like a steering wheel. Screen-space sideways tilt, with a small dead zone.
    static float TiltSteer()
    {
        var acc = Accelerometer.current;
        if (acc == null) return 0f;
        Vector3 a = acc.acceleration.ReadValue();
        float side = Screen.orientation == ScreenOrientation.LandscapeRight ? a.y : -a.y;
        float s = Mathf.Abs(side) < 0.05f ? 0f : side * 2.5f;
        return Mathf.Clamp(s, -1f, 1f);
    }

    void ApplyScheme()
    {
        ControlScheme s = GameSettings.Scheme;
        left.gameObject.SetActive(s != ControlScheme.Tilt);
        right.gameObject.SetActive(s != ControlScheme.Tilt);
        gas.gameObject.SetActive(s == ControlScheme.Pro);
    }

    // ---- pause menu ----

    void BuildMenu(RectTransform root)
    {
        menu = new GameObject("Menu", typeof(RectTransform), typeof(Image));
        var panel = Place(menu, root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 860));
        menu.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.1f, 0.92f);

        Label(panel, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1400, 70), 56, TextAnchor.UpperCenter).text = "APEX COAST";

        // Car picker: < name > (60 cars don't fit as buttons)
        Label(panel, new Vector2(0, 1), new Vector2(40, -175), new Vector2(260, 60), 40, TextAnchor.UpperLeft).text = "Car";
        var carName = Label(panel, new Vector2(0, 1), new Vector2(520, -150), new Vector2(700, 110), 40, TextAnchor.MiddleCenter);
        System.Action<int> step = d =>
        {
            int n = World.I.specs.Length;
            World.I.SpawnCar(((GameSettings.Car + d) % n + n) % n);
        };
        Button(panel, "<", new Vector2(0, 1), new Vector2(300, -150), new Vector2(200, 110), Pad).onPress = () => step(-1);
        Button(panel, ">", new Vector2(0, 1), new Vector2(1240, -150), new Vector2(200, 110), Pad).onPress = () => step(1);
        refreshCarName = () =>
        {
            var sp = World.I.specs[GameSettings.Car];
            carName.text = $"{sp.displayName}\n<size=28>{sp.carClass}   {GameSettings.Car + 1}/{World.I.specs.Length}</size>";
        };
        Row(panel, -290, "Controls", new[] { "Buttons\n<size=26>auto gas</size>", "Tilt\n<size=26>auto gas</size>", "Pro\n<size=26>gas + brake</size>" },
            i => (int)GameSettings.Scheme == i, i => { GameSettings.Scheme = (ControlScheme)i; ApplyScheme(); });
        Row(panel, -430, "Assists", new[] { "On", "Off" }, i => GameSettings.Assists == (i == 0),
            i => { GameSettings.Assists = i == 0; Car.assists = GameSettings.Assists; });
        Row(panel, -570, "Quality", new[] { "Auto", "Lite", "Low", "Mid", "High" },
            i => i == 0 ? tiers.Auto : !tiers.Auto && (int)tiers.Current == i - 1, i => tiers.SetManual(i == 0 ? null : (Tier)(i - 1)));
        Row(panel, -710, "Vibration", new[] { "On", "Off" }, i => GameSettings.Haptics == (i == 0), i => GameSettings.Haptics = i == 0);

        Button(panel, "DRIVE", new Vector2(1, 0), new Vector2(-40, 40), new Vector2(300, 110), new Color(0.2f, 0.9f, 0.3f, 0.5f)).onPress = () => ShowMenu(false);
        Button(panel, "GARAGE", new Vector2(1, 0), new Vector2(-360, 40), new Vector2(300, 110), new Color(0.2f, 0.6f, 1f, 0.5f)).onPress = () => ShowGarage(true);
        BuildGarage(panel);
        menu.SetActive(false);
    }

    // ---- garage (covers the pause menu) ----

    GameObject garage;
    System.Action refreshGarage;

    void BuildGarage(RectTransform menuPanel)
    {
        garage = new GameObject("Garage", typeof(RectTransform), typeof(Image));
        var panel = Place(garage, menuPanel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 860));
        garage.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.1f, 1f);
        var title = Label(panel, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1400, 130), 56, TextAnchor.UpperCenter);

        var info = new Text[Garage.Parts.Length];
        var buy = new HoldButton[Garage.Parts.Length];
        for (int i = 0; i < Garage.Parts.Length; i++)
        {
            int part = i;
            info[i] = Label(panel, new Vector2(0, 1), new Vector2(100, -230 - i * 150), new Vector2(800, 110), 44, TextAnchor.MiddleLeft);
            buy[i] = Button(panel, "", new Vector2(1, 1), new Vector2(-100, -230 - i * 150), new Vector2(420, 110), Pad);
            buy[i].onPress = () =>
            {
                if (!Garage.Buy(World.I.specs[GameSettings.Car], part)) return;
                World.I.SpawnCar(GameSettings.Car); // rebuild with the new part
                Haptics.Buzz(40);
                refreshGarage();
            };
        }
        var paint = Label(panel, new Vector2(0, 1), new Vector2(100, -230 - info.Length * 150), new Vector2(800, 110), 44, TextAnchor.MiddleLeft);
        for (int k = 0; k < 2; k++)
        {
            int d = k == 0 ? 1 : -1;
            Button(panel, k == 0 ? ">" : "<", new Vector2(1, 1), new Vector2(-100 - k * 220, -230 - info.Length * 150), new Vector2(200, 110), Pad).onPress = () =>
            {
                Garage.NextPaint(World.I.specs[GameSettings.Car], d);
                World.I.SpawnCar(GameSettings.Car);
                refreshGarage();
            };
        }
        Button(panel, "BACK", new Vector2(0.5f, 0), new Vector2(0, 25), new Vector2(300, 90), Pad).onPress = () => ShowGarage(false);

        refreshGarage = () =>
        {
            var spec = World.I.specs[GameSettings.Car];
            title.text = $"GARAGE   {Garage.Credits} CR\n<size=36>{spec.displayName}   {spec.carClass}</size>";
            paint.text = $"Paint   {Garage.PaintLabel(spec)}";
            for (int i = 0; i < info.Length; i++)
            {
                int lvl = Garage.Level(spec, i);
                bool max = lvl >= Garage.MaxLevel;
                info[i].text = $"{Garage.Parts[i]}   level {lvl}/{Garage.MaxLevel}";
                buy[i].GetComponentInChildren<Text>().text = max ? "MAX" : $"UPGRADE  {Garage.Cost(lvl)} CR";
                buy[i].SetColor(!max && Garage.Credits >= Garage.Cost(lvl) ? new Color(0.2f, 0.9f, 0.3f, 0.5f) : Pad);
            }
        };
        garage.SetActive(false);
    }

    public void ShowGarage(bool show)
    {
        garage.SetActive(show);
        if (show) refreshGarage();
    }

    void Row(RectTransform panel, float y, string title, string[] options, System.Func<int, bool> isSelected, System.Action<int> choose)
    {
        Label(panel, new Vector2(0, 1), new Vector2(40, y - 25), new Vector2(260, 60), 40, TextAnchor.UpperLeft).text = title;
        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            var b = Button(panel, options[i], new Vector2(0, 1), new Vector2(300 + i * 236, y), new Vector2(220, 110), Pad);
            b.GetComponentInChildren<Text>().fontSize = 34;
            b.onPress = () => { choose(idx); RefreshMenu(); };
            menuOptions.Add((b, () => isSelected(idx)));
        }
    }

    System.Action refreshCarName;

    void RefreshMenu()
    {
        refreshCarName?.Invoke();
        foreach (var (btn, selected) in menuOptions)
            btn.SetColor(selected() ? new Color(1f, 0.75f, 0.1f, 0.6f) : Pad);
    }

    public void ShowMenu(bool show)
    {
        garage.SetActive(false);
        menu.SetActive(show);
        Time.timeScale = show ? 0f : 1f;
        if (show) RefreshMenu();
    }

    // ---- UI helpers ----

    HoldButton Button(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, anchor, pos, size);
        go.GetComponent<Image>().color = color;
        var txt = Label(rt, new Vector2(0.5f, 0.5f), Vector2.zero, size, 44, TextAnchor.MiddleCenter);
        txt.text = label;
        return go.AddComponent<HoldButton>();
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
