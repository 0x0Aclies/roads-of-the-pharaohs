using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Top-level scene coordinator for Roads of the Pharaohs (CSC-317).
    /// Connects pure-C# session/navigation state, vehicle seating, 4-city harbors,
    /// Egyptian UX/HUD, persisted settings & journey save, and curated CC0 audio.
    /// </summary>
    public sealed class RoadsOfThePharaohsGame : MonoBehaviour
    {
        public PharaohRoadSession Session { get; private set; }
        public PharaohGuideEngine Guide { get; private set; }
        public GameSettingsData Settings { get; private set; }
        public TransportMode ActiveMode { get; private set; } = TransportMode.OnFoot;
        public GameHudController Hud => _hud;
        public bool IsAudioMuted => _audio != null && _audio.IsMuted;
        public bool IsGuideBannerVisible => _hud != null && _lastGuide.IsVisible && !_hud.IsInMainMenu;

        private PlayerInputHandler _input;
        private ThirdPersonOrbitCamera _camCtrl;
        private NileWorldArtifacts _world;
        private GameHudController _hud;
        private PharaohAudioManager _audio;
        private WorldGuidanceIndicator _worldGuide;
        private GuideActiveInstruction _lastGuide;
        private int _framesRendered;
        private bool _shownCartHint;
        private bool _shownBoatHint;
        private bool _guideDirty = true;
        private float _guideMovedDistance;
        private float _guideCameraRotatedDeg;
        private float _lastTrackedCamYaw;
        private float _guideRefreshCooldown;
        private bool _wasTutorialCompleted;

        public void ToggleAudioMute() => _audio?.ToggleMute();
        public void PlayUiClick() => _audio?.PlayUiClick();
        public void NotifyGuideImmediateRefresh() => _guideDirty = true;

        public void SkipGuideStep()
        {
            Guide?.SkipCurrentStep();
            _guideDirty = true;
        }

        public void ReplayTutorial()
        {
            _guideMovedDistance = 0f;
            _guideCameraRotatedDeg = 0f;
            _lastTrackedCamYaw = _camCtrl != null ? _camCtrl.YawDegrees : 0f;
            _wasTutorialCompleted = false;
            Guide?.ReplayTutorial();
            if (Settings != null && Settings.GuidanceMode == (int)GuidanceMode.Off)
            {
                Settings.GuidanceMode = (int)GuidanceMode.Guided;
                Settings.Save();
            }
            _guideDirty = true;
            _hud?.ShowToast("Pharaoh's Guide restarted from Step 1.", ToastKind.Info, 3.2f);
        }

        public void SetShowcaseMode(bool enabled)
        {
            if (_camCtrl != null) _camCtrl.ShowcaseOrbitMode = enabled;
        }

        public void ApplySettings()
        {
            if (Settings == null) return;
            Settings.ApplyQuality();
            _audio?.ApplySettings(Settings);
            if (_camCtrl != null)
            {
                _camCtrl.Sensitivity = Settings.CameraSensitivity;
                _camCtrl.InvertY = Settings.InvertCameraY;
            }
            _hud?.ApplySettings(Settings);
            Session?.SetUnlimitedCapacity(Settings.FreePlayUnlimitedCapacity);
            if (Guide != null)
            {
                Guide.Mode = (GuidanceMode)Settings.GuidanceMode;
                _guideDirty = true;
            }
        }

        private void Start()
        {
            Settings = GameSettingsData.Load();
            Session = new PharaohRoadSession();
            Guide = new PharaohGuideEngine { Mode = (GuidanceMode)Settings.GuidanceMode };
            Session.OnStateChanged += () => _guideDirty = true;
            Guide.OnGuideChanged += () => _guideDirty = true;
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
                        _hud?.ShowToast($"Approaching {KingdomCatalog.GetCity(city).DisplayName} Dock — steer into the glowing harbor!", ToastKind.Info, 3.6f);
                    }
                };
                kv.Value.OnBoatEntered += HandleHarborEntered;
            }

            _audio = gameObject.AddComponent<PharaohAudioManager>();
            _audio.Initialize();

            _worldGuide = gameObject.AddComponent<WorldGuidanceIndicator>();

            _hud = gameObject.AddComponent<GameHudController>();
            _hud.Initialize(this, _input);

            _lastTrackedCamYaw = _camCtrl.YawDegrees;
            ApplySettings();
            SyncAllCargoVisuals();
            UpdatePharaohGuide(forceEvaluate: true);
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
                _hud.HandleEscapeOrPause();
            }
            else if (_input.InventoryPressed && !_hud.IsInMainMenu)
            {
                _hud.ToggleInventoryModal();
            }
            else if (_input.MapPressed)
            {
                _hud.ToggleTravelMapModal();
            }

            if (!_hud.IsModalOpen)
            {
                _camCtrl.AddLookInput(_input.LookDelta);
                if (Session.TickMissionTimer(UnityEngine.Time.deltaTime))
                {
                    _audio?.PlayWarning();
                    TriggerLightHaptic();
                    _hud.ShowToast($"Time expired for '{Session.ActiveMissionDef?.Title}'! Retry at any Mission Board.", ToastKind.Warning, 4.5f);
                }
            }

            Transform trackedTf = ActiveMode == TransportMode.DrivingCart
                ? _world.Cart.transform
                : (ActiveMode == TransportMode.SailingBoat ? _world.Boat.transform : _world.Player.transform);
            Vector3 posBefore = trackedTf.position;

            switch (ActiveMode)
            {
                case TransportMode.OnFoot:
                    if (!_hud.IsModalOpen)
                    {
                        _world.Player.StepOnFoot(_input.MoveAxis, _input.RunHeld);
                        _world.Player.RefreshNearestInteractable(ActiveMode);

                        if (_input.InteractPressed && _world.Player.NearestInteractable != null)
                        {
                            _world.Player.NearestInteractable.Interact();
                        }
                        else if (_input.VehicleTogglePressed)
                        {
                            TryQuickBoardNearestVehicle();
                        }
                    }
                    else
                    {
                        _world.Player.StepOnFoot(Vector2.zero, false);
                    }
                    _world.Boat.StepBoat(0f, 0f, false);
                    break;

                case TransportMode.DrivingCart:
                    if (!_hud.IsModalOpen)
                    {
                        _world.Cart.StepVehicle(_input.MoveAxis.y, _input.MoveAxis.x, _input.BrakeHeld);
                        if (_input.InteractPressed || _input.VehicleTogglePressed)
                        {
                            ExitCart();
                        }
                    }
                    _world.Boat.StepBoat(0f, 0f, false);
                    break;

                case TransportMode.SailingBoat:
                    if (!_hud.IsModalOpen)
                    {
                        _world.Boat.StepBoat(_input.MoveAxis.y, _input.MoveAxis.x, _input.BrakeHeld);
                        if (_input.InteractPressed || _input.VehicleTogglePressed)
                        {
                            ExitBoat();
                        }
                    }
                    else
                    {
                        _world.Boat.StepBoat(0f, 0f, false);
                    }
                    break;
            }

            float dtSafe = Mathf.Max(0.0001f, UnityEngine.Time.deltaTime);
            float stepMoved = Vector3.Distance(posBefore, trackedTf.position);
            float moveSpeed = stepMoved / dtSafe;
            _audio?.UpdateMovementAndAmbience(trackedTf.position, ActiveMode, moveSpeed, _input.RunHeld);

            if (!_hud.IsInMainMenu && !_hud.IsModalOpen)
            {
                if (stepMoved > 0.001f) _guideMovedDistance += stepMoved;
                float camYawDelta = Mathf.Abs(Mathf.DeltaAngle(_lastTrackedCamYaw, _camCtrl.YawDegrees));
                if (camYawDelta > 0.05f) _guideCameraRotatedDeg += camYawDelta;
            }
            _lastTrackedCamYaw = _camCtrl.YawDegrees;

            CityId currentCity = GetCurrentCity();
            ObjectiveStepInfo step = Session.GetActiveObjectiveStep(currentCity);
            Vector3 objTargetPos = GetObjectiveTargetPos(step);

            UpdatePharaohGuide(forceEvaluate: false);
            UpdateObjectiveBeacon(step, objTargetPos);

            string objBadge = step.HasActiveMission
                ? $"{KingdomCatalog.GetCity(step.TargetCity).DisplayName.ToUpperInvariant()} {GetShortStationTag((StationKind)step.TargetStation)}"
                : "MISSION BOARD";
            _hud.Navigation?.UpdateNavigation(
                Camera.main,
                trackedTf.position,
                _camCtrl.YawDegrees,
                objTargetPos,
                objBadge,
                step.HasActiveMission && !step.IsFailed,
                _world.Stations,
                ActiveMode,
                _world.HarborZones);

            _hud.RefreshHud(Session, currentCity, ActiveMode, BuildInteractionContext());
        }

        private void UpdatePharaohGuide(bool forceEvaluate)
        {
            if (Guide == null || _hud == null || _world == null) return;

            _guideRefreshCooldown -= UnityEngine.Time.deltaTime;
            bool needEval = forceEvaluate || _guideDirty || _guideRefreshCooldown <= 0f;
            Transform trackedTf = ActiveMode == TransportMode.DrivingCart
                ? _world.Cart.transform
                : (ActiveMode == TransportMode.SailingBoat ? _world.Boat.transform : _world.Player.transform);

            if (needEval)
            {
                _guideDirty = false;
                _guideRefreshCooldown = 0.16f;

                var snap = BuildGuideValidationSnapshot(trackedTf.position);
                var bindings = _input.GetCurrentBindingLabels();
                _lastGuide = Guide.Evaluate(Session, in snap, in bindings);

                if (!_wasTutorialCompleted && Guide.TutorialCompleted)
                {
                    _wasTutorialCompleted = true;
                    _hud.ShowToast("Pharaoh's Guide Complete! Dynamic guidance remains active for remaining contracts.", ToastKind.Success, 4.5f);
                }

                _hud.RefreshGuideUi(in _lastGuide);
            }

            if (_worldGuide != null)
            {
                bool showWorld = _lastGuide.IsVisible && _lastGuide.UseWorldGuidance && !_hud.IsInMainMenu && !_hud.IsModalOpen;
                Vector3 guideWorldPos = ResolveGuideWorldTargetPos(_lastGuide);
                _worldGuide.UpdateIndicator(showWorld, _lastGuide.TargetKind, guideWorldPos, trackedTf.position);
            }
        }

        private GuideValidationSnapshot BuildGuideValidationSnapshot(Vector3 trackedPos)
        {
            CityId currentCity = GetCurrentCity();
            ObjectiveStationTarget? nearbyStation = null;
            if (_world.Player != null && _world.Player.NearestInteractable is CityStationInteractable st)
            {
                nearbyStation = (ObjectiveStationTarget)st.Kind;
            }

            bool nearCart = _world.Cart != null && Vector3.Distance(_world.Player.transform.position, _world.Cart.transform.position) <= 5.5f;
            bool nearBoat = _world.Boat != null && Vector3.Distance(_world.Player.transform.position, _world.Boat.transform.position) <= 7.8f;

            var thebesMeta = KingdomCatalog.GetCity(CityId.Thebes);
            float distThebesHarbor = Vector2.Distance(
                new Vector2(trackedPos.x, trackedPos.z),
                new Vector2(thebesMeta.HarborCenterX, thebesMeta.HarborCenterZ));
            bool atThebesHarbor = distThebesHarbor <= 18.0f;

            var curMeta = KingdomCatalog.GetCity(currentCity);
            float distCurHarbor = Vector2.Distance(
                new Vector2(trackedPos.x, trackedPos.z),
                new Vector2(curMeta.HarborCenterX, curMeta.HarborCenterZ));
            bool atCurrentHarbor = distCurHarbor <= 18.0f;

            CityId destCity = Session.ActiveMissionDef?.DestinationCity ?? CityId.Abydos;
            var destMeta = KingdomCatalog.GetCity(destCity);
            float distDestHarbor = Vector2.Distance(
                new Vector2(trackedPos.x, trackedPos.z),
                new Vector2(destMeta.HarborCenterX, destMeta.HarborCenterZ));
            bool atDestHarbor = distDestHarbor <= 18.5f
                || (Session.ActiveMissionState != null && Session.ActiveMissionState.HarborArrived);

            var previewPos = ResolveGuideWorldTargetPos(_lastGuide);
            float distTarget = Vector2.Distance(new Vector2(trackedPos.x, trackedPos.z), new Vector2(previewPos.x, previewPos.z));

            return new GuideValidationSnapshot
            {
                CurrentCity = currentCity,
                TransportMode = ActiveMode,
                PlayerMovedDistance = _guideMovedDistance,
                CameraRotatedDegrees = _guideCameraRotatedDeg,
                IsMarketOpen = _hud.IsMarketOpen,
                IsInventoryOpen = _hud.IsInventoryOpen,
                IsMissionBoardOpen = _hud.IsMissionBoardOpen,
                IsWarehouseOpen = _hud.IsWarehouseOpen,
                IsStationDialogOpen = _hud.IsStationDialogOpen,
                IsAnyModalOpen = _hud.IsModalOpen,
                NearbyStationTarget = nearbyStation,
                IsNearCart = nearCart,
                IsNearBoat = nearBoat,
                IsAtThebesHarbor = atThebesHarbor,
                IsAtCurrentHarbor = atCurrentHarbor,
                IsAtDestinationHarbor = atDestHarbor,
                DistanceToActiveWorldTarget = distTarget
            };
        }

        private Vector3 ResolveGuideWorldTargetPos(in GuideActiveInstruction guide)
        {
            if (_world == null) return Vector3.zero;
            switch (guide.TargetKind)
            {
                case GuideTargetKind.OxCart:
                    return _world.Cart != null ? _world.Cart.transform.position : _world.Player.transform.position;
                case GuideTargetKind.NileBoat:
                    return _world.Boat != null ? _world.Boat.transform.position : _world.Player.transform.position;
                case GuideTargetKind.Location:
                case GuideTargetKind.NpcMerchant:
                case GuideTargetKind.DeliveryZone:
                    if (guide.TargetStation == ObjectiveStationTarget.HarborTransfer)
                    {
                        var meta = KingdomCatalog.GetCity(guide.TargetCity);
                        return new Vector3(meta.HarborCenterX, 1.5f, meta.HarborCenterZ);
                    }
                    if (_world.StationPositions.TryGetValue((guide.TargetCity, (StationKind)guide.TargetStation), out Vector3 stPos))
                    {
                        return stPos;
                    }
                    break;
            }
            var fallback = KingdomCatalog.GetCity(guide.TargetCity);
            return new Vector3(fallback.HarborCenterX, 1.5f, fallback.HarborCenterZ);
        }

        public void StartNewJourney()
        {
            RestartWorld(silent: true);
            _hud.CloseModal();
            _hud.ShowToast("Welcome to Thebes! Check the Mission Tracker or talk to the Merchant.", ToastKind.Info, 4.5f);
        }

        public void ContinueSavedJourney()
        {
            if (!JourneyPersistence.TryLoadJourney(out SessionSnapshot snap))
            {
                StartNewJourney();
                return;
            }

            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            if (ActiveMode == TransportMode.SailingBoat)
            {
                ActiveMode = TransportMode.OnFoot;
                _world.Boat.SetOccupied(false);
                _world.Player.DismountSafely(_world.Boat.GetDockDismountCandidates(), 0f);
            }

            Session.RestoreFromSnapshot(snap);
            Guide?.RestoreFromSnapshot(snap, Session);
            _wasTutorialCompleted = Guide != null && Guide.TutorialCompleted;
            _guideMovedDistance = snap.TutorialStepIndex > 0 ? 5f : 0f;
            _guideCameraRotatedDeg = snap.TutorialStepIndex > 0 ? 25f : 0f;
            _lastTrackedCamYaw = _camCtrl.YawDegrees;
            _guideDirty = true;

            Vector3 safePlayerPos = new Vector3(snap.PlayerX, snap.PlayerY, snap.PlayerZ);
            if (NileWorldBuilder.IsDeepWater(safePlayerPos.x, safePlayerPos.z))
            {
                safePlayerPos = NileWorldBuilder.PlayerSpawnPos;
            }

            var pCc = _world.Player.GetComponent<CharacterController>();
            if (pCc != null) pCc.enabled = false;
            _world.Player.transform.position = safePlayerPos;
            _world.Player.transform.rotation = Quaternion.Euler(0f, snap.PlayerYaw, 0f);
            if (pCc != null) pCc.enabled = true;

            var cCc = _world.Cart.GetComponent<CharacterController>();
            if (cCc != null) cCc.enabled = false;
            _world.Cart.transform.position = new Vector3(snap.CartX, snap.CartY, snap.CartZ);
            _world.Cart.transform.rotation = Quaternion.Euler(0f, snap.CartYaw, 0f);
            if (cCc != null) cCc.enabled = true;

            _world.Boat.transform.position = new Vector3(snap.BoatX, snap.BoatY, snap.BoatZ);
            _world.Boat.transform.rotation = Quaternion.Euler(0f, snap.BoatYaw, 0f);

            foreach (var kv in _world.HarborZones) kv.Value.ResetZone();
            SyncAllCargoVisuals();
            _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            _hud.CloseModal();
            _hud.ForceHudRefresh();
            _hud.ShowToast($"Journey Resumed · {Session.MoneyDeben} Deben · {Session.CompletedMissionCount}/6 Contracts", ToastKind.Success, 4.0f);
        }

        public void SaveCurrentJourney()
        {
            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            else if (ActiveMode == TransportMode.SailingBoat)
            {
                ActiveMode = TransportMode.OnFoot;
                _world.Boat.SetOccupied(false);
                _world.Player.DismountSafely(_world.Boat.GetDockDismountCandidates(), _world.Boat.transform.eulerAngles.y);
                _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            }

            JourneyPersistence.SaveJourney(
                Session,
                _world.Player.transform.position, _world.Player.transform.eulerAngles.y,
                _world.Cart.transform.position, _world.Cart.transform.eulerAngles.y,
                _world.Boat.transform.position, _world.Boat.transform.eulerAngles.y,
                Guide);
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
            _input.ClearTouchHolds();
            _world.Player.MountToSeat(_world.Cart.DriverSeat, transform);
            _world.Cart.SetOccupied(true);
            _camCtrl.SetTarget(_world.Cart.transform, TransportMode.DrivingCart);
            _audio?.PlayMountVehicle();
            TriggerLightHaptic();

            if (!_shownCartHint)
            {
                _shownCartHint = true;
                string hint = _input.TouchControlsEnabled
                    ? "Ox-Cart Mounted: Use Left/Right pedals + GO/SAIL. Follow the West-Bank King's Road."
                    : "Ox-Cart Mounted: W/S Drive, A/D Steer, Space Brake, E/F Dismount.";
                _hud.ShowToast(hint, ToastKind.Info, 4.5f);
            }
            else
            {
                _hud.ShowToast("Driving Ox-Cart.", ToastKind.Info, 2.2f);
            }
        }

        public void ExitCart()
        {
            if (ActiveMode != TransportMode.DrivingCart) return;
            ActiveMode = TransportMode.OnFoot;
            _input.ClearTouchHolds();
            _world.Cart.SetOccupied(false);
            _world.Player.DismountSafely(_world.Cart.GetDismountCandidates(), _world.Cart.transform.eulerAngles.y);
            _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            _audio?.PlayMountVehicle();
        }

        public void EnterBoat()
        {
            if (ActiveMode == TransportMode.SailingBoat) return;
            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            if (ActiveMode != TransportMode.OnFoot) return;

            bool nearDock = _world.Boat.TryGetDockedCity(out _) ||
                            Vector3.Distance(_world.Player.transform.position, _world.Boat.transform.position) <= 16.0f;
            if (!nearDock)
            {
                // Dock boat gently to the active city's harbor pier so players can board without artificial distance blocks
                CityId nearestCity = GetCurrentCity();
                var meta = KingdomCatalog.GetCity(nearestCity);
                _world.Boat.transform.position = new Vector3(meta.HarborCenterX - 5f, NileWorldBuilder.WaterSurfaceY + 0.05f, meta.HarborCenterZ);
            }

            ActiveMode = TransportMode.SailingBoat;
            _input.ClearTouchHolds();
            _world.Player.MountToSeat(_world.Boat.CaptainSeat, transform);
            _world.Boat.SetOccupied(true);
            _camCtrl.SetTarget(_world.Boat.transform, TransportMode.SailingBoat);
            _audio?.PlayMountVehicle();
            TriggerLightHaptic();

            if (!_shownBoatHint)
            {
                _shownBoatHint = true;
                string hint = _input.TouchControlsEnabled
                    ? "Nile Boat Boarded: Use pedals to sail north/south between glowing harbors."
                    : "Nile Boat Boarded: W/S Sail, A/D Rudder, Space Brake, E/F Disembark at Harbor.";
                _hud.ShowToast(hint, ToastKind.Info, 4.5f);
            }
            else
            {
                _hud.ShowToast("Sailing the Nile.", ToastKind.Info, 2.2f);
            }
        }

        public void ExitBoat()
        {
            if (ActiveMode != TransportMode.SailingBoat) return;
            CityId dockedCity = _world.Boat.TryGetDockedCity(out CityId exactCity) ? exactCity : GetCurrentCity();

            ActiveMode = TransportMode.OnFoot;
            _input.ClearTouchHolds();
            _world.Boat.SetOccupied(false);
            _world.Player.DismountSafely(_world.Boat.GetDockDismountCandidates(), _world.Boat.transform.eulerAngles.y);
            _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            _audio?.PlayMountVehicle();
            _hud.ShowToast($"Disembarked at {KingdomCatalog.GetCity(dockedCity).DisplayName} Shore.", ToastKind.Info, 3.0f);
        }

        public void FastTravelToCity(CityId city)
        {
            if (_world == null) return;
            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            if (ActiveMode == TransportMode.SailingBoat)
            {
                ActiveMode = TransportMode.OnFoot;
                _world.Boat.SetOccupied(false);
                _camCtrl.SetTarget(_world.Player.transform, TransportMode.OnFoot);
            }

            var meta = KingdomCatalog.GetCity(city);
            Vector3 marketPos = _world.StationPositions.TryGetValue((city, StationKind.CityMarket), out Vector3 mPos)
                ? mPos + new Vector3(-3.5f, 0f, -4.5f)
                : new Vector3(-12f, NileWorldBuilder.SampleGroundHeight(-12f, meta.CenterZ), meta.CenterZ);
            marketPos.y = NileWorldBuilder.SampleGroundHeight(marketPos.x, marketPos.z) + 0.1f;

            var pCc = _world.Player.GetComponent<CharacterController>();
            if (pCc != null) pCc.enabled = false;
            _world.Player.transform.position = marketPos;
            _world.Player.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            if (pCc != null) pCc.enabled = true;

            Vector3 cartPos = new Vector3(-6f, NileWorldBuilder.SampleGroundHeight(-6f, meta.CenterZ - 6f) + 0.1f, meta.CenterZ - 6f);
            var cCc = _world.Cart.GetComponent<CharacterController>();
            if (cCc != null) cCc.enabled = false;
            _world.Cart.transform.position = cartPos;
            _world.Cart.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            if (cCc != null) cCc.enabled = true;

            _world.Boat.transform.position = new Vector3(meta.HarborCenterX - 5f, NileWorldBuilder.WaterSurfaceY + 0.05f, meta.HarborCenterZ);
            _world.Boat.transform.rotation = Quaternion.identity;

            foreach (var kv in _world.HarborZones) kv.Value.ResetZone();
            _guideDirty = true;
            _hud?.CloseModal();
            _hud?.ShowToast($"Traveled to {meta.DisplayName} (Cart & Boat Ready).", ToastKind.Success, 3.6f);
        }

        public void UiAcceptMission(string missionId)
        {
            if (Session.AcceptMission(missionId, out string msg))
            {
                _hud.ShowToast(msg, ToastKind.Success, 3.8f);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast(msg, ToastKind.Warning);
            }
        }

        public void UiBuy(CityId city, CargoType type, int qty)
        {
            bool wasCompleted = Session.ActiveMissionState?.Status == MissionStatus.Completed;
            if (Session.TryBuyCommodityAutoHold(city, type, qty, out string holdLabel, out string err))
            {
                SyncAllCargoVisuals();
                _audio?.PlayCoins();
                if (!wasCompleted && Session.ActiveMissionState?.Status == MissionStatus.Completed)
                {
                    _audio?.PlayMissionComplete();
                    TriggerLightHaptic();
                    _hud.ShowToast($"Mission Complete: {Session.ActiveMissionDef.Title} (+{Session.ActiveMissionDef.RewardDeben}d)!", ToastKind.Success, 4.5f);
                }
                else
                {
                    _hud.ShowToast($"+{qty} {KingdomCatalog.GetCargoInfo(type).DisplayName} -> {holdLabel}.", ToastKind.Success);
                }
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast(err, ToastKind.Warning);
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
                    TriggerLightHaptic();
                    _hud.ShowToast($"+{totalRev}d Earned · Completed {Session.ActiveMissionDef.Title}!", ToastKind.Success, 4.8f);
                }
                else
                {
                    _hud.ShowToast($"Sold Cargo at {KingdomCatalog.GetCity(city).DisplayName} (+{totalRev} Deben).", ToastKind.Success);
                }
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast("No Grain, Timber, or Copper aboard Satchel, Cart, or Boat.", ToastKind.Warning);
            }
        }

        public void UiCollectSpecial(CargoType type, int qty, CargoHold targetHold)
        {
            if (Session.TryCollectSpecialAutoHold(type, qty, targetHold, out string holdLabel, out string err))
            {
                SyncAllCargoVisuals();
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"+{qty} {KingdomCatalog.GetCargoInfo(type).DisplayName} -> {holdLabel}.", ToastKind.Success);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast(err, ToastKind.Warning);
            }
        }

        public void UiDiscardSingle(CargoHold hold, CargoType type, int qty)
        {
            if (Session.TryDiscardCargo(hold, type, qty))
            {
                SyncAllCargoVisuals();
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"Dropped {qty} {KingdomCatalog.GetCargoInfo(type).DisplayName}.", ToastKind.Info);
            }
        }

        public void UiDeliverToCity(CityId city)
        {
            int delivered = Session.DeliverRelevantCargoAtCity(city, out bool completed, out string note);
            SyncAllCargoVisuals();
            if (completed)
            {
                _audio?.PlayMissionComplete();
                TriggerLightHaptic();
                _hud.ShowToast(note, ToastKind.Success, 4.5f);
            }
            else if (delivered > 0)
            {
                _audio?.PlayCargoTransfer();
                _hud.ShowToast(note, ToastKind.Success, 3.8f);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast(note, ToastKind.Warning, 3.8f);
            }
        }

        public void UiTransferSingle(CargoHold from, CargoHold to, CargoType type, int qty)
        {
            if (Session.TryTransferItem(from, to, type, qty))
            {
                SyncAllCargoVisuals();
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"+{qty} {KingdomCatalog.GetCargoInfo(type).DisplayName} Transferred.", ToastKind.Success);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast("Hold Capacity Full or No Space Remaining.", ToastKind.Warning);
            }
        }

        public void UiTransferSatchelToCart()
        {
            int moved = Session.TransferAll(Session.Satchel, Session.CartHold);
            SyncAllCargoVisuals();
            if (moved > 0)
            {
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"+{moved} Cargo Loaded onto Ox-Cart.", ToastKind.Success);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast("Satchel empty or Ox-Cart full.", ToastKind.Warning);
            }
        }

        public void UiTransferCartToBoat()
        {
            int moved = Session.TransferAll(Session.CartHold, Session.BoatHold);
            SyncAllCargoVisuals();
            if (moved > 0)
            {
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"+{moved} Units Loaded onto Nile Boat.", ToastKind.Success);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast("Ox-Cart empty or Nile Boat hold full.", ToastKind.Warning);
            }
        }

        public void UiTransferAllToBoat()
        {
            int m1 = Session.TransferAll(Session.CartHold, Session.BoatHold);
            int m2 = Session.TransferAll(Session.Satchel, Session.BoatHold);
            int total = m1 + m2;
            SyncAllCargoVisuals();
            if (total > 0)
            {
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"+{total} Units Loaded onto Nile Boat.", ToastKind.Success);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast("No cargo available or Nile Boat hold full.", ToastKind.Warning);
            }
        }

        public void UiTransferBoatToCart()
        {
            int moved = Session.TransferAll(Session.BoatHold, Session.CartHold);
            SyncAllCargoVisuals();
            if (moved > 0)
            {
                _audio?.PlayCargoTransfer();
                _hud.ShowToast($"+{moved} Units Unloaded onto Ox-Cart.", ToastKind.Success);
            }
            else
            {
                _audio?.PlayWarning();
                _hud.ShowToast("Nile Boat empty or Ox-Cart full.", ToastKind.Warning);
            }
        }

        public void RestartWorld(bool silent = false)
        {
            if (ActiveMode == TransportMode.DrivingCart) ExitCart();
            if (ActiveMode == TransportMode.SailingBoat)
            {
                ActiveMode = TransportMode.OnFoot;
                _world.Boat.SetOccupied(false);
            }

            Session.Reset();
            _input.ClearTouchHolds();
            _guideMovedDistance = 0f;
            _guideCameraRotatedDeg = 0f;
            _wasTutorialCompleted = false;
            Guide?.ResetForNewJourney((GuidanceMode)(Settings?.GuidanceMode ?? 0));
            _guideDirty = true;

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
            _hud.ForceHudRefresh();
            if (!silent)
            {
                _hud.ShowToast("World & contracts reset at Thebes.", ToastKind.Info, 3.5f);
            }
        }

        private void HandleHarborEntered(CityId city)
        {
            if (Session.MarkHarborArrived(city))
            {
                _audio?.PlayArrivalConfirm();
                TriggerLightHaptic();
                _hud?.ShowToast($"Arrived at {KingdomCatalog.GetCity(city).DisplayName} Harbor! Disembark to deliver.", ToastKind.Success, 4.5f);
            }
            else if (ActiveMode == TransportMode.SailingBoat)
            {
                _hud?.ShowToast($"Docked at {KingdomCatalog.GetCity(city).DisplayName} Harbor Zone.", ToastKind.Info, 2.8f);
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

        private InteractionContext BuildInteractionContext()
        {
            if (ActiveMode == TransportMode.DrivingCart)
            {
                return new InteractionContext
                {
                    HasAction = true,
                    PcPrompt = "E / F — Dismount Ox-Cart",
                    TouchVerb = "EXIT CART"
                };
            }

            if (ActiveMode == TransportMode.SailingBoat)
            {
                if (_world.Boat.TryGetDockedCity(out CityId docked))
                {
                    string cName = KingdomCatalog.GetCity(docked).DisplayName;
                    return new InteractionContext
                    {
                        HasAction = true,
                        PcPrompt = $"E / F — Disembark at {cName} Pier",
                        TouchVerb = "DISEMBARK"
                    };
                }
                if (_world.Boat.TryGetApproachingCity(out CityId near))
                {
                    return new InteractionContext
                    {
                        HasAction = true,
                        PcPrompt = $"Approaching {KingdomCatalog.GetCity(near).DisplayName} Harbor — Steer Inside Glowing Zone",
                        TouchVerb = "SAILING"
                    };
                }
                return new InteractionContext { HasAction = false };
            }

            float dCart = Vector3.Distance(_world.Player.transform.position, _world.Cart.transform.position);
            float dBoat = Vector3.Distance(_world.Player.transform.position, _world.Boat.transform.position);
            bool canBoat = dBoat <= 7.8f;
            bool canCart = dCart <= 5.5f;

            var nearest = _world.Player.NearestInteractable;
            if (nearest == null)
            {
                return new InteractionContext
                {
                    HasAction = false,
                    CanQuickBoard = canBoat || canCart,
                    QuickBoardVerb = canBoat ? "BOARD BOAT" : (canCart ? "MOUNT CART" : string.Empty)
                };
            }

            string baseLabel = nearest.GetPrompt(_world.Player, ActiveMode);
            string verb = "USE";
            if (nearest is CityStationInteractable st)
            {
                verb = st.Kind switch
                {
                    StationKind.MissionBoard => "MISSIONS",
                    StationKind.CityMarket => "TRADE",
                    StationKind.WarehouseDelivery => "WAREHOUSE",
                    StationKind.LivestockPen => "LIVESTOCK",
                    StationKind.MilitaryPost => "GARRISON",
                    StationKind.HarborTransfer => "HARBOR",
                    _ => "USE"
                };
            }
            else if (nearest is OxCartVehicle) verb = "CART";
            else if (nearest is NileBoatVehicle) verb = "BOARD";

            var bindings = _input.GetCurrentBindingLabels();
            string pcPrompt = canCart && nearest is OxCartVehicle
                ? $"{bindings.InteractKey} — {baseLabel}  |  {bindings.VehicleKey} — Quick Drive"
                : $"{bindings.InteractKey} — {baseLabel}";

            return new InteractionContext
            {
                HasAction = true,
                PcPrompt = pcPrompt,
                TouchVerb = verb,
                CanQuickBoard = canBoat || canCart,
                QuickBoardVerb = canBoat ? "BOARD BOAT" : (canCart ? "MOUNT CART" : string.Empty)
            };
        }

        private Vector3 GetObjectiveTargetPos(ObjectiveStepInfo step)
        {
            if (!step.HasActiveMission)
            {
                CityId nearest = GetCurrentCity();
                if (_world.StationPositions.TryGetValue((nearest, StationKind.MissionBoard), out Vector3 mbPos)) return mbPos;
                return _world.StationPositions[(CityId.Thebes, StationKind.MissionBoard)];
            }

            if (ActiveMode == TransportMode.SailingBoat)
            {
                var c = KingdomCatalog.GetCity(step.TargetCity);
                return new Vector3(c.HarborCenterX, 1.5f, c.HarborCenterZ);
            }

            StationKind kind = (StationKind)step.TargetStation;
            if (_world.StationPositions.TryGetValue((step.TargetCity, kind), out Vector3 pos)) return pos;
            if (_world.StationPositions.TryGetValue((step.TargetCity, StationKind.CityMarket), out pos)) return pos;
            return _world.Player.transform.position;
        }

        private static string GetShortStationTag(StationKind kind)
        {
            return kind switch
            {
                StationKind.MissionBoard => "BOARD",
                StationKind.CityMarket => "MARKET",
                StationKind.WarehouseDelivery => "WAREHOUSE",
                StationKind.LivestockPen => "YARD",
                StationKind.MilitaryPost => "GARRISON",
                StationKind.HarborTransfer => "HARBOR",
                _ => "TARGET"
            };
        }

        private void UpdateObjectiveBeacon(ObjectiveStepInfo step, Vector3 targetPos)
        {
            if (_world.ObjectiveBeacon == null) return;
            bool suppressForGuide = _lastGuide.IsVisible && _lastGuide.UseWorldGuidance;
            bool show = !suppressForGuide && step.HasActiveMission && !step.IsFailed;
            _world.ObjectiveBeacon.gameObject.SetActive(show);
            if (!show) return;
            _world.ObjectiveBeacon.position = new Vector3(targetPos.x, 5.4f + Mathf.Sin(UnityEngine.Time.time * 2.5f) * 0.45f, targetPos.z);
            _world.ObjectiveBeacon.Rotate(0f, 55f * UnityEngine.Time.deltaTime, 0f, Space.World);
        }

        private void TriggerLightHaptic()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Settings != null && Settings.VibrationEnabled)
            {
                Handheld.Vibrate();
            }
#endif
        }
    }
}
