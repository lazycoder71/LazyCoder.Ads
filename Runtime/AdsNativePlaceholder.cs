#if LAZYCODER_ADMOB && UNITY_EDITOR

using System;
using GoogleMobileAds.Api;
using UnityEngine;

namespace LazyCoder.Ads
{
    /// <summary>
    /// Editor stand-in for <see cref="NativeOverlayAd"/>: the SDK's editor client draws nothing for a native overlay,
    /// so this paints a look-alike of Google's Small / Medium template with IMGUI, which draws over every canvas the way
    /// the real overlay sits above the game. It shows where the ad lands and how big it is, not the real layout,
    /// and unlike the real one it does not block touches. Only the members <see cref="AdsNative"/> uses exist.
    /// </summary>
    internal sealed class AdsNativePlaceholder : MonoBehaviour
    {
        // The editor has no device density: the Game view is treated as a phone whose short side is this many dp.
        private const float ShortSideInDp = 411f;

        // Natural template sizes for Show(AdPosition), roughly Google's layouts.
        private static readonly Vector2 SmallSizeInDp = new(360f, 90f);
        private static readonly Vector2 MediumSizeInDp = new(360f, 350f);

        private static readonly Color ColorBackground = Color.white;
        private static readonly Color ColorBorder = new(0.8f, 0.8f, 0.8f);
        private static readonly Color ColorText = new(0.13f, 0.13f, 0.13f);
        private static readonly Color ColorTextDim = new(0.4f, 0.4f, 0.4f);
        private static readonly Color ColorIcon = new(0.75f, 0.85f, 1f);
        private static readonly Color ColorMedia = new(0.9f, 0.9f, 0.9f);
        private static readonly Color ColorBadge = new(0.98f, 0.74f, 0.02f);
        private static readonly Color ColorCta = new(0.1f, 0.45f, 0.91f);
        private static readonly Color ColorAdChoices = new(0f, 0.6f, 0.85f);

        private string _templateId;
        private AdChoicesPlacement _adChoicesPlacement;
        private Vector2 _sizeInDp;
        private Vector2 _positionInDp;
        private AdPosition? _position;

        private float _styleScale;
        private GUIStyle _styleHeadline;
        private GUIStyle _styleBody;
        private GUIStyle _styleCenter;
        private GUIStyle _styleButton;

        /// <summary>
        /// Never raised: a placeholder earns nothing.
        /// </summary>
        public event Action<AdValue> OnAdPaid
        {
            add { }
            remove { }
        }

        /// <summary>
        /// Pixels per dp, standing in for <see cref="MobileAds.Utils.GetDeviceScale"/>.
        /// </summary>
        public static float DeviceScale => Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / ShortSideInDp);

        #region MonoBehaviour

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;

            float scale = DeviceScale;
            UpdateStyles(scale);

            // Lower depth draws later, so the ad stays above any other IMGUI overlay.
            GUI.depth = -1000;

            Rect rect = GetRectInPixels();
            Color color = GUI.color;

