using System;
using Game.Presentation.UnityRuntime;
using UnityEngine;
using UnityEngine.UI;

namespace RoadsOfThePharaohs
{
    public enum ToastKind
    {
        Info = 0,
        Success = 1,
        Warning = 2
    }

    /// <summary>
    /// Persisted player preferences controlling audio mix, camera sensitivity/inversion,
    /// responsive UI scale, readable text boost, graphics quality, and Android haptics.
    /// </summary>
    [Serializable]
    public sealed class GameSettingsData
    {
        private const string PrefKey = "ROTP_Settings_v1";

        public float MasterVolume = 0.85f;
        public float MusicVolume = 0.65f;
        public float SfxVolume = 0.85f;
        public float CameraSensitivity = 1.0f;
        public bool InvertCameraY = false;
        public float UiScale = 1.0f;
        public bool LargeText = false;
        public int QualityLevel = 1; // 0 = Fast, 1 = Balanced, 2 = High
        public bool VibrationEnabled = true;
        public int GuidanceMode = 0; // 0 = Guided, 1 = Hint, 2 = Off
        public bool FreePlayUnlimitedCapacity = false;

        public static GameSettingsData Load()
        {
            string raw = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return new GameSettingsData();
            try
            {
                var data = JsonUtility.FromJson<GameSettingsData>(raw);
                if (data == null) return new GameSettingsData();
                data.Clamp();
                return data;
            }
            catch
            {
                return new GameSettingsData();
            }
        }

        public void Save()
        {
            Clamp();
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public void Clamp()
        {
            MasterVolume = Mathf.Clamp01(MasterVolume);
            MusicVolume = Mathf.Clamp01(MusicVolume);
            SfxVolume = Mathf.Clamp01(SfxVolume);
            CameraSensitivity = Mathf.Clamp(CameraSensitivity, 0.4f, 2.0f);
            UiScale = Mathf.Clamp(UiScale, 0.85f, 1.15f);
            QualityLevel = Mathf.Clamp(QualityLevel, 0, 2);
            GuidanceMode = Mathf.Clamp(GuidanceMode, 0, 2);
        }

        public void ApplyQuality()
        {
            Clamp();
            int maxIdx = Mathf.Max(0, QualitySettings.names.Length - 1);
            int target = Mathf.Clamp(QualityLevel, 0, maxIdx);
            if (QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() != target)
            {
                QualitySettings.SetQualityLevel(target, false);
            }
            Application.targetFrameRate = QualityLevel == 0 ? 30 : 60;
        }
    }

    /// <summary>
    /// Shared Ancient Egyptian visual language: papyrus cards, warm dark-brown panels,
    /// sandstone surfaces, restrained gold & copper borders, high-contrast typography, and Kenney sprite bindings.
    /// </summary>
    public static class EgyptianUiTheme
    {
        public static int FontSizeBoost = 0;

        public static readonly Color DarkBrownBg = new Color(0.14f, 0.10f, 0.07f, 0.94f);
        public static readonly Color WarmBrownPanel = new Color(0.22f, 0.16f, 0.11f, 0.96f);
        public static readonly Color PapyrusBg = new Color(0.94f, 0.88f, 0.75f, 0.97f);
        public static readonly Color PapyrusInset = new Color(0.86f, 0.78f, 0.63f, 0.96f);
        public static readonly Color InkDark = new Color(0.16f, 0.11f, 0.07f, 1f);
        public static readonly Color ParchmentText = new Color(0.96f, 0.91f, 0.80f, 1f);
        public static readonly Color MutedSandText = new Color(0.82f, 0.75f, 0.62f, 1f);
        public static readonly Color GoldAccent = new Color(0.89f, 0.72f, 0.30f, 1f);
        public static readonly Color CopperAccent = new Color(0.75f, 0.44f, 0.24f, 1f);
        public static readonly Color SuccessGreen = new Color(0.22f, 0.56f, 0.30f, 1f);
        public static readonly Color WarningTerracotta = new Color(0.76f, 0.28f, 0.20f, 1f);
        public static readonly Color NileBlue = new Color(0.18f, 0.46f, 0.64f, 1f);
        public static readonly Color PrimaryButtonFill = new Color(0.56f, 0.38f, 0.14f, 0.98f);
        public static readonly Color SecondaryButtonFill = new Color(0.32f, 0.24f, 0.17f, 0.96f);

        public static Font ResolveFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                   ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        public static void ApplySafeArea(RectTransform safeRoot)
        {
            if (safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = Screen.safeArea;
            Vector2 anchorMin = new Vector2(area.x / Screen.width, area.y / Screen.height);
            Vector2 anchorMax = new Vector2((area.x + area.width) / Screen.width, (area.y + area.height) / Screen.height);
            safeRoot.anchorMin = anchorMin;
            safeRoot.anchorMax = anchorMax;
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;
        }

        public static GameObject CreatePanel(
            Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            Color tint, Sprite sprite = null, bool raycast = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var img = go.AddComponent<Image>();
            img.color = tint;
            img.raycastTarget = raycast;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }
            return go;
        }

