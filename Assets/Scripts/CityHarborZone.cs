using System;
using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Forgiving physics trigger volume and glowing buoy perimeter for each Egyptian city harbor.
    /// Avoids stripped SphereCollider primitives by using Cube/Cylinder visual markers.
    /// </summary>
    public sealed class CityHarborZone : MonoBehaviour
    {
        [SerializeField] private Vector3 _zoneSize = new Vector3(
            HarborZoneMath.DefaultHalfExtentX * 2f,
            10f,
            HarborZoneMath.DefaultHalfExtentZ * 2f);
        [SerializeField] private float _approachRadius = HarborZoneMath.DefaultApproachRadius;

        private BoxCollider _triggerBox;
        private NileBoatVehicle _trackedBoat;
        private Collider _boatCollider;
        private Material _ringMat;
        private Material _buoyMat;
        private bool _approachNotified;

        public CityId City { get; private set; }
        public bool IsBoatInsideZone { get; private set; }
        public bool IsBoatApproaching { get; private set; }

        public event Action<CityId> OnBoatApproaching;
        public event Action<CityId> OnBoatEntered;

        public void Initialize(CityId city, NileBoatVehicle boat, Material templateMat = null)
        {
            City = city;
            _trackedBoat = boat;
            _boatCollider = boat != null ? boat.GetComponent<Collider>() : null;

            _triggerBox = gameObject.GetComponent<BoxCollider>();
            if (_triggerBox == null)
            {
                _triggerBox = gameObject.AddComponent<BoxCollider>();
            }
            _triggerBox.isTrigger = true;
            _triggerBox.center = new Vector3(0f, 1.8f, 0f);
            _triggerBox.size = _zoneSize;

            BuildVisualMarkers(templateMat);
            ResetZone();
        }

        public void ResetZone()
        {
            IsBoatInsideZone = false;
            IsBoatApproaching = false;
            _approachNotified = false;
            UpdateVisualColor(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsTrackedBoat(other)) SetInside(true);
        }

        private void OnTriggerStay(Collider other)
        {
            if (IsTrackedBoat(other)) SetInside(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsTrackedBoat(other)) SetInside(false);
        }

        private void Update()
        {
            if (_trackedBoat == null) return;
            Vector3 p = _trackedBoat.transform.position;
            Vector3 c = transform.position;
            float hx = _zoneSize.x * 0.5f;
            float hz = _zoneSize.z * 0.5f;

            bool boundsHit = _triggerBox != null && _boatCollider != null && HorizontalOverlap(_triggerBox.bounds, _boatCollider.bounds);
            bool inside = boundsHit || HarborZoneMath.IsInsideHarborZone(p.x, p.z, c.x, c.z, hx, hz);

            if (inside)
            {
                IsBoatApproaching = false;
                _approachNotified = false;
                SetInside(true);
                return;
            }

            if (IsBoatInsideZone) SetInside(false);

            bool approaching = HarborZoneMath.IsApproachingHarborZone(p.x, p.z, c.x, c.z, _approachRadius, hx, hz);
            IsBoatApproaching = approaching;
            if (approaching && !_approachNotified)
            {
                _approachNotified = true;
                OnBoatApproaching?.Invoke(City);
            }
            else if (!approaching)
            {
                _approachNotified = false;
            }
        }

        private void SetInside(bool inside)
        {
            bool newlyEntered = inside && !IsBoatInsideZone;
            IsBoatInsideZone = inside;
            UpdateVisualColor(inside);
            if (newlyEntered)
            {
                OnBoatEntered?.Invoke(City);
            }
        }

        private bool IsTrackedBoat(Collider other)
        {
            if (other == null) return false;
            if (_boatCollider != null && other == _boatCollider) return true;
            return other.GetComponentInParent<NileBoatVehicle>() != null;
        }

        private static bool HorizontalOverlap(Bounds a, Bounds b)
        {
            return a.min.x <= b.max.x && a.max.x >= b.min.x &&
                   a.min.z <= b.max.z && a.max.z >= b.min.z;
        }

        private void BuildVisualMarkers(Material templateMat)
        {
            Shader shader = Shader.Find("Custom/MobileCivilizationLit")
                            ?? Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Sprites/Default");

            _ringMat = shader != null ? new Material(shader) : new Material(templateMat);
            _buoyMat = shader != null ? new Material(shader) : new Material(templateMat);
            SetMatColor(_buoyMat, new Color(0.86f, 0.68f, 0.24f));

            float hx = _zoneSize.x * 0.5f;
            float hz = _zoneSize.z * 0.5f;
            float y = 0.20f;

            CreateBar("NorthBar", new Vector3(0f, y, hz), new Vector3(_zoneSize.x, 0.16f, 0.55f), _ringMat);
            CreateBar("SouthBar", new Vector3(0f, y, -hz), new Vector3(_zoneSize.x, 0.16f, 0.55f), _ringMat);
            CreateBar("WestBar", new Vector3(-hx, y, 0f), new Vector3(0.55f, 0.16f, _zoneSize.z), _ringMat);
            CreateBar("EastBar", new Vector3(hx, y, 0f), new Vector3(0.55f, 0.16f, _zoneSize.z), _ringMat);

            Vector3[] corners =
            {
                new Vector3(-hx + 0.8f, 0.4f, -hz + 0.8f),
                new Vector3(hx - 0.8f, 0.4f, -hz + 0.8f),
                new Vector3(-hx + 0.8f, 0.4f, hz - 0.8f),
                new Vector3(hx - 0.8f, 0.4f, hz - 0.8f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                var buoy = GameObject.CreatePrimitive(PrimitiveType.Cube);
                buoy.name = $"{City}Buoy_{i}";
                buoy.transform.SetParent(transform, false);
                buoy.transform.localPosition = corners[i];
                buoy.transform.localScale = new Vector3(0.70f, 1.85f, 0.70f);
                var bc = buoy.GetComponent<Collider>();
                if (bc != null) Destroy(bc);
                buoy.GetComponent<Renderer>().sharedMaterial = _buoyMat;

                var beaconCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beaconCube.name = $"{City}BuoyLight_{i}";
                beaconCube.transform.SetParent(buoy.transform, false);
                beaconCube.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                beaconCube.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                beaconCube.transform.localScale = new Vector3(0.95f, 0.55f, 0.95f);
                var oc = beaconCube.GetComponent<Collider>();
                if (oc != null) Destroy(oc);
                beaconCube.GetComponent<Renderer>().sharedMaterial = _ringMat;
            }
        }

        private void CreateBar(string barName, Vector3 localPos, Vector3 scale, Material mat)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = barName;
            bar.transform.SetParent(transform, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = scale;
            var col = bar.GetComponent<Collider>();
            if (col != null) Destroy(col);
            bar.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void UpdateVisualColor(bool inside)
        {
            SetMatColor(_ringMat, inside ? new Color(0.22f, 0.92f, 0.45f) : new Color(0.98f, 0.76f, 0.16f));
        }

        private static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }
    }
}
