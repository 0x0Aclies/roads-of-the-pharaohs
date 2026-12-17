using System;
using System.Collections.Generic;
using System.Text;

namespace RoadsOfThePharaohs
{
    public enum CityId
    {
        Edfu = 0,
        Thebes = 1,
        Abydos = 2,
        Memphis = 3
    }

    public enum CargoType
    {
        Grain = 0,
        Timber = 1,
        Copper = 2,
        Livestock = 3,
        Soldiers = 4
    }

    public enum TransportMode
    {
        OnFoot = 0,
        DrivingCart = 1,
        SailingBoat = 2
    }

    public enum MissionType
    {
        AgriculturalSupply = 0,
        LivestockTransport = 1,
        TimberCopperTrade = 2,
        MilitaryReinforcement = 3,
        UrgentDelivery = 4,
        MarketProcurement = 5
    }

    public enum MissionStatus
    {
        Available = 0,
        Active = 1,
        Completed = 2,
        Failed = 3
    }

    public readonly struct CityMetadata
    {
        public readonly CityId Id;
        public readonly string DisplayName;
        public readonly string Specialty;
        public readonly float CenterZ;
        public readonly float HarborCenterX;
        public readonly float HarborCenterZ;

        public CityMetadata(CityId id, string name, string specialty, float centerZ, float harborX, float harborZ)
        {
            Id = id;
            DisplayName = name;
            Specialty = specialty;
            CenterZ = centerZ;
            HarborCenterX = harborX;
            HarborCenterZ = harborZ;
        }
    }

    public readonly struct CargoInfo
    {
        public readonly CargoType Type;
        public readonly string DisplayName;
        public readonly int WeightUnits;
        public readonly bool IsMarketCommodity;

        public CargoInfo(CargoType type, string displayName, int weightUnits, bool isMarketCommodity)
        {
            Type = type;
            DisplayName = displayName;
            WeightUnits = weightUnits;
            IsMarketCommodity = isMarketCommodity;
        }
    }

    public static class KingdomCatalog
    {
        private static readonly CityMetadata[] Cities =
        {
            new CityMetadata(CityId.Edfu, "Edfu", "Southern Granaries, Cattle Yards & Copper Ore", -125f, 55f, -125f),
            new CityMetadata(CityId.Thebes, "Thebes", "Royal Capital, Garrison & Nile Trade Hub", 18f, 55f, 42f),
            new CityMetadata(CityId.Abydos, "Abydos", "Sacred Precinct, Copper Forge & Timber Market", 175f, 55f, 175f),
            new CityMetadata(CityId.Memphis, "Memphis", "Northern Citadel, Grand Harbor & Royal Treasury", 315f, 55f, 315f)
        };

        private static readonly CargoInfo[] CargoInfos =
        {
            new CargoInfo(CargoType.Grain, "Emmer Grain", 1, true),
            new CargoInfo(CargoType.Timber, "Cedar Timber", 2, true),
            new CargoInfo(CargoType.Copper, "Copper Ingots", 2, true),
            new CargoInfo(CargoType.Livestock, "Livestock", 3, false),
            new CargoInfo(CargoType.Soldiers, "Nile Soldiers", 2, false)
        };

        // City-specific buy prices so regional trade routes yield genuine profit
        private static readonly int[,] BuyPrices =
        {
            // Grain, Timber, Copper, Livestock(collect), Soldiers(muster)
            { 10, 22, 24, 0, 0 }, // Edfu: cheap grain & copper
            { 12, 18, 30, 0, 0 }, // Thebes: balanced capital market
            { 15, 16, 26, 0, 0 }, // Abydos: cheap cedar timber & copper
            { 18, 24, 34, 0, 0 }  // Memphis: high northern demand
        };

        private static readonly int[,] SellPrices =
        {
            { 12, 28, 28, 0, 0 }, // Edfu
            { 15, 24, 34, 0, 0 }, // Thebes
            { 22, 22, 32, 0, 0 }, // Abydos
            { 24, 36, 48, 0, 0 }  // Memphis: highest market sale value
        };

        public static IReadOnlyList<CityMetadata> AllCities => Cities;
        public static CityMetadata GetCity(CityId id) => Cities[(int)id];
        public static CargoInfo GetCargoInfo(CargoType type) => CargoInfos[(int)type];
        public static int GetBuyPrice(CityId city, CargoType type) => BuyPrices[(int)city, (int)type];
        public static int GetSellPrice(CityId city, CargoType type) => SellPrices[(int)city, (int)type];

