using System;

namespace RoadsOfThePharaohs
{
    public enum GuidanceMode
    {
        Guided = 0,
        Hint = 1,
        Off = 2
    }

    public enum GuideTargetKind
    {
        None = 0,
        Location = 1,
        NpcMerchant = 2,
        OxCart = 3,
        NileBoat = 4,
        DeliveryZone = 5,
        UiControl = 6
    }

    public enum GuideUiControlId
    {
        None = 0,
        MoveControls = 1,
        InteractAction = 2,
        VehicleToggleAction = 3,
        HudCargoButton = 4,
        HudMapButton = 5,
        HudMissionsButton = 6,
        MarketBuyPrimary = 7,
        InventoryTransferToCart = 8,
        InventoryTransferToBoat = 9,
        StationDeliverButton = 10,
        MissionBoardAccept = 11,
        StationCollectButton = 12
    }

    /// <summary>
    /// Control labels synchronized with active PC or Android input bindings so guidance
    /// never hardcodes outdated or platform-wrong button hints.
    /// </summary>
    public readonly struct InputBindingLabels
    {
        public readonly bool TouchMode;
        public readonly string MoveLabel;
        public readonly string CameraLabel;
        public readonly string InteractKey;
        public readonly string VehicleKey;
        public readonly string CargoKey;
        public readonly string MapKey;
        public readonly string BrakeKey;
        public readonly string RunKey;

        public InputBindingLabels(
            bool touchMode,
            string moveLabel,
            string cameraLabel,
            string interactKey,
            string vehicleKey,
            string cargoKey,
            string mapKey,
            string brakeKey,
            string runKey)
        {
            TouchMode = touchMode;
            MoveLabel = moveLabel;
            CameraLabel = cameraLabel;
            InteractKey = interactKey;
            VehicleKey = vehicleKey;
            CargoKey = cargoKey;
            MapKey = mapKey;
            BrakeKey = brakeKey;
            RunKey = runKey;
        }

        public static InputBindingLabels DesktopDefault => new InputBindingLabels(
            touchMode: false,
            moveLabel: "WASD / Arrows",
            cameraLabel: "Right-Mouse Drag",
            interactKey: "E",
            vehicleKey: "F",
            cargoKey: "I",
            mapKey: "M",
            brakeKey: "Space",
            runKey: "Shift");

        public static InputBindingLabels AndroidTouchDefault => new InputBindingLabels(
            touchMode: true,
            moveLabel: "Left Joystick",
            cameraLabel: "Right-Screen Touch Drag",
            interactKey: "USE button",
            vehicleKey: "DRIVE / BOARD button",
            cargoKey: "CARGO button",
            mapKey: "MAP button",
            brakeKey: "BRAKE button",
            runKey: "RUN button");
    }

    /// <summary>
    /// Authoritative runtime state snapshot fed into PharaohGuideEngine for event/state validation.
    /// </summary>
    public struct GuideValidationSnapshot
    {
        public CityId CurrentCity;
        public TransportMode TransportMode;
        public float PlayerMovedDistance;
        public float CameraRotatedDegrees;
        public bool IsMarketOpen;
        public bool IsInventoryOpen;
        public bool IsMissionBoardOpen;
        public bool IsWarehouseOpen;
        public bool IsStationDialogOpen;
        public bool IsAnyModalOpen;
        public ObjectiveStationTarget? NearbyStationTarget;
        public bool IsNearCart;
        public bool IsNearBoat;
        public bool IsAtThebesHarbor;
        public bool IsAtCurrentHarbor;
        public bool IsAtDestinationHarbor;
        public float DistanceToActiveWorldTarget;
    }

    /// <summary>
    /// Resolved instruction state consumed by HUD, WorldGuidanceIndicator, and UiSpotlightController.
    /// </summary>
    public readonly struct GuideActiveInstruction
    {
        public readonly bool IsVisible;
        public readonly bool IsTutorialActive;
        public readonly bool IsPaused;
        public readonly bool UseSpotlight;
        public readonly bool UseWorldGuidance;
        public readonly GuidanceMode Mode;
        public readonly string StageTitle;
        public readonly int StepNumber;
        public readonly int TotalSteps;
        public readonly string InstructionText;
        public readonly string WhyItMattersText;
        public readonly string ActionHintText;
        public readonly GuideTargetKind TargetKind;
        public readonly CityId TargetCity;
        public readonly ObjectiveStationTarget TargetStation;
        public readonly GuideUiControlId SpotlightControl;
        public readonly string TargetUiElementName;

        public GuideActiveInstruction(
            bool isVisible,
            bool isTutorialActive,
            bool isPaused,
            bool useSpotlight,
            bool useWorldGuidance,
            GuidanceMode mode,
            string stageTitle,
            int stepNumber,
            int totalSteps,
            string instructionText,
            string whyItMattersText,
            string actionHintText,
            GuideTargetKind targetKind,
            CityId targetCity,
            ObjectiveStationTarget targetStation,
            GuideUiControlId spotlightControl,
            string targetUiElementName)
        {
            IsVisible = isVisible;
            IsTutorialActive = isTutorialActive;
            IsPaused = isPaused;
            UseSpotlight = useSpotlight;
            UseWorldGuidance = useWorldGuidance;
            Mode = mode;
            StageTitle = stageTitle;
            StepNumber = stepNumber;
            TotalSteps = totalSteps;
            InstructionText = instructionText;
            WhyItMattersText = whyItMattersText;
            ActionHintText = actionHintText;
            TargetKind = targetKind;
            TargetCity = targetCity;
            TargetStation = targetStation;
            SpotlightControl = spotlightControl;
            TargetUiElementName = targetUiElementName;
        }
    }

