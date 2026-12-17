using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Top-level scene bootstrap and coordinator for Roads of the Pharaohs (CSC-317).
    /// Connects player movement, vehicles, 4 city harbors, mission progression, cargo visuals, audio, and HUD.
    /// </summary>
    public sealed class RoadsOfThePharaohsGame : MonoBehaviour
    {
        public PharaohRoadSession Session { get; private set; }
        public TransportMode ActiveMode { get; private set; } = TransportMode.OnFoot;
        public GameHudController Hud => _hud;
        public bool IsAudioMuted => _audio != null && _audio.IsMuted;

        private PlayerInputHandler _input;
        private ThirdPersonOrbitCamera _camCtrl;
        private NileWorldArtifacts _world;
        private GameHudController _hud;
        private PharaohAudioManager _audio;
        private int _framesRendered;

        public void ToggleAudioMute() => _audio?.ToggleMute();
        public void PlayUiClick() => _audio?.PlayUiClick();

        private void Start()
        {
            Session = new PharaohRoadSession();
            _input = gameObject.AddComponent<PlayerInputHandler>();

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var cGo = new GameObject("Main Camera") { tag = "MainCamera" };
                mainCam = cGo.AddComponent<Camera>();
                cGo.AddComponent<AudioListener>();
            }
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.66f, 0.82f, 0.94f, 1f);
            mainCam.nearClipPlane = 0.25f;
            mainCam.farClipPlane = 800f;
            mainCam.fieldOfView = 58f;

            _camCtrl = gameObject.AddComponent<ThirdPersonOrbitCamera>();
            _world = NileWorldBuilder.BuildWorld(transform, _camCtrl);
            _camCtrl.Configure(mainCam, _world.Player.transform, 42f);

            for (int i = 0; i < _world.Stations.Count; i++)
            {
                _world.Stations[i].OnInteract = (city, kind) => _hud.OpenStationModal(city, kind);
            }

            _world.Cart.OnInteractRequested = () =>
            {
                if (Session.Satchel.TotalItemCount > 0) _hud.OpenStationModal(GetCurrentCity(), StationKind.HarborTransfer);
                else EnterCart();
            };
            _world.Boat.OnBoardRequested = EnterBoat;

            foreach (var kv in _world.HarborZones)
            {
                kv.Value.OnBoatApproaching += city =>
                {
                    if (ActiveMode == TransportMode.SailingBoat)
                    {
                        _hud?.ShowToast($"Approaching {KingdomCatalog.GetCity(city).DisplayName} Harbor — steer into the glowing zone!", 3.6f);
                    }
                };
                kv.Value.OnBoatEntered += HandleHarborEntered;
            }

            _hud = gameObject.AddComponent<GameHudController>();
            _hud.Initialize(this, _input);

            _audio = gameObject.AddComponent<PharaohAudioManager>();
            _audio.Initialize();

            SyncAllCargoVisuals();
            _hud.ShowToast("Welcome to Thebes! Check the Mission Board or load Grain for Abydos.", 4.5f);
        }

        private void Update()
        {
            if (_hud == null || _world == null) return;

            _framesRendered++;
            if (_framesRendered == 5)
            {
                Debug.Log($"[RoadsOfThePharaohs] Frame 5 rendered | Treasury={Session.MoneyDeben}d | City={GetCurrentCity()}");
            }

            if (_input.PausePressed)
            {
                if (_hud.IsModalOpen) _hud.CloseModal();
                else _hud.TogglePauseModal();
            }

            if (!_hud.IsModalOpen)
            {
                _camCtrl.AddLookInput(_input.LookDelta);
            }

            if (Session.TickMissionTimer(UnityEngine.Time.deltaTime))
            {
                _hud.ShowToast($"Time expired for '{Session.ActiveMissionDef?.Title}'! Retry at any Mission Board.", 4.5f);
            }

            Transform trackedTf = ActiveMode == TransportMode.DrivingCart
                ? _world.Cart.transform
                : (ActiveMode == TransportMode.SailingBoat ? _world.Boat.transform : _world.Player.transform);
            Vector3 posBefore = trackedTf.position;

            switch (ActiveMode)
            {
                case TransportMode.OnFoot:
                    _world.Player.StepOnFoot(_input.MoveAxis, _input.RunHeld);
                    _world.Player.RefreshNearestInteractable(ActiveMode);

                    if (!_hud.IsModalOpen)
                    {
                        if (_input.InteractPressed && _world.Player.NearestInteractable != null)
                        {
                            _world.Player.NearestInteractable.Interact();
                        }
                        else if (_input.VehicleTogglePressed)
                        {
                            TryQuickBoardNearestVehicle();
                        }
                    }
                    _world.Boat.StepBoat(0f, 0f, false);
                    break;

                case TransportMode.DrivingCart:
                    _world.Cart.StepVehicle(_input.MoveAxis.y, _input.MoveAxis.x, _input.BrakeHeld);
                    if (!_hud.IsModalOpen && (_input.InteractPressed || _input.VehicleTogglePressed))
                    {
                        ExitCart();
                    }
                    _world.Boat.StepBoat(0f, 0f, false);
                    break;

                case TransportMode.SailingBoat:
                    _world.Boat.StepBoat(_input.MoveAxis.y, _input.MoveAxis.x, _input.BrakeHeld);
                    if (!_hud.IsModalOpen && (_input.InteractPressed || _input.VehicleTogglePressed))
                    {
                        ExitBoat();
                    }
                    break;
            }

            float dtSafe = Mathf.Max(0.0001f, UnityEngine.Time.deltaTime);
            float moveSpeed = Vector3.Distance(posBefore, trackedTf.position) / dtSafe;
            _audio?.UpdateMovementAndAmbience(trackedTf.position, ActiveMode, moveSpeed, _input.RunHeld);

            UpdateObjectiveBeacon();

            CityId currentCity = GetCurrentCity();
            _hud.RefreshHud(Session, currentCity, ActiveMode, GetContextPrompt(), GetDistanceHint());
        }

        public CityId GetCurrentCity()
        {
            Transform tf = ActiveMode == TransportMode.DrivingCart
                ? _world.Cart.transform
                : (ActiveMode == TransportMode.SailingBoat ? _world.Boat.transform : _world.Player.transform);
            return KingdomCatalog.GetNearestCityByZ(tf.position.z);
        }

        public void EnterCart()
        {
            if (ActiveMode == TransportMode.DrivingCart) return;
            if (ActiveMode == TransportMode.SailingBoat) ExitBoat();
            if (ActiveMode != TransportMode.OnFoot) return;

            ActiveMode = TransportMode.DrivingCart;
            _world.Player.MountToSeat(_world.Cart.DriverSeat, transform);
            _world.Cart.SetOccupied(true);
            _camCtrl.SetTarget(_world.Cart.transform, TransportMode.DrivingCart);
            _audio?.PlayUiClick();
            _hud.ShowToast("Driving Ox-Cart. Follow the King's Road or drive east to a Nile Pier.");
        }

        public void ExitCart()
        {
            if (ActiveMode != TransportMode.DrivingCart) return;
            ActiveMode = TransportMode.OnFoot;
            _world.Cart.SetOccupied(false);
            _world.Player.DismountSafely(_world.Cart.GetDismountCandidates(), _world.Cart.transform.eulerAngles.y);
            _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            _audio?.PlayUiClick();
        }

        public void EnterBoat()
        {
            if (ActiveMode == TransportMode.SailingBoat) return;
            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            if (ActiveMode != TransportMode.OnFoot) return;

            bool nearDock = _world.Boat.TryGetDockedCity(out _) ||
                            Vector3.Distance(_world.Player.transform.position, _world.Boat.transform.position) <= 8.5f;
            if (!nearDock)
            {
                _hud.ShowToast("Walk onto a city wooden pier near the Nile Boat to board.");
                return;
            }

            ActiveMode = TransportMode.SailingBoat;
            _world.Player.MountToSeat(_world.Boat.CaptainSeat, transform);
            _world.Boat.SetOccupied(true);
            _camCtrl.SetTarget(_world.Boat.transform, TransportMode.SailingBoat);
            _audio?.PlayUiClick();
            _hud.ShowToast("Sailing the Nile! Follow the buoys to Edfu, Thebes, Abydos, or Memphis.");
        }

        public void ExitBoat()
        {
            if (ActiveMode != TransportMode.SailingBoat) return;
            if (!_world.Boat.TryGetDockedCity(out CityId dockedCity))
            {
                _hud.ShowToast("Steer into any glowing city harbor zone before disembarking!");
                return;
            }

            ActiveMode = TransportMode.OnFoot;
            _world.Boat.SetOccupied(false);
            _world.Player.DismountSafely(_world.Boat.GetDockDismountCandidates(), _world.Boat.transform.eulerAngles.y);
            _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            _audio?.PlayUiClick();
            _hud.ShowToast($"Disembarked at {KingdomCatalog.GetCity(dockedCity).DisplayName} Pier.");
        }

        public void UiAcceptMission(string missionId)
        {
            if (Session.AcceptMission(missionId, out string msg))
            {
                _hud.ShowToast(msg, 3.8f);
            }
            else
            {
                _hud.ShowToast(msg);
            }
        }

        public void UiBuy(CityId city, CargoType type, int qty)
        {
            bool wasCompleted = Session.ActiveMissionState?.Status == MissionStatus.Completed;
            if (Session.TryBuyCommodity(city, type, qty, Session.Satchel, out string err))
            {
                _audio?.PlayCoins();
                if (!wasCompleted && Session.ActiveMissionState?.Status == MissionStatus.Completed)
                {
                    _audio?.PlayMissionComplete();
                    _hud.ShowToast($"Mission Complete: {Session.ActiveMissionDef.Title} (+{Session.ActiveMissionDef.RewardDeben}d)!", 4.5f);
                }
                else
                {
                    _hud.ShowToast($"Purchased {qty} {KingdomCatalog.GetCargoInfo(type).DisplayName}.");
                }
            }
            else
            {
                _hud.ShowToast(err);
            }
        }

        public void UiSellAllAtCity(CityId city)
        {
            int totalRev = 0;
            bool wasCompleted = Session.ActiveMissionState?.Status == MissionStatus.Completed;
            CargoHold[] holds = { Session.Satchel, Session.CartHold, Session.BoatHold };
            CargoType[] marketTypes = { CargoType.Grain, CargoType.Timber, CargoType.Copper };

            for (int h = 0; h < holds.Length; h++)
            {
                for (int t = 0; t < marketTypes.Length; t++)
                {
                    int q = holds[h].GetQuantity(marketTypes[t]);
                    if (q > 0 && Session.TrySellCommodity(city, marketTypes[t], q, holds[h], out int rev, out _))
                    {
                        totalRev += rev;
                    }
                }
            }

            SyncAllCargoVisuals();
            if (totalRev > 0)
            {
                _audio?.PlayCoins();
                if (!wasCompleted && Session.ActiveMissionState?.Status == MissionStatus.Completed)
                {
                    _audio?.PlayMissionComplete();
                    _hud.ShowToast($"Sold for +{totalRev}d & Completed {Session.ActiveMissionDef.Title}!", 4.8f);
                }
                else
                {
                    _hud.ShowToast($"Sold market cargo at {KingdomCatalog.GetCity(city).DisplayName} for +{totalRev} Deben!");
                }
            }
            else
            {
                _hud.ShowToast("No Grain, Timber, or Copper aboard Satchel/Cart/Boat to sell.");
            }
        }

        public void UiCollectSpecial(CargoType type, int qty, CargoHold targetHold)
        {
            if (Session.TryCollectSpecialUnit(type, qty, targetHold, out string err))
            {
                SyncAllCargoVisuals();
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"Boarded {qty} {KingdomCatalog.GetCargoInfo(type).DisplayName}!");
            }
            else
            {
                _hud.ShowToast(err);
            }
        }

        public void UiDeliverToCity(CityId city)
        {
            int delivered = Session.DeliverRelevantCargoAtCity(city, out bool completed, out string note);
            SyncAllCargoVisuals();
            if (delivered > 0) _audio?.PlayCargoTransfer();
            if (completed) _audio?.PlayMissionComplete();
            _hud.ShowToast(note, 4.2f);
        }

        public void UiTransferSatchelToCart()
        {
            int moved = Session.TransferAll(Session.Satchel, Session.CartHold);
            SyncAllCargoVisuals();
            if (moved > 0) _audio?.PlayCargoTransfer();
            _hud.ShowToast(moved > 0 ? $"Loaded {moved} items onto Ox-Cart." : "No space or no satchel items.");
        }

        public void UiTransferCartToBoat()
        {
            int moved = Session.TransferAll(Session.CartHold, Session.BoatHold);
            SyncAllCargoVisuals();
            if (moved > 0) _audio?.PlayCargoTransfer();
            _hud.ShowToast(moved > 0 ? $"Transferred {moved} units onto Nile Boat." : "Ox-Cart empty or boat full.");
        }

        public void UiTransferAllToBoat()
        {
            int m1 = Session.TransferAll(Session.CartHold, Session.BoatHold);
            int m2 = Session.TransferAll(Session.Satchel, Session.BoatHold);
            int total = m1 + m2;
            SyncAllCargoVisuals();
            if (total > 0) _audio?.PlayCargoTransfer();
            _hud.ShowToast(total > 0 ? $"Loaded {total} units onto Nile Boat." : "No cargo available or boat hold full.");
        }

        public void UiTransferBoatToCart()
        {
            int moved = Session.TransferAll(Session.BoatHold, Session.CartHold);
            SyncAllCargoVisuals();
            if (moved > 0) _audio?.PlayCargoTransfer();
            _hud.ShowToast(moved > 0 ? $"Transferred {moved} units onto Ox-Cart." : "Boat empty or Ox-Cart full.");
        }

        public void RestartWorld()
        {
            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            if (ActiveMode == TransportMode.SailingBoat) ExitBoat();

            Session.Reset();

            var pCc = _world.Player.GetComponent<CharacterController>();
            if (pCc != null) pCc.enabled = false;
            _world.Player.transform.position = NileWorldBuilder.PlayerSpawnPos;
            _world.Player.transform.rotation = Quaternion.Euler(0f, 42f, 0f);
            if (pCc != null) pCc.enabled = true;

            var cCc = _world.Cart.GetComponent<CharacterController>();
            if (cCc != null) cCc.enabled = false;
            _world.Cart.transform.position = NileWorldBuilder.CartSpawnPos;
            _world.Cart.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            if (cCc != null) cCc.enabled = true;

            _world.Boat.transform.position = NileWorldBuilder.InitialBoatDockPos;
            _world.Boat.transform.rotation = Quaternion.identity;
            foreach (var kv in _world.HarborZones) kv.Value.ResetZone();

            SyncAllCargoVisuals();
            _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            _hud.ShowToast("World & missions reset! Check Thebes Mission Board.");
        }

        private void HandleHarborEntered(CityId city)
        {
            if (Session.MarkHarborArrived(city))
            {
                _audio?.PlayArrivalConfirm();
                _hud?.ShowToast($"Arrived at {KingdomCatalog.GetCity(city).DisplayName} Harbor! Press E / BOARD to disembark & complete delivery.", 4.5f);
            }
            else if (ActiveMode == TransportMode.SailingBoat)
            {
                _hud?.ShowToast($"Docked inside {KingdomCatalog.GetCity(city).DisplayName} Harbor Zone.", 2.8f);
            }
        }

        private void TryQuickBoardNearestVehicle()
        {
            float dCart = Vector3.Distance(_world.Player.transform.position, _world.Cart.transform.position);
            float dBoat = Vector3.Distance(_world.Player.transform.position, _world.Boat.transform.position);
            if (dBoat <= 7.8f) EnterBoat();
            else if (dCart <= 5.5f) EnterCart();
        }

        private void SyncAllCargoVisuals()
        {
            _world.Cart.SyncCargoVisuals(Session.CartHold);
            _world.Boat.SyncCargoVisuals(Session.BoatHold);
        }

        private string GetContextPrompt()
        {
            if (ActiveMode == TransportMode.DrivingCart) return "[E / F] Dismount Ox-Cart";
            if (ActiveMode == TransportMode.SailingBoat)
            {
                if (_world.Boat.TryGetDockedCity(out CityId docked))
                    return $"Docked at {KingdomCatalog.GetCity(docked).DisplayName} Harbor — [E / EXIT] Disembark onto Pier";
                if (_world.Boat.TryGetApproachingCity(out CityId near))
                    return $"Approaching {KingdomCatalog.GetCity(near).DisplayName} Harbor — Enter Glowing Zone";
                return "Sailing Nile (Follow Buoys to Any City Harbor)";
            }
            return _world.Player.NearestInteractable?.GetPrompt(_world.Player, ActiveMode) ?? string.Empty;
        }

        private Vector3 GetObjectiveTargetPos()
        {
            var def = Session.ActiveMissionDef;
            if (def == null) return _world.StationPositions[(CityId.Thebes, StationKind.MissionBoard)];

            StationKind targetKind = def.Type switch
            {
                MissionType.LivestockTransport => Session.GetTotalOwnedCount(CargoType.Livestock) < def.PrimaryTargetQty
                    ? StationKind.LivestockPen : StationKind.LivestockPen,
                MissionType.MilitaryReinforcement => Session.GetTotalOwnedCount(CargoType.Soldiers) < def.PrimaryTargetQty
                    ? StationKind.MilitaryPost : StationKind.MilitaryPost,
                MissionType.TimberCopperTrade => StationKind.CityMarket,
                MissionType.MarketProcurement => StationKind.CityMarket,
                _ => StationKind.WarehouseDelivery
            };

            CityId targetCity = def.DestinationCity;
            if (def.Type == MissionType.LivestockTransport && Session.GetTotalOwnedCount(CargoType.Livestock) < def.PrimaryTargetQty)
                targetCity = def.OriginCity;
            else if (def.Type == MissionType.MilitaryReinforcement && Session.GetTotalOwnedCount(CargoType.Soldiers) < def.PrimaryTargetQty)
                targetCity = def.OriginCity;
            else if (def.Type != MissionType.MarketProcurement &&
                     Session.GetTotalOwnedCount(def.PrimaryCargo) < def.PrimaryTargetQty)
                targetCity = def.OriginCity;

            if (ActiveMode == TransportMode.SailingBoat)
            {
                var c = KingdomCatalog.GetCity(targetCity);
                return new Vector3(c.HarborCenterX, 1.5f, c.HarborCenterZ);
            }

            if (_world.StationPositions.TryGetValue((targetCity, targetKind), out Vector3 pos)) return pos;
            if (_world.StationPositions.TryGetValue((targetCity, StationKind.CityMarket), out pos)) return pos;
            return _world.Player.transform.position;
        }

        private string GetDistanceHint()
        {
            var st = Session.ActiveMissionState;
            if (st == null || st.Status == MissionStatus.Completed) return "";
            Transform refTf = ActiveMode == TransportMode.DrivingCart
                ? _world.Cart.transform
                : (ActiveMode == TransportMode.SailingBoat ? _world.Boat.transform : _world.Player.transform);
            Vector3 target = GetObjectiveTargetPos();
            Vector3 d = target - refTf.position;
            d.y = 0f;
            return $"| Dist: {Mathf.RoundToInt(d.magnitude)}m";
        }

        private void UpdateObjectiveBeacon()
        {
            if (_world.ObjectiveBeacon == null) return;
            bool show = Session.ActiveMissionState != null && Session.ActiveMissionState.Status == MissionStatus.Active;
            _world.ObjectiveBeacon.gameObject.SetActive(show);
            if (!show) return;
            Vector3 target = GetObjectiveTargetPos();
            _world.ObjectiveBeacon.position = new Vector3(target.x, 5.4f + Mathf.Sin(UnityEngine.Time.time * 2.5f) * 0.45f, target.z);
            _world.ObjectiveBeacon.Rotate(0f, 55f * UnityEngine.Time.deltaTime, 0f, Space.World);
        }
    }
}
