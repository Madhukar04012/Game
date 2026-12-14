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
    Image img;
    Color baseColor;

    void Awake() { img = GetComponent<Image>(); baseColor = img.color; }

    public void OnPointerDown(PointerEventData e)
    {
        Held = true;
        img.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Min(1f, baseColor.a + 0.35f));
        onPress?.Invoke();
    }

    public void OnPointerUp(PointerEventData e) => Release();
    public void OnPointerExit(PointerEventData e) => Release();

    void Release() { Held = false; img.color = baseColor; }
}

// Builds the HUD + on-screen controls, and feeds touch (or keyboard, for Editor testing) into the car.
public class GameUI : MonoBehaviour
{
    public CarController car;
    public RaceManager race;
    public TierManager tiers;

    HoldButton left, right, gas, brake, hand;
    Text speedText, statusText, flashText, tierText;
    Font font;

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

        Color pad = new(1f, 1f, 1f, 0.22f);
        left  = Button(root, "<",  new Vector2(0, 0), new Vector2(60, 50),   new Vector2(240, 240), pad);
        right = Button(root, ">",  new Vector2(0, 0), new Vector2(330, 50),  new Vector2(240, 240), pad);
        gas   = Button(root, "GAS",   new Vector2(1, 0), new Vector2(-60, 50),  new Vector2(220, 300), new Color(0.2f, 0.9f, 0.3f, 0.3f));
        brake = Button(root, "BRAKE", new Vector2(1, 0), new Vector2(-300, 50), new Vector2(200, 200), new Color(1f, 0.25f, 0.2f, 0.3f));
        hand  = Button(root, "DRIFT\n(hand-\nbrake)", new Vector2(1, 0), new Vector2(-300, 270), new Vector2(200, 160), new Color(1f, 0.6f, 0.1f, 0.3f));

        var reset = Button(root, "RESET", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(170, 90), pad);
        reset.onPress = car.Respawn;
        var tierBtn = Button(root, "", new Vector2(1, 1), new Vector2(-230, -40), new Vector2(300, 90), pad);
        tierBtn.onPress = tiers.CycleManual;
        tierText = tierBtn.GetComponentInChildren<Text>();
        tierText.fontSize = 30;

        speedText  = Label(root, new Vector2(0, 1), new Vector2(40, -30), new Vector2(500, 120), 96, TextAnchor.UpperLeft);
        statusText = Label(root, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1000, 140), 44, TextAnchor.UpperCenter);
        flashText  = Label(root, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1200, 200), 80, TextAnchor.MiddleCenter);
        flashText.color = new Color(1f, 0.9f, 0.2f);
    }

    void Update()
    {
        float kbSteer = 0f, kbGas = 0f, kbBrake = 0f;
        bool kbHand = false;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbSteer -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbSteer += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbGas = 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbBrake = 1f;
            kbHand = kb.spaceKey.isPressed;
            if (kb.rKey.wasPressedThisFrame) car.Respawn();
        }

        car.steerInput = Mathf.Clamp((right.Held ? 1f : 0f) - (left.Held ? 1f : 0f) + kbSteer, -1f, 1f);
        car.throttleInput = Mathf.Max(gas.Held ? 1f : 0f, kbGas);
        car.brakeInput = Mathf.Max(brake.Held ? 1f : 0f, kbBrake);
        car.handbrake = hand.Held || kbHand;

        speedText.text = $"{car.SpeedKmh:0} <size=40>km/h</size>";
        statusText.text = race.Status;
        flashText.text = race.Flash;
        tierText.text = $"{tiers.Current}{(tiers.Auto ? " (auto)" : "")}\n{tiers.Fps:0} FPS";
    }

    HoldButton Button(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, anchor, pos, size);
        go.GetComponent<Image>().color = color;
        var txt = Label(rt, new Vector2(0.5f, 0.5f), Vector2.zero, size, 44, TextAnchor.MiddleCenter);
        txt.text = label;
        txt.raycastTarget = false;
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