        public static CityId GetNearestCityByZ(float z)
        {
            CityId best = CityId.Thebes;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Cities.Length; i++)
            {
                float d = Math.Abs(z - Cities[i].CenterZ);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = Cities[i].Id;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Shared capacity-enforced inventory for the player's satchel, ox-cart, river boat, or city warehouse.
    /// </summary>
    public sealed class CargoHold
    {
        private readonly int[] _counts = new int[5];

        public int MaxCapacityUnits { get; }

        public CargoHold(int maxCapacityUnits)
        {
            if (maxCapacityUnits <= 0) throw new ArgumentOutOfRangeException(nameof(maxCapacityUnits));
            MaxCapacityUnits = maxCapacityUnits;
        }

        public int GetQuantity(CargoType type) => _counts[(int)type];

        public int TotalItemCount
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < _counts.Length; i++) sum += _counts[i];
                return sum;
            }
        }

        public int UsedCapacityUnits
        {
            get
            {
                int units = 0;
                for (int i = 0; i < _counts.Length; i++)
                {
                    units += _counts[i] * KingdomCatalog.GetCargoInfo((CargoType)i).WeightUnits;
                }
                return units;
            }
        }

        public int RemainingCapacityUnits => Math.Max(0, MaxCapacityUnits - UsedCapacityUnits);

        public bool CanFit(CargoType type, int quantity)
        {
            if (quantity <= 0) return false;
            long needed = (long)quantity * KingdomCatalog.GetCargoInfo(type).WeightUnits;
            return needed <= RemainingCapacityUnits;
        }

        public bool TryAdd(CargoType type, int quantity)
        {
            if (!CanFit(type, quantity)) return false;
            _counts[(int)type] += quantity;
            return true;
        }

        public bool TryRemove(CargoType type, int quantity)
        {
            if (quantity <= 0 || _counts[(int)type] < quantity) return false;
            _counts[(int)type] -= quantity;
            return true;
        }

        public void Clear()
        {
            Array.Clear(_counts, 0, _counts.Length);
        }

        public string FormatCompactSummary()
        {
            var sb = new StringBuilder();
            AppendPart(sb, "G", GetQuantity(CargoType.Grain));
            AppendPart(sb, "T", GetQuantity(CargoType.Timber));
            AppendPart(sb, "C", GetQuantity(CargoType.Copper));
            AppendPart(sb, "L", GetQuantity(CargoType.Livestock));
            AppendPart(sb, "S", GetQuantity(CargoType.Soldiers));
            return sb.Length > 0 ? sb.ToString() : "Empty";
        }

