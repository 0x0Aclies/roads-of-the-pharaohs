using System.Collections.Generic;
using Game.Presentation.UnityRuntime;
using UnityEngine;
using UnityEngine.UI;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Compact top compass bar plus pooled screen-space markers for the active mission objective
    /// and nearby city landmarks (Markets, Warehouses, Docks, Livestock Pens, Garrisons, Mission Boards).
    /// Zero per-frame GameObject instantiation or garbage-heavy updates.
    /// </summary>
    public sealed class NavigationGuideUi : MonoBehaviour
    {
        private struct CardinalTick
        {
            public float BearingDeg;
            public RectTransform Rect;
        }

        private sealed class MarkerSlot
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Text Label;
            public int LastDist = -1;
            public string LastTitle = string.Empty;
        }

        private RectTransform _safeRoot;
        private Canvas _canvas;
        private Font _font;

        private GameObject _compassRoot;
        private RectTransform _objChevronRt;
        private Text _compassDestText;
        private readonly CardinalTick[] _ticks = new CardinalTick[8];
        private string _lastCompassLabel = string.Empty;
        private int _lastCompassDist = -1;

        private MarkerSlot _objectiveMarker;
        private readonly List<MarkerSlot> _stationMarkers = new List<MarkerSlot>(6);

        private const float CompassHalfWidthPx = 200f;
        private const float CompassHalfFovDeg = 85f;

        public void Initialize(RectTransform safeRoot, Canvas canvas, Font font, VisualAssetCatalog catalog)
        {
            _safeRoot = safeRoot;
            _canvas = canvas;
            _font = font;

            BuildCompassStrip(catalog);
            _objectiveMarker = CreateMarkerSlot("ObjScreenMarker", EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent, EgyptianUiTheme.GoldAccent, 14);
            for (int i = 0; i < 6; i++)
            {
                _stationMarkers.Add(CreateMarkerSlot($"StationMarker_{i}", new Color(0.14f, 0.11f, 0.08f, 0.84f), EgyptianUiTheme.CopperAccent, EgyptianUiTheme.ParchmentText, 13));
            }
        }

        public void SetVisible(bool visible)
        {
            if (_compassRoot != null && _compassRoot.activeSelf != visible)
            {
                _compassRoot.SetActive(visible);
            }
            if (!visible)
            {
                if (_objectiveMarker != null && _objectiveMarker.Root.activeSelf) _objectiveMarker.Root.SetActive(false);
                for (int i = 0; i < _stationMarkers.Count; i++)
                {
                    if (_stationMarkers[i].Root.activeSelf) _stationMarkers[i].Root.SetActive(false);
                }
            }
        }

        public void UpdateNavigation(
            Camera cam,
            Vector3 playerRefPos,
            float headingYawDeg,
            Vector3 objectiveWorldPos,
            string objectiveShortLabel,
            bool hasObjective,
            IReadOnlyList<CityStationInteractable> stations,
            TransportMode activeMode,
            IReadOnlyDictionary<CityId, CityHarborZone> harbors)
        {
            if (cam == null || _compassRoot == null || !_compassRoot.activeSelf) return;

            // 1. Update cardinal ticks along compass strip
            for (int i = 0; i < _ticks.Length; i++)
            {
                float signed = NavigationMath.ComputeSignedDeltaAngle(headingYawDeg, _ticks[i].BearingDeg);
                bool showTick = Mathf.Abs(signed) <= CompassHalfFovDeg;
                _ticks[i].Rect.gameObject.SetActive(showTick);
                if (showTick)
                {
                    float x = NavigationMath.ComputeCompassNormalizedX(signed, CompassHalfFovDeg) * CompassHalfWidthPx;
                    _ticks[i].Rect.anchoredPosition = new Vector2(x, 8f);
                }
            }

            // 2. Update compass objective chevron and distance caption
            float distMeters = NavigationMath.ComputeHorizontalDistance(playerRefPos.x, playerRefPos.z, objectiveWorldPos.x, objectiveWorldPos.z);
            int distInt = Mathf.RoundToInt(distMeters);
            _objChevronRt.gameObject.SetActive(hasObjective);

            if (hasObjective)
            {
                float bearing = NavigationMath.ComputeBearingDegrees(playerRefPos.x, playerRefPos.z, objectiveWorldPos.x, objectiveWorldPos.z);
                float signed = NavigationMath.ComputeSignedDeltaAngle(headingYawDeg, bearing);
                float nx = NavigationMath.ComputeCompassNormalizedX(signed, CompassHalfFovDeg);
                _objChevronRt.anchoredPosition = new Vector2(nx * CompassHalfWidthPx, 10f);

                if (distInt != _lastCompassDist || objectiveShortLabel != _lastCompassLabel)
                {
                    _lastCompassDist = distInt;
                    _lastCompassLabel = objectiveShortLabel;
                    _compassDestText.text = $"{objectiveShortLabel}  ·  {distInt}m";
                }
            }
            else if (_lastCompassLabel != "NO ACTIVE CONTRACT")
            {
                _lastCompassLabel = "NO ACTIVE CONTRACT";
                _lastCompassDist = -1;
                _compassDestText.text = "Select a contract at any Mission Board";
            }

            // 3. Project primary objective marker in screen space (edge-clamped)
            UpdateProjectedMarker(
                _objectiveMarker,
                cam,
                objectiveWorldPos + Vector3.up * 3.8f,
                objectiveShortLabel,
                distInt,
                hasObjective,
                clampToEdges: true,
                EgyptianUiTheme.DarkBrownBg,
                EgyptianUiTheme.GoldAccent);

            // 4. Project nearby station markers (max 6 pooled)
            int used = 0;
            if (activeMode == TransportMode.SailingBoat && harbors != null)
            {
                foreach (var kv in harbors)
                {
                    if (used >= _stationMarkers.Count) break;
                    Vector3 hPos = kv.Value.transform.position;
                    if (hasObjective && Vector3.Distance(hPos, objectiveWorldPos) < 10f) continue;

                    float d = NavigationMath.ComputeHorizontalDistance(playerRefPos.x, playerRefPos.z, hPos.x, hPos.z);
                    if (d > 220f) continue;

                    string tag = $"{KingdomCatalog.GetCity(kv.Key).DisplayName.ToUpperInvariant()} DOCK";
                    UpdateProjectedMarker(
                        _stationMarkers[used], cam, hPos + Vector3.up * 3.2f,
                        tag, Mathf.RoundToInt(d), true, clampToEdges: false,
                        new Color(0.10f, 0.24f, 0.36f, 0.88f), EgyptianUiTheme.ParchmentText);
                    used++;
                }
            }
            else if (stations != null)
            {
                for (int i = 0; i < stations.Count && used < _stationMarkers.Count; i++)
                {
                    var st = stations[i];
                    if (st == null) continue;
                    Vector3 sPos = st.WorldPosition;
                    if (hasObjective && Vector3.Distance(sPos, objectiveWorldPos) < 3.0f) continue;

                    float d = NavigationMath.ComputeHorizontalDistance(playerRefPos.x, playerRefPos.z, sPos.x, sPos.z);
                    if (d > 48f) continue;

                    GetStationStyle(st.Kind, out string shortTag, out Color tint);
                    UpdateProjectedMarker(
                        _stationMarkers[used], cam, sPos + Vector3.up * 2.9f,
                        shortTag, Mathf.RoundToInt(d), true, clampToEdges: false,
                        tint, EgyptianUiTheme.ParchmentText);
                    used++;
                }
            }

            for (int i = used; i < _stationMarkers.Count; i++)
            {
                if (_stationMarkers[i].Root.activeSelf) _stationMarkers[i].Root.SetActive(false);
            }
        }

        private void BuildCompassStrip(VisualAssetCatalog catalog)
        {
            _compassRoot = EgyptianUiTheme.CreateFramedPanel(
                _safeRoot, "CompassStrip",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-235f, -130f), new Vector2(235f, -74f),
                EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent,
                catalog != null ? catalog.uiPanelBrown : null, raycast: false);

            string[] labels = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < 8; i++)
            {
                float bearing = i * 45f;
                bool major = (i % 2) == 0;
                var t = EgyptianUiTheme.CreateText(
                    _compassRoot.transform, $"Tick_{labels[i]}", _font,
                    labels[i], major ? 17 : 13,
                    major ? EgyptianUiTheme.ParchmentText : EgyptianUiTheme.MutedSandText,
                    TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-24f, -14f), new Vector2(24f, 14f),
                    major ? FontStyle.Bold : FontStyle.Normal, false);
                _ticks[i] = new CardinalTick { BearingDeg = bearing, Rect = t.rectTransform };
            }

            var chevronText = EgyptianUiTheme.CreateText(
                _compassRoot.transform, "ObjectiveChevron", _font,
                "v", 18, EgyptianUiTheme.GoldAccent, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-18f, -12f), new Vector2(18f, 14f),
                FontStyle.Bold, false);
            _objChevronRt = chevronText.rectTransform;

            _compassDestText = EgyptianUiTheme.CreateText(
                _compassRoot.transform, "CompassDestLabel", _font,
                "Select Contract", 14, EgyptianUiTheme.GoldAccent, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0.44f),
                new Vector2(10f, 2f), new Vector2(-10f, 0f),
                FontStyle.Bold, false);
        }

        private MarkerSlot CreateMarkerSlot(string name, Color bgColor, Color borderColor, Color textColor, int fontSize)
        {
            var go = EgyptianUiTheme.CreateFramedPanel(
                _safeRoot, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-94f, -25f), new Vector2(94f, 25f),
                bgColor, borderColor, null, raycast: false);
            go.SetActive(false);

            var lbl = EgyptianUiTheme.CreateText(
                go.transform, "Text", _font, "", fontSize, textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f),
                FontStyle.Bold, false);

            return new MarkerSlot
            {
                Root = go,
                Rect = go.GetComponent<RectTransform>(),
                Bg = go.GetComponent<Image>(),
                Label = lbl
            };
        }

        private void UpdateProjectedMarker(
            MarkerSlot slot, Camera cam, Vector3 worldPos,
            string title, int distInt, bool active, bool clampToEdges,
            Color bgTint, Color textColor)
        {
            if (slot == null) return;
            if (!active)
            {
                if (slot.Root.activeSelf) slot.Root.SetActive(false);
                return;
            }

            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            if (!clampToEdges && screenPos.z <= 0f)
            {
                if (slot.Root.activeSelf) slot.Root.SetActive(false);
                return;
            }

            if (screenPos.z < 0f)
            {
                screenPos.x = Screen.width - screenPos.x;
                screenPos.y = Screen.height * 0.30f;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_safeRoot, screenPos, null, out Vector2 localPt))
            {
                slot.Root.SetActive(false);
                return;
            }

            Rect safeRect = _safeRoot.rect;
            float halfW = safeRect.width * 0.5f - 108f;
            float topLimit = safeRect.height * 0.5f - 150f;
            // Keep screen markers clearly above lower-left/right touch controls
            float bottomLimit = -safeRect.height * 0.5f + 270f;
            if (halfW < 40f) halfW = 40f;
            if (topLimit < bottomLimit + 40f) bottomLimit = -topLimit;

            if (!clampToEdges)
            {
                if (Mathf.Abs(localPt.x) > halfW || localPt.y > topLimit || localPt.y < bottomLimit)
                {
                    if (slot.Root.activeSelf) slot.Root.SetActive(false);
                    return;
                }
            }
            else
            {
                localPt.x = Mathf.Clamp(localPt.x, -halfW, halfW);
                localPt.y = Mathf.Clamp(localPt.y, bottomLimit, topLimit);
            }

            if (!slot.Root.activeSelf) slot.Root.SetActive(true);
            slot.Rect.anchoredPosition = localPt;
            slot.Bg.color = bgTint;
            slot.Label.color = textColor;

            if (slot.LastDist != distInt || slot.LastTitle != title)
            {
                slot.LastDist = distInt;
                slot.LastTitle = title;
                slot.Label.text = $"{title} · {distInt}m";
            }
        }

        private static void GetStationStyle(StationKind kind, out string tag, out Color tint)
        {
            switch (kind)
            {
                case StationKind.MissionBoard:
                    tag = "MISSIONS";
                    tint = new Color(0.36f, 0.25f, 0.08f, 0.90f);
                    break;
                case StationKind.CityMarket:
                    tag = "MARKET";
                    tint = new Color(0.38f, 0.19f, 0.10f, 0.90f);
                    break;
                case StationKind.WarehouseDelivery:
                    tag = "WAREHOUSE";
                    tint = new Color(0.16f, 0.30f, 0.16f, 0.90f);
                    break;
                case StationKind.LivestockPen:
                    tag = "LIVESTOCK";
                    tint = new Color(0.30f, 0.24f, 0.14f, 0.90f);
                    break;
                case StationKind.MilitaryPost:
                    tag = "GARRISON";
                    tint = new Color(0.38f, 0.14f, 0.12f, 0.90f);
                    break;
                case StationKind.HarborTransfer:
                    tag = "HARBOR";
                    tint = new Color(0.12f, 0.28f, 0.38f, 0.90f);
                    break;
                default:
                    tag = "STATION";
                    tint = EgyptianUiTheme.DarkBrownBg;
                    break;
            }
        }
    }
}