        public static GameObject CreateFramedPanel(
            Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            Color bgTint, Color borderColor, Sprite sprite = null, bool raycast = true)
        {
            var go = CreatePanel(parent, name, aMin, aMax, oMin, oMax, bgTint, sprite, raycast);
            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
            return go;
        }

        public static GameObject CreatePapyrusCard(
            Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            VisualAssetCatalog catalog)
        {
            Sprite sp = catalog != null ? (catalog.uiPanelBeigeLight ?? catalog.uiPanelBeige) : null;
            return CreateFramedPanel(parent, name, aMin, aMax, oMin, oMax, PapyrusBg, CopperAccent, sp, true);
        }

        public static GameObject CreateCardArtwork(
            Transform parent, string name, Sprite sprite, Color fallbackTint, Color borderColor,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, bool preserveAspect = false)
        {
            var frame = CreateFramedPanel(parent, name, aMin, aMax, oMin, oMax, DarkBrownBg, borderColor, null, false);
            frame.AddComponent<RectMask2D>();
            var imgGo = CreatePanel(frame.transform, "ArtImage", Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f),
                sprite != null ? Color.white : fallbackTint, null, false);
            var img = imgGo.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = preserveAspect;
            return frame;
        }

        public static Text CreateText(
            Transform parent, string name, Font font,
            string content, int size, Color col, TextAnchor align,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            FontStyle style = FontStyle.Normal, bool raycast = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            int effectiveSize = Mathf.Max(15, size + FontSizeBoost);
            t.font = font;
            t.text = content;
            t.fontSize = effectiveSize;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = raycast;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(12, effectiveSize - 6);
            t.resizeTextMaxSize = effectiveSize;
            return t;
        }

        public static Button CreateButton(
            Transform parent, string name, Font font, string label,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            Color bgTint, Color borderTint, Color textCol, int fontSize,
            Action onClick, Sprite sprite = null)
        {
            var go = CreateFramedPanel(parent, name, aMin, aMax, oMin, oMax, bgTint, borderTint, sprite, true);
            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.08f, 1.0f, 1f);
            colors.pressedColor = new Color(0.84f, 0.78f, 0.68f, 1f);
            colors.disabledColor = new Color(0.55f, 0.50f, 0.44f, 0.65f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(go.transform, "Label", font, label, fontSize, textCol, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f), FontStyle.Bold, false);
            return btn;
        }

        public static Button CreatePrimaryButton(
            Transform parent, string name, Font font, string label,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            int fontSize, Action onClick, VisualAssetCatalog catalog = null)
        {
            Sprite sp = catalog != null ? catalog.uiButtonBrown : null;
            return CreateButton(parent, name, font, label, aMin, aMax, oMin, oMax,
                PrimaryButtonFill, GoldAccent, ParchmentText, fontSize, onClick, sp);
        }

        public static Button CreateSecondaryButton(
            Transform parent, string name, Font font, string label,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            int fontSize, Action onClick, VisualAssetCatalog catalog = null)
        {
            Sprite sp = catalog != null ? catalog.uiButtonBeige : null;
            return CreateButton(parent, name, font, label, aMin, aMax, oMin, oMax,
                SecondaryButtonFill, CopperAccent, ParchmentText, fontSize, onClick, sp);
        }

        public static void CreateProgressBar(
            Transform parent, string name, Font font,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax,
            Color fillTint, VisualAssetCatalog catalog,
            out RectTransform fillRt, out Image fillImage, out Text valueLabel)
        {
            Sprite backSp = catalog != null ? catalog.uiBarBackMid : null;
            Sprite fillSp = catalog != null ? catalog.uiBarGreenMid : null;

            var bg = CreateFramedPanel(parent, name, aMin, aMax, oMin, oMax,
                new Color(0.10f, 0.08f, 0.06f, 0.92f), CopperAccent, backSp, false);

            var fillContainer = CreatePanel(bg.transform, "FillClip", Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f), Color.clear, null, false);
            var fillGo = CreatePanel(fillContainer.transform, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, fillTint, fillSp, false);
            fillRt = fillGo.GetComponent<RectTransform>();
            fillImage = fillGo.GetComponent<Image>();

            valueLabel = CreateText(bg.transform, "BarText", font, "0 / 0", 14, ParchmentText,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                FontStyle.Bold, false);
        }

        public static void SetProgressBar(RectTransform fillRt, Image fillImg, Text label, float current, float max, string text, Color? tintOverride = null)
        {
            float ratio = max > 0.0001f ? Mathf.Clamp01(current / max) : 0f;
            if (fillRt != null)
            {
                fillRt.anchorMax = new Vector2(ratio, 1f);
            }
            if (fillImg != null)
            {
                fillImg.enabled = ratio > 0.001f;
                if (tintOverride.HasValue) fillImg.color = tintOverride.Value;
            }
            if (label != null) label.text = text;
        }
    }
}