    /// <summary>
    /// Deterministic, Unity-independent core engine for Pharaoh's Guide:
    /// runs a strictly action-validated 12-step interactive first-time tutorial ("Grain for Abydos")
    /// and seamlessly transitions into dynamic guidance for all 6 multi-city contracts.
    /// </summary>
    public sealed class PharaohGuideEngine
    {
        public const int TutorialTotalSteps = 12;
        public const string TutorialMissionId = "m_agri_abydos";
        public const int TutorialGrainQty = 3;

        public GuidanceMode Mode { get; set; } = GuidanceMode.Guided;
        public bool TutorialCompleted { get; private set; }
        public bool TutorialPaused { get; private set; }
        public int TutorialStepIndex { get; private set; }

        public event Action OnGuideChanged;

        public void ResetForNewJourney(GuidanceMode initialMode = GuidanceMode.Guided)
        {
            Mode = initialMode;
            TutorialCompleted = false;
            TutorialPaused = false;
            TutorialStepIndex = 0;
            OnGuideChanged?.Invoke();
        }

        public void PauseTutorial()
        {
            if (TutorialCompleted || TutorialPaused) return;
            TutorialPaused = true;
            OnGuideChanged?.Invoke();
        }

        public void ResumeTutorial()
        {
            if (TutorialCompleted || !TutorialPaused) return;
            TutorialPaused = false;
            OnGuideChanged?.Invoke();
        }

        public void SkipCurrentStep()
        {
            if (TutorialCompleted) return;
            if (TutorialStepIndex < TutorialTotalSteps - 1)
            {
                TutorialStepIndex++;
            }
            else
            {
                TutorialCompleted = true;
                TutorialStepIndex = TutorialTotalSteps;
                TutorialPaused = false;
            }
            OnGuideChanged?.Invoke();
        }

        public void SkipTutorialAll()
        {
            if (TutorialCompleted && !TutorialPaused) return;
            TutorialCompleted = true;
            TutorialPaused = false;
            TutorialStepIndex = TutorialTotalSteps;
            OnGuideChanged?.Invoke();
        }

        public void ReplayTutorial()
        {
            TutorialCompleted = false;
            TutorialPaused = false;
            TutorialStepIndex = 0;
            if (Mode == GuidanceMode.Off) Mode = GuidanceMode.Guided;
            OnGuideChanged?.Invoke();
        }

        public void WriteToSnapshot(SessionSnapshot snap)
        {
            if (snap == null) return;
            snap.TutorialCompleted = TutorialCompleted;
            snap.TutorialStepIndex = TutorialStepIndex;
            snap.TutorialPaused = TutorialPaused;
        }

        public void RestoreFromSnapshot(SessionSnapshot snap, PharaohRoadSession session)
        {
            if (snap == null)
            {
                ResetForNewJourney(Mode);
                return;
            }

            TutorialCompleted = snap.TutorialCompleted;
            TutorialPaused = snap.TutorialPaused;
            TutorialStepIndex = Math.Max(0, Math.Min(TutorialTotalSteps, snap.TutorialStepIndex));

            // Respect completed initial mission in legacy or completed saves so finished players aren't re-tutorialized.
            var introState = session?.GetMissionState(TutorialMissionId);
            if (!TutorialCompleted && introState != null && introState.Status == MissionStatus.Completed)
            {
                TutorialCompleted = true;
                TutorialStepIndex = TutorialTotalSteps;
                TutorialPaused = false;
            }

            OnGuideChanged?.Invoke();
        }

