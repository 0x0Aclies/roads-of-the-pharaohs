using Game.Presentation.UnityRuntime;
using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Reusable World Guidance system built exclusively with PrimitiveType.Cube primitives
    /// (safe against Android IL2CPP stripping) displaying a single dominant world target:
    /// floating golden arrow, pulsing ground arrival ring, distant beacon beam, and pooled route chevrons.
    /// </summary>
    public sealed class WorldGuidanceIndicator : MonoBehaviour
    {
        private const int RingSegments = 12;
        private const int ChevronCount = 5;

        private Transform _markerRoot;
        private Transform _arrowRoot;
        private Transform _beamTransform;
        private Transform _ringRoot;
        private Renderer[] _ringRenderers;
        private Renderer[] _arrowRenderers;
        private Renderer _beamRenderer;

        private Transform[] _chevrons;
        private Renderer[] _chevronRenderers;

        private Material _goldMat;
        private Material _emeraldMat;
        private Material _beamMat;
        private Material _chevronMat;

        private bool _built;

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _goldMat = CreateAccentMaterial(new Color(0.96f, 0.78f, 0.24f, 1f), new Color(0.65f, 0.45f, 0.08f, 1f));
            _emeraldMat = CreateAccentMaterial(new Color(0.32f, 0.88f, 0.44f, 1f), new Color(0.10f, 0.48f, 0.20f, 1f));
            _beamMat = CreateAccentMaterial(new Color(0.95f, 0.76f, 0.26f, 1f), new Color(0.42f, 0.30f, 0.05f, 1f));
            _chevronMat = CreateAccentMaterial(new Color(0.98f, 0.84f, 0.34f, 1f), new Color(0.45f, 0.33f, 0.08f, 1f));

            _markerRoot = new GameObject("GuideMarkerRoot").transform;
            _markerRoot.SetParent(transform, false);

            // Floating downward arrow (shaft + two angled arrowhead blades + cap)
            _arrowRoot = new GameObject("FloatingArrow").transform;
            _arrowRoot.SetParent(_markerRoot, false);
            _arrowRenderers = new Renderer[4];
            _arrowRenderers[0] = CreateCubePart(_arrowRoot, "ArrowShaft", new Vector3(0f, 0.75f, 0f), new Vector3(0.42f, 1.35f, 0.42f), Vector3.zero, _goldMat);
            _arrowRenderers[1] = CreateCubePart(_arrowRoot, "ArrowWingL", new Vector3(-0.34f, 0.14f, 0f), new Vector3(0.32f, 0.92f, 0.38f), new Vector3(0f, 0f, 40f), _goldMat);
            _arrowRenderers[2] = CreateCubePart(_arrowRoot, "ArrowWingR", new Vector3(0.34f, 0.14f, 0f), new Vector3(0.32f, 0.92f, 0.38f), new Vector3(0f, 0f, -40f), _goldMat);
            _arrowRenderers[3] = CreateCubePart(_arrowRoot, "ArrowTip", new Vector3(0f, -0.26f, 0f), new Vector3(0.40f, 0.42f, 0.40f), new Vector3(0f, 45f, 0f), _goldMat);

            // Distant tall vertical beam (shrinks cleanly as player closes within 10m)
            var beamObj = CreateCubePart(_markerRoot, "DistantBeam", new Vector3(0f, 9f, 0f), new Vector3(0.28f, 18f, 0.28f), new Vector3(0f, 45f, 0f), _beamMat);
            _beamTransform = beamObj.transform;
            _beamRenderer = beamObj;

            // Ground ring (12 cube segments, no sphere/cylinder)
            _ringRoot = new GameObject("GroundRing").transform;
            _ringRoot.SetParent(_markerRoot, false);
            _ringRenderers = new Renderer[RingSegments];
            for (int i = 0; i < RingSegments; i++)
            {
                float angleRad = (i / (float)RingSegments) * Mathf.PI * 2f;
                float radius = 2.0f;
                Vector3 pos = new Vector3(Mathf.Sin(angleRad) * radius, 0.14f, Mathf.Cos(angleRad) * radius);
                Vector3 rot = new Vector3(0f, angleRad * Mathf.Rad2Deg, 0f);
                _ringRenderers[i] = CreateCubePart(_ringRoot, $"RingSeg_{i}", pos, new Vector3(0.76f, 0.14f, 0.22f), rot, _goldMat);
            }

            // Pooled route breadcrumb chevrons
            _chevrons = new Transform[ChevronCount];
            _chevronRenderers = new Renderer[ChevronCount * 2];
            for (int i = 0; i < ChevronCount; i++)
            {
                var chev = new GameObject($"RouteChevron_{i}").transform;
                chev.SetParent(transform, false);
                _chevronRenderers[i * 2] = CreateCubePart(chev, "ArmL", new Vector3(-0.26f, 0f, -0.14f), new Vector3(0.18f, 0.10f, 0.72f), new Vector3(0f, 34f, 0f), _chevronMat);
                _chevronRenderers[i * 2 + 1] = CreateCubePart(chev, "ArmR", new Vector3(0.26f, 0f, -0.14f), new Vector3(0.18f, 0.10f, 0.72f), new Vector3(0f, -34f, 0f), _chevronMat);
                _chevrons[i] = chev;
                chev.gameObject.SetActive(false);
            }
        }

        public void HideAll()
        {
            if (!_built) return;
            if (_markerRoot != null) _markerRoot.gameObject.SetActive(false);
            if (_chevrons != null)
            {
                for (int i = 0; i < _chevrons.Length; i++)
                {
                    if (_chevrons[i] != null) _chevrons[i].gameObject.SetActive(false);
                }
            }
        }

        public void UpdateIndicator(
            bool visible,
            GuideTargetKind targetKind,
            Vector3 targetWorldPos,
            Vector3 playerWorldPos,
            float arrivalRadius = 4.6f)
        {
            if (!visible || targetKind == GuideTargetKind.None || targetKind == GuideTargetKind.UiControl)
            {
                HideAll();
                return;
            }

            EnsureBuilt();
            if (!_markerRoot.gameObject.activeSelf) _markerRoot.gameObject.SetActive(true);

            _markerRoot.position = targetWorldPos;

            Vector3 flatDelta = targetWorldPos - playerWorldPos;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;
            bool arrived = dist <= arrivalRadius;

            float t = UnityEngine.Time.time;
            float arrowHeight = targetKind switch
            {
                GuideTargetKind.NileBoat => 5.4f,
                GuideTargetKind.OxCart => 4.2f,
                GuideTargetKind.NpcMerchant => 3.7f,
                _ => 4.3f
            };

            _arrowRoot.localPosition = new Vector3(0f, arrowHeight + Mathf.Sin(t * 3.1f) * 0.35f, 0f);
            _arrowRoot.localRotation = Quaternion.Euler(0f, t * 72f, 0f);

            float ringScale = targetKind switch
            {
                GuideTargetKind.NileBoat => 1.9f,
                GuideTargetKind.DeliveryZone => 1.75f,
                GuideTargetKind.Location => 1.55f,
                GuideTargetKind.OxCart => 1.35f,
                _ => 0.95f
            };
            float pulse = 1f + Mathf.Sin(t * 4.5f) * 0.08f;
            _ringRoot.localScale = new Vector3(ringScale * pulse, 1f, ringScale * pulse);
            _ringRoot.localRotation = Quaternion.Euler(0f, -t * 28f, 0f);

            Material activeMat = arrived ? _emeraldMat : _goldMat;
            for (int i = 0; i < _arrowRenderers.Length; i++)
            {
                if (_arrowRenderers[i] != null && _arrowRenderers[i].sharedMaterial != activeMat)
                    _arrowRenderers[i].sharedMaterial = activeMat;
            }
            for (int i = 0; i < _ringRenderers.Length; i++)
            {
                if (_ringRenderers[i] != null && _ringRenderers[i].sharedMaterial != activeMat)
                    _ringRenderers[i].sharedMaterial = activeMat;
            }

            // Shrink distant beam smoothly inside 10m so it stays unobtrusive up close
            float beamFactor = Mathf.Clamp01((dist - 5.5f) / 10f);
            bool showBeam = beamFactor > 0.05f;
            _beamTransform.gameObject.SetActive(showBeam);
            if (showBeam)
            {
                float h = Mathf.Lerp(4f, 18f, beamFactor);
                _beamTransform.localPosition = new Vector3(0f, h * 0.5f + 0.5f, 0f);
                _beamTransform.localScale = new Vector3(0.28f, h, 0.28f);
                _beamTransform.localRotation = Quaternion.Euler(0f, t * 25f, 0f);
            }

            // Pooled route chevrons between player and target when separated (>11m)
            bool showRoute = dist > 11f;
            Vector3 dir = dist > 0.01f ? (flatDelta / dist) : Vector3.forward;
            Quaternion routeRot = Quaternion.LookRotation(dir, Vector3.up);
            float groundY = Mathf.Max(playerWorldPos.y, targetWorldPos.y) + 0.28f;

            for (int i = 0; i < _chevrons.Length; i++)
            {
                var chev = _chevrons[i];
                if (!showRoute)
                {
                    if (chev.gameObject.activeSelf) chev.gameObject.SetActive(false);
                    continue;
                }

                float frac = Mathf.Lerp(0.16f, 0.78f, i / (float)(_chevrons.Length - 1));
                float maxRange = Mathf.Min(dist - 4.0f, 34f * frac + 4.5f);
                if (maxRange <= 3.5f || maxRange >= dist - 2.5f)
                {
                    if (chev.gameObject.activeSelf) chev.gameObject.SetActive(false);
                    continue;
                }

                Vector3 pos = playerWorldPos + dir * maxRange;
                pos.y = groundY + Mathf.Sin(t * 5.0f - i * 0.75f) * 0.08f;
                chev.position = pos;
                chev.rotation = routeRot;
                float bobScale = 0.85f + 0.20f * Mathf.Clamp01(Mathf.Sin(t * 5.0f - i * 0.75f));
                chev.localScale = Vector3.one * bobScale;
                if (!chev.gameObject.activeSelf) chev.gameObject.SetActive(true);
            }
        }

        private static Renderer CreateCubePart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return r;
        }

        private static Material CreateAccentMaterial(Color baseColor, Color emissionColor)
        {
            Shader shader = Shader.Find("Custom/MobileCivilizationLit")
                            ?? Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Sprites/Default")
                            ?? Shader.Find("Standard");

            Material templateMat = VisualAssetCatalog.Instance != null
                ? (VisualAssetCatalog.Instance.goldLapisMaterial ?? VisualAssetCatalog.Instance.sandstoneMaterial)
                : null;

            Material mat = shader != null
                ? new Material(shader)
                : (templateMat != null ? new Material(templateMat) : null);

            if (mat == null) return null;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            mat.color = baseColor;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            return mat;
        }
    }
}
