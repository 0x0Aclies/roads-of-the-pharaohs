using NUnit.Framework;
using RoadsOfThePharaohs;

namespace RoadsOfThePharaohs.Tests
{
    [TestFixture]
    public sealed class RoadsOfThePharaohsTests
    {
        [Test]
        public void AllSixMissions_CompleteThroughRealStateAndPayExactOnceRewards()
        {
            var session = new PharaohRoadSession();
            Assert.That(session.MoneyDeben, Is.EqualTo(260));
            Assert.That(MissionBoardCatalog.All.Count, Is.EqualTo(6));

            // 1. Agricultural Supply: Grain for Abydos (starts active)
            Assert.That(session.ActiveMissionDef.Id, Is.EqualTo("m_agri_abydos"));
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, session.Satchel, out string err), Is.True, err);
            Assert.That(session.TransferAll(session.Satchel, session.CartHold), Is.EqualTo(3));
            int d1 = session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool comp1, out _);
            Assert.That(d1, Is.EqualTo(3));
            Assert.That(comp1, Is.True);
            Assert.That(session.GetMissionState("m_agri_abydos").RewardPaid, Is.True);
            int moneyAfterM1 = session.MoneyDeben; // 260 - 36 + 90 = 314

            // Duplicate delivery cannot repay
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool dup1, out _), Is.EqualTo(0));
            Assert.That(dup1, Is.False);
            Assert.That(session.MoneyDeben, Is.EqualTo(moneyAfterM1));

            // 2. Livestock Transport: Royal Herd to Edfu
            Assert.That(session.AcceptMission("m_livestock_edfu", out _), Is.True);
            Assert.That(session.TryCollectSpecialUnit(CargoType.Livestock, 2, session.CartHold, out err), Is.True, err);
            Assert.That(session.CartHold.UsedCapacityUnits, Is.EqualTo(6)); // 2 * 3 cap
            Assert.That(session.TransferAll(session.CartHold, session.BoatHold), Is.EqualTo(2));
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Edfu, out bool comp2, out _), Is.EqualTo(2));
            Assert.That(comp2, Is.True);

            // 3. Timber & Copper Trade: Cedar & Copper for Memphis (sold at Memphis Market)
            Assert.That(session.AcceptMission("m_trade_memphis", out _), Is.True);
            Assert.That(session.TryBuyCommodity(CityId.Abydos, CargoType.Timber, 2, session.CartHold, out err), Is.True, err);
            Assert.That(session.TryBuyCommodity(CityId.Abydos, CargoType.Copper, 2, session.CartHold, out err), Is.True, err);
            Assert.That(session.TrySellCommodity(CityId.Memphis, CargoType.Timber, 2, session.CartHold, out int revT, out _), Is.True);
            Assert.That(session.TrySellCommodity(CityId.Memphis, CargoType.Copper, 2, session.CartHold, out int revC, out _), Is.True);
            Assert.That(revT, Is.EqualTo(2 * 36));
            Assert.That(revC, Is.EqualTo(2 * 48));
            Assert.That(session.GetMissionState("m_trade_memphis").Status, Is.EqualTo(MissionStatus.Completed));

            // 4. Military Reinforcement: Garrison Reinforcement (4 Soldiers -> Memphis)
            Assert.That(session.AcceptMission("m_military_memphis", out _), Is.True);
            Assert.That(session.TryCollectSpecialUnit(CargoType.Soldiers, 4, session.BoatHold, out err), Is.True, err);
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Memphis, out bool comp4, out _), Is.EqualTo(4));
            Assert.That(comp4, Is.True);

            // 5. Urgent Delivery: Urgent Flood Relief (Edfu -> Abydos within 180s)
            Assert.That(session.AcceptMission("m_urgent_abydos", out _), Is.True);
            Assert.That(session.TickMissionTimer(45f), Is.False);
            Assert.That(session.ActiveMissionState.RemainingSeconds, Is.EqualTo(135f).Within(0.01f));
            Assert.That(session.TryBuyCommodity(CityId.Edfu, CargoType.Grain, 3, session.BoatHold, out err), Is.True, err);
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool comp5, out _), Is.EqualTo(3));
            Assert.That(comp5, Is.True);

            // 6. Market Procurement: Southern Copper Procurement at Edfu
            Assert.That(session.AcceptMission("m_procure_edfu", out _), Is.True);
            Assert.That(session.TryBuyCommodity(CityId.Edfu, CargoType.Copper, 3, session.Satchel, out err), Is.True, err);
            Assert.That(session.GetMissionState("m_procure_edfu").Status, Is.EqualTo(MissionStatus.Completed));
            Assert.That(session.CompletedMissionCount, Is.EqualTo(6));
        }

        [Test]
        public void UrgentMission_ExpiresOnTimeoutAndCanBeRetriedCleanly()
        {
            var session = new PharaohRoadSession();
            Assert.That(session.AcceptMission("m_urgent_abydos", out _), Is.True);
            Assert.That(session.TickMissionTimer(179f), Is.False);
            Assert.That(session.TickMissionTimer(2f), Is.True);
            Assert.That(session.GetMissionState("m_urgent_abydos").Status, Is.EqualTo(MissionStatus.Failed));

            // Retry resets countdown cleanly
            Assert.That(session.AcceptMission("m_urgent_abydos", out _), Is.True);
            Assert.That(session.GetMissionState("m_urgent_abydos").Status, Is.EqualTo(MissionStatus.Active));
            Assert.That(session.GetMissionState("m_urgent_abydos").RemainingSeconds, Is.EqualTo(180f).Within(0.01f));
        }

        [Test]
        public void CargoHold_EnforcesCapacityAndPreventsOverfillOrNegativeRemoval()
        {
            var cart = new CargoHold(24);
            // 8 Livestock * 3 weight = 24 exact fit; 9th rejected
            Assert.That(cart.TryAdd(CargoType.Livestock, 8), Is.True);
            Assert.That(cart.CanFit(CargoType.Livestock, 1), Is.False);
            Assert.That(cart.TryAdd(CargoType.Grain, 1), Is.False);
            Assert.That(cart.TryRemove(CargoType.Livestock, 0), Is.False);
            Assert.That(cart.TryRemove(CargoType.Livestock, 9), Is.False);
            Assert.That(cart.UsedCapacityUnits, Is.EqualTo(24));
        }

        [Test]
        public void HarborZoneMath_CoversAllFourCitiesAndRejectsOutsideWater()
        {
            foreach (var city in KingdomCatalog.AllCities)
            {
                Assert.That(HarborZoneMath.IsInsideHarborZone(city.HarborCenterX, city.HarborCenterZ, city.HarborCenterX, city.HarborCenterZ), Is.True);
                Assert.That(HarborZoneMath.IsInsideHarborZone(city.HarborCenterX + 10f, city.HarborCenterZ - 14f, city.HarborCenterX, city.HarborCenterZ), Is.True);
                Assert.That(HarborZoneMath.IsApproachingHarborZone(city.HarborCenterX, city.HarborCenterZ - 35f, city.HarborCenterX, city.HarborCenterZ), Is.True);
                Assert.That(HarborZoneMath.IsInsideHarborZone(city.HarborCenterX, city.HarborCenterZ + 30f, city.HarborCenterX, city.HarborCenterZ), Is.False);
            }
        }

        [Test]
        public void ObjectiveStep_TransitionsFromAcquireToDeliverAndNeverShowsCompletedAsActive()
        {
            var session = new PharaohRoadSession();

            // Initially needs 3 Emmer Grain at Thebes Market
            var step1 = session.GetActiveObjectiveStep(CityId.Thebes);
            Assert.That(step1.HasActiveMission, Is.True);
            Assert.That(step1.TargetCity, Is.EqualTo(CityId.Thebes));
            Assert.That(step1.TargetStation, Is.EqualTo(ObjectiveStationTarget.CityMarket));

            // After buying 3 Grain, objective switches to delivering at Abydos Warehouse
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, session.Satchel, out _), Is.True);
            var step2 = session.GetActiveObjectiveStep(CityId.Thebes);
            Assert.That(step2.TargetCity, Is.EqualTo(CityId.Abydos));
            Assert.That(step2.TargetStation, Is.EqualTo(ObjectiveStationTarget.WarehouseDelivery));

            // After delivery completes mission, completed mission is NOT shown as active
            session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool comp1, out _);
            Assert.That(comp1, Is.True);
            var stepIdle = session.GetActiveObjectiveStep(CityId.Abydos);
            Assert.That(stepIdle.HasActiveMission, Is.False);
            Assert.That(stepIdle.TargetStation, Is.EqualTo(ObjectiveStationTarget.MissionBoard));

            // Secondary cargo check on TimberCopperTrade (buying Timber alone still asks for Copper at Abydos)
            Assert.That(session.AcceptMission("m_trade_memphis", out _), Is.True);
            Assert.That(session.TryBuyCommodity(CityId.Abydos, CargoType.Timber, 2, session.CartHold, out _), Is.True);
            var stepNeedCopper = session.GetActiveObjectiveStep(CityId.Abydos);
            Assert.That(stepNeedCopper.TargetCity, Is.EqualTo(CityId.Abydos));
            Assert.That(stepNeedCopper.TargetStation, Is.EqualTo(ObjectiveStationTarget.CityMarket));
            Assert.That(stepNeedCopper.StepText, Does.Contain("Copper"));

            Assert.That(session.TryBuyCommodity(CityId.Abydos, CargoType.Copper, 2, session.CartHold, out _), Is.True);
            var stepDeliverMemphis = session.GetActiveObjectiveStep(CityId.Abydos);
            Assert.That(stepDeliverMemphis.TargetCity, Is.EqualTo(CityId.Memphis));
            Assert.That(stepDeliverMemphis.TargetStation, Is.EqualTo(ObjectiveStationTarget.CityMarket));
        }

        [Test]
        public void NavigationMath_ComputesCardinalBearingsAndSignedCompassAnglesAccurately()
        {
            Assert.That(NavigationMath.ComputeBearingDegrees(0f, 0f, 0f, 100f), Is.EqualTo(0f).Within(0.01f));   // North (+Z)
            Assert.That(NavigationMath.ComputeBearingDegrees(0f, 0f, 100f, 0f), Is.EqualTo(90f).Within(0.01f));  // East (+X)
            Assert.That(NavigationMath.ComputeBearingDegrees(0f, 0f, 0f, -100f), Is.EqualTo(180f).Within(0.01f)); // South (-Z)
            Assert.That(NavigationMath.ComputeBearingDegrees(0f, 0f, -100f, 0f), Is.EqualTo(270f).Within(0.01f)); // West (-X)

            // Shortest signed wrap around 350 -> 10 is +20 deg, 10 -> 350 is -20 deg
            Assert.That(NavigationMath.ComputeSignedDeltaAngle(350f, 10f), Is.EqualTo(20f).Within(0.01f));
            Assert.That(NavigationMath.ComputeSignedDeltaAngle(10f, 350f), Is.EqualTo(-20f).Within(0.01f));
            Assert.That(NavigationMath.ComputeHorizontalDistance(0f, 0f, 30f, 40f), Is.EqualTo(50f).Within(0.01f));
            Assert.That(NavigationMath.ComputeCompassNormalizedX(180f, 90f), Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void SessionSnapshot_SaveAndRestorePreservesCargoMissionsAndExactOnceRewards()
        {
            var original = new PharaohRoadSession();
            Assert.That(original.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, original.Satchel, out _), Is.True);
            original.DeliverRelevantCargoAtCity(CityId.Abydos, out _, out _);
            Assert.That(original.AcceptMission("m_trade_memphis", out _), Is.True);
            Assert.That(original.TryBuyCommodity(CityId.Abydos, CargoType.Timber, 1, original.CartHold, out _), Is.True);

            var snap = original.ExportSnapshot(1f, 2f, 3f, 45f, 4f, 5f, 6f, 90f, 50f, 0f, 175f, 0f);

            var restored = new PharaohRoadSession();
            Assert.That(restored.RestoreFromSnapshot(snap), Is.True);
            Assert.That(restored.MoneyDeben, Is.EqualTo(original.MoneyDeben));
            Assert.That(restored.CompletedMissionCount, Is.EqualTo(1));
            Assert.That(restored.HasCompletedDestination(CityId.Abydos), Is.True);
            Assert.That(restored.CartHold.GetQuantity(CargoType.Timber), Is.EqualTo(1));
            Assert.That(restored.GetDeliveredCount(CargoType.Grain), Is.EqualTo(3));
            Assert.That(restored.ActiveMissionId, Is.EqualTo("m_trade_memphis"));

            // Already-completed mission cannot be re-accepted or double-paid after restore
            Assert.That(restored.AcceptMission("m_agri_abydos", out _), Is.False);
            Assert.That(restored.MoneyDeben, Is.EqualTo(original.MoneyDeben));
        }

        [Test]
        public void TryTransferItem_EnforcesCapacityAndTracksDeliveredCountsAndStateVersion()
        {
            var session = new PharaohRoadSession();
            int v0 = session.StateVersion;
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, session.Satchel, out _), Is.True);
            Assert.That(session.StateVersion, Is.GreaterThan(v0));

            int v1 = session.StateVersion;
            Assert.That(session.TryTransferItem(session.Satchel, session.CartHold, CargoType.Grain, 2), Is.True);
            Assert.That(session.Satchel.GetQuantity(CargoType.Grain), Is.EqualTo(1));
            Assert.That(session.CartHold.GetQuantity(CargoType.Grain), Is.EqualTo(2));
            Assert.That(session.StateVersion, Is.GreaterThan(v1));

            // Invalid transfer qty > available fails cleanly
            Assert.That(session.TryTransferItem(session.Satchel, session.CartHold, CargoType.Grain, 5), Is.False);
            Assert.That(session.TryTransferItem(session.Satchel, session.Satchel, CargoType.Grain, 1), Is.False);
        }

        [Test]
        public void EdgeCases_InsufficientFundsFullCapacityAndInvalidTransfers()
        {
            var session = new PharaohRoadSession(startingMoney: 20);

            // Insufficient funds rejected without partial deduction or cargo creation
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Copper, 1, session.Satchel, out string errFunds), Is.False);
            Assert.That(errFunds, Does.Contain("Need 30 Deben"));
            Assert.That(session.MoneyDeben, Is.EqualTo(20));
            Assert.That(session.Satchel.UsedCapacityUnits, Is.EqualTo(0));

            // Negative/zero quantities rejected safely
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 0, session.Satchel, out _), Is.False);
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, -2, session.Satchel, out _), Is.False);
            Assert.That(session.TryCollectSpecialUnit(CargoType.Livestock, -1, session.CartHold, out _), Is.False);

            // Fill Satchel cleanly to exact capacity (16 units = 16 Grain)
            var richSession = new PharaohRoadSession(startingMoney: 500);
            Assert.That(richSession.TryBuyCommodity(CityId.Edfu, CargoType.Grain, 16, richSession.Satchel, out _), Is.True);
            Assert.That(richSession.Satchel.RemainingCapacityUnits, Is.EqualTo(0));

            // Full hold rejects further purchases and transfers without losing existing items
            Assert.That(richSession.TryBuyCommodity(CityId.Edfu, CargoType.Grain, 1, richSession.Satchel, out string errFull), Is.False);
            Assert.That(errFull, Does.Contain("capacity"));
            Assert.That(richSession.Satchel.GetQuantity(CargoType.Grain), Is.EqualTo(16));
            Assert.That(richSession.TryTransferItem(richSession.Satchel, null, CargoType.Grain, 1), Is.False);
            Assert.That(richSession.TryTransferItem(richSession.Satchel, richSession.CartHold, CargoType.Grain, 0), Is.False);

            // Partial TransferAll stops cleanly at Cart capacity (24 units) while leaving excess in Boat (36 units)
            Assert.That(richSession.TryCollectSpecialUnit(CargoType.Soldiers, 15, richSession.BoatHold, out _), Is.True); // 30 cap units
            int moved = richSession.TransferAll(richSession.BoatHold, richSession.CartHold);
            Assert.That(moved, Is.EqualTo(12)); // 12 * 2 = 24 cap max on Cart
            Assert.That(richSession.CartHold.UsedCapacityUnits, Is.EqualTo(24));
            Assert.That(richSession.BoatHold.GetQuantity(CargoType.Soldiers), Is.EqualTo(3));
        }

        [Test]
        public void EdgeCases_HarborReentryWrongCityAndCompletedObjectiveReplay()
        {
            var session = new PharaohRoadSession();
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, session.BoatHold, out _), Is.True);

            // Leaving and re-entering harbor zone
            var abydos = KingdomCatalog.GetCity(CityId.Abydos);
            Assert.That(HarborZoneMath.IsApproachingHarborZone(abydos.HarborCenterX, abydos.HarborCenterZ - 30f, abydos.HarborCenterX, abydos.HarborCenterZ), Is.True);
            Assert.That(HarborZoneMath.IsInsideHarborZone(abydos.HarborCenterX, abydos.HarborCenterZ, abydos.HarborCenterX, abydos.HarborCenterZ), Is.True);
            Assert.That(HarborZoneMath.IsInsideHarborZone(abydos.HarborCenterX, abydos.HarborCenterZ - 28f, abydos.HarborCenterX, abydos.HarborCenterZ), Is.False);
            Assert.That(HarborZoneMath.IsInsideHarborZone(abydos.HarborCenterX - 6f, abydos.HarborCenterZ + 10f, abydos.HarborCenterX, abydos.HarborCenterZ), Is.True);

            // Harbor arrival triggers exact-once per mission
            Assert.That(session.MarkHarborArrived(CityId.Abydos), Is.True);
            Assert.That(session.MarkHarborArrived(CityId.Abydos), Is.False);

            // Attempting delivery at wrong city transfers 0 cargo and preserves holds
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Thebes, out bool compWrong, out _), Is.EqualTo(0));
            Assert.That(compWrong, Is.False);
            Assert.That(session.BoatHold.GetQuantity(CargoType.Grain), Is.EqualTo(3));

            // Completing at Abydos credits +90d exact-once and survives save/restore
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool compOk, out _), Is.EqualTo(3));
            Assert.That(compOk, Is.True);
            int expectedMoney = 260 - (3 * 12) + 90;
            Assert.That(session.MoneyDeben, Is.EqualTo(expectedMoney));

            // Extra Grain bought later cannot trigger replay reward on completed contract
            Assert.That(session.TryBuyCommodity(CityId.Abydos, CargoType.Grain, 3, session.Satchel, out _), Is.True);
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool replayComp, out _), Is.EqualTo(0));
            Assert.That(replayComp, Is.False);

            var snap = session.ExportSnapshot();
            var reloaded = new PharaohRoadSession();
            Assert.That(reloaded.RestoreFromSnapshot(snap), Is.True);
            Assert.That(reloaded.GetMissionState("m_agri_abydos").Status, Is.EqualTo(MissionStatus.Completed));
            Assert.That(reloaded.AcceptMission("m_agri_abydos", out _), Is.False);
            Assert.That(reloaded.DeliverRelevantCargoAtCity(CityId.Abydos, out bool postReloadReplay, out _), Is.EqualTo(0));
            Assert.That(postReloadReplay, Is.False);
            Assert.That(reloaded.MoneyDeben, Is.EqualTo(expectedMoney - (3 * 15)));
        }

        [Test]
        public void CardArtKeys_MapsAllEntitiesToValidUniqueResourcePaths()
        {
            var missionKeys = new System.Collections.Generic.HashSet<string>();
            foreach (var def in MissionBoardCatalog.All)
            {
                string key = CardArtKeys.GetMissionArtKey(def.Id);
                Assert.That(key, Does.StartWith("CardArt/Missions/"));
                Assert.That(missionKeys.Add(key), Is.True, $"Duplicate mission art key for {def.Id}");
            }
            Assert.That(missionKeys.Count, Is.EqualTo(6));

            var cityKeys = new System.Collections.Generic.HashSet<string>();
            foreach (var c in KingdomCatalog.AllCities)
            {
                string key = CardArtKeys.GetCityArtKey(c.Id);
                Assert.That(key, Does.StartWith("CardArt/Cities/"));
                Assert.That(cityKeys.Add(key), Is.True);
            }
            Assert.That(cityKeys.Count, Is.EqualTo(4));

            var cargoKeys = new System.Collections.Generic.HashSet<string>();
            foreach (CargoType ct in System.Enum.GetValues(typeof(CargoType)))
            {
                Assert.That(cargoKeys.Add(CardArtKeys.GetCargoArtKey(ct, false)), Is.True);
            }
            Assert.That(cargoKeys.Add(CardArtKeys.GetCargoArtKey(CargoType.Livestock, true)), Is.True);
            Assert.That(cargoKeys.Count, Is.EqualTo(6));

            var merchantKeys = new System.Collections.Generic.HashSet<string>();
            foreach (MerchantSpecialty ms in System.Enum.GetValues(typeof(MerchantSpecialty)))
            {
                Assert.That(merchantKeys.Add(CardArtKeys.GetMerchantArtKey(ms)), Is.True);
            }
            Assert.That(merchantKeys.Count, Is.EqualTo(4));
        }

        [Test]
        public void PharaohGuide_AllTwelveTutorialSteps_AdvanceOnlyOnValidActions()
        {
            var session = new PharaohRoadSession();
            var guide = new PharaohGuideEngine();
            guide.ResetForNewJourney(GuidanceMode.Guided);
            var bindings = InputBindingLabels.DesktopDefault;
            var snap = new GuideValidationSnapshot { CurrentCity = CityId.Thebes, TransportMode = TransportMode.OnFoot };

            // Step 1: Orientation
            var s1 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s1.StepNumber, Is.EqualTo(1));
            Assert.That(s1.TotalSteps, Is.EqualTo(12));
            Assert.That(s1.IsTutorialActive, Is.True);

            snap.PlayerMovedDistance = 3f;
            snap.CameraRotatedDegrees = 18f;
            var s2 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s2.StepNumber, Is.EqualTo(2));

            // Step 2 -> 3: Approach Thebes Market
            snap.NearbyStationTarget = ObjectiveStationTarget.CityMarket;
            var s3 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s3.StepNumber, Is.EqualTo(3));
            Assert.That(s3.TargetKind, Is.EqualTo(GuideTargetKind.NpcMerchant));

            // Step 3 -> 4: Open Market -> spotlight switches to MarketBuyPrimary
            snap.IsMarketOpen = true;
            var s4 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s4.StepNumber, Is.EqualTo(4));
            Assert.That(s4.SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));

            // Step 4 -> 5: Buy 3 Grain
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, session.Satchel, out _), Is.True);
            var s5 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s5.StepNumber, Is.EqualTo(5));
            Assert.That(s5.SpotlightControl, Is.EqualTo(GuideUiControlId.HudCargoButton));

            // Step 5 -> 6: Open Cargo Inventory -> spotlight switches to InventoryTransferToCart
            snap.IsMarketOpen = false;
            snap.IsInventoryOpen = true;
            var s6 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s6.StepNumber, Is.EqualTo(6));
            Assert.That(s6.SpotlightControl, Is.EqualTo(GuideUiControlId.InventoryTransferToCart));

            // Step 6 -> 7: Load onto Ox-Cart
            Assert.That(session.TransferAll(session.Satchel, session.CartHold), Is.EqualTo(3));
            snap.IsInventoryOpen = false;
            var s7 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s7.StepNumber, Is.EqualTo(7));
            Assert.That(s7.TargetKind, Is.EqualTo(GuideTargetKind.OxCart));

            // Step 7 -> 8: Mount Ox-Cart
            snap.TransportMode = TransportMode.DrivingCart;
            var s8 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s8.StepNumber, Is.EqualTo(8));
            Assert.That(s8.TargetStation, Is.EqualTo(ObjectiveStationTarget.HarborTransfer));

            // Step 8 -> 9: Arrive Thebes Harbor
            snap.IsAtThebesHarbor = true;
            var s9 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s9.StepNumber, Is.EqualTo(9));

            // Step 9 -> 10: Transfer Grain into Nile Boat
            Assert.That(session.TransferAll(session.CartHold, session.BoatHold), Is.EqualTo(3));
            var s10 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s10.StepNumber, Is.EqualTo(10));
            Assert.That(s10.TargetKind, Is.EqualTo(GuideTargetKind.NileBoat));

            // Step 10 -> 11: Board Nile Boat
            snap.TransportMode = TransportMode.SailingBoat;
            var s11 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s11.StepNumber, Is.EqualTo(11));
            Assert.That(s11.TargetCity, Is.EqualTo(CityId.Abydos));

            // Step 11 -> 12: Enter Abydos Harbor -> Deliver at Warehouse
            snap.CurrentCity = CityId.Abydos;
            snap.IsAtDestinationHarbor = true;
            snap.TransportMode = TransportMode.OnFoot;
            var s12 = guide.Evaluate(session, in snap, in bindings);
            Assert.That(s12.StepNumber, Is.EqualTo(12));
            Assert.That(s12.TargetStation, Is.EqualTo(ObjectiveStationTarget.WarehouseDelivery));

            // Completing mission completes tutorial
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool completedNow, out _), Is.EqualTo(3));
            Assert.That(completedNow, Is.True);
            var done = guide.Evaluate(session, in snap, in bindings);
            Assert.That(guide.TutorialCompleted, Is.True);
            Assert.That(done.IsTutorialActive, Is.False);
        }

        [Test]
        public void PharaohGuide_DoesNotAdvanceOnFailedBuyInvalidTransferOrFullInventory()
        {
            var brokeSession = new PharaohRoadSession(startingMoney: 10); // Grain costs 12d at Thebes
            var guide = new PharaohGuideEngine();
            guide.ResetForNewJourney(GuidanceMode.Guided);
            var bindings = InputBindingLabels.DesktopDefault;
            var snap = new GuideValidationSnapshot
            {
                CurrentCity = CityId.Thebes,
                PlayerMovedDistance = 5f,
                CameraRotatedDegrees = 30f,
                NearbyStationTarget = ObjectiveStationTarget.CityMarket,
                IsMarketOpen = true
            };

            // Advances to Step 4 (Buy 3 Grain) and stops there
            var step = guide.Evaluate(brokeSession, in snap, in bindings);
            Assert.That(step.StepNumber, Is.EqualTo(4));

            // Failed buy due to insufficient money leaves step at 4
            Assert.That(brokeSession.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 1, brokeSession.Satchel, out _), Is.False);
            Assert.That(guide.Evaluate(brokeSession, in snap, in bindings).StepNumber, Is.EqualTo(4));

            // Full satchel blocks purchase -> still does not advance
            var richSession = new PharaohRoadSession(startingMoney: 500);
            Assert.That(richSession.TryBuyCommodity(CityId.Thebes, CargoType.Timber, 8, richSession.Satchel, out _), Is.True); // 16/16 capacity
            var guide2 = new PharaohGuideEngine();
            guide2.ResetForNewJourney(GuidanceMode.Guided);
            Assert.That(guide2.Evaluate(richSession, in snap, in bindings).StepNumber, Is.EqualTo(4));
            Assert.That(richSession.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 1, richSession.Satchel, out _), Is.False);
            Assert.That(guide2.Evaluate(richSession, in snap, in bindings).StepNumber, Is.EqualTo(4));

            // Valid Grain purchase advances to Step 5/6, then fill Cart with Soldiers so Grain cannot transfer to Cart -> stays at Step 6
            var transferSession = new PharaohRoadSession(startingMoney: 500);
            Assert.That(transferSession.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, transferSession.Satchel, out _), Is.True);
            Assert.That(transferSession.TryCollectSpecialUnit(CargoType.Soldiers, 12, transferSession.CartHold, out _), Is.True); // 24/24 Cart full
            var snapInv = snap;
            snapInv.IsMarketOpen = false;
            snapInv.IsInventoryOpen = true;
            var guide3 = new PharaohGuideEngine();
            guide3.ResetForNewJourney(GuidanceMode.Guided);
            Assert.That(guide3.Evaluate(transferSession, in snapInv, in bindings).StepNumber, Is.EqualTo(6));
            Assert.That(transferSession.TryTransferItem(transferSession.Satchel, transferSession.CartHold, CargoType.Grain, 1), Is.False);
            Assert.That(guide3.Evaluate(transferSession, in snapInv, in bindings).StepNumber, Is.EqualTo(6));
        }

        [Test]
        public void PharaohGuide_PauseResumeSkipReplayAndModes_WorkReliably()
        {
            var session = new PharaohRoadSession();
            var guide = new PharaohGuideEngine();
            guide.ResetForNewJourney(GuidanceMode.Guided);
            var bindings = InputBindingLabels.DesktopDefault;
            var snap = new GuideValidationSnapshot { CurrentCity = CityId.Thebes };

            Assert.That(guide.Evaluate(session, in snap, in bindings).StepNumber, Is.EqualTo(1));

            guide.SkipCurrentStep();
            Assert.That(guide.TutorialStepIndex, Is.EqualTo(1));
            Assert.That(guide.Evaluate(session, in snap, in bindings).StepNumber, Is.EqualTo(2));

            guide.PauseTutorial();
            var paused = guide.Evaluate(session, in snap, in bindings);
            Assert.That(paused.IsPaused, Is.True);
            Assert.That(paused.UseSpotlight, Is.False);

            // Actions do not advance while paused even when evaluated
            snap.PlayerMovedDistance = 10f;
            snap.CameraRotatedDegrees = 50f;
            snap.IsMarketOpen = true;
            guide.Evaluate(session, in snap, in bindings);
            Assert.That(guide.TutorialStepIndex, Is.EqualTo(1));

            guide.ResumeTutorial();
            guide.Mode = GuidanceMode.Hint;
            snap.IsMarketOpen = false; // World view should show active guidance ring/arrow in Hint mode
            var hintEval = guide.Evaluate(session, in snap, in bindings);
            Assert.That(hintEval.IsPaused, Is.False);
            Assert.That(hintEval.UseSpotlight, Is.False);
            Assert.That(hintEval.UseWorldGuidance, Is.True);

            guide.Mode = GuidanceMode.Off;
            var offEval = guide.Evaluate(session, in snap, in bindings);
            Assert.That(offEval.IsVisible, Is.False);
            Assert.That(offEval.UseWorldGuidance, Is.False);

            guide.ReplayTutorial();
            Assert.That(guide.Mode, Is.EqualTo(GuidanceMode.Guided));
            Assert.That(guide.TutorialCompleted, Is.False);
            Assert.That(guide.TutorialStepIndex, Is.EqualTo(0));
        }

        [Test]
        public void PharaohGuide_DynamicMultiMissionAndInputModes_BindCorrectLabelsAndTargets()
        {
            var session = new PharaohRoadSession();
            var guide = new PharaohGuideEngine();
            guide.SkipTutorialAll();

            // Android touch labels must never instruct player to press keyboard E
            var touchBindings = InputBindingLabels.AndroidTouchDefault;
            Assert.That(session.AcceptMission("m_livestock_edfu", out _), Is.True);
            var snapThebes = new GuideValidationSnapshot
            {
                CurrentCity = CityId.Thebes,
                NearbyStationTarget = ObjectiveStationTarget.LivestockPen,
                DistanceToActiveWorldTarget = 2.0f
            };
            var livestockGuide = guide.Evaluate(session, in snapThebes, in touchBindings);
            Assert.That(livestockGuide.IsVisible, Is.True);
            Assert.That(livestockGuide.IsTutorialActive, Is.False);
            Assert.That(livestockGuide.TargetStation, Is.EqualTo(ObjectiveStationTarget.LivestockPen));
            Assert.That(livestockGuide.SpotlightControl, Is.EqualTo(GuideUiControlId.InteractAction));
            Assert.That(livestockGuide.ActionHintText, Does.Not.Contain("Press E"));

            // Collect 2 Livestock -> destination flips to Edfu (inter-city river travel)
            Assert.That(session.TryCollectSpecialUnit(CargoType.Livestock, 2, session.BoatHold, out _), Is.True);
            var pcBindings = InputBindingLabels.DesktopDefault;
            var travelGuide = guide.Evaluate(session, in snapThebes, in pcBindings);
            Assert.That(travelGuide.TargetCity, Is.EqualTo(CityId.Thebes)); // Head to harbor / board boat
            Assert.That(travelGuide.TargetStation, Is.EqualTo(ObjectiveStationTarget.HarborTransfer));

            // Arrived on boat -> directs to Edfu harbor; arriving ashore -> Edfu LivestockPen
            var snapBoat = new GuideValidationSnapshot { CurrentCity = CityId.Abydos, TransportMode = TransportMode.SailingBoat };
            var sailGuide = guide.Evaluate(session, in snapBoat, in pcBindings);
            Assert.That(sailGuide.TargetCity, Is.EqualTo(CityId.Edfu));

            // Timber & Copper trade mission -> targets Abydos Market then Memphis Market
            Assert.That(session.AcceptMission("m_trade_memphis", out _), Is.True);
            var snapAbydos = new GuideValidationSnapshot { CurrentCity = CityId.Abydos, IsMarketOpen = true };
            var tradeGuide = guide.Evaluate(session, in snapAbydos, in pcBindings);
            Assert.That(tradeGuide.SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));

            // Military mission -> MilitaryPost target
            Assert.That(session.AcceptMission("m_military_memphis", out _), Is.True);
            var milGuide = guide.Evaluate(session, in snapThebes, in pcBindings);
            Assert.That(milGuide.TargetStation, Is.EqualTo(ObjectiveStationTarget.MilitaryPost));
        }

        [Test]
        public void PharaohGuide_SaveRestore_PreservesCompletedAndInProgressTutorial()
        {
            var session = new PharaohRoadSession();
            var guide = new PharaohGuideEngine();
            guide.ResetForNewJourney(GuidanceMode.Guided);
            guide.SkipCurrentStep();
            guide.SkipCurrentStep();
            guide.PauseTutorial();

            var snap = session.ExportSnapshot();
            guide.WriteToSnapshot(snap);

            var restoredSession = new PharaohRoadSession();
            Assert.That(restoredSession.RestoreFromSnapshot(snap), Is.True);
            var restoredGuide = new PharaohGuideEngine();
            restoredGuide.RestoreFromSnapshot(snap, restoredSession);
            Assert.That(restoredGuide.TutorialCompleted, Is.False);
            Assert.That(restoredGuide.TutorialStepIndex, Is.EqualTo(2));
            Assert.That(restoredGuide.TutorialPaused, Is.True);

            // Now complete initial mission and verify completed tutorial persists
            Assert.That(restoredSession.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 3, restoredSession.BoatHold, out _), Is.True);
            Assert.That(restoredSession.DeliverRelevantCargoAtCity(CityId.Abydos, out bool comp, out _), Is.EqualTo(3));
            Assert.That(comp, Is.True);
            restoredGuide.ResumeTutorial();
            restoredGuide.Evaluate(restoredSession, new GuideValidationSnapshot { CurrentCity = CityId.Abydos }, InputBindingLabels.DesktopDefault);
            Assert.That(restoredGuide.TutorialCompleted, Is.True);

            var doneSnap = restoredSession.ExportSnapshot();
            restoredGuide.WriteToSnapshot(doneSnap);
            var thirdGuide = new PharaohGuideEngine();
            thirdGuide.RestoreFromSnapshot(doneSnap, restoredSession);
            Assert.That(thirdGuide.TutorialCompleted, Is.True);
        }

        [Test]
        public void AutoHold_SpillsPurchasesAndSpecialsAcrossHoldsAndAllowsDiscard()
        {
            var session = new PharaohRoadSession(startingMoney: 600);
            // Satchel has 14/16u (2u free), CartHold has 24u free -> buying 3 Grain routes cleanly onto Ox-Cart
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 14, session.Satchel, out _), Is.True);
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Thebes, CargoType.Grain, 3, out string label, out _), Is.True);
            Assert.That(session.Satchel.GetQuantity(CargoType.Grain), Is.EqualTo(14));
            Assert.That(session.CartHold.GetQuantity(CargoType.Grain), Is.EqualTo(3));
            Assert.That(label, Is.EqualTo("Ox-Cart"));

            // Fill CartHold to 22/24u (2u free) + Satchel still has 2u free -> buying 3 Grain combines both
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 19, session.CartHold, out _), Is.True);
            Assert.That(session.TryBuyCommodity(CityId.Thebes, CargoType.Grain, 34, session.BoatHold, out _), Is.False); // out of money check or use Timber/Soldiers to fill BoatHold
            Assert.That(session.TryCollectSpecialAutoHold(CargoType.Soldiers, 17, session.BoatHold, out _, out _), Is.True); // 34/36 BoatHold (only 2u free)
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Thebes, CargoType.Grain, 5, out string splitLabel, out _), Is.True);
            Assert.That(splitLabel, Is.EqualTo("Combined Holds"));
            Assert.That(session.Satchel.GetQuantity(CargoType.Grain), Is.EqualTo(16));
            Assert.That(session.CartHold.GetQuantity(CargoType.Grain), Is.EqualTo(24));

            // Discard removes unwanted items cleanly to free space for Livestock -> Boat
            Assert.That(session.TryDiscardCargo(session.BoatHold, CargoType.Soldiers, 17), Is.True);
            Assert.That(session.TryCollectSpecialAutoHold(CargoType.Livestock, 8, session.CartHold, out string lvLabel, out _), Is.True);
            Assert.That(lvLabel, Is.EqualTo("Nile Boat"));
            Assert.That(session.BoatHold.GetQuantity(CargoType.Livestock), Is.EqualTo(8));
            Assert.That(session.TryDiscardCargo(session.BoatHold, CargoType.Livestock, 3), Is.True);
            Assert.That(session.BoatHold.GetQuantity(CargoType.Livestock), Is.EqualTo(5));
        }

        [Test]
        public void UnlimitedCapacityMode_RemovesHoldRestrictions()
        {
            var session = new PharaohRoadSession(startingMoney: 2000);
            session.SetUnlimitedCapacity(true);

            Assert.That(session.TryBuyCommodityAutoHold(CityId.Thebes, CargoType.Timber, 25, out string label, out _), Is.True);
            Assert.That(label, Is.EqualTo("Satchel"));
            Assert.That(session.Satchel.GetQuantity(CargoType.Timber), Is.EqualTo(25));
            Assert.That(session.Satchel.RemainingCapacityUnits, Is.GreaterThan(100));

            Assert.That(session.TryCollectSpecialAutoHold(CargoType.Soldiers, 30, session.CartHold, out string milLabel, out _), Is.True);
            Assert.That(milLabel, Is.EqualTo("Ox-Cart"));
            Assert.That(session.CartHold.GetQuantity(CargoType.Soldiers), Is.EqualTo(30));
        }

        [Test]
        public void LivestockDelivery_AutoMatchesDestinationContractAtEdfu()
        {
            var session = new PharaohRoadSession();
            // Even when Grain for Abydos is still active, collecting 2 Livestock and delivering at Edfu completes Royal Herd to Edfu!
            Assert.That(session.ActiveMissionId, Is.EqualTo("m_agri_abydos"));
            Assert.That(session.TryCollectSpecialAutoHold(CargoType.Livestock, 2, session.CartHold, out _, out _), Is.True);
            int delivered = session.DeliverRelevantCargoAtCity(CityId.Edfu, out bool completed, out _);
            Assert.That(delivered, Is.EqualTo(2));
            Assert.That(completed, Is.True);
            Assert.That(session.GetMissionState("m_livestock_edfu").Status, Is.EqualTo(MissionStatus.Completed));
            Assert.That(session.MoneyDeben, Is.EqualTo(260 + 110));
        }

        [Test]
        public void Mission3_GetNextNeededMarketCargo_TransitionsTimberToCopperThenNull()
        {
            var session = new PharaohRoadSession(startingMoney: 500);
            Assert.That(session.AcceptMission("m_trade_memphis", out _), Is.True);

            // Step 1: Needs Timber first
            Assert.That(session.GetNextNeededMarketCargo(), Is.EqualTo(CargoType.Timber));
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Abydos, CargoType.Timber, 1, out _, out _), Is.True);
            Assert.That(session.GetNextNeededMarketCargo(), Is.EqualTo(CargoType.Timber));

            // Step 2: Buying 2nd Timber advances market target immediately to Copper
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Abydos, CargoType.Timber, 1, out _, out _), Is.True);
            Assert.That(session.GetNextNeededMarketCargo(), Is.EqualTo(CargoType.Copper));

            // Step 3: Buying 2 Copper clears market buy spotlight cleanly (ready to travel/sell at Memphis)
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Abydos, CargoType.Copper, 2, out _, out _), Is.True);
            Assert.That(session.GetNextNeededMarketCargo(), Is.Null);
        }

        [Test]
        public void AllSixMissions_FullStepByStepGuideAndEconomyPlaythrough()
        {
            var session = new PharaohRoadSession();
            var guide = new PharaohGuideEngine();
            guide.ResetForNewJourney(GuidanceMode.Guided);
            var bindings = InputBindingLabels.AndroidTouchDefault;

            // --- Mission 1: Grain for Abydos (also completes 12-step interactive tutorial) ---
            Assert.That(session.AcceptMission("m_agri_abydos", out _), Is.True);
            var snap = new GuideValidationSnapshot { CurrentCity = CityId.Thebes, PlayerMovedDistance = 5f, CameraRotatedDegrees = 20f, IsMarketOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));
            Assert.That(session.GetNextNeededMarketCargo(CityId.Thebes), Is.EqualTo(CargoType.Grain));
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Thebes, CargoType.Grain, 3, out _, out _), Is.True);
            Assert.That(session.GetNextNeededMarketCargo(CityId.Thebes), Is.Null);
            snap.IsMarketOpen = false;
            snap.IsInventoryOpen = true;
            Assert.That(session.TransferAll(session.Satchel, session.CartHold), Is.EqualTo(3));
            snap.IsInventoryOpen = false;
            snap.TransportMode = TransportMode.DrivingCart;
            snap.IsAtThebesHarbor = true;
            Assert.That(session.TransferAll(session.CartHold, session.BoatHold), Is.EqualTo(3));
            snap.TransportMode = TransportMode.SailingBoat;
            snap.CurrentCity = CityId.Abydos;
            snap.IsAtDestinationHarbor = true;
            snap.TransportMode = TransportMode.OnFoot;
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool c1, out _), Is.EqualTo(3));
            Assert.That(c1, Is.True);
            guide.Evaluate(session, in snap, in bindings);
            Assert.That(guide.TutorialCompleted, Is.True);

            // --- Mission 2: Royal Herd to Edfu ---
            Assert.That(session.AcceptMission("m_livestock_edfu", out _), Is.True);
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Thebes, IsStationDialogOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.StationCollectButton));
            Assert.That(session.TryCollectSpecialAutoHold(CargoType.Livestock, 2, session.CartHold, out _, out _), Is.True);
            Assert.That(guide.Evaluate(session, in snap, in bindings).TargetCity, Is.EqualTo(CityId.Edfu));
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Edfu, IsStationDialogOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.StationDeliverButton));
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Edfu, out bool c2, out _), Is.EqualTo(2));
            Assert.That(c2, Is.True);

            // --- Mission 3: Cedar & Copper for Memphis ---
            Assert.That(session.AcceptMission("m_trade_memphis", out _), Is.True);
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Abydos, IsMarketOpen = true };
            Assert.That(session.GetNextNeededMarketCargo(CityId.Abydos), Is.EqualTo(CargoType.Timber));
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Abydos, CargoType.Timber, 2, out _, out _), Is.True);
            Assert.That(session.GetNextNeededMarketCargo(CityId.Abydos), Is.EqualTo(CargoType.Copper));
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Abydos, CargoType.Copper, 2, out _, out _), Is.True);
            Assert.That(session.GetNextNeededMarketCargo(CityId.Abydos), Is.Null);
            Assert.That(guide.Evaluate(session, in snap, in bindings).TargetCity, Is.EqualTo(CityId.Memphis));
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Memphis, IsMarketOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.StationDeliverButton));
            Assert.That(session.TrySellCommodity(CityId.Memphis, CargoType.Timber, 2, session.Satchel, out _, out _), Is.True);
            Assert.That(session.TrySellCommodity(CityId.Memphis, CargoType.Copper, 2, session.Satchel, out _, out _), Is.True);
            Assert.That(session.GetMissionState("m_trade_memphis").Status, Is.EqualTo(MissionStatus.Completed));

            // --- Mission 4: Garrison Reinforcement ---
            Assert.That(session.AcceptMission("m_military_memphis", out _), Is.True);
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Thebes, IsStationDialogOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.StationCollectButton));
            Assert.That(session.TryCollectSpecialAutoHold(CargoType.Soldiers, 4, session.BoatHold, out _, out _), Is.True);
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Memphis, IsStationDialogOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.StationDeliverButton));
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Memphis, out bool c4, out _), Is.EqualTo(4));
            Assert.That(c4, Is.True);

            // --- Mission 5: Urgent Flood Relief ---
            Assert.That(session.AcceptMission("m_urgent_abydos", out _), Is.True);
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Edfu, IsMarketOpen = true };
            Assert.That(session.GetNextNeededMarketCargo(CityId.Edfu), Is.EqualTo(CargoType.Grain));
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Edfu, CargoType.Grain, 3, out _, out _), Is.True);
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Abydos, IsWarehouseOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.StationDeliverButton));
            Assert.That(session.DeliverRelevantCargoAtCity(CityId.Abydos, out bool c5, out _), Is.EqualTo(3));
            Assert.That(c5, Is.True);

            // --- Mission 6: Southern Copper Procurement ---
            Assert.That(session.AcceptMission("m_procure_edfu", out _), Is.True);
            // Opening Thebes market must NOT spotlight Copper there; Edfu market MUST spotlight Copper
            Assert.That(session.GetNextNeededMarketCargo(CityId.Thebes), Is.Null);
            Assert.That(session.GetNextNeededMarketCargo(CityId.Edfu), Is.EqualTo(CargoType.Copper));
            snap = new GuideValidationSnapshot { CurrentCity = CityId.Edfu, IsMarketOpen = true };
            Assert.That(guide.Evaluate(session, in snap, in bindings).SpotlightControl, Is.EqualTo(GuideUiControlId.MarketBuyPrimary));
            Assert.That(session.TryBuyCommodityAutoHold(CityId.Edfu, CargoType.Copper, 3, out _, out _), Is.True);
            Assert.That(session.GetMissionState("m_procure_edfu").Status, Is.EqualTo(MissionStatus.Completed));

            // All 6 contracts finished
            Assert.That(session.CompletedMissionCount, Is.EqualTo(6));
            var allDone = guide.Evaluate(session, in snap, in bindings);
            Assert.That(allDone.StageTitle, Does.Contain("TRIUMPH"));
        }
    }
}
