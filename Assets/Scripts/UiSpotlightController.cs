using UnityEngine;
using UnityEngine.UI;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Reusable UI Spotlight system that dims surrounding screen space via four non-blocking
    /// scrim panels around any active persistent HUD or dynamic modal RectTransform control,
    /// with a pulsing golden border and CanvasScaler / Screen.safeArea support.
    /// </summary>
    public sealed class UiSpotlightController : MonoBehaviour
    {
        private RectTransform _layerRect;
        private Image _topScrim;
        private Image _bottomScrim;
        private Image _leftScrim;
        private Image _rightScrim;

        private Image _borderTop;
        private Image _borderBottom;
        private Image _borderLeft;
        private Image _borderRight;

        private bool _built;
        private bool _visible;
        private bool _dimBackdrop = true;
        private RectTransform _target;
        private readonly Vector3[] _corners = new Vector3[4];

        public void Initialize(Transform parent)
        {
            if (_built) return;
            _built = true;

            var rootGo = new GameObject("UiSpotlightLayer");
            rootGo.transform.SetParent(parent, false);
            _layerRect = rootGo.AddComponent<RectTransform>();
            _layerRect.anchorMin = Vector2.zero;
            _layerRect.anchorMax = Vector2.one;
            // Overflow generously so areas outside SafeArea cutouts also dim seamlessly without blocking touches.
            _layerRect.offsetMin = new Vector2(-320f, -180f);
            _layerRect.offsetMax = new Vector2(320f, 180f);

            Color scrimCol = new Color(0.03f, 0.02f, 0.01f, 0.56f);
            _topScrim = CreateStrip("ScrimTop", scrimCol);
            _bottomScrim = CreateStrip("ScrimBottom", scrimCol);
            _leftScrim = CreateStrip("ScrimLeft", scrimCol);
            _rightScrim = CreateStrip("ScrimRight", scrimCol);

            Color glowCol = EgyptianUiTheme.GoldAccent;
            _borderTop = CreateStrip("GlowTop", glowCol);
            _borderBottom = CreateStrip("GlowBottom", glowCol);
            _borderLeft = CreateStrip("GlowLeft", glowCol);
            _borderRight = CreateStrip("GlowRight", glowCol);

            _layerRect.gameObject.SetActive(false);
        }

        public void SetTarget(bool active, RectTransform targetRect, bool dimBackdrop = true)
        {
            if (!_built) return;
            _visible = active && targetRect != null && targetRect.gameObject.activeInHierarchy;
            _target = _visible ? targetRect : null;
            _dimBackdrop = dimBackdrop;
            if (_layerRect != null && _layerRect.gameObject.activeSelf != _visible)
            {
                _layerRect.gameObject.SetActive(_visible);
            }
            if (_visible)
            {
                RefreshGeometry();
            }
        }

        private void LateUpdate()
        {
            if (!_built || !_visible) return;
            if (_target == null || !_target.gameObject.activeInHierarchy)
            {
                _visible = false;
                if (_layerRect != null) _layerRect.gameObject.SetActive(false);
                return;
            }
            RefreshGeometry();
        }

        private void RefreshGeometry()
        {
            if (_target == null || _layerRect == null) return;

            _target.GetWorldCorners(_corners);
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(null, _corners[i]);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_layerRect, screenPt, null, out Vector2 localPt))
                {
                    if (localPt.x < minX) minX = localPt.x;
                    if (localPt.x > maxX) maxX = localPt.x;
                    if (localPt.y < minY) minY = localPt.y;
                    if (localPt.y > maxY) maxY = localPt.y;
                }
            }

            Rect bounds = _layerRect.rect;
            if (maxX <= minX || maxY <= minY)
            {
                return;
            }

            float pulse = Mathf.Sin(UnityEngine.Time.unscaledTime * 5.2f) * 0.5f + 0.5f;
            float pad = 7f + pulse * 4f;
            float x0 = Mathf.Clamp(minX - pad, bounds.xMin, bounds.xMax);
            float x1 = Mathf.Clamp(maxX + pad, bounds.xMin, bounds.xMax);
            float y0 = Mathf.Clamp(minY - pad, bounds.yMin, bounds.yMax);
            float y1 = Mathf.Clamp(maxY + pad, bounds.yMin, bounds.yMax);

            _topScrim.gameObject.SetActive(_dimBackdrop);
            _bottomScrim.gameObject.SetActive(_dimBackdrop);
            _leftScrim.gameObject.SetActive(_dimBackdrop);
            _rightScrim.gameObject.SetActive(_dimBackdrop);

            if (_dimBackdrop)
            {
                // Top: above y1 across full width
                SetRect(_topScrim.rectTransform, bounds.xMin, y1, bounds.xMax, bounds.yMax);
                // Bottom: below y0 across full width
                SetRect(_bottomScrim.rectTransform, bounds.xMin, bounds.yMin, bounds.xMax, y0);
                // Left: between y0..y1 left of x0
                SetRect(_leftScrim.rectTransform, bounds.xMin, y0, x0, y1);
                // Right: between y0..y1 right of x1
                SetRect(_rightScrim.rectTransform, x1, y0, bounds.xMax, y1);
            }

            float t = 4.5f;
            Color pulseGlow = Color.Lerp(EgyptianUiTheme.GoldAccent, new Color(1f, 0.94f, 0.55f, 1f), pulse);
            _borderTop.color = pulseGlow;
            _borderBottom.color = pulseGlow;
            _borderLeft.color = pulseGlow;
            _borderRight.color = pulseGlow;

            SetRect(_borderTop.rectTransform, x0 - t, y1, x1 + t, y1 + t);
            SetRect(_borderBottom.rectTransform, x0 - t, y0 - t, x1 + t, y0);
            SetRect(_borderLeft.rectTransform, x0 - t, y0, x0, y1);
            SetRect(_borderRight.rectTransform, x1, y0, x1 + t, y1);
        }

        private Image CreateStrip(string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_layerRect, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void SetRect(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            float w = Mathf.Max(0f, xMax - xMin);
            float h = Mathf.Max(0f, yMax - yMin);
            rt.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
