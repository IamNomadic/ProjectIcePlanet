#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Menu: Tools > Movement Style UI > Build Basic HUD
public static class MovementStyleUIBuilder
{
    [MenuItem("Tools/Movement Style UI/Build Basic HUD")]
    public static void Build()
    {
        var canvasGO = new GameObject("MovementStyleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Build Movement Style HUD");
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(es, "Build Movement Style HUD");
        }

        var root = canvasGO.AddComponent<MovementStyleUI>();
        var so = new SerializedObject(root);
        var bar = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        // Style feed + rank (right side)
        var feed = NewRect("StyleFeed", canvasGO.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, -60), new Vector2(420, 400));
        var vlg = feed.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperRight;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = vlg.childForceExpandHeight = false;
        vlg.spacing = 6;

        var rankPanel = NewRect("RankPanel", canvasGO.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(300, 160));
        var rankLetter = NewText("RankLetter", rankPanel, "D", 110, TextAlignmentOptions.Right, new Vector2(0, 0.35f), new Vector2(1, 1));
        var rankBar = NewFill("RankMeter", rankPanel, bar, Image.FillMethod.Horizontal, new Vector2(0, 0.22f), new Vector2(1, 0.3f));
        var score = NewText("TotalScore", rankPanel, "0 PTS", 28, TextAlignmentOptions.Right, new Vector2(0, 0), new Vector2(1, 0.2f));

        // Speedometer + stance (bottom left)
        var speedPanel = NewRect("SpeedPanel", canvasGO.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(30, 30), new Vector2(340, 150));
        var glow = NewImage("SpeedGlow", speedPanel, bar, new Color(1, 1, 1, 0.15f), Vector2.zero, Vector2.one);
        var speed = NewText("SpeedText", speedPanel, "00.0 M/S", 60, TextAlignmentOptions.Left, new Vector2(0.05f, 0.4f), new Vector2(1, 1));
        var stance = NewText("StanceText", speedPanel, "STANDING", 30, TextAlignmentOptions.Left, new Vector2(0.05f, 0), new Vector2(1, 0.4f));

        // Double jump (bottom center)
        var djPanel = NewRect("DoubleJumpPanel", canvasGO.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(160, 190));
        var djBg = NewImage("DJBackground", djPanel, knob, new Color(0, 0, 0, 0.5f), new Vector2(0, 0.2f), Vector2.one);
        var djFill = NewFill("DJRadial", djPanel, knob, Image.FillMethod.Radial360, new Vector2(0, 0.2f), Vector2.one);
        djFill.fillOrigin = (int)Image.Origin360.Top;
        var djStatus = NewText("DJStatus", djPanel, "READY", 24, TextAlignmentOptions.Center, new Vector2(0, 0), new Vector2(1, 0.2f));
        var alertRect = NewRect("DJAlert", canvasGO.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 240), new Vector2(500, 60));
        var alertGroup = alertRect.gameObject.AddComponent<CanvasGroup>();
        var alertText = NewText("DJAlertText", alertRect, "", 36, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);

        // Slide boost meter (center, below crosshair)
        var boostRect = NewRect("BoostMeter", canvasGO.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(360, 50));
        var boostGroup = boostRect.gameObject.AddComponent<CanvasGroup>();
        NewImage("BoostBG", boostRect, bar, new Color(0, 0, 0, 0.5f), new Vector2(0, 0.4f), Vector2.one);
        var boostFill = NewFill("BoostFill", boostRect, bar, Image.FillMethod.Horizontal, new Vector2(0, 0.4f), Vector2.one);
        var boostText = NewText("BoostText", boostRect, "", 20, TextAlignmentOptions.Center, new Vector2(0, 0), new Vector2(1, 0.4f));
        boostGroup.alpha = 0f;

        so.FindProperty("styleFeedContainer").objectReferenceValue = feed;
        so.FindProperty("rankLetterText").objectReferenceValue = rankLetter;
        so.FindProperty("rankMeterBar").objectReferenceValue = rankBar;
        so.FindProperty("totalScoreText").objectReferenceValue = score;
        so.FindProperty("doubleJumpRadialMeter").objectReferenceValue = djFill;
        so.FindProperty("doubleJumpStatusText").objectReferenceValue = djStatus;
        so.FindProperty("doubleJumpAlertBadge").objectReferenceValue = alertGroup;
        so.FindProperty("doubleJumpAlertText").objectReferenceValue = alertText;
        so.FindProperty("speedText").objectReferenceValue = speed;
        so.FindProperty("stanceBadgeText").objectReferenceValue = stance;
        so.FindProperty("speedGlowImage").objectReferenceValue = glow;
        so.FindProperty("boostMeterGroup").objectReferenceValue = boostGroup;
        so.FindProperty("boostTimingFill").objectReferenceValue = boostFill;
        so.FindProperty("boostStateText").objectReferenceValue = boostText;
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player != null) so.FindProperty("player").objectReferenceValue = player;
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = canvasGO;
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(RectTransform rt, Transform parent, Vector2 aMin, Vector2 aMax)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        Stretch(go.GetComponent<RectTransform>(), parent, aMin, aMax);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = align;
        t.richText = true; t.raycastTarget = false;
        return t;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        Stretch(go.GetComponent<RectTransform>(), parent, aMin, aMax);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return img;
    }

    static Image NewFill(string name, Transform parent, Sprite sprite, Image.FillMethod method, Vector2 aMin, Vector2 aMax)
    {
        var img = NewImage(name, parent, sprite, Color.white, aMin, aMax);
        img.type = Image.Type.Filled;
        img.fillMethod = method;
        img.fillAmount = 1f;
        return img;
    }
}
#endif
