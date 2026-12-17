using System;
using System.Collections.Generic;
using Game.Presentation.UnityRuntime;
using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Ox-pulled Bronze Age transport cart supporting real 3D cargo for all 5 cargo categories
    /// (Grain sacks, Lumber timber, Copper crates/pots, Livestock inside pen rails, and Soldier escorts).
    /// </summary>
    public sealed class OxCartVehicle : MonoBehaviour, IRoadInteractable
    {
        private readonly List<GameObject> _visualCargoProps = new List<GameObject>();
        private Animator _oxAnimator;
        private CharacterController _cc;
        private Transform _driverSeat;
        private Transform _cargoBedRoot;
        private GameObject _penRailsObj;
        private VisualAssetCatalog _catalog;

        private float _forwardSpeed;
        private float _verticalVelocity;
        private bool _isOccupied;

        public Action OnInteractRequested;
        public float MaxForwardSpeed = 14.0f;
        public float MaxReverseSpeed = 4.8f;
        public float Acceleration = 12.0f;
        public float BrakeDeceleration = 18.0f;
        public float CoastDrag = 4.5f;
        public float SteerRateDeg = 84f;

        public Transform DriverSeat => _driverSeat;
        public Vector3 WorldPosition => transform.position;
        public float InteractRadius => 4.5f;

        public void Initialize(
            CharacterController cc,
            Animator oxAnimator,
            Transform driverSeat,
            Transform cargoBedRoot,
            GameObject penRailsObj,
            VisualAssetCatalog catalog)
        {
            _cc = cc;
            _oxAnimator = oxAnimator;
            _driverSeat = driverSeat;
            _cargoBedRoot = cargoBedRoot;
            _penRailsObj = penRailsObj;
            _catalog = catalog;
            if (_penRailsObj != null) _penRailsObj.SetActive(false);
        }

        public void SetOccupied(bool occupied)
        {
            _isOccupied = occupied;
            if (!occupied)
            {
                _forwardSpeed = 0f;
                UpdateOxAnimation(0f);
            }
        }

        public bool CanInteract(PlayerCharacterController player, TransportMode activeMode) => activeMode == TransportMode.OnFoot;
        public string GetPrompt(PlayerCharacterController player, TransportMode activeMode) => "[E] Ox-Cart (Load / Drive [F])";
        public void Interact() => OnInteractRequested?.Invoke();

        public Vector3[] GetDismountCandidates()
        {
            return new[]
            {
                transform.position - transform.right * 2.4f,
                transform.position + transform.right * 2.45f,
                transform.position - transform.forward * 2.95f,
                transform.position - transform.right * 2.9f + Vector3.up * 0.4f
            };
        }

        public void StepVehicle(float throttleInput, float steerInput, bool brakeHeld)
        {
            if (!_isOccupied || _cc == null) return;

            float dt = UnityEngine.Time.deltaTime;
            if (brakeHeld)
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, BrakeDeceleration * dt);
            }
            else if (Mathf.Abs(throttleInput) > 0.05f)
            {
                float targetMax = throttleInput > 0f ? MaxForwardSpeed : -MaxReverseSpeed;
                float accel = (throttleInput > 0f && _forwardSpeed < 0f) || (throttleInput < 0f && _forwardSpeed > 0f)
                    ? BrakeDeceleration
                    : Acceleration;
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, throttleInput * Mathf.Abs(targetMax), accel * dt);
            }
            else
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, CoastDrag * dt);
            }

            float steerEff = Mathf.Clamp01(Mathf.Abs(_forwardSpeed) / 1.4f);
            if (Mathf.Abs(_forwardSpeed) < 0.15f && Mathf.Abs(steerInput) > 0.1f) steerEff = 0.35f;
            float steerSign = _forwardSpeed < -0.1f ? -1f : 1f;
            transform.Rotate(0f, steerInput * steerSign * SteerRateDeg * steerEff * dt, 0f, Space.World);

            Vector3 horizMove = transform.forward * _forwardSpeed;
            Vector3 probe = transform.position + horizMove * dt + transform.forward * (_forwardSpeed >= 0f ? 2.2f : -1.5f);
            if (NileWorldBuilder.IsDeepWater(probe.x, probe.z))
            {
                _forwardSpeed = 0f;
                horizMove = Vector3.zero;
            }

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += -24f * dt;

            _cc.Move((horizMove + Vector3.up * _verticalVelocity) * dt);

            Vector3 clamped = NileWorldBuilder.ClampCartPosition(transform.position);
            if ((clamped - transform.position).sqrMagnitude > 0.0004f)
            {
                _cc.enabled = false;
                transform.position = clamped;
                _cc.enabled = true;
                _forwardSpeed *= 0.25f;
            }

            AlignPitchToTerrain(dt);
            UpdateOxAnimation(Mathf.Abs(_forwardSpeed));
        }

        public void SyncCargoVisuals(CargoHold cartHold)
        {
            for (int i = 0; i < _visualCargoProps.Count; i++)
            {
                if (_visualCargoProps[i] != null) Destroy(_visualCargoProps[i]);
            }
            _visualCargoProps.Clear();

            if (_cargoBedRoot == null || cartHold == null) return;

            int livestockCount = cartHold.GetQuantity(CargoType.Livestock);
            int soldierCount = cartHold.GetQuantity(CargoType.Soldiers);
            if (_penRailsObj != null) _penRailsObj.SetActive(livestockCount > 0);

            int slot = 0;
            SpawnCargoProps(cartHold.GetQuantity(CargoType.Grain), _catalog?.sack, new Color(0.84f, 0.72f, 0.36f), 0.54f, ref slot);
            SpawnCargoProps(cartHold.GetQuantity(CargoType.Timber), _catalog?.resourceLumber, new Color(0.55f, 0.34f, 0.16f), 0.54f, ref slot);
            SpawnCargoProps(cartHold.GetQuantity(CargoType.Copper), _catalog?.crateWood, new Color(0.72f, 0.42f, 0.20f), 0.54f, ref slot);

            // Render real scaled sheep/calf inside pen rails when transporting livestock
            int shownLivestock = Mathf.Min(livestockCount, 3);
            for (int i = 0; i < shownLivestock; i++)
            {
                GameObject animalPrefab = (i % 2 == 0) ? _catalog?.animalSheep : _catalog?.animalOx;
                float scale = (i % 2 == 0) ? 0.62f : 0.46f;
                Vector3 localPos = new Vector3((i - (shownLivestock - 1) * 0.5f) * 0.48f, 0.16f, -0.15f);
                var go = SpawnPrefabClean(animalPrefab, new Color(0.72f, 0.66f, 0.56f), _cargoBedRoot, localPos, Quaternion.identity, scale);
                _visualCargoProps.Add(go);
            }

            // Render armed soldier passengers seated cleanly along cart sides facing forward
            int shownSoldiers = Mathf.Min(soldierCount, 4);
            for (int i = 0; i < shownSoldiers; i++)
            {
                float sideX = (i % 2 == 0) ? -0.52f : 0.52f;
                float zOff = 0.22f - (i / 2) * 0.68f;
                var soldier = SpawnEquippedSoldier(_catalog, _cargoBedRoot, new Vector3(sideX, 0.12f, zOff), Quaternion.identity, 0.68f);
                _visualCargoProps.Add(soldier);
            }
        }

        private void SpawnCargoProps(int count, GameObject prefab, Color fallbackColor, float scale, ref int slot)
        {
            int visualCount = Mathf.Min(count, 4);
            for (int i = 0; i < visualCount && slot < 9; i++)
            {
                int row = slot / 3;
                int col = slot % 3;
                Vector3 localPos = new Vector3((col - 1) * 0.40f, 0.16f + (row / 2) * 0.32f, (row % 2 == 0 ? 0.22f : -0.22f));
                _visualCargoProps.Add(SpawnPrefabClean(prefab, fallbackColor, _cargoBedRoot, localPos, Quaternion.identity, scale));
                slot++;
            }
        }

        internal static GameObject SpawnEquippedSoldier(VisualAssetCatalog catalog, Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            var soldier = SpawnPrefabClean(catalog?.citizenMaleWorker, new Color(0.78f, 0.68f, 0.50f), parent, localPos, localRot, scale);
            if (catalog != null && catalog.shield != null)
            {
                SpawnPrefabClean(catalog.shield, new Color(0.65f, 0.52f, 0.25f), soldier.transform, new Vector3(-0.34f, 0.92f, 0.20f), Quaternion.Euler(0f, 90f, 0f), 0.55f);
            }
            if (catalog != null && catalog.sword != null)
            {
                SpawnPrefabClean(catalog.sword, new Color(0.72f, 0.55f, 0.26f), soldier.transform, new Vector3(0.32f, 0.96f, 0.18f), Quaternion.Euler(20f, 0f, -15f), 0.55f);
            }
            return soldier;
        }

        internal static GameObject SpawnPrefabClean(GameObject prefab, Color fallbackColor, Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(parent, false);
                Destroy(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial.color = fallbackColor;
            }
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private void AlignPitchToTerrain(float dt)
        {
            float hFront = NileWorldBuilder.SampleGroundHeight(transform.position.x + transform.forward.x * 1.6f, transform.position.z + transform.forward.z * 1.6f);
            float hBack = NileWorldBuilder.SampleGroundHeight(transform.position.x - transform.forward.x * 1.6f, transform.position.z - transform.forward.z * 1.6f);
            float slopeAngle = Mathf.Clamp(-Mathf.Atan2(hFront - hBack, 3.2f) * Mathf.Rad2Deg, -14f, 14f);
            float yaw = transform.eulerAngles.y;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(slopeAngle, yaw, 0f), 1f - Mathf.Exp(-10f * dt));
        }

        private void UpdateOxAnimation(float speed)
        {
            if (_oxAnimator != null) _oxAnimator.SetBool("IsMoving", speed > 0.25f);
        }
    }
}