        private static void AppendPart(StringBuilder sb, string label, int count)
        {
            if (count <= 0) return;
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(label).Append(':').Append(count);
        }
    }

    public sealed class MissionDefinition
    {
        public string Id;
        public string Title;
        public string Description;
        public MissionType Type;
        public CityId OriginCity;
        public CityId DestinationCity;
        public CargoType PrimaryCargo;
        public int PrimaryTargetQty;
        public CargoType? SecondaryCargo;
        public int SecondaryTargetQty;
        public float TimeLimitSeconds; // 0 = untimed
        public int RewardDeben;
    }

    public static class MissionBoardCatalog
    {
        private static readonly MissionDefinition[] Missions =
        {
            new MissionDefinition
            {
                Id = "m_agri_abydos",
                Title = "Grain for Abydos",
                Description = "Buy 3 Emmer Grain at Thebes (or Edfu) and deliver to Abydos Warehouse.",
                Type = MissionType.AgriculturalSupply,
                OriginCity = CityId.Thebes,
                DestinationCity = CityId.Abydos,
                PrimaryCargo = CargoType.Grain,
                PrimaryTargetQty = 3,
                RewardDeben = 90
            },
            new MissionDefinition
            {
                Id = "m_livestock_edfu",
                Title = "Royal Herd to Edfu",
                Description = "Collect 2 Livestock at Thebes Livestock Pen and escort them south to Edfu.",
                Type = MissionType.LivestockTransport,
                OriginCity = CityId.Thebes,
                DestinationCity = CityId.Edfu,
                PrimaryCargo = CargoType.Livestock,
                PrimaryTargetQty = 2,
                RewardDeben = 110
            },
            new MissionDefinition
            {
                Id = "m_trade_memphis",
                Title = "Cedar & Copper for Memphis",
                Description = "Load 2 Cedar Timber + 2 Copper Ingots (best prices in Abydos) and sell them at Memphis Market.",
                Type = MissionType.TimberCopperTrade,
                OriginCity = CityId.Abydos,
                DestinationCity = CityId.Memphis,
                PrimaryCargo = CargoType.Timber,
                PrimaryTargetQty = 2,
                SecondaryCargo = CargoType.Copper,
                SecondaryTargetQty = 2,
                RewardDeben = 130
            },
            new MissionDefinition
            {
                Id = "m_military_memphis",
                Title = "Garrison Reinforcement",
                Description = "Muster 4 Nile Soldiers at Thebes Barracks and transport them north to Memphis Garrison.",
                Type = MissionType.MilitaryReinforcement,
                OriginCity = CityId.Thebes,
                DestinationCity = CityId.Memphis,
                PrimaryCargo = CargoType.Soldiers,
                PrimaryTargetQty = 4,
                RewardDeben = 140
            },
            new MissionDefinition
            {
                Id = "m_urgent_abydos",
                Title = "Urgent Flood Relief",
                Description = "Urgent! Transport 3 Emmer Grain from Edfu to Abydos Warehouse before 180s expire.",
                Type = MissionType.UrgentDelivery,
                OriginCity = CityId.Edfu,
                DestinationCity = CityId.Abydos,
                PrimaryCargo = CargoType.Grain,
                PrimaryTargetQty = 3,
                TimeLimitSeconds = 180f,
                RewardDeben = 160
            },
            new MissionDefinition
            {
                Id = "m_procure_edfu",
                Title = "Southern Copper Procurement",
                Description = "Visit Edfu Market in the south and purchase 3 Copper Ingots for royal stores.",
                Type = MissionType.MarketProcurement,
                OriginCity = CityId.Thebes,
                DestinationCity = CityId.Edfu,
                PrimaryCargo = CargoType.Copper,
                PrimaryTargetQty = 3,
                RewardDeben = 85
            }
        };

        public static IReadOnlyList<MissionDefinition> All => Missions;

        public static MissionDefinition GetById(string id)
        {
            for (int i = 0; i < Missions.Length; i++)
            {
                if (string.Equals(Missions[i].Id, id, StringComparison.Ordinal))
                {
                    return Missions[i];
                }
            }
            return Missions[0];
        }
    }

    public sealed class MissionProgressState
    {
        public string MissionId { get; }
        public MissionStatus Status { get; set; }
        public float RemainingSeconds { get; set; }
        public int DeliveredPrimary { get; set; }
        public int DeliveredSecondary { get; set; }
        public bool HarborArrived { get; set; }
        public bool RewardPaid { get; set; }

        public MissionProgressState(MissionDefinition def)
        {
            MissionId = def.Id;
            Reset(def);
        }

        public void Reset(MissionDefinition def)
        {
            Status = MissionStatus.Available;
            RemainingSeconds = def.TimeLimitSeconds;
            DeliveredPrimary = 0;
            DeliveredSecondary = 0;
            HarborArrived = false;
            RewardPaid = false;
        }
    }

    /// <summary>
    /// Shared geometric harbor evaluation so PC/Android physics triggers and unit tests use identical zone math.
    /// </summary>
    public static class HarborZoneMath
    {
        public const float DefaultHalfExtentX = 14f;
        public const float DefaultHalfExtentZ = 18f;
        public const float DefaultApproachRadius = 46f;

        public static bool IsInsideHarborZone(
            float x,
            float z,
            float centerX,
            float centerZ,
            float halfExtentX = DefaultHalfExtentX,
            float halfExtentZ = DefaultHalfExtentZ)
        {
            return Math.Abs(x - centerX) <= halfExtentX &&
                   Math.Abs(z - centerZ) <= halfExtentZ;
        }

        public static bool IsApproachingHarborZone(
            float x,
            float z,
            float centerX,
            float centerZ,
            float approachRadius = DefaultApproachRadius,
            float halfExtentX = DefaultHalfExtentX,
            float halfExtentZ = DefaultHalfExtentZ)
        {
            if (IsInsideHarborZone(x, z, centerX, centerZ, halfExtentX, halfExtentZ))
            {
                return false;
            }
            float dx = x - centerX;
            float dz = z - centerZ;
            return (dx * dx + dz * dz) <= (approachRadius * approachRadius);
        }
    }

    /// <summary>
    /// Authoritative game state for treasury, satchel/cart/boat inventories,
    /// authored mission progression, exact-once rewards, and city trade.
    /// Independent of UnityEngine so EditMode/dotnet unit tests run headlessly.
    /// </summary>
    public sealed class PharaohRoadSession
    {
        public const int DefaultStartingMoney = 260;
        public const int SatchelCapacity = 16;
        public const int CartCapacity = 24;
        public const int BoatCapacity = 36;

        private readonly Dictionary<string, MissionProgressState> _missionStates = new Dictionary<string, MissionProgressState>(StringComparer.Ordinal);
        private readonly HashSet<string> _paidMissionRewards = new HashSet<string>(StringComparer.Ordinal);

        public int MoneyDeben { get; private set; }
        public int TotalSpentDeben { get; private set; }
        public int TotalEarnedDeben { get; private set; }
        public int TotalDeliveredUnits { get; private set; }
        public int TotalSoldUnits { get; private set; }

        public CargoHold Satchel { get; } = new CargoHold(SatchelCapacity);
        public CargoHold CartHold { get; } = new CargoHold(CartCapacity);
        public CargoHold BoatHold { get; } = new CargoHold(BoatCapacity);

        public string ActiveMissionId { get; private set; }
        public MissionDefinition ActiveMissionDef => string.IsNullOrEmpty(ActiveMissionId) ? null : MissionBoardCatalog.GetById(ActiveMissionId);
        public MissionProgressState ActiveMissionState => (!string.IsNullOrEmpty(ActiveMissionId) && _missionStates.TryGetValue(ActiveMissionId, out var st)) ? st : null;

        public int CompletedMissionCount
        {
            get
            {
                int c = 0;
                foreach (var kv in _missionStates)
                {
                    if (kv.Value.Status == MissionStatus.Completed) c++;
                }
                return c;
            }
        }

        public PharaohRoadSession(int startingMoney = DefaultStartingMoney)
        {
            MoneyDeben = startingMoney;
            Reset(startingMoney);
        }

        public void Reset(int startingMoney = DefaultStartingMoney)
        {
            MoneyDeben = startingMoney;
            TotalSpentDeben = 0;
            TotalEarnedDeben = 0;
            TotalDeliveredUnits = 0;
            TotalSoldUnits = 0;
            Satchel.Clear();
            CartHold.Clear();
            BoatHold.Clear();
            _paidMissionRewards.Clear();

            foreach (var def in MissionBoardCatalog.All)
            {
                if (_missionStates.TryGetValue(def.Id, out var existing))
                {
                    existing.Reset(def);
                }
                else
                {
                    _missionStates[def.Id] = new MissionProgressState(def);
                }
            }

            // Start immediately with the introductory Grain for Abydos contract active
            AcceptMission(MissionBoardCatalog.All[0].Id, out _);
        }

        public MissionProgressState GetMissionState(string missionId)
        {
            return _missionStates.TryGetValue(missionId, out var st) ? st : null;
        }

        public bool AcceptMission(string missionId, out string message)
        {
            message = string.Empty;
            if (!_missionStates.TryGetValue(missionId, out var next))
            {
                message = "Unknown mission.";
                return false;
            }
            if (next.Status == MissionStatus.Completed)
            {
                message = "Mission already completed.";
                return false;
            }

            if (!string.IsNullOrEmpty(ActiveMissionId) &&
                ActiveMissionId != missionId &&
                _missionStates.TryGetValue(ActiveMissionId, out var prev) &&
                prev.Status == MissionStatus.Active)
            {
                prev.Status = MissionStatus.Available;
            }

            var def = MissionBoardCatalog.GetById(missionId);
            if (next.Status == MissionStatus.Failed)
            {
                next.Reset(def);
            }

            next.Status = MissionStatus.Active;
            next.RemainingSeconds = def.TimeLimitSeconds;
            ActiveMissionId = missionId;
            message = $"Accepted: {def.Title}";
            return true;
        }

        public bool TryBuyCommodity(CityId city, CargoType type, int qty, CargoHold targetHold, out string error)
        {
            error = string.Empty;
            var info = KingdomCatalog.GetCargoInfo(type);
            if (!info.IsMarketCommodity)
            {
                error = $"{info.DisplayName} is collected at pens/barracks, not bought at market.";
                return false;
            }
            if (qty <= 0)
            {
                error = "Quantity must be positive.";
                return false;
            }

            int unitPrice = KingdomCatalog.GetBuyPrice(city, type);
            long totalCost = (long)unitPrice * qty;
            if (totalCost > MoneyDeben)
            {
                error = $"Need {totalCost} Deben (have {MoneyDeben}d).";
                return false;
            }
            if (targetHold == null || !targetHold.CanFit(type, qty))
            {
                error = "Target hold does not have enough capacity.";
                return false;
            }
            if (!targetHold.TryAdd(type, qty))
            {
                error = "Could not add cargo.";
                return false;
            }

            MoneyDeben -= (int)totalCost;
            TotalSpentDeben += (int)totalCost;

            // Check Market Procurement missions (e.g. buy Copper at Edfu)
            EvaluateProcurementOnBuy(city, type, qty);
            return true;
        }

        public bool TrySellCommodity(CityId city, CargoType type, int qty, CargoHold sourceHold, out int revenue, out string error)
        {
            revenue = 0;
            error = string.Empty;
            var info = KingdomCatalog.GetCargoInfo(type);
            if (!info.IsMarketCommodity)
            {
                error = $"{info.DisplayName} cannot be sold at market stalls.";
                return false;
            }
            if (qty <= 0 || sourceHold == null || !sourceHold.TryRemove(type, qty))
            {
                error = $"Not enough {info.DisplayName} in hold.";
                return false;
            }

            revenue = KingdomCatalog.GetSellPrice(city, type) * qty;
            MoneyDeben += revenue;
            TotalEarnedDeben += revenue;
            TotalSoldUnits += qty;

            // Check Timber & Copper Trade mission credit when selling at destination
            EvaluateDeliveryOrSale(city, type, qty, isMarketSale: true);
            return true;
        }

        public bool TryCollectSpecialUnit(CargoType type, int qty, CargoHold targetHold, out string error)
        {
            error = string.Empty;
            if (type != CargoType.Livestock && type != CargoType.Soldiers)
            {
                error = "Only Livestock or Soldiers are collected from special stations.";
                return false;
            }
            if (qty <= 0)
            {
                error = "Quantity must be positive.";
                return false;
            }
            if (targetHold == null || !targetHold.CanFit(type, qty))
            {
                int avail = targetHold?.RemainingCapacityUnits ?? 0;
                int weight = KingdomCatalog.GetCargoInfo(type).WeightUnits;
                error = $"Hold full! Need {qty * weight} cap units, {avail} free.";
                return false;
            }
            if (!targetHold.TryAdd(type, qty))
            {
                error = "Failed to board unit into cargo hold.";
                return false;
            }
            return true;
        }

        public int TransferAll(CargoHold from, CargoHold to, bool skipNonMarketSpecials = false)
        {
            if (from == null || to == null || from == to) return 0;
            int moved = 0;
            for (int i = 0; i < 5; i++)
            {
                var type = (CargoType)i;
                if (skipNonMarketSpecials && (type == CargoType.Livestock || type == CargoType.Soldiers))
                {
                    continue;
                }
                int count = from.GetQuantity(type);
                for (int q = 0; q < count; q++)
                {
                    if (!to.CanFit(type, 1)) break;
                    if (from.TryRemove(type, 1) && to.TryAdd(type, 1))
                    {
                        moved++;
                    }
                }
            }
            return moved;
        }

        public int DeliverRelevantCargoAtCity(CityId city, out bool missionCompletedNow, out string note)
        {
            missionCompletedNow = false;
            note = string.Empty;

            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active)
            {
                note = "No active mission.";
                return 0;
            }
            if (def.DestinationCity != city)
            {
                note = $"Destination for '{def.Title}' is {KingdomCatalog.GetCity(def.DestinationCity).DisplayName}.";
                return 0;
            }
            if (def.Type == MissionType.MarketProcurement)
            {
                note = $"Purchase {def.PrimaryTargetQty} {KingdomCatalog.GetCargoInfo(def.PrimaryCargo).DisplayName} at {KingdomCatalog.GetCity(city).DisplayName} Market.";
                return 0;
            }
            if (def.Type == MissionType.TimberCopperTrade)
            {
                note = $"Sell Timber & Copper at {KingdomCatalog.GetCity(city).DisplayName} Market to complete this trade contract!";
                return 0;
            }

            int neededPrimary = Math.Max(0, def.PrimaryTargetQty - st.DeliveredPrimary);
            int delivered = PullFromAllHolds(def.PrimaryCargo, neededPrimary);
            if (delivered > 0)
            {
                st.DeliveredPrimary += delivered;
                TotalDeliveredUnits += delivered;
            }

            if (def.SecondaryCargo.HasValue && def.SecondaryTargetQty > 0)
            {
                int neededSec = Math.Max(0, def.SecondaryTargetQty - st.DeliveredSecondary);
                int secDel = PullFromAllHolds(def.SecondaryCargo.Value, neededSec);
                if (secDel > 0)
                {
                    st.DeliveredSecondary += secDel;
                    TotalDeliveredUnits += secDel;
                    delivered += secDel;
                }
            }

            missionCompletedNow = CheckAndCompleteActiveMission();
            if (delivered == 0)
            {
                note = $"No matching {KingdomCatalog.GetCargoInfo(def.PrimaryCargo).DisplayName} aboard Satchel, Cart, or Boat.";
            }
            else if (missionCompletedNow)
            {
                note = $"Mission Complete: {def.Title} (+{def.RewardDeben} Deben)!";
            }
            else
            {
                note = $"Delivered {delivered} units ({st.DeliveredPrimary}/{def.PrimaryTargetQty}).";
            }
            return delivered;
        }

        public bool MarkHarborArrived(CityId harborCity)
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return false;
            if (def.DestinationCity != harborCity || st.HarborArrived) return false;
            st.HarborArrived = true;
            return true;
        }

        public bool TickMissionTimer(float deltaTimeSeconds)
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return false;
            if (def.TimeLimitSeconds <= 0f) return false;

            st.RemainingSeconds = Math.Max(0f, st.RemainingSeconds - Math.Max(0f, deltaTimeSeconds));
            if (st.RemainingSeconds <= 0f)
            {
                st.Status = MissionStatus.Failed;
                return true; // expired just now
            }
            return false;
        }

        public int GetTotalOwnedCount(CargoType type)
        {
            return Satchel.GetQuantity(type) + CartHold.GetQuantity(type) + BoatHold.GetQuantity(type);
        }

        private int PullFromAllHolds(CargoType type, int maxToPull)
        {
            if (maxToPull <= 0) return 0;
            int pulled = 0;
            CargoHold[] holds = { BoatHold, CartHold, Satchel };
            for (int h = 0; h < holds.Length && pulled < maxToPull; h++)
            {
                int avail = holds[h].GetQuantity(type);
                int take = Math.Min(avail, maxToPull - pulled);
                if (take > 0 && holds[h].TryRemove(type, take))
                {
                    pulled += take;
                }
            }
            return pulled;
        }

        private void EvaluateProcurementOnBuy(CityId city, CargoType type, int qty)
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return;
            if (def.Type != MissionType.MarketProcurement || def.DestinationCity != city) return;

            if (type == def.PrimaryCargo)
            {
                st.DeliveredPrimary = Math.Min(def.PrimaryTargetQty, st.DeliveredPrimary + qty);
                CheckAndCompleteActiveMission();
            }
        }

        private void EvaluateDeliveryOrSale(CityId city, CargoType type, int qty, bool isMarketSale)
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return;
            if (def.DestinationCity != city) return;
            if (def.Type == MissionType.TimberCopperTrade && !isMarketSale) return;

            if (type == def.PrimaryCargo)
            {
                st.DeliveredPrimary = Math.Min(def.PrimaryTargetQty, st.DeliveredPrimary + qty);
            }
            else if (def.SecondaryCargo.HasValue && type == def.SecondaryCargo.Value)
            {
                st.DeliveredSecondary = Math.Min(def.SecondaryTargetQty, st.DeliveredSecondary + qty);
            }
            CheckAndCompleteActiveMission();
        }

        private bool CheckAndCompleteActiveMission()
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return false;

            bool primaryDone = st.DeliveredPrimary >= def.PrimaryTargetQty;
            bool secondaryDone = !def.SecondaryCargo.HasValue || st.DeliveredSecondary >= def.SecondaryTargetQty;
            if (!primaryDone || !secondaryDone) return false;

            st.Status = MissionStatus.Completed;
            if (!st.RewardPaid && _paidMissionRewards.Add(def.Id))
            {
                st.RewardPaid = true;
                MoneyDeben += def.RewardDeben;
                TotalEarnedDeben += def.RewardDeben;
            }
            return true;
        }
    }
}
