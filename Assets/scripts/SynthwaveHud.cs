using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the neon HUD at runtime (score, combo, hits, big centre status text, boost bar) and
/// feeds the texts straight into the GameManager. No canvas or font assets needed in the scene.
/// </summary>
public class SynthwaveHud : MonoBehaviour
{
    public GameManager game;
    public Text scoreText, comboText, hitsText, statusText;

    RectTransform boostFill;
    Image boostFillImage;
    float shownBoost;

    static readonly Color ScoreColor = new Color(0.55f, 1.00f, 1.00f);
    static readonly Color ComboColor = new Color(1.00f, 0.45f, 0.95f);
    static readonly Color HitsColor = new Color(0.85f, 0.95f, 1.00f);
    static readonly Color StatusColor = new Color(1.00f, 0.85f, 0.35f);

    static Font _font;

    public static SynthwaveHud Build(GameManager gm)
    {
        var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var hud = go.AddComponent<SynthwaveHud>();
        hud.game = gm;

        hud.scoreText = MakeText(go.transform, "Score", 50, TextAnchor.UpperLeft, ScoreColor,
            new Vector2(0f, 1f), new Vector2(48f, -40f), new Vector2(800f, 70f));

        hud.comboText = MakeText(go.transform, "Combo", 44, TextAnchor.UpperLeft, ComboColor,
            new Vector2(0f, 1f), new Vector2(48f, -105f), new Vector2(500f, 60f));

        hud.hitsText = MakeText(go.transform, "Hits", 38, TextAnchor.UpperRight, HitsColor,
            new Vector2(1f, 1f), new Vector2(-48f, -42f), new Vector2(600f, 60f));

        hud.statusText = MakeText(go.transform, "Status", 76, TextAnchor.MiddleCenter, StatusColor,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(1500f, 600f));

        hud.BuildBoostBar(go.transform);

        gm.scoreText = hud.scoreText;
        gm.comboText = hud.comboText;
        gm.hitsText = hud.hitsText;
        gm.statusText = hud.statusText;
        return hud;
    }

    void BuildBoostBar(Transform parent)
    {
        var backGo = new GameObject("Boost Bar", typeof(RectTransform), typeof(Image));
        backGo.transform.SetParent(parent, false);

        var back = backGo.GetComponent<Image>();
        back.color = new Color(0.10f, 0.00f, 0.18f, 0.75f);
        back.raycastTarget = false;

        var backRt = (RectTransform)backGo.transform;
        backRt.anchorMin = backRt.anchorMax = new Vector2(0f, 1f);
        backRt.pivot = new Vector2(0f, 1f);
        backRt.anchoredPosition = new Vector2(48f, -170f);
        backRt.sizeDelta = new Vector2(320f, 14f);

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(backGo.transform, false);

        boostFillImage = fillGo.GetComponent<Image>();
        boostFillImage.color = new Color(0.6f, 0.2f, 1f);
        boostFillImage.raycastTarget = false;

        boostFill = (RectTransform)fillGo.transform;
        boostFill.anchorMin = Vector2.zero;
        boostFill.anchorMax = Vector2.one;
        boostFill.pivot = new Vector2(0f, 0.5f);
        boostFill.offsetMin = Vector2.zero;
        boostFill.offsetMax = Vector2.zero;
    }

    void Update()
    {
        float target = game != null ? game.BoostAmount : 0f;
        shownBoost = Mathf.MoveTowards(shownBoost, target, Time.unscaledDeltaTime * 3f);

        if (boostFill != null) boostFill.anchorMax = new Vector2(Mathf.Clamp01(shownBoost), 1f);
        if (boostFillImage != null)
            boostFillImage.color = Color.Lerp(new Color(0.6f, 0.2f, 1f), new Color(1f, 0.4f, 0.95f), shownBoost);
    }

    // ------------------------------------------------------------------ helpers
    static Text MakeText(Transform parent, string name, int size, TextAnchor align, Color color,
                         Vector2 anchor, Vector2 position, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = GetFont();
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = align;
        text.color = color;
        text.text = "";
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.04f, 0f, 0.10f, 0.95f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = sizeDelta;
        return text;
    }

    static Font GetFont()
    {
        if (_font != null) return _font;

        try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (_font == null) { try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
        if (_font == null) _font = UnityEngine.Font.CreateDynamicFontFromOSFont("Arial", 32);
        return _font;
    }
}
