using System;
using System.Collections.Generic;
using Game.Presentation.UnityRuntime;
using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Nile cargo felucca controller supporting navigation between all 4 cities (Edfu, Thebes, Abydos, Memphis),
    /// forgiving harbor docking detection, and visible deck cargo/livestock/soldier formation.
    /// </summary>
    public sealed class NileBoatVehicle : MonoBehaviour, IRoadInteractable
    {
        private readonly List<GameObject> _visualCargoProps = new List<GameObject>();
        private readonly Dictionary<CityId, CityHarborZone> _harborZones = new Dictionary<CityId, CityHarborZone>();

        private Transform _captainSeat;
        private Transform _cargoDeckRoot;
        private GameObject _deckPenRails;
        private VisualAssetCatalog _catalog;

        private float _forwardSpeed;
        private float _angularVelDeg;
        private bool _isOccupied;
        private float _bobTime;

        public Action OnBoardRequested;
        public float MaxForwardSpeed = 16.5f;
        public float MaxReverseSpeed = 4.5f;
        public float SailAcceleration = 8.2f;
        public float RudderAcceleration = 85f;
        public float WaterDrag = 1.6f;

        public Transform CaptainSeat => _captainSeat;
        public Vector3 WorldPosition => transform.position;
        public float InteractRadius => 6.8f;

        public void Initialize(
            Transform captainSeat,
            Transform cargoDeckRoot,
            GameObject deckPenRails,
            VisualAssetCatalog catalog)
        {
            _captainSeat = captainSeat;
            _cargoDeckRoot = cargoDeckRoot;
            _deckPenRails = deckPenRails;
            _catalog = catalog;
            if (_deckPenRails != null) _deckPenRails.SetActive(false);
        }

        public void RegisterHarborZone(CityId city, CityHarborZone zone)
        {
            if (zone != null) _harborZones[city] = zone;
        }

        public void SetOccupied(bool occupied)
        {
            _isOccupied = occupied;
            if (!occupied)
            {
                _forwardSpeed = 0f;
                _angularVelDeg = 0f;
            }
        }

        public bool CanInteract(PlayerCharacterController player, TransportMode activeMode) => activeMode == TransportMode.OnFoot;
        public string GetPrompt(PlayerCharacterController player, TransportMode activeMode) => "[E] Board Nile Cargo Boat";
        public void Interact() => OnBoardRequested?.Invoke();

        public bool TryGetDockedCity(out CityId dockedCity)
        {
            foreach (var meta in KingdomCatalog.AllCities)
            {
                if (_harborZones.TryGetValue(meta.Id, out var zone) && zone != null && zone.IsBoatInsideZone)
                {
                    dockedCity = meta.Id;
                    return true;
                }
                if (HarborZoneMath.IsInsideHarborZone(transform.position.x, transform.position.z, meta.HarborCenterX, meta.HarborCenterZ))
                {
                    dockedCity = meta.Id;
                    return true;
                }
            }
            dockedCity = CityId.Thebes;
            return false;
        }

        public bool TryGetApproachingCity(out CityId approachingCity)
        {
            foreach (var meta in KingdomCatalog.AllCities)
            {
                if (_harborZones.TryGetValue(meta.Id, out var zone) && zone != null && zone.IsBoatApproaching)
                {
                    approachingCity = meta.Id;
                    return true;
                }
            }
            approachingCity = CityId.Thebes;
            return false;
        }

        public Vector3[] GetDockDismountCandidates()
        {
            CityId city = TryGetDockedCity(out CityId exact) ? exact : KingdomCatalog.GetNearestCityByZ(transform.position.z);
            float pierZ = KingdomCatalog.GetCity(city).HarborCenterZ;
            return new[]
            {
                new Vector3(39.0f, 1.68f, pierZ),
                new Vector3(38.5f, 1.68f, pierZ + 1.8f),
                new Vector3(38.5f, 1.68f, pierZ - 1.8f),
                new Vector3(34.5f, 1.68f, pierZ)
            };
        }

        public void StepBoat(float throttleInput, float steerInput, bool brakeHeld)
        {
            float dt = UnityEngine.Time.deltaTime;
            _bobTime += dt;

            if (_isOccupied)
            {
                if (brakeHeld) _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, 11f * dt);
                else if (Mathf.Abs(throttleInput) > 0.05f)
                {
                    float target = throttleInput > 0f ? throttleInput * MaxForwardSpeed : throttleInput * MaxReverseSpeed;
                    _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, target, SailAcceleration * dt);
                }
                else _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, WaterDrag * dt);

                float rudderAuth = 0.45f + 0.55f * Mathf.Clamp01(Mathf.Abs(_forwardSpeed) / 4f);
                float targetAngVel = steerInput * RudderAcceleration * 0.65f * rudderAuth;
                _angularVelDeg = Mathf.Lerp(_angularVelDeg, targetAngVel, 1f - Mathf.Exp(-4.5f * dt));
                transform.Rotate(0f, _angularVelDeg * dt, 0f, Space.World);
            }
            else
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, WaterDrag * 2f * dt);
            }

            Vector3 pos = transform.position + transform.forward * (_forwardSpeed * dt);
            Vector3 clamped = NileWorldBuilder.ClampBoatToChannel(pos);
            if ((clamped - pos).sqrMagnitude > 0.001f) _forwardSpeed *= 0.35f;

            float bobY = NileWorldBuilder.WaterSurfaceY + Mathf.Sin(_bobTime * 1.9f) * 0.08f;
            float roll = -_angularVelDeg * 0.08f + Mathf.Cos(_bobTime * 1.4f) * 1.3f;
            float pitch = -_forwardSpeed * 0.22f + Mathf.Sin(_bobTime * 1.7f) * 0.8f;

            transform.position = new Vector3(clamped.x, bobY, clamped.z);
            transform.rotation = Quaternion.Euler(pitch, transform.eulerAngles.y, roll);
        }

        public void SyncCargoVisuals(CargoHold boatHold)
        {
            for (int i = 0; i < _visualCargoProps.Count; i++)
            {
                if (_visualCargoProps[i] != null) Destroy(_visualCargoProps[i]);
            }
            _visualCargoProps.Clear();

            if (_cargoDeckRoot == null || boatHold == null) return;

            int livestockCount = boatHold.GetQuantity(CargoType.Livestock);
            int soldierCount = boatHold.GetQuantity(CargoType.Soldiers);
            if (_deckPenRails != null) _deckPenRails.SetActive(livestockCount > 0);

            int slot = 0;
            SpawnDeckCargo(boatHold.GetQuantity(CargoType.Grain), _catalog?.sack, new Color(0.84f, 0.72f, 0.36f), 0.70f, ref slot);
            SpawnDeckCargo(boatHold.GetQuantity(CargoType.Timber), _catalog?.resourceLumber, new Color(0.55f, 0.34f, 0.16f), 0.70f, ref slot);
            SpawnDeckCargo(boatHold.GetQuantity(CargoType.Copper), _catalog?.crateWood, new Color(0.72f, 0.42f, 0.20f), 0.70f, ref slot);

            // Visible livestock standing inside enclosed forward pen on the boat deck
            int shownAnimals = Mathf.Min(livestockCount, 4);
            for (int i = 0; i < shownAnimals; i++)
            {
                GameObject animalPrefab = (i % 2 == 0) ? _catalog?.animalSheep : _catalog?.animalOx;
                float scale = (i % 2 == 0) ? 0.68f : 0.52f;
                Vector3 localPos = new Vector3((i % 2 == 0 ? -0.45f : 0.45f), 0.12f, 1.35f + (i / 2) * 0.85f);
                _visualCargoProps.Add(OxCartVehicle.SpawnPrefabClean(animalPrefab, new Color(0.74f, 0.68f, 0.56f), _cargoDeckRoot, localPos, Quaternion.identity, scale));
            }

            // Visible Nile soldiers standing in clean two-column formation on deck facing forward
            int shownSoldiers = Mathf.Min(soldierCount, 6);
            for (int i = 0; i < shownSoldiers; i++)
            {
                float x = (i % 2 == 0) ? -0.68f : 0.68f;
                float z = -0.35f + (i / 2) * 0.85f;
                _visualCargoProps.Add(OxCartVehicle.SpawnEquippedSoldier(_catalog, _cargoDeckRoot, new Vector3(x, 0.08f, z), Quaternion.identity, 0.82f));
            }
        }

        private void SpawnDeckCargo(int count, GameObject prefab, Color fallbackColor, float scale, ref int slot)
        {
            int visualCount = Mathf.Min(count, 6);
            for (int i = 0; i < visualCount && slot < 12; i++)
            {
                int row = slot / 3;
                int col = slot % 3;
                Vector3 localPos = new Vector3((col - 1) * 0.62f, 0.18f + (row / 3) * 0.40f, -0.55f + (row % 3) * 0.78f);
                _visualCargoProps.Add(OxCartVehicle.SpawnPrefabClean(prefab, fallbackColor, _cargoDeckRoot, localPos, Quaternion.identity, scale));
                slot++;
            }
        }
    }
}
