using OcModUi;
using UnityEngine;

namespace ConfigurationManager.UI
{
    /// <summary>
    /// 周りの uGUI に色を合わせた IMGUI のスキン。
    /// 標準のスキンは他の MOD も使うため、複製したものだけを書き換える
    /// </summary>
    internal static class ImguiSkin
    {
        private const int Radius = 6;
        private const int FontSize = 13;

        private static GUISkin cached;

        public static GUISkin Get(GUISkin source)
        {
            if (cached == null)
            {
                cached = build(source);
            }

            return cached;
        }

        private static GUISkin build(GUISkin source)
        {
            GUISkin skin = Object.Instantiate(source);
            skin.hideFlags = HideFlags.HideAndDontSave;

            GUIStyle button = new GUIStyle(skin.button)
            {
                border = new RectOffset(Radius + 1, Radius + 1, Radius + 1, Radius + 1),
                padding = new RectOffset(10, 10, 5, 5),
                fontSize = FontSize,
            };
            paint(button.normal, UiTheme.ButtonBack, UiTheme.TextPrimary);
            paint(button.hover, UiTheme.ButtonHover, UiTheme.TextPrimary);
            paint(button.active, UiTheme.ButtonPressed, UiTheme.TextPrimary);
            paint(button.focused, UiTheme.ButtonBack, UiTheme.TextPrimary);
            paint(button.onNormal, UiTheme.Accent, UiTheme.TextOnAccent);
            paint(button.onHover, UiTheme.Accent, UiTheme.TextOnAccent);
            paint(button.onActive, UiTheme.Accent, UiTheme.TextOnAccent);
            paint(button.onFocused, UiTheme.Accent, UiTheme.TextOnAccent);
            skin.button = button;

            skin.textField = field(skin.textField);
            skin.textArea = field(skin.textArea);

            skin.label = new GUIStyle(skin.label) { fontSize = FontSize };
            skin.label.normal.textColor = UiTheme.TextPrimary;

            skin.toggle = new GUIStyle(skin.toggle) { fontSize = FontSize };

            skin.settings.cursorColor = UiTheme.Accent;
            return skin;
        }

        private static GUIStyle field(GUIStyle source)
        {
            GUIStyle style = new GUIStyle(source)
            {
                border = new RectOffset(Radius + 1, Radius + 1, Radius + 1, Radius + 1),
                padding = new RectOffset(8, 8, 5, 5),
                fontSize = FontSize,
            };

            paint(style.normal, UiTheme.FieldBack, UiTheme.TextPrimary);
            paint(style.hover, UiTheme.FieldBack, UiTheme.TextPrimary);
            paint(style.focused, UiTheme.FieldBack, UiTheme.TextPrimary);
            paint(style.onNormal, UiTheme.FieldBack, UiTheme.TextPrimary);
            return style;
        }

        private static void paint(GUIStyleState state, Color back, Color text)
        {
            state.background = tinted(back);
            state.textColor = text;
        }

        private static Texture2D tinted(Color color)
        {
            Texture2D source = UiKit.Rounded(Radius).texture;
            Color[] pixels = source.GetPixels();

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] *= color;
            }

            Texture2D texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
            };

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