        /// <summary>
        /// Evaluates current gameplay + session state, advancing tutorial steps ONLY when
        /// real underlying actions have succeeded (never merely from button clicks).
        /// </summary>
        public GuideActiveInstruction Evaluate(
            PharaohRoadSession session,
            in GuideValidationSnapshot snap,
            in InputBindingLabels bindings)
        {
            if (session == null)
            {
                return HiddenInstruction();
            }

            var introMission = session.GetMissionState(TutorialMissionId);
            bool introCompleted = introMission != null && introMission.Status == MissionStatus.Completed;
            bool runningIntroTutorial = !TutorialCompleted
                && session.ActiveMissionId == TutorialMissionId
                && (Mode == GuidanceMode.Guided || Mode == GuidanceMode.Hint);

            if (!TutorialCompleted && introCompleted)
            {
                TutorialCompleted = true;
                TutorialStepIndex = TutorialTotalSteps;
                TutorialPaused = false;
                OnGuideChanged?.Invoke();
                runningIntroTutorial = false;
            }

            if (Mode == GuidanceMode.Off)
            {
                return HiddenInstruction();
            }

            if (runningIntroTutorial && !TutorialPaused)
            {
                AdvanceValidatedTutorialSteps(session, in snap);
                if (TutorialCompleted)
                {
                    runningIntroTutorial = false;
                }
            }

            if (runningIntroTutorial)
            {
                return BuildTutorialInstruction(session, in snap, in bindings);
            }

            return BuildDynamicMissionInstruction(session, in snap, in bindings);
        }

        private void AdvanceValidatedTutorialSteps(PharaohRoadSession session, in GuideValidationSnapshot snap)
        {
            int ownedGrain = session.GetTotalOwnedCount(CargoType.Grain);
            int cartOrBoatGrain = session.CartHold.GetQuantity(CargoType.Grain) + session.BoatHold.GetQuantity(CargoType.Grain);
            int boatGrain = session.BoatHold.GetQuantity(CargoType.Grain);
            var introState = session.GetMissionState(TutorialMissionId);
            bool missionDone = introState != null && introState.Status == MissionStatus.Completed;

            int before = TutorialStepIndex;

            // Evaluate sequentially from current step using real verified state (supports natural catch-up if player leaps ahead).
            bool advanced = true;
            while (advanced && !TutorialCompleted)
            {
                advanced = false;
                switch (TutorialStepIndex)
                {
                    case 0: // Stage A: Move & look around
                        if ((snap.PlayerMovedDistance >= 2.0f && snap.CameraRotatedDegrees >= 10.0f) || snap.PlayerMovedDistance >= 6.0f || snap.IsMarketOpen || ownedGrain >= TutorialGrainQty)
                        {
                            TutorialStepIndex = 1;
                            advanced = true;
                        }
                        break;

                    case 1: // Stage B1: Approach Thebes Market
                        if ((snap.CurrentCity == CityId.Thebes && snap.NearbyStationTarget == ObjectiveStationTarget.CityMarket)
                            || snap.IsMarketOpen || ownedGrain >= TutorialGrainQty)
                        {
                            TutorialStepIndex = 2;
                            advanced = true;
                        }
                        break;

                    case 2: // Stage B2: Open Market
                        if (snap.IsMarketOpen || ownedGrain >= TutorialGrainQty)
                        {
                            TutorialStepIndex = 3;
                            advanced = true;
                        }
                        break;

                    case 3: // Stage C: Purchase 3 Emmer Grain (validates actual inventory increase)
                        if (ownedGrain >= TutorialGrainQty || missionDone)
                        {
                            TutorialStepIndex = 4;
                            advanced = true;
                        }
                        break;

                    case 4: // Stage D1: Open Cargo & Inventory
                        if (snap.IsInventoryOpen || cartOrBoatGrain >= TutorialGrainQty || missionDone)
                        {
                            TutorialStepIndex = 5;
                            advanced = true;
                        }
                        break;

                    case 5: // Stage D2: Load Grain onto Ox-Cart
                        if (cartOrBoatGrain >= TutorialGrainQty || snap.TransportMode == TransportMode.SailingBoat || missionDone)
                        {
                            TutorialStepIndex = 6;
                            advanced = true;
                        }
                        break;

                    case 6: // Stage E1: Mount Ox-Cart
                        if (snap.TransportMode == TransportMode.DrivingCart || snap.TransportMode == TransportMode.SailingBoat || snap.IsAtThebesHarbor || boatGrain >= TutorialGrainQty || missionDone)
                        {
                            TutorialStepIndex = 7;
                            advanced = true;
                        }
                        break;

                    case 7: // Stage E2: Drive Cart to Thebes Harbor
                        if (snap.IsAtThebesHarbor || snap.TransportMode == TransportMode.SailingBoat || boatGrain >= TutorialGrainQty || snap.IsAtDestinationHarbor || missionDone)
                        {
                            TutorialStepIndex = 8;
                            advanced = true;
                        }
                        break;

                    case 8: // Stage F1: Transfer cargo to Nile Boat
                        if (boatGrain >= TutorialGrainQty || snap.IsAtDestinationHarbor || missionDone)
                        {
                            TutorialStepIndex = 9;
                            advanced = true;
                        }
                        break;

                    case 9: // Stage F2: Board the Nile Boat
                        if (snap.TransportMode == TransportMode.SailingBoat || snap.IsAtDestinationHarbor || (snap.CurrentCity == CityId.Abydos && cartOrBoatGrain > 0) || missionDone)
                        {
                            TutorialStepIndex = 10;
                            advanced = true;
                        }
                        break;

                    case 10: // Stage F3: Sail north to Abydos Harbor
                        if (snap.IsAtDestinationHarbor || (snap.CurrentCity == CityId.Abydos && snap.TransportMode == TransportMode.OnFoot && snap.DistanceToActiveWorldTarget <= 18f) || missionDone)
                        {
                            TutorialStepIndex = 11;
                            advanced = true;
                        }
                        break;

                    case 11: // Stage G: Deliver cargo at Abydos Warehouse & collect reward
                        if (missionDone)
                        {
                            TutorialCompleted = true;
                            TutorialStepIndex = TutorialTotalSteps;
                            TutorialPaused = false;
                            advanced = false;
                        }
                        break;
                }
            }

            if (TutorialStepIndex != before || TutorialCompleted)
            {
                OnGuideChanged?.Invoke();
            }
        }

