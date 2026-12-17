using System;
using System.Collections.Generic;
using Game.Presentation.UnityRuntime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Mobile-friendly and desktop HUD covering city indicator, cargo holds, authored Mission Board,
    /// market trade, livestock/military stations, harbor transfers, and touch controls.
    /// </summary>
    public sealed class GameHudController : MonoBehaviour
    {
        private enum ModalKind
        {
            None,
            MissionBoard,
            CityMarket,
            WarehouseDelivery,
            LivestockPen,
            MilitaryPost,
            HarborTransfer,
            PauseMenu
        }

        private sealed class TouchJoystickZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public PlayerInputHandler InputTarget;
            public RectTransform Knob;
            private float _radius = 68f;

            public void OnPointerDown(PointerEventData eventData) => UpdateStick(eventData);
            public void OnDrag(PointerEventData eventData) => UpdateStick(eventData);
            public void OnPointerUp(PointerEventData eventData)
            {
                InputTarget?.SetTouchMove(Vector2.zero);
                if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            }

            private void UpdateStick(PointerEventData eventData)
            {
                var rt = (RectTransform)transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out Vector2 local))
                {
                    Vector2 clamped = Vector2.ClampMagnitude(local, _radius);
                    if (Knob != null) Knob.anchoredPosition = clamped;
                    InputTarget?.SetTouchMove(clamped / _radius);
                }
            }
        }

        private sealed class TouchCameraDragZone : MonoBehaviour, IDragHandler
        {
            public PlayerInputHandler InputTarget;
            public void OnDrag(PointerEventData eventData) => InputTarget?.AddTouchLook(eventData.delta);
        }

        private sealed class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            public Action<bool> OnHoldChanged;
            public void OnPointerDown(PointerEventData eventData) => OnHoldChanged?.Invoke(true);
            public void OnPointerUp(PointerEventData eventData) => OnHoldChanged?.Invoke(false);
            public void OnPointerExit(PointerEventData eventData) => OnHoldChanged?.Invoke(false);
        }

        private RoadsOfThePharaohsGame _game;
        private PlayerInputHandler _input;
        private Font _font;
        private Canvas _canvas;

        private Text _topStatsText;
        private Text _missionTitleText;
        private Text _missionHintText;
        private GameObject _promptBox;
        private Text _promptText;
        private GameObject _toastBox;
        private Text _toastText;
        private float _toastTimer;

        private GameObject _modalRoot;
        private Text _modalTitleText;
        private Text _modalBodyText;
        private Transform _modalButtonsContainer;
        private readonly List<GameObject> _modalDynamicItems = new List<GameObject>();

        private GameObject _touchRoot;
        private GameObject _touchFootRoot;
        private GameObject _touchVehicleRoot;

        private ModalKind _activeModal = ModalKind.None;
        private CityId _modalCity = CityId.Thebes;

        public bool IsModalOpen => _activeModal != ModalKind.None;

        public void Initialize(RoadsOfThePharaohsGame game, PlayerInputHandler input)
        {
            _game = game;
            _input = input;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            EnsureEventSystem();
            BuildUi();
        }

        public void ShowToast(string msg, float seconds = 3.2f)
        {
            if (_toastBox == null || _toastText == null) return;
            _toastText.text = msg;
            _toastBox.SetActive(true);
            _toastTimer = seconds;
        }

        public void OpenStationModal(CityId city, StationKind kind)
        {
            _modalCity = city;
            _activeModal = kind switch
            {
                StationKind.MissionBoard => ModalKind.MissionBoard,
                StationKind.CityMarket => ModalKind.CityMarket,
                StationKind.WarehouseDelivery => ModalKind.WarehouseDelivery,
                StationKind.LivestockPen => ModalKind.LivestockPen,
                StationKind.MilitaryPost => ModalKind.MilitaryPost,
                StationKind.HarborTransfer => ModalKind.HarborTransfer,
                _ => ModalKind.MissionBoard
            };
            RefreshModal();
        }

        public void OpenMissionBoard()
        {
            _activeModal = ModalKind.MissionBoard;
            RefreshModal();
        }

        public void TogglePauseModal()
        {
            _activeModal = _activeModal == ModalKind.PauseMenu ? ModalKind.None : ModalKind.PauseMenu;
            RefreshModal();
        }

        public void CloseModal()
        {
            _activeModal = ModalKind.None;
            RefreshModal();
        }

        public void RefreshHud(
            PharaohRoadSession session,
            CityId currentCity,
            TransportMode mode,
            string contextPrompt,
            string distanceHint)
        {
            if (session == null) return;

            string cityName = KingdomCatalog.GetCity(currentCity).DisplayName;
            string vehicleSummary = mode switch
            {
                TransportMode.DrivingCart => $"Ox-Cart: {session.CartHold.FormatCompactSummary()} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})",
                TransportMode.SailingBoat => $"Nile Boat: {session.BoatHold.FormatCompactSummary()} ({session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits})",
                _ => $"Cart {session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits} | Boat {session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits}"
            };

            if (_topStatsText != null)
            {
                _topStatsText.text =
                    $"City: {cityName}  |  Treasury: {session.MoneyDeben}d  |  Satchel: {session.Satchel.FormatCompactSummary()} ({session.Satchel.UsedCapacityUnits}/{session.Satchel.MaxCapacityUnits})  |  {vehicleSummary}  |  Missions: {session.CompletedMissionCount}/{MissionBoardCatalog.All.Count}";
            }

            var def = session.ActiveMissionDef;
            var st = session.ActiveMissionState;
            if (_missionTitleText != null && _missionHintText != null)
            {
                if (def != null && st != null)
                {
                    string statusTag = st.Status switch
                    {
                        MissionStatus.Completed => "[COMPLETED] ",
                        MissionStatus.Failed => "[FAILED - RETRY AT BOARD] ",
                        _ => ""
                    };
                    string timerPart = def.TimeLimitSeconds > 0f && st.Status == MissionStatus.Active
                        ? $"  |  Time: {Mathf.CeilToInt(st.RemainingSeconds)}s"
                        : "";
                    _missionTitleText.text = $"{statusTag}{def.Title} (+{def.RewardDeben}d){timerPart}";

                    string secPart = def.SecondaryCargo.HasValue
                        ? $" & {st.DeliveredSecondary}/{def.SecondaryTargetQty} {KingdomCatalog.GetCargoInfo(def.SecondaryCargo.Value).DisplayName}"
                        : "";
                    string destName = KingdomCatalog.GetCity(def.DestinationCity).DisplayName;
                    _missionHintText.text =
                        $"{def.Description}\nDest: {destName} | Progress: {st.DeliveredPrimary}/{def.PrimaryTargetQty} {KingdomCatalog.GetCargoInfo(def.PrimaryCargo).DisplayName}{secPart}  {distanceHint}";
                }
                else
                {
                    _missionTitleText.text = "Select a Mission at any City Mission Board";
                    _missionHintText.text = "Walk to a Golden Pillar [Mission Board] and press E (USE).";
                }
            }

            if (_promptBox != null && _promptText != null)
            {
                bool showPrompt = !IsModalOpen && !string.IsNullOrEmpty(contextPrompt);
                _promptBox.SetActive(showPrompt);
                if (showPrompt) _promptText.text = contextPrompt;
            }

            if (_toastBox != null && _toastBox.activeSelf)
            {
                _toastTimer -= UnityEngine.Time.deltaTime;
                if (_toastTimer <= 0f) _toastBox.SetActive(false);
            }

            if (_touchRoot != null)
            {
                bool showTouch = _input.TouchControlsEnabled && !IsModalOpen;
                _touchRoot.SetActive(showTouch);
                if (showTouch)
                {
                    _touchFootRoot.SetActive(mode == TransportMode.OnFoot);
                    _touchVehicleRoot.SetActive(mode != TransportMode.OnFoot);
                }
            }

            _input.BlockGameplayInput = IsModalOpen;
        }

        public void RefreshModal()
        {
            if (_modalRoot == null) return;
            for (int i = 0; i < _modalDynamicItems.Count; i++) Destroy(_modalDynamicItems[i]);
            _modalDynamicItems.Clear();

            if (_activeModal == ModalKind.None)
            {
                _modalRoot.SetActive(false);
                return;
            }

            _modalRoot.SetActive(true);
            var session = _game.Session;
            string cityName = KingdomCatalog.GetCity(_modalCity).DisplayName;

            switch (_activeModal)
            {
                case ModalKind.MissionBoard:
                    _modalTitleText.text = $"{cityName} Mission Board ({session.CompletedMissionCount}/{MissionBoardCatalog.All.Count} Complete)";
                    _modalBodyText.text = "Select a royal contract below. Rewards are paid once upon completion:";
                    foreach (var def in MissionBoardCatalog.All)
                    {
                        var st = session.GetMissionState(def.Id);
                        string orig = KingdomCatalog.GetCity(def.OriginCity).DisplayName;
                        string dest = KingdomCatalog.GetCity(def.DestinationCity).DisplayName;
                        string tag = st.Status switch
                        {
                            MissionStatus.Active => "ACTIVE",
                            MissionStatus.Completed => "DONE",
                            MissionStatus.Failed => "RETRY",
                            _ => "ACCEPT"
                        };
                        string label = $"[{tag}] {def.Title} ({orig}->{dest}, +{def.RewardDeben}d)";
                        AddModalButton(label, () =>
                        {
                            if (st.Status == MissionStatus.Completed) _game.Hud.ShowToast($"{def.Title} already completed!");
                            else { _game.UiAcceptMission(def.Id); RefreshModal(); }
                        });
                    }
                    AddModalButton("Close [Esc]", CloseModal);
                    break;

                case ModalKind.CityMarket:
                    int bG = KingdomCatalog.GetBuyPrice(_modalCity, CargoType.Grain);
                    int bT = KingdomCatalog.GetBuyPrice(_modalCity, CargoType.Timber);
                    int bC = KingdomCatalog.GetBuyPrice(_modalCity, CargoType.Copper);
                    int sG = KingdomCatalog.GetSellPrice(_modalCity, CargoType.Grain);
                    int sT = KingdomCatalog.GetSellPrice(_modalCity, CargoType.Timber);
                    int sC = KingdomCatalog.GetSellPrice(_modalCity, CargoType.Copper);
                    _modalTitleText.text = $"{cityName} Royal Market — Treasury: {session.MoneyDeben}d";
                    _modalBodyText.text =
                        $"Buy: Grain {bG}d | Timber {bT}d | Copper {bC}d\n" +
                        $"Sell: Grain {sG}d | Timber {sT}d | Copper {sC}d\n" +
                        $"Satchel: {session.Satchel.FormatCompactSummary()} | Cart: {session.CartHold.FormatCompactSummary()}";
                    AddModalButton($"Buy 1 Grain ({bG}d)  /  Buy 3 Grain ({bG * 3}d)", () => { _game.UiBuy(_modalCity, CargoType.Grain, 3); RefreshModal(); });
                    AddModalButton($"Buy 2 Cedar Timber ({bT * 2}d)", () => { _game.UiBuy(_modalCity, CargoType.Timber, 2); RefreshModal(); });
                    AddModalButton($"Buy 2 Copper Ingots ({bC * 2}d)", () => { _game.UiBuy(_modalCity, CargoType.Copper, 2); RefreshModal(); });
                    AddModalButton($"Sell All Market Cargo Here ({cityName})", () => { _game.UiSellAllAtCity(_modalCity); RefreshModal(); });
                    AddModalButton("Load Satchel -> Ox-Cart", () => { _game.UiTransferSatchelToCart(); RefreshModal(); });
                    AddModalButton("Close [Esc]", CloseModal);
                    break;

                case ModalKind.WarehouseDelivery:
                    _modalTitleText.text = $"{cityName} Warehouse & Supply Depot";
                    _modalBodyText.text =
                        $"Active Mission: {session.ActiveMissionDef?.Title ?? "None"}\n" +
                        $"Aboard Satchel/Cart/Boat -> Grain:{session.GetTotalOwnedCount(CargoType.Grain)} Timber:{session.GetTotalOwnedCount(CargoType.Timber)} Copper:{session.GetTotalOwnedCount(CargoType.Copper)} Livestock:{session.GetTotalOwnedCount(CargoType.Livestock)}";
                    AddModalButton($"Deliver Active Mission Supplies to {cityName}", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                    AddModalButton("Load Satchel -> Ox-Cart", () => { _game.UiTransferSatchelToCart(); RefreshModal(); });
                    AddModalButton("Close [Esc]", CloseModal);
                    break;

                case ModalKind.LivestockPen:
                    _modalTitleText.text = $"{cityName} Livestock Yard";
                    _modalBodyText.text =
                        $"Animals use 3 capacity units each and require Ox-Cart or Nile Boat transport.\n" +
                        $"Cart: {session.CartHold.GetQuantity(CargoType.Livestock)} Animals ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits}) | Boat: {session.BoatHold.GetQuantity(CargoType.Livestock)} Animals";
                    AddModalButton("Load 1 Livestock onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Livestock, 1, session.CartHold); RefreshModal(); });
                    AddModalButton("Load 2 Livestock onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Livestock, 2, session.CartHold); RefreshModal(); });
                    AddModalButton("Transfer Livestock Cart -> Boat", () => { _game.UiTransferCartToBoat(); RefreshModal(); });
                    AddModalButton($"Deliver Livestock to {cityName} Yard", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                    AddModalButton("Close [Esc]", CloseModal);
                    break;

                case ModalKind.MilitaryPost:
                    _modalTitleText.text = $"{cityName} Military Garrison Post";
                    _modalBodyText.text =
                        $"Soldiers board visibly onto your Ox-Cart or Nile Felucca (2 cap units each).\n" +
                        $"Cart Soldiers: {session.CartHold.GetQuantity(CargoType.Soldiers)} | Boat Soldiers: {session.BoatHold.GetQuantity(CargoType.Soldiers)}";
                    AddModalButton("Muster 2 Nile Soldiers onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Soldiers, 2, session.CartHold); RefreshModal(); });
                    AddModalButton("Muster 4 Soldiers onto Nile Boat", () => { _game.UiCollectSpecial(CargoType.Soldiers, 4, session.BoatHold); RefreshModal(); });
                    AddModalButton($"Deploy Soldiers at {cityName} Garrison", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                    AddModalButton("Close [Esc]", CloseModal);
                    break;

                case ModalKind.HarborTransfer:
                    _modalTitleText.text = $"{cityName} Nile Harbor Transfer";
                    _modalBodyText.text =
                        $"Ox-Cart: {session.CartHold.FormatCompactSummary()} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})\n" +
                        $"Nile Boat: {session.BoatHold.FormatCompactSummary()} ({session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits})\n" +
                        $"Satchel: {session.Satchel.FormatCompactSummary()}";
                    AddModalButton("Transfer All (Satchel + Cart) -> Nile Boat", () => { _game.UiTransferAllToBoat(); RefreshModal(); });
                    AddModalButton("Transfer Boat -> Ox-Cart", () => { _game.UiTransferBoatToCart(); RefreshModal(); });
                    AddModalButton("Board Nile Boat Now", () => { CloseModal(); _game.EnterBoat(); });
                    AddModalButton("Close [Esc]", CloseModal);
                    break;

                case ModalKind.PauseMenu:
                    _modalTitleText.text = "Roads of the Pharaohs — Menu";
                    _modalBodyText.text =
                        $"City: {cityName} | Treasury: {session.MoneyDeben}d | Completed: {session.CompletedMissionCount}/{MissionBoardCatalog.All.Count}\n" +
                        "PC: WASD Move/Drive | Shift Run | RMB Drag Look | E Interact | F Board/Exit | Space Brake\n" +
                        "Touch: Left Stick/Pedals | Drag Right Half Look | USE / BOARD / MISSIONS";
                    AddModalButton("Resume Journey", CloseModal);
                    AddModalButton("Open Mission Board", OpenMissionBoard);
                    AddModalButton($"Audio ({(_game.IsAudioMuted ? "MUTED" : "ON")})", () => { _game.ToggleAudioMute(); RefreshModal(); });
                    AddModalButton($"On-Screen Touch Controls ({(_input.TouchControlsEnabled ? "ON" : "OFF")})", () => { _input.TouchControlsEnabled = !_input.TouchControlsEnabled; RefreshModal(); });
                    AddModalButton("Reset World & Missions", () => { CloseModal(); _game.RestartWorld(); });
                    AddModalButton("Quit Game", () => Application.Quit());
                    break;
            }
        }

        private void BuildUi()
        {
            var cat = VisualAssetCatalog.Instance;
            var canvasGo = new GameObject("PharaohsCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Color bgDark = new Color(0.16f, 0.12f, 0.08f, 0.88f);
            Color parchment = new Color(0.95f, 0.90f, 0.78f, 1f);
            Color gold = new Color(0.96f, 0.79f, 0.32f, 1f);

            var topBar = CreatePanel(canvasGo.transform, "TopStatsBar", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(20f, -68f), new Vector2(-336f, -14f), bgDark, null);
            _topStatsText = CreateText(topBar.transform, "StatsText", "Roads of the Pharaohs", 20, parchment, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f));

            CreateButton(canvasGo.transform, "BtnMissions", "MISSIONS", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-324f, -68f), new Vector2(-174f, -14f), new Color(0.55f, 0.39f, 0.14f, 0.95f), gold, 20, OpenMissionBoard);
            CreateButton(canvasGo.transform, "BtnPause", "MENU", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-164f, -68f), new Vector2(-20f, -14f), new Color(0.45f, 0.30f, 0.16f, 0.95f), parchment, 20, TogglePauseModal);

            var objBox = CreatePanel(canvasGo.transform, "ObjectiveBox", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -214f), new Vector2(640f, -82f), bgDark, null);
            _missionTitleText = CreateText(objBox.transform, "ObjTitle", "Mission", 21, gold, TextAnchor.UpperLeft,
                new Vector2(0f, 0.58f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -8f));
            _missionHintText = CreateText(objBox.transform, "ObjHint", "Objective", 16, parchment, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.60f), new Vector2(14f, 6f), new Vector2(-14f, 0f));

            _promptBox = CreatePanel(canvasGo.transform, "PromptBox", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-260f, 130f), new Vector2(260f, 184f), new Color(0.22f, 0.15f, 0.08f, 0.92f), null);
            _promptText = CreateText(_promptBox.transform, "PromptText", "[E] Interact", 21, gold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _promptBox.SetActive(false);

            _toastBox = CreatePanel(canvasGo.transform, "ToastBox", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-310f, -138f), new Vector2(310f, -84f), new Color(0.14f, 0.28f, 0.16f, 0.95f), null);
            _toastText = CreateText(_toastBox.transform, "ToastText", "", 19, parchment, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            _toastBox.SetActive(false);

            _modalRoot = CreatePanel(canvasGo.transform, "ModalRoot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-460f, -350f), new Vector2(460f, 350f), new Color(0.16f, 0.11f, 0.07f, 0.97f), null);
            _modalTitleText = CreateText(_modalRoot.transform, "ModalTitle", "Title", 25, gold, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.87f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -8f));
            _modalBodyText = CreateText(_modalRoot.transform, "ModalBody", "Body", 18, parchment, TextAnchor.UpperLeft,
                new Vector2(0f, 0.65f), new Vector2(1f, 0.87f), new Vector2(22f, 0f), new Vector2(-22f, -4f));

            var btnArea = new GameObject("ModalButtons");
            btnArea.transform.SetParent(_modalRoot.transform, false);
            var btnRt = btnArea.AddComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.05f, 0.04f);
            btnRt.anchorMax = new Vector2(0.95f, 0.63f);
            btnRt.offsetMin = Vector2.zero;
            btnRt.offsetMax = Vector2.zero;
            var vlg = btnArea.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            _modalButtonsContainer = btnArea.transform;
            _modalRoot.SetActive(false);

            BuildTouchControls(canvasGo.transform, parchment, gold);
        }

        private void BuildTouchControls(Transform canvasTf, Color parchment, Color gold)
        {
            _touchRoot = new GameObject("TouchControlsRoot");
            _touchRoot.transform.SetParent(canvasTf, false);
            var trt = _touchRoot.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var dragGo = new GameObject("CameraDragZone");
            dragGo.transform.SetParent(_touchRoot.transform, false);
            var drt = dragGo.AddComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.45f, 0f);
            drt.anchorMax = new Vector2(1f, 0.88f);
            drt.offsetMin = Vector2.zero;
            drt.offsetMax = Vector2.zero;
            dragGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            dragGo.AddComponent<TouchCameraDragZone>().InputTarget = _input;

            _touchFootRoot = new GameObject("TouchFootRoot");
            _touchFootRoot.transform.SetParent(_touchRoot.transform, false);
            var frt = _touchFootRoot.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;

            var joyBg = CreatePanel(_touchFootRoot.transform, "JoystickBase", Vector2.zero, Vector2.zero,
                new Vector2(44f, 44f), new Vector2(236f, 236f), new Color(0.15f, 0.12f, 0.08f, 0.55f), null);
            var knob = CreatePanel(joyBg.transform, "JoystickKnob", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-38f, -38f), new Vector2(38f, 38f), new Color(0.92f, 0.76f, 0.34f, 0.85f), null);
            var jc = joyBg.AddComponent<TouchJoystickZone>();
            jc.InputTarget = _input;
            jc.Knob = knob.GetComponent<RectTransform>();

            _touchVehicleRoot = new GameObject("TouchVehicleRoot");
            _touchVehicleRoot.transform.SetParent(_touchRoot.transform, false);
            var vrt = _touchVehicleRoot.AddComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;

            CreateHoldButton(_touchVehicleRoot.transform, "BtnSteerLeft", "< LEFT", Vector2.zero, Vector2.zero,
                new Vector2(36f, 48f), new Vector2(164f, 152f), new Color(0.25f, 0.20f, 0.14f, 0.85f), parchment, held => _input.SetTouchSteer(held ? -1f : 0f));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnSteerRight", "RIGHT >", Vector2.zero, Vector2.zero,
                new Vector2(180f, 48f), new Vector2(308f, 152f), new Color(0.25f, 0.20f, 0.14f, 0.85f), parchment, held => _input.SetTouchSteer(held ? 1f : 0f));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnReverse", "REV", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-318f, 48f), new Vector2(-190f, 146f), new Color(0.55f, 0.22f, 0.18f, 0.85f), parchment, held => _input.SetTouchAccel(held ? -1f : 0f));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnAccel", "GO / SAIL", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-174f, 48f), new Vector2(-36f, 168f), new Color(0.22f, 0.52f, 0.28f, 0.90f), parchment, held => _input.SetTouchAccel(held ? 1f : 0f));

            CreateButton(_touchRoot.transform, "BtnTouchInteract", "USE", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-178f, 194f), new Vector2(-36f, 294f), new Color(0.70f, 0.50f, 0.18f, 0.92f), gold, 24, () => _input.TriggerTouchInteract());
            CreateButton(_touchRoot.transform, "BtnTouchBoard", "BOARD", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-334f, 194f), new Vector2(-194f, 294f), new Color(0.24f, 0.44f, 0.62f, 0.92f), parchment, 22, () => _input.TriggerTouchVehicle());
        }

        private void AddModalButton(string label, Action onClick)
        {
            var btn = CreateButton(_modalButtonsContainer, "ModalBtn", label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.42f, 0.30f, 0.16f, 0.96f), new Color(0.98f, 0.93f, 0.80f), 19, () =>
                {
                    _game?.PlayUiClick();
                    onClick?.Invoke();
                });
            _modalDynamicItems.Add(btn.gameObject);
        }

        private static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bg, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var img = go.AddComponent<Image>();
            img.color = bg;
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int size, Color col, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            t.font = _font; t.text = content; t.fontSize = size; t.color = col; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bg, Color textCol, int fontSize, Action onClick)
        {
            var go = CreatePanel(parent, name, aMin, aMax, oMin, oMax, bg, null);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(go.transform, "Label", label, fontSize, textCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f));
            return btn;
        }

        private void CreateHoldButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bg, Color textCol, Action<bool> onHold)
        {
            var go = CreatePanel(parent, name, aMin, aMax, oMin, oMax, bg, null);
            go.AddComponent<TouchHoldButton>().OnHoldChanged = onHold;
            CreateText(go.transform, "Label", label, 20, textCol, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-6f, -4f));
        }
    }
}