            Fill(rect, ColorBorder);
            Fill(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f), ColorBackground);

            if (_templateId == NativeTemplateId.Small)
                DrawSmall(rect, scale);
            else
                DrawMedium(rect, scale);

            DrawAdChoices(rect, scale);

            GUI.color = color;
        }

        #endregion

        #region Functions -> Public

        public static AdsNativePlaceholder Create()
        {
            var gameObject = new GameObject("[Ads] Native Placeholder");
            DontDestroyOnLoad(gameObject);

            var placeholder = gameObject.AddComponent<AdsNativePlaceholder>();
            placeholder.enabled = false;

            return placeholder;
        }

        public ResponseInfo GetResponseInfo()
        {
            return null;
        }

        public void RenderTemplate(NativeTemplateStyle style, AdPosition position)
        {
            Render(style);

            Vector2 natural = _templateId == NativeTemplateId.Small ? SmallSizeInDp : MediumSizeInDp;
            float safeWidthInDp = Screen.safeArea.width / DeviceScale;

            _sizeInDp = new Vector2(Mathf.Min(natural.x, safeWidthInDp), natural.y);
            _position = position;
        }

        /// <param name="x">Left edge in dp from the left of the screen.</param>
        /// <param name="y">Top edge in dp from the top of the screen.</param>
        public void RenderTemplate(NativeTemplateStyle style, AdSize size, int x, int y)
        {
            Render(style);

            _sizeInDp = new Vector2(size.Width, size.Height);
            SetTemplatePosition(x, y);
        }

        public void SetTemplatePosition(AdPosition position)
        {
            _position = position;
        }

        public void SetTemplatePosition(int x, int y)
        {
            _positionInDp = new Vector2(x, y);
            _position = null;
        }

        public void Show()
        {
            enabled = true;
        }

        public void Hide()
        {
            enabled = false;
        }

        public void Destroy()
        {
            // Already gone when Play mode ended with the ad on screen.
            if (this != null)
                Destroy(gameObject);
        }

        public float GetTemplateWidthInPixels()
        {
            return _sizeInDp.x * DeviceScale;
        }

        public float GetTemplateHeightInPixels()
        {
            return _sizeInDp.y * DeviceScale;
        }

        #endregion

        #region Functions -> Private

        private void Render(NativeTemplateStyle style)
        {
            _templateId = style.TemplateId;
            _adChoicesPlacement = AdsSos.NativeAdChoicesPlacement;
        }

        /// <returns>Pixels from the top-left of the screen, as IMGUI draws.</returns>
        private Rect GetRectInPixels()
        {
            float scale = DeviceScale;
            Vector2 size = _sizeInDp * scale;

            if (_position == null)
                return new Rect(_positionInDp * scale, size);

            // Screen.safeArea is measured from the bottom-left.
            Rect safe = Screen.safeArea;
            float left = safe.xMin;
            float right = safe.xMax;
            float top = Screen.height - safe.yMax;
            float bottom = Screen.height - safe.yMin;

            float x = _position.Value switch
            {
                AdPosition.TopLeft or AdPosition.BottomLeft => left,
                AdPosition.TopRight or AdPosition.BottomRight => right - size.x,
                _ => (left + right - size.x) * 0.5f,
            };

            float y = _position.Value switch
            {
                AdPosition.Top or AdPosition.TopLeft or AdPosition.TopRight => top,
                AdPosition.Bottom or AdPosition.BottomLeft or AdPosition.BottomRight => bottom - size.y,
                _ => (top + bottom - size.y) * 0.5f,
            };

            return new Rect(x, y, size.x, size.y);
        }

        private void DrawMedium(Rect rect, float scale)
        {
            float pad = 8f * scale;
            float x = rect.x + pad;
            float width = rect.width - pad * 2f;

            float iconSize = 40f * scale;
            var icon = new Rect(x, rect.y + pad, iconSize, iconSize);
            Fill(icon, ColorIcon);

            float textX = icon.xMax + pad;
            float textWidth = rect.xMax - pad - textX;
            Label(new Rect(textX, icon.y, textWidth, iconSize * 0.5f), "Test Ad", _styleHeadline, ColorText);
            DrawBadgeLine(new Rect(textX, icon.y + iconSize * 0.55f, textWidth, iconSize * 0.45f), scale, "Editor placeholder");

            float buttonHeight = 40f * scale;
            var button = new Rect(x, rect.yMax - pad - buttonHeight, width, buttonHeight);
            Fill(button, ColorCta);
            Label(button, "Install", _styleButton, Color.white);

            float bodyHeight = 20f * scale;
            var body = new Rect(x, button.y - pad - bodyHeight, width, bodyHeight);
            Label(body, GetSizeText(), _styleBody, ColorTextDim);

            var media = new Rect(x, icon.yMax + pad, width, body.y - pad - (icon.yMax + pad));
            if (media.height > 0f)
            {
                Fill(media, ColorMedia);
                Label(media, "Media", _styleCenter, ColorTextDim);
            }
        }

        private void DrawSmall(Rect rect, float scale)
        {
            float pad = 8f * scale;
            float innerHeight = rect.height - pad * 2f;

            float iconSize = Mathf.Min(innerHeight, 56f * scale);
            var icon = new Rect(rect.x + pad, rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize);
            Fill(icon, ColorIcon);

            float buttonWidth = Mathf.Min(96f * scale, rect.width * 0.3f);
            float buttonHeight = Mathf.Min(36f * scale, innerHeight);
            var button = new Rect(rect.xMax - pad - buttonWidth, rect.y + (rect.height - buttonHeight) * 0.5f, buttonWidth, buttonHeight);
            Fill(button, ColorCta);
            Label(button, "Install", _styleButton, Color.white);

            float textX = icon.xMax + pad;
            float textWidth = button.x - pad - textX;
            Label(new Rect(textX, rect.y + pad, textWidth, innerHeight * 0.5f), "Test Ad", _styleHeadline, ColorText);
            DrawBadgeLine(new Rect(textX, rect.y + pad + innerHeight * 0.5f, textWidth, innerHeight * 0.5f), scale, GetSizeText());
        }

        private void DrawBadgeLine(Rect rect, float scale, string text)
        {
            float badgeHeight = Mathf.Min(16f * scale, rect.height);
            var badge = new Rect(rect.x, rect.y + (rect.height - badgeHeight) * 0.5f, 22f * scale, badgeHeight);
            Fill(badge, ColorBadge);
            Label(badge, "Ad", _styleButton, Color.white);

            float gap = 4f * scale;
            Label(new Rect(badge.xMax + gap, rect.y, rect.xMax - badge.xMax - gap, rect.height), text, _styleBody, ColorTextDim);
        }

        private void DrawAdChoices(Rect rect, float scale)
        {
            float size = 15f * scale;

            float x = _adChoicesPlacement is AdChoicesPlacement.TopLeftCorner or AdChoicesPlacement.BottomLeftCorner
                ? rect.x
                : rect.xMax - size;
            float y = _adChoicesPlacement is AdChoicesPlacement.BottomLeftCorner or AdChoicesPlacement.BottomRightCorner
                ? rect.yMax - size
                : rect.y;

            var icon = new Rect(x, y, size, size);
            Fill(icon, ColorAdChoices);
            Label(icon, "i", _styleButton, Color.white);
        }

        private string GetSizeText()
        {
            return $"{_sizeInDp.x:0} x {_sizeInDp.y:0} dp";
        }

        private void UpdateStyles(float scale)
        {
            if (_styleHeadline != null && Mathf.Approximately(_styleScale, scale))
                return;

            _styleScale = scale;

            _styleHeadline = CreateStyle(15f * scale, FontStyle.Bold, TextAnchor.MiddleLeft);
            _styleBody = CreateStyle(12f * scale, FontStyle.Normal, TextAnchor.MiddleLeft);
            _styleCenter = CreateStyle(13f * scale, FontStyle.Normal, TextAnchor.MiddleCenter);
            _styleButton = CreateStyle(12f * scale, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        private static GUIStyle CreateStyle(float fontSize, FontStyle fontStyle, TextAnchor alignment)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(fontSize)),
                fontStyle = fontStyle,
                alignment = alignment,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(),
                margin = new RectOffset(),
            };
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        private static void Label(Rect rect, string text, GUIStyle style, Color color)
        {
            GUI.color = Color.white;
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        #endregion
    }
}

#endif