        private GuideActiveInstruction BuildTutorialInstruction(
            PharaohRoadSession session,
            in GuideValidationSnapshot snap,
            in InputBindingLabels bindings)
        {
            bool allowSpotlight = Mode == GuidanceMode.Guided && !TutorialPaused;
            if (TutorialPaused)
            {
                return new GuideActiveInstruction(
                    isVisible: true,
                    isTutorialActive: true,
                    isPaused: true,
                    useSpotlight: false,
                    useWorldGuidance: Mode != GuidanceMode.Off,
                    mode: Mode,
                    stageTitle: "PHARAOH'S GUIDE — PAUSED",
                    stepNumber: TutorialStepIndex + 1,
                    totalSteps: TutorialTotalSteps,
                    instructionText: "Tutorial guidance is paused. Explore freely or press Resume when ready.",
                    whyItMattersText: "The royal guide tracks your progress automatically.",
                    actionHintText: "Press Resume or open Pause Menu to manage guidance.",
                    targetKind: GuideTargetKind.None,
                    targetCity: CityId.Thebes,
                    targetStation: ObjectiveStationTarget.CityMarket,
                    spotlightControl: GuideUiControlId.None,
                    targetUiElementName: "Paused");
            }

            int ownedGrain = session.GetTotalOwnedCount(CargoType.Grain);
            int remainingBuy = Math.Max(0, TutorialGrainQty - ownedGrain);
            int cartOrBoatGrain = session.CartHold.GetQuantity(CargoType.Grain) + session.BoatHold.GetQuantity(CargoType.Grain);
            int remainingCart = Math.Max(0, TutorialGrainQty - cartOrBoatGrain);
            int boatGrain = session.BoatHold.GetQuantity(CargoType.Grain);
            int remainingBoat = Math.Max(0, TutorialGrainQty - boatGrain);

            switch (TutorialStepIndex)
            {
                case 0:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight && bindings.TouchMode,
                        true, Mode,
                        "STAGE A · ORIENTATION",
                        1, TutorialTotalSteps,
                        $"Move with {bindings.MoveLabel} and turn the view with {bindings.CameraLabel}.",
                        "Learn your movement and camera view before visiting Thebes Market.",
                        $"Move a short distance & rotate camera ({Math.Min(100, (int)(snap.PlayerMovedDistance * 50f))}%).",
                        GuideTargetKind.NpcMerchant,
                        CityId.Thebes,
                        ObjectiveStationTarget.CityMarket,
                        bindings.TouchMode ? GuideUiControlId.MoveControls : GuideUiControlId.None,
                        bindings.TouchMode ? "TouchMoveStick" : "Movement & Camera");

                case 1:
                    return new GuideActiveInstruction(
                        true, true, false,
                        false,
                        true, Mode,
                        "STAGE B · FIND MERCHANT",
                        2, TutorialTotalSteps,
                        "Walk toward the golden marker to reach the Thebes Grain Merchant.",
                        "Markets let you purchase Nile crops and raw trade commodities.",
                        $"Follow the golden beam & ground ring ({snap.DistanceToActiveWorldTarget:0}m away).",
                        GuideTargetKind.NpcMerchant,
                        CityId.Thebes,
                        ObjectiveStationTarget.CityMarket,
                        GuideUiControlId.None,
                        "Thebes Market Stall");

                case 2:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight && bindings.TouchMode,
                        true, Mode,
                        "STAGE B · TALK TO MERCHANT",
                        3, TutorialTotalSteps,
                        $"Stand beside the Thebes Merchant and use {bindings.InteractKey} to open the Market.",
                        "All city trades happen through local merchants in each settlement.",
                        $"Contextual action: {bindings.InteractKey} -> Open Thebes Market",
                        GuideTargetKind.NpcMerchant,
                        CityId.Thebes,
                        ObjectiveStationTarget.CityMarket,
                        GuideUiControlId.InteractAction,
                        bindings.TouchMode ? "TouchUseBtn" : "InteractPrompt");

