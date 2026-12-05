using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tiny helpers to build uGUI hierarchies from code so the project does not depend on
/// hand-wired prefabs for menus and HUD. Everything is created at runtime.
/// </summary>
public static class UIFactory
{
    static Font _font;
    static Sprite _white;

    public static Font Font
    {
        get
        {
            if (_font == null)
            {
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 18);
            }
            return _font;
        }
    }

    public static Sprite White
    {
        get
        {
            if (_white == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply();
                _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            }
            return _white;
        }
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static Canvas Canvas(string name, Transform parent, int sortingOrder = 0, bool worldSpace = false)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = worldSpace ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        if (!worldSpace)
        {
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
        }
        return canvas;
    }

    public static Image Panel(Transform parent, Color color, string name = "Panel")
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = White;
        img.type = Image.Type.Sliced;
        img.color = color;
        return img;
    }

    public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, string name = "Label")
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    public static Button Button(Transform parent, string label, int fontSize, System.Action onClick, string name = "Button")
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = White;
        img.color = new Color(0.16f, 0.19f, 0.24f, 0.95f);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.2f, 1f);
        colors.pressedColor = new Color(0.75f, 0.8f, 0.9f, 1f);
        btn.colors = colors;
        if (onClick != null) btn.onClick.AddListener(() => onClick());

        var txt = Label(rt, label, fontSize, Color.white);
        Stretch(txt.rectTransform);

        return btn;
    }

    public static InputField Input(Transform parent, string placeholder, string initial, string name = "Input")
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = White;
        img.color = new Color(0.1f, 0.12f, 0.15f, 0.95f);

        var input = rt.gameObject.AddComponent<InputField>();

        var textRt = Rect("Text", rt);
        var text = textRt.gameObject.AddComponent<Text>();
        text.font = Font;
        text.fontSize = 22;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleLeft;
        text.supportRichText = false;
        Stretch(textRt, 12f, 12f, 4f, 4f);

        var phRt = Rect("Placeholder", rt);
        var ph = phRt.gameObject.AddComponent<Text>();
        ph.font = Font;
        ph.fontSize = 22;
        ph.fontStyle = FontStyle.Italic;
        ph.color = new Color(1f, 1f, 1f, 0.35f);
        ph.text = placeholder;
        ph.alignment = TextAnchor.MiddleLeft;
        Stretch(phRt, 12f, 12f, 4f, 4f);

        input.textComponent = text;
        input.placeholder = ph;
        input.targetGraphic = img;
        input.text = initial;
        return input;
    }

    public static void Stretch(RectTransform rt, float left = 0, float right = 0, float bottom = 0, float top = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
