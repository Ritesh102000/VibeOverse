using UnityEngine;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// Shared look for the workspace screen: a deep neutral canvas holding
    /// separated panel cards with 1 px borders, one indigo accent, and a
    /// monospace code style. Textures and styles build lazily because
    /// GUI styles are only safe to touch during OnGUI.
    /// </summary>
    internal static class WorkspaceTheme
    {
        public const float CardHeaderHeight = 30f;

        public static Texture2D BackdropTex;
        public static Texture2D CanvasTex;
        public static Texture2D CardTex;
        public static Texture2D BorderTex;
        public static Texture2D RailTex;
        public static Texture2D RailActiveTex;
        public static Texture2D AccentTex;
        public static Texture2D AccentHoverTex;
        public static Texture2D HoverTex;
        public static Texture2D InputTex;
        public static Texture2D TabActiveTex;
        public static Texture2D SelectionTex;

        public static GUIStyle HeaderTitle;
        public static GUIStyle CardTitle;
        public static GUIStyle Body;
        public static GUIStyle Strong;
        public static GUIStyle MutedCenter;
        public static GUIStyle Code;
        public static GUIStyle CodePlain;
        public static GUIStyle CodeError;
        public static GUIStyle CodeSystem;
        /// <summary>Indexed by SyntaxHighlighter token kind.</summary>
        public static GUIStyle[] TokenStyles;
        public static GUIStyle LineNumber;
        public static GUIStyle ButtonLabel;
        public static GUIStyle SmallButtonLabel;
        public static GUIStyle Tab;
        public static GUIStyle TabMuted;
        public static GUIStyle TreeItem;
        public static GUIStyle TreeItemActive;
        public static GUIStyle InputText;
        public static GUIStyle Pill;
        public static GUIStyle StatusLeft;
        public static GUIStyle StatusRight;
        public static GUIStyle RailIcon;

        private static bool ready;

        public static void EnsureReady()
        {
            if (ready)
            {
                return;
            }

            BackdropTex = Tex(new Color(0f, 0f, 0f, 0.55f));
            CanvasTex = Tex(new Color(0.055f, 0.055f, 0.070f));
            CardTex = Tex(new Color(0.086f, 0.086f, 0.104f));
            BorderTex = Tex(new Color(0.165f, 0.165f, 0.196f));
            RailTex = Tex(new Color(0.070f, 0.070f, 0.086f));
            RailActiveTex = Tex(new Color(0.125f, 0.125f, 0.155f));
            AccentTex = Tex(new Color(0.353f, 0.396f, 0.878f));
            AccentHoverTex = Tex(new Color(0.427f, 0.475f, 0.949f));
            HoverTex = Tex(new Color(1f, 1f, 1f, 0.09f));
            InputTex = Tex(new Color(0.055f, 0.055f, 0.070f));
            TabActiveTex = Tex(new Color(0.086f, 0.086f, 0.104f));
            SelectionTex = Tex(new Color(0.353f, 0.396f, 0.878f, 0.30f));

            Color light = new Color(0.855f, 0.855f, 0.886f);
            Color mid = new Color(0.60f, 0.60f, 0.65f);
            Color muted = new Color(0.42f, 0.42f, 0.47f);

            Font mono = Font.CreateDynamicFontFromOSFont(
                new[] { "Menlo", "Monaco", "Courier New" }, 12);

            HeaderTitle = Style(13, light, TextAnchor.MiddleLeft, FontStyle.Bold);
            CardTitle = Style(10, muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            Body = Style(12, mid, TextAnchor.UpperLeft);
            Body.wordWrap = true;
            Strong = Style(13, light, TextAnchor.UpperLeft, FontStyle.Bold);
            MutedCenter = Style(12, muted, TextAnchor.MiddleCenter);
            Code = Style(12, mid, TextAnchor.MiddleLeft);
            Code.richText = true;
            if (mono != null)
            {
                Code.font = mono;
            }
            // Real file content renders without rich text so source code
            // containing markup-like tokens displays literally.
            CodePlain = Style(12, light, TextAnchor.MiddleLeft);
            if (mono != null)
            {
                CodePlain.font = mono;
            }
            CodeError = MonoStyle(mono, new Color(0.878f, 0.424f, 0.459f));
            CodeSystem = MonoStyle(mono, muted);
            TokenStyles = new[]
            {
                CodePlain,                                            // normal
                MonoStyle(mono, new Color(0.776f, 0.471f, 0.867f)),   // keyword
                MonoStyle(mono, new Color(0.596f, 0.765f, 0.475f)),   // string
                MonoStyle(mono, new Color(0.361f, 0.388f, 0.439f)),   // comment
                MonoStyle(mono, new Color(0.820f, 0.604f, 0.400f)),   // number
                MonoStyle(mono, new Color(0.380f, 0.686f, 0.937f))    // call
            };
            LineNumber = Style(11, muted, TextAnchor.MiddleRight);
            if (mono != null)
            {
                LineNumber.font = mono;
            }
            ButtonLabel = Style(12, Color.white, TextAnchor.MiddleCenter);
            SmallButtonLabel = Style(11, Color.white, TextAnchor.MiddleCenter);
            Tab = Style(11, light, TextAnchor.MiddleCenter);
            TabMuted = Style(11, muted, TextAnchor.MiddleCenter);
            TreeItem = Style(12, mid, TextAnchor.MiddleLeft);
            TreeItemActive = Style(12, light, TextAnchor.MiddleLeft);
            InputText = Style(12, light, TextAnchor.MiddleLeft);
            if (mono != null)
            {
                InputText.font = mono;
            }
            Pill = Style(11, muted, TextAnchor.MiddleCenter);
            StatusLeft = Style(11, mid, TextAnchor.MiddleLeft);
            StatusLeft.richText = true;
            StatusRight = Style(11, muted, TextAnchor.MiddleRight);
            RailIcon = Style(15, mid, TextAnchor.MiddleCenter);
            ready = true;
        }

        /// <summary>Bordered card; returns the content rect below the
        /// header, or the full inner rect when the title is null.</summary>
        public static Rect DrawCard(Rect rect, string title)
        {
            GUI.DrawTexture(rect, BorderTex);
            Rect inner = new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
            GUI.DrawTexture(inner, CardTex);
            if (title == null)
            {
                return inner;
            }

            GUI.Label(
                new Rect(inner.x + 12f, inner.y, inner.width - 24f, CardHeaderHeight),
                title,
                CardTitle);
            GUI.DrawTexture(
                new Rect(inner.x, inner.y + CardHeaderHeight, inner.width, 1f),
                BorderTex);
            return new Rect(
                inner.x,
                inner.y + CardHeaderHeight + 1f,
                inner.width,
                inner.height - CardHeaderHeight - 1f);
        }

        private static GUIStyle MonoStyle(Font mono, Color color)
        {
            GUIStyle style = Style(12, color, TextAnchor.MiddleLeft);
            if (mono != null)
            {
                style.font = mono;
            }
            return style;
        }

        private static GUIStyle Style(
            int fontSize,
            Color color,
            TextAnchor anchor,
            FontStyle fontStyle = FontStyle.Normal)
        {
            return new GUIStyle
            {
                fontSize = fontSize,
                alignment = anchor,
                fontStyle = fontStyle,
                normal = { textColor = color }
            };
        }

        private static Texture2D Tex(Color color)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