                case 3:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight,
                        !snap.IsMarketOpen, Mode,
                        "STAGE C · BUY EMMER GRAIN",
                        4, TutorialTotalSteps,
                        snap.IsMarketOpen
                            ? $"Select Emmer Grain (+1) and buy {remainingBuy} more sack(s) to fulfill your Abydos contract."
                            : $"Re-open Thebes Market ({bindings.InteractKey}) and buy {remainingBuy} Emmer Grain.",
                        "Thebes grain costs 12 Deben; Abydos pays a 90 Deben royal reward.",
                        snap.IsMarketOpen
                            ? $"Click Emmer Grain Buy button ({ownedGrain}/{TutorialGrainQty} owned, {session.MoneyDeben}d)"
                            : $"Use {bindings.InteractKey} at Thebes Market",
                        snap.IsMarketOpen ? GuideTargetKind.UiControl : GuideTargetKind.NpcMerchant,
                        CityId.Thebes,
                        ObjectiveStationTarget.CityMarket,
                        snap.IsMarketOpen ? GuideUiControlId.MarketBuyPrimary : GuideUiControlId.InteractAction,
                        snap.IsMarketOpen ? "MarketGrainBuyBtn" : "TouchUseBtn");

                case 4:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight,
                        false, Mode,
                        "STAGE D · OPEN CARGO HOLD",
                        5, TutorialTotalSteps,
                        $"Close the market if open, then open Cargo & Inventory ({bindings.CargoKey}).",
                        "Your personal satchel holds heavy goods temporarily; vehicles haul larger loads.",
                        $"Select CARGO ({bindings.CargoKey}) in the top bar.",
                        GuideTargetKind.UiControl,
                        CityId.Thebes,
                        ObjectiveStationTarget.CityMarket,
                        GuideUiControlId.HudCargoButton,
                        "TopCargoButton");

                case 5:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight,
                        false, Mode,
                        "STAGE D · LOAD THE OX-CART",
                        6, TutorialTotalSteps,
                        snap.IsInventoryOpen
                            ? $"Transfer {remainingCart} Emmer Grain from Satchel to your Ox-Cart hold."
                            : $"Open Cargo ({bindings.CargoKey}) and move {remainingCart} Grain into your Ox-Cart.",
                        "Loaded cargo stacks visibly on your cart bed and increases safe hauling capacity.",
                        snap.IsInventoryOpen
                            ? $"Click 'To Cart' transfer ({cartOrBoatGrain}/{TutorialGrainQty} loaded)"
                            : $"Select CARGO ({bindings.CargoKey})",
                        GuideTargetKind.UiControl,
                        CityId.Thebes,
                        ObjectiveStationTarget.CityMarket,
                        snap.IsInventoryOpen ? GuideUiControlId.InventoryTransferToCart : GuideUiControlId.HudCargoButton,
                        snap.IsInventoryOpen ? "InventoryCartTransferBtn" : "TopCargoButton");

                case 6:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight && bindings.TouchMode && !snap.IsAnyModalOpen && snap.IsNearCart,
                        true, Mode,
                        "STAGE E · MOUNT THE OX-CART",
                        7, TutorialTotalSteps,
                        snap.IsAnyModalOpen
                            ? "Close open panels, walk to your loaded Ox-Cart, then mount it."
                            : $"Approach the wooden Ox-Cart and use {bindings.VehicleKey} to take the reins.",
                        "The Ox-Cart carries cargo rapidly along desert roads down to the Nile harbor.",
                        $"Press/Tap {bindings.VehicleKey} near the Ox-Cart",
                        GuideTargetKind.OxCart,
                        CityId.Thebes,
                        ObjectiveStationTarget.HarborTransfer,
                        bindings.TouchMode ? GuideUiControlId.VehicleToggleAction : GuideUiControlId.None,
                        bindings.TouchMode ? "TouchDriveBtn" : "OxCart");

                case 7:
                    return new GuideActiveInstruction(
                        true, true, false,
                        false,
                        true, Mode,
                        "STAGE E · DRIVE TO THEBES HARBOR",
                        8, TutorialTotalSteps,
                        $"Drive the Ox-Cart ({bindings.MoveLabel}, brake {bindings.BrakeKey}) north toward Thebes Harbor pier.",
                        "Nile cargo feluccas connect river cities much faster than overland travel.",
                        $"Follow the golden arrows to Thebes Harbor ({snap.DistanceToActiveWorldTarget:0}m)",
                        GuideTargetKind.Location,
                        CityId.Thebes,
                        ObjectiveStationTarget.HarborTransfer,
                        GuideUiControlId.None,
                        "Thebes Harbor Pier");

                case 8:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight,
                        true, Mode,
                        "STAGE F · LOAD THE NILE BOAT",
                        9, TutorialTotalSteps,
                        snap.IsInventoryOpen
                            ? $"Transfer {remainingBoat} Emmer Grain into the Nile Boat hold so all cargo sails with you."
                            : $"Open Cargo ({bindings.CargoKey}) at the harbor and load {remainingBoat} Grain onto the Nile Boat.",
                        "Stowing cargo inside the boat hold moves freight visibly onto the deck for river shipping.",
                        snap.IsInventoryOpen
                            ? $"Click 'To Boat' transfer ({boatGrain}/{TutorialGrainQty} aboard)"
                            : $"Open CARGO ({bindings.CargoKey}) -> To Boat",
                        GuideTargetKind.UiControl,
                        CityId.Thebes,
                        ObjectiveStationTarget.HarborTransfer,
                        snap.IsInventoryOpen ? GuideUiControlId.InventoryTransferToBoat : GuideUiControlId.HudCargoButton,
                        snap.IsInventoryOpen ? "InventoryBoatTransferBtn" : "TopCargoButton");

                case 9:
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight && bindings.TouchMode && !snap.IsAnyModalOpen && snap.IsNearBoat,
                        true, Mode,
                        "STAGE F · BOARD THE NILE BOAT",
                        10, TutorialTotalSteps,
                        snap.TransportMode == TransportMode.DrivingCart
                            ? $"Dismount the Ox-Cart ({bindings.VehicleKey}), walk onto the pier beside the felucca, and use {bindings.VehicleKey} to board."
                            : $"Approach the Nile Boat beside the pier and use {bindings.VehicleKey} to embark.",
                        "River feluccas navigate the Nile current between Edfu, Thebes, Abydos, and Memphis.",
                        $"Use {bindings.VehicleKey} beside the Nile Boat",
                        GuideTargetKind.NileBoat,
                        CityId.Thebes,
                        ObjectiveStationTarget.HarborTransfer,
                        bindings.TouchMode ? GuideUiControlId.VehicleToggleAction : GuideUiControlId.None,
                        bindings.TouchMode ? "TouchDriveBtn" : "NileBoat");

                case 10:
                    return new GuideActiveInstruction(
                        true, true, false,
                        false,
                        true, Mode,
                        "STAGE F · SAIL NORTH TO ABYDOS",
                        11, TutorialTotalSteps,
                        $"Sail north on the Nile ({bindings.MoveLabel}) until you enter the glowing Abydos Harbor zone.",
                        "Harbor arrival zones accept your vessel smoothly as soon as you enter the marked river basin.",
                        $"Steer along the Nile markers to Abydos Harbor ({snap.DistanceToActiveWorldTarget:0}m)",
                        GuideTargetKind.Location,
                        CityId.Abydos,
                        ObjectiveStationTarget.HarborTransfer,
                        GuideUiControlId.None,
                        "Abydos Harbor");

                default: // case 11
                    bool canDeliver = snap.IsWarehouseOpen || snap.IsStationDialogOpen;
                    return new GuideActiveInstruction(
                        true, true, false,
                        allowSpotlight && (canDeliver || bindings.TouchMode),
                        !canDeliver, Mode,
                        "STAGE G · DELIVER & COLLECT REWARD",
                        12, TutorialTotalSteps,
                        canDeliver
                            ? "Select Deliver Cargo to fulfill Grain for Abydos and claim +90 Deben!"
                            : (snap.TransportMode == TransportMode.SailingBoat
                                ? $"Disembark at Abydos Pier ({bindings.VehicleKey}) and follow the golden beam to Abydos Warehouse."
                                : $"Walk into the marked Abydos Warehouse and use {bindings.InteractKey} to deliver."),
                        "Completing a contract credits Deben to your treasury and unlocks new royal routes.",
                        canDeliver
                            ? "Click Deliver Cargo button"
                            : (snap.TransportMode == TransportMode.SailingBoat ? $"Press/Tap {bindings.VehicleKey} to disembark" : $"Press/Tap {bindings.InteractKey} at Abydos Warehouse"),
                        canDeliver ? GuideTargetKind.UiControl : GuideTargetKind.DeliveryZone,
                        CityId.Abydos,
                        ObjectiveStationTarget.WarehouseDelivery,
                        canDeliver ? GuideUiControlId.StationDeliverButton : (bindings.TouchMode && snap.NearbyStationTarget == ObjectiveStationTarget.WarehouseDelivery ? GuideUiControlId.InteractAction : GuideUiControlId.None),
                        canDeliver ? "StationDeliverBtn" : "Abydos Warehouse");
            }
        }

        private GuideActiveInstruction BuildDynamicMissionInstruction(
            PharaohRoadSession session,
            in GuideValidationSnapshot snap,
            in InputBindingLabels bindings)
        {
            var step = session.GetActiveObjectiveStep(snap.CurrentCity);
            bool allowSpotlight = Mode == GuidanceMode.Guided;

            if (step.AllMissionsCompleted)
            {
                return new GuideActiveInstruction(
                    true, false, false, false, false, Mode,
                    "PHARAOH'S GUIDE · TRIUMPH",
                    0, 0,
                    "All 6 Royal Nile contracts are complete! Explore freely or replay the tutorial from Pause Menu.",
                    "Your merchant house commands trade from Edfu to Memphis.",
                    $"Treasury: {session.MoneyDeben} Deben",
                    GuideTargetKind.None,
                    snap.CurrentCity,
                    ObjectiveStationTarget.MissionBoard,
                    GuideUiControlId.None,
                    "AllComplete");
            }

            if (step.IsFailed)
            {
                return new GuideActiveInstruction(
                    true, false, false, allowSpotlight, true, Mode,
                    "PHARAOH'S GUIDE · RETRY CONTRACT",
                    0, 0,
                    $"Time expired for '{step.MissionTitle}'. Open the Mission Board ({bindings.InteractKey} at board) to accept it again.",
                    "Urgent contracts must arrive before their Nile sandglass runs out.",
                    $"Approach a Mission Board or tap MISSIONS",
                    GuideTargetKind.Location,
                    snap.CurrentCity,
                    ObjectiveStationTarget.MissionBoard,
                    GuideUiControlId.HudMissionsButton,
                    "TopMissionsButton");
            }

            if (!step.HasActiveMission)
            {
                return new GuideActiveInstruction(
                    true, false, false, allowSpotlight && snap.IsMissionBoardOpen, true, Mode,
                    "PHARAOH'S GUIDE · NEXT CONTRACT",
                    0, 0,
                    snap.IsMissionBoardOpen
                        ? "Choose an available contract card and press Accept Contract."
                        : $"Visit the nearest Mission Board ({bindings.InteractKey}) or open MISSIONS to accept your next contract.",
                    "New contracts span agricultural grain, livestock herds, timber/copper trade, and garrison deployment.",
                    snap.IsMissionBoardOpen ? "Click Accept Contract on a Mission Card" : $"Press {bindings.InteractKey} at Mission Board",
                    snap.IsMissionBoardOpen ? GuideTargetKind.UiControl : GuideTargetKind.Location,
                    snap.CurrentCity,
                    ObjectiveStationTarget.MissionBoard,
                    snap.IsMissionBoardOpen ? GuideUiControlId.MissionBoardAccept : GuideUiControlId.HudMissionsButton,
                    snap.IsMissionBoardOpen ? "MissionAcceptBtn" : "TopMissionsButton");
            }

            var def = session.ActiveMissionDef;
            bool needTravelBetweenCities = def != null && snap.CurrentCity != step.TargetCity;
            bool isDeliveryPhase = def != null
                && step.TargetCity == def.DestinationCity
                && def.Type != MissionType.MarketProcurement
                && (step.TargetStation == ObjectiveStationTarget.WarehouseDelivery
                    || step.TargetStation == ObjectiveStationTarget.LivestockPen
                    || step.TargetStation == ObjectiveStationTarget.MilitaryPost
                    || (def.Type == MissionType.TimberCopperTrade && step.TargetStation == ObjectiveStationTarget.CityMarket));

            if (needTravelBetweenCities)
            {
                if (snap.IsMarketOpen || snap.IsStationDialogOpen)
                {
                    return new GuideActiveInstruction(
                        true, false, false, allowSpotlight, false, Mode,
                        $"ACTIVE MISSION · {step.MissionTitle.ToUpperInvariant()}",
                        0, 0,
                        $"Proceed to {KingdomCatalog.GetCity(step.TargetCity).DisplayName} (tap the highlighted Travel button or close menu).",
                        step.StepText,
                        $"Travel to {KingdomCatalog.GetCity(step.TargetCity).DisplayName}",
                        GuideTargetKind.UiControl,
                        step.TargetCity,
                        step.TargetStation,
                        GuideUiControlId.StationDeliverButton,
                        "TravelToTargetBtn");
                }

                // Guide player efficiently between cities using Boat on Nile or harbor
                if (snap.TransportMode == TransportMode.SailingBoat)
                {
                    return new GuideActiveInstruction(
                        true, false, false, false, true, Mode,
                        $"ACTIVE MISSION · {step.MissionTitle.ToUpperInvariant()}",
                        0, 0,
                        $"Sail along the Nile ({bindings.MoveLabel}) to {KingdomCatalog.GetCity(step.TargetCity).DisplayName} Harbor.",
                        step.StepText,
                        $"Target Harbor: {KingdomCatalog.GetCity(step.TargetCity).DisplayName} ({snap.DistanceToActiveWorldTarget:0}m)",
                        GuideTargetKind.Location,
                        step.TargetCity,
                        ObjectiveStationTarget.HarborTransfer,
                        GuideUiControlId.None,
                        "DestinationHarbor");
                }

                if (snap.IsAtCurrentHarbor || (snap.CurrentCity == CityId.Thebes && snap.IsAtThebesHarbor) || snap.IsNearBoat)
                {
                    return new GuideActiveInstruction(
                        true, false, false, allowSpotlight && bindings.TouchMode, true, Mode,
                        $"ACTIVE MISSION · {step.MissionTitle.ToUpperInvariant()}",
                        0, 0,
                        $"Board the Nile Boat ({bindings.VehicleKey}) to travel swiftly to {KingdomCatalog.GetCity(step.TargetCity).DisplayName}.",
                        step.StepText,
                        $"Use {bindings.VehicleKey} beside the felucca",
                        GuideTargetKind.NileBoat,
                        snap.CurrentCity,
                        ObjectiveStationTarget.HarborTransfer,
                        bindings.TouchMode ? GuideUiControlId.VehicleToggleAction : GuideUiControlId.None,
                        "TouchDriveBtn");
                }

                return new GuideActiveInstruction(
                    true, false, false, false, true, Mode,
                    $"ACTIVE MISSION · {step.MissionTitle.ToUpperInvariant()}",
                    0, 0,
                    $"Head to {KingdomCatalog.GetCity(snap.CurrentCity).DisplayName} Harbor ({bindings.MoveLabel}) or use MAP -> Travel Here for {KingdomCatalog.GetCity(step.TargetCity).DisplayName}.",
                    step.StepText,
                    $"Route: {step.RouteLabel} ({snap.DistanceToActiveWorldTarget:0}m)",
                    GuideTargetKind.Location,
                    snap.CurrentCity,
                    ObjectiveStationTarget.HarborTransfer,
                    GuideUiControlId.None,
                    "LocalHarbor");
            }

            // Already in TargetCity!
            if (snap.TransportMode == TransportMode.SailingBoat && snap.DistanceToActiveWorldTarget > 6f)
            {
                return new GuideActiveInstruction(
                    true, false, false, allowSpotlight && bindings.TouchMode, true, Mode,
                    $"ACTIVE MISSION · {step.MissionTitle.ToUpperInvariant()}",
                    0, 0,
                    $"Disembark at the harbor ({bindings.VehicleKey}) and follow the marker into {KingdomCatalog.GetCity(step.TargetCity).DisplayName}.",
                    step.StepText,
                    $"Use {bindings.VehicleKey} to step ashore",
                    GuideTargetKind.DeliveryZone,
                    step.TargetCity,
                    step.TargetStation,
                    bindings.TouchMode ? GuideUiControlId.VehicleToggleAction : GuideUiControlId.None,
                    "TouchDriveBtn");
            }

            bool dialogOpen = snap.IsMarketOpen || snap.IsWarehouseOpen || snap.IsStationDialogOpen;
            GuideUiControlId modalControl = GuideUiControlId.None;
            string modalHint = $"Follow golden indicator ({snap.DistanceToActiveWorldTarget:0}m) -> {bindings.InteractKey}";
            if (dialogOpen)
            {
                if (!isDeliveryPhase && step.TargetStation == ObjectiveStationTarget.CityMarket)
                {
                    modalControl = GuideUiControlId.MarketBuyPrimary;
                    modalHint = "Buy required cargo from this merchant";
                }
                else if (!isDeliveryPhase && (step.TargetStation == ObjectiveStationTarget.LivestockPen || step.TargetStation == ObjectiveStationTarget.MilitaryPost))
                {
                    modalControl = GuideUiControlId.StationCollectButton;
                    modalHint = step.TargetStation == ObjectiveStationTarget.LivestockPen
                        ? "Load livestock onto your vehicle"
                        : "Muster soldiers onto your vehicle";
                }
                else
                {
                    modalControl = GuideUiControlId.StationDeliverButton;
                    modalHint = "Confirm delivery / sale to complete contract";
                }
            }
            else if (bindings.TouchMode && snap.NearbyStationTarget == step.TargetStation)
            {
                modalControl = GuideUiControlId.InteractAction;
            }

            GuideTargetKind kind = dialogOpen
                ? GuideTargetKind.UiControl
                : (step.TargetStation == ObjectiveStationTarget.CityMarket && !isDeliveryPhase
                    ? GuideTargetKind.NpcMerchant
                    : GuideTargetKind.DeliveryZone);

            return new GuideActiveInstruction(
                true, false, false, allowSpotlight && modalControl != GuideUiControlId.None, !dialogOpen, Mode,
                $"ACTIVE MISSION · {step.MissionTitle.ToUpperInvariant()}",
                0, 0,
                step.StepText,
                $"Contract Reward: +{step.RewardDeben} Deben",
                modalHint,
                kind,
                step.TargetCity,
                step.TargetStation,
                modalControl,
                modalControl.ToString());
        }

        private GuideActiveInstruction HiddenInstruction()
        {
            return new GuideActiveInstruction(
                false, false, TutorialPaused, false, false, Mode,
                string.Empty, 0, 0, string.Empty, string.Empty, string.Empty,
                GuideTargetKind.None, CityId.Thebes, ObjectiveStationTarget.MissionBoard,
                GuideUiControlId.None, string.Empty);
        }
    }
}
