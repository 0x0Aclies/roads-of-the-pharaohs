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
    }
}
