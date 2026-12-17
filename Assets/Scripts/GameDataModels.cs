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

    public enum ObjectiveStationTarget
    {
        MissionBoard = 0,
        CityMarket = 1,
        WarehouseDelivery = 2,
        LivestockPen = 3,
        MilitaryPost = 4,
        HarborTransfer = 5
    }

    public enum MerchantSpecialty
    {
        General = 0,
        GrainAgriculture = 1,
        Livestock = 2,
        TimberCopper = 3
    }

    /// <summary>
    /// Centralized, Unity-independent Resources path mappings for all merchant,
    /// mission, cargo, and city illustrations so UI cards stay purely data-driven.
    /// </summary>
    public static class CardArtKeys
    {
        public static MerchantSpecialty GetMerchantSpecialty(CityId city, bool isLivestockStation = false)
        {
            if (isLivestockStation) return MerchantSpecialty.Livestock;
            return city switch
            {
                CityId.Edfu => MerchantSpecialty.GrainAgriculture,
                CityId.Abydos => MerchantSpecialty.TimberCopper,
                _ => MerchantSpecialty.General
            };
        }

        public static string GetMerchantArtKey(MerchantSpecialty specialty)
        {
            return specialty switch
            {
                MerchantSpecialty.GrainAgriculture => "CardArt/Merchants/merchant_grain",
                MerchantSpecialty.Livestock => "CardArt/Merchants/merchant_livestock",
                MerchantSpecialty.TimberCopper => "CardArt/Merchants/merchant_timber_copper",
                _ => "CardArt/Merchants/merchant_general"
            };
        }

        public static string GetMissionArtKey(string missionId)
        {
            return missionId switch
            {
                "m_agri_abydos" => "CardArt/Missions/mission_grain_delivery",
                "m_livestock_edfu" => "CardArt/Missions/mission_livestock_transport",
                "m_trade_memphis" => "CardArt/Missions/mission_timber_copper",
                "m_military_memphis" => "CardArt/Missions/mission_military_reinforcement",
                "m_urgent_abydos" => "CardArt/Missions/mission_urgent_delivery",
                "m_procure_edfu" => "CardArt/Missions/mission_market_procurement",
                _ => "CardArt/Missions/mission_grain_delivery"
            };
        }

        public static string GetCargoArtKey(CargoType cargoType, bool alternateCattle = false)
        {
            return cargoType switch
            {
                CargoType.Grain => "CardArt/Cargo/cargo_grain",
                CargoType.Timber => "CardArt/Cargo/cargo_timber",
                CargoType.Copper => "CardArt/Cargo/cargo_copper",
                CargoType.Livestock => alternateCattle ? "CardArt/Cargo/cargo_cattle" : "CardArt/Cargo/cargo_goats",
                CargoType.Soldiers => "CardArt/Cargo/cargo_military",
                _ => "CardArt/Cargo/cargo_grain"
            };
        }

        public static string GetCityArtKey(CityId city)
        {
            return city switch
            {
                CityId.Edfu => "CardArt/Cities/city_edfu",
                CityId.Thebes => "CardArt/Cities/city_thebes",
                CityId.Abydos => "CardArt/Cities/city_abydos",
                CityId.Memphis => "CardArt/Cities/city_memphis",
                _ => "CardArt/Cities/city_thebes"
            };
        }
    }

    public readonly struct ObjectiveStepInfo
    {
        public readonly bool HasActiveMission;
        public readonly bool AllMissionsCompleted;
        public readonly string MissionId;
        public readonly string MissionTitle;
        public readonly string RouteLabel;
        public readonly string StepText;
        public readonly int CurrentProgress;
        public readonly int TargetProgress;
        public readonly string SecondaryProgressText;
        public readonly int RewardDeben;
        public readonly float RemainingSeconds;
        public readonly bool IsTimed;
        public readonly bool IsFailed;
        public readonly CityId TargetCity;
        public readonly ObjectiveStationTarget TargetStation;

        public ObjectiveStepInfo(
            bool hasActiveMission,
            bool allMissionsCompleted,
            string missionId,
            string missionTitle,
            string routeLabel,
            string stepText,
            int currentProgress,
            int targetProgress,
            string secondaryProgressText,
            int rewardDeben,
            float remainingSeconds,
            bool isTimed,
            bool isFailed,
            CityId targetCity,
            ObjectiveStationTarget targetStation)
        {
            HasActiveMission = hasActiveMission;
            AllMissionsCompleted = allMissionsCompleted;
            MissionId = missionId;
            MissionTitle = missionTitle;
            RouteLabel = routeLabel;
            StepText = stepText;
            CurrentProgress = currentProgress;
            TargetProgress = targetProgress;
            SecondaryProgressText = secondaryProgressText;
            RewardDeben = rewardDeben;
            RemainingSeconds = remainingSeconds;
            IsTimed = isTimed;
            IsFailed = isFailed;
            TargetCity = targetCity;
            TargetStation = targetStation;
        }
    }

    /// <summary>
    /// Pure navigation calculations for the HUD compass strip and destination direction markers.
    /// </summary>
    public static class NavigationMath
    {
        public static float ComputeBearingDegrees(float fromX, float fromZ, float toX, float toZ)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            if ((dx * dx + dz * dz) < 0.0001f) return 0f;
            double deg = Math.Atan2(dx, dz) * (180.0 / Math.PI);
            deg %= 360.0;
            if (deg < 0.0) deg += 360.0;
            return (float)deg;
        }

        public static float ComputeSignedDeltaAngle(float currentHeadingDeg, float targetBearingDeg)
        {
            double delta = (targetBearingDeg - currentHeadingDeg) % 360.0;
            if (delta > 180.0) delta -= 360.0;
            if (delta < -180.0) delta += 360.0;
            return (float)delta;
        }

        public static float ComputeHorizontalDistance(float fromX, float fromZ, float toX, float toZ)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static float ComputeCompassNormalizedX(float signedDeltaDeg, float halfFovDeg = 90f)
        {
            if (halfFovDeg <= 0.01f) return 0f;
            float norm = signedDeltaDeg / halfFovDeg;
            if (norm < -1f) return -1f;
            if (norm > 1f) return 1f;
            return norm;
        }
    }

    [Serializable]
    public sealed class SessionSnapshot
    {
        public int MoneyDeben;
        public int TotalSpentDeben;
        public int TotalEarnedDeben;
        public int TotalDeliveredUnits;
        public int TotalSoldUnits;
        public string ActiveMissionId;
        public int[] SatchelCounts = new int[5];
        public int[] CartCounts = new int[5];
        public int[] BoatCounts = new int[5];
        public int[] DeliveredByCargo = new int[5];
        public int CompletedDestinationMask;

        public string[] MissionIds = Array.Empty<string>();
        public int[] MissionStatuses = Array.Empty<int>();
        public float[] MissionRemainingSeconds = Array.Empty<float>();
        public int[] MissionDeliveredPrimary = Array.Empty<int>();
        public int[] MissionDeliveredSecondary = Array.Empty<int>();
        public bool[] MissionHarborArrived = Array.Empty<bool>();
        public bool[] MissionRewardPaid = Array.Empty<bool>();

        public float PlayerX;
        public float PlayerY;
        public float PlayerZ;
        public float PlayerYaw;
        public float CartX;
        public float CartY;
        public float CartZ;
        public float CartYaw;
        public float BoatX;
        public float BoatY;
        public float BoatZ;
        public float BoatYaw;

        public bool TutorialCompleted;
        public int TutorialStepIndex;
        public bool TutorialPaused;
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
        public bool UnlimitedCapacity { get; set; }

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

        public int RemainingCapacityUnits => UnlimitedCapacity ? 9999 : Math.Max(0, MaxCapacityUnits - UsedCapacityUnits);

        public int MaxQuantityFit(CargoType type)
        {
            if (UnlimitedCapacity) return 9999;
            int w = Math.Max(1, KingdomCatalog.GetCargoInfo(type).WeightUnits);
            return RemainingCapacityUnits / w;
        }

        public bool CanFit(CargoType type, int quantity)
        {
            if (quantity <= 0) return false;
            if (UnlimitedCapacity) return true;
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
        private readonly int[] _deliveredByCargo = new int[5];
        private readonly HashSet<CityId> _completedDestinations = new HashSet<CityId>();

        public event Action OnStateChanged;
        public int StateVersion { get; private set; }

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
            Array.Clear(_deliveredByCargo, 0, _deliveredByCargo.Length);
            _completedDestinations.Clear();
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
            NotifyChanged();
        }

        public int GetDeliveredCount(CargoType type) => _deliveredByCargo[(int)type];
        public bool HasCompletedDestination(CityId city) => _completedDestinations.Contains(city);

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
            NotifyChanged();
            return true;
        }

        public bool TryBuyCommodityAutoHold(CityId city, CargoType type, int qty, out string holdLabel, out string error)
        {
            holdLabel = "Satchel";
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

            CargoHold singleFit = null;
            if (Satchel.CanFit(type, qty)) { singleFit = Satchel; holdLabel = "Satchel"; }
            else if (CartHold.CanFit(type, qty)) { singleFit = CartHold; holdLabel = "Ox-Cart"; }
            else if (BoatHold.CanFit(type, qty)) { singleFit = BoatHold; holdLabel = "Nile Boat"; }

            if (singleFit != null)
            {
                if (!singleFit.TryAdd(type, qty))
                {
                    error = "Could not add cargo.";
                    return false;
                }
            }
            else
            {
                int totalFit = Satchel.MaxQuantityFit(type) + CartHold.MaxQuantityFit(type) + BoatHold.MaxQuantityFit(type);
                if (totalFit < qty)
                {
                    int freeUnits = Satchel.RemainingCapacityUnits + CartHold.RemainingCapacityUnits + BoatHold.RemainingCapacityUnits;
                    error = $"All holds full! Need {qty * info.WeightUnits}u, {freeUnits}u free total. Drop items or enable Free Play.";
                    return false;
                }

                int remaining = qty;
                CargoHold[] order = { Satchel, CartHold, BoatHold };
                for (int i = 0; i < order.Length && remaining > 0; i++)
                {
                    int take = Math.Min(remaining, order[i].MaxQuantityFit(type));
                    if (take > 0 && order[i].TryAdd(type, take)) remaining -= take;
                }
                holdLabel = "Combined Holds";
            }

            MoneyDeben -= (int)totalCost;
            TotalSpentDeben += (int)totalCost;
            EvaluateProcurementOnBuy(city, type, qty);
            NotifyChanged();
            return true;
        }

        public void SetUnlimitedCapacity(bool enabled)
        {
            Satchel.UnlimitedCapacity = enabled;
            CartHold.UnlimitedCapacity = enabled;
            BoatHold.UnlimitedCapacity = enabled;
            NotifyChanged();
        }

        public void GrantDebugDeben(int amount)
        {
            if (amount <= 0) return;
            MoneyDeben += amount;
            NotifyChanged();
        }

        public bool TryDiscardCargo(CargoHold hold, CargoType type, int qty)
        {
            if (hold == null || qty <= 0) return false;
            int avail = hold.GetQuantity(type);
            int drop = Math.Min(avail, qty);
            if (drop <= 0 || !hold.TryRemove(type, drop)) return false;
            NotifyChanged();
            return true;
        }

        public bool TryCollectSpecialAutoHold(CargoType type, int qty, CargoHold preferredHold, out string holdLabel, out string error)
        {
            holdLabel = "Ox-Cart";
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

            CargoHold[] order = preferredHold == BoatHold
                ? new[] { BoatHold, CartHold, Satchel }
                : new[] { CartHold, BoatHold, Satchel };
            string[] names = preferredHold == BoatHold
                ? new[] { "Nile Boat", "Ox-Cart", "Satchel" }
                : new[] { "Ox-Cart", "Nile Boat", "Satchel" };

            for (int i = 0; i < order.Length; i++)
            {
                if (order[i].CanFit(type, qty) && order[i].TryAdd(type, qty))
                {
                    holdLabel = names[i];
                    NotifyChanged();
                    return true;
                }
            }

            int totalFit = order[0].MaxQuantityFit(type) + order[1].MaxQuantityFit(type) + order[2].MaxQuantityFit(type);
            if (totalFit >= qty)
            {
                int rem = qty;
                for (int i = 0; i < order.Length && rem > 0; i++)
                {
                    int take = Math.Min(rem, order[i].MaxQuantityFit(type));
                    if (take > 0 && order[i].TryAdd(type, take)) rem -= take;
                }
                holdLabel = "Combined Holds";
                NotifyChanged();
                return true;
            }

            int freeUnits = CartHold.RemainingCapacityUnits + BoatHold.RemainingCapacityUnits + Satchel.RemainingCapacityUnits;
            int weight = KingdomCatalog.GetCargoInfo(type).WeightUnits;
            error = $"All holds full! Need {qty * weight}u, {freeUnits}u free total. Drop items or enable Free Play.";
            return false;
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
            NotifyChanged();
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
            NotifyChanged();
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
            NotifyChanged();
            return true;
        }

        public bool TryTransferItem(CargoHold from, CargoHold to, CargoType type, int qty)
        {
            if (from == null || to == null || from == to || qty <= 0) return false;
            if (from.GetQuantity(type) < qty || !to.CanFit(type, qty)) return false;
            if (!from.TryRemove(type, qty)) return false;
            if (!to.TryAdd(type, qty))
            {
                from.TryAdd(type, qty);
                return false;
            }
            NotifyChanged();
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
            if (moved > 0) NotifyChanged();
            return moved;
        }

        public int DeliverRelevantCargoAtCity(CityId city, out bool missionCompletedNow, out string note)
        {
            missionCompletedNow = false;
            note = string.Empty;

            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active || def.DestinationCity != city)
            {
                // Auto-match an available/failed delivery contract targeting this city if the player arrived with its required cargo
                foreach (var m in MissionBoardCatalog.All)
                {
                    if (m.DestinationCity != city) continue;
                    if (m.Type != MissionType.LivestockTransport && m.Type != MissionType.MilitaryReinforcement) continue;
                    if (_missionStates.TryGetValue(m.Id, out var candSt) && candSt.Status != MissionStatus.Completed && GetTotalOwnedCount(m.PrimaryCargo) > 0)
                    {
                        AcceptMission(m.Id, out _);
                        def = ActiveMissionDef;
                        st = ActiveMissionState;
                        break;
                    }
                }
            }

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
                _deliveredByCargo[(int)def.PrimaryCargo] += delivered;
            }

            if (def.SecondaryCargo.HasValue && def.SecondaryTargetQty > 0)
            {
                int neededSec = Math.Max(0, def.SecondaryTargetQty - st.DeliveredSecondary);
                int secDel = PullFromAllHolds(def.SecondaryCargo.Value, neededSec);
                if (secDel > 0)
                {
                    st.DeliveredSecondary += secDel;
                    TotalDeliveredUnits += secDel;
                    _deliveredByCargo[(int)def.SecondaryCargo.Value] += secDel;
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
            if (delivered > 0 || missionCompletedNow) NotifyChanged();
            return delivered;
        }

        public CargoType? GetNextNeededMarketCargo(CityId? marketCity = null)
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return null;

            if (def.Type == MissionType.MarketProcurement)
            {
                if (marketCity.HasValue && marketCity.Value != def.DestinationCity) return null;
                return st.DeliveredPrimary < def.PrimaryTargetQty ? def.PrimaryCargo : (CargoType?)null;
            }

            if (KingdomCatalog.GetCargoInfo(def.PrimaryCargo).IsMarketCommodity)
            {
                int remPrimary = Math.Max(0, def.PrimaryTargetQty - st.DeliveredPrimary);
                if (remPrimary > 0 && GetTotalOwnedCount(def.PrimaryCargo) < remPrimary)
                {
                    return def.PrimaryCargo;
                }
            }

            if (def.SecondaryCargo.HasValue && KingdomCatalog.GetCargoInfo(def.SecondaryCargo.Value).IsMarketCommodity)
            {
                int remSec = Math.Max(0, def.SecondaryTargetQty - st.DeliveredSecondary);
                if (remSec > 0 && GetTotalOwnedCount(def.SecondaryCargo.Value) < remSec)
                {
                    return def.SecondaryCargo.Value;
                }
            }

            return null;
        }

        public bool MarkHarborArrived(CityId harborCity)
        {
            var def = ActiveMissionDef;
            var st = ActiveMissionState;
            if (def == null || st == null || st.Status != MissionStatus.Active) return false;
            if (def.DestinationCity != harborCity || st.HarborArrived) return false;
            st.HarborArrived = true;
            NotifyChanged();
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
                NotifyChanged();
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
                int prev = st.DeliveredPrimary;
                st.DeliveredPrimary = Math.Min(def.PrimaryTargetQty, st.DeliveredPrimary + qty);
                if (isMarketSale) _deliveredByCargo[(int)type] += (st.DeliveredPrimary - prev);
            }
            else if (def.SecondaryCargo.HasValue && type == def.SecondaryCargo.Value)
            {
                int prev = st.DeliveredSecondary;
                st.DeliveredSecondary = Math.Min(def.SecondaryTargetQty, st.DeliveredSecondary + qty);
                if (isMarketSale) _deliveredByCargo[(int)type] += (st.DeliveredSecondary - prev);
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
            _completedDestinations.Add(def.DestinationCity);
            if (!st.RewardPaid && _paidMissionRewards.Add(def.Id))
            {
                st.RewardPaid = true;
                MoneyDeben += def.RewardDeben;
                TotalEarnedDeben += def.RewardDeben;
            }
            return true;
        }

        public ObjectiveStepInfo GetActiveObjectiveStep(CityId currentCity)
        {
            bool allDone = CompletedMissionCount >= MissionBoardCatalog.All.Count;
            var def = ActiveMissionDef;
            var st = ActiveMissionState;

            if (def == null || st == null || st.Status == MissionStatus.Completed)
            {
                string idleText = allDone
                    ? "All 6 royal contracts complete! Sail or trade freely across Egypt."
                    : "All clear! Visit any Golden Pillar Mission Board or tap MISSIONS.";
                return new ObjectiveStepInfo(
                    hasActiveMission: false,
                    allMissionsCompleted: allDone,
                    missionId: string.Empty,
                    missionTitle: allDone ? "Grand Merchant of the Nile" : "No Active Contract",
                    routeLabel: KingdomCatalog.GetCity(currentCity).DisplayName.ToUpperInvariant(),
                    stepText: idleText,
                    currentProgress: CompletedMissionCount,
                    targetProgress: MissionBoardCatalog.All.Count,
                    secondaryProgressText: string.Empty,
                    rewardDeben: 0,
                    remainingSeconds: 0f,
                    isTimed: false,
                    isFailed: false,
                    targetCity: currentCity,
                    targetStation: ObjectiveStationTarget.MissionBoard);
            }

            string origName = KingdomCatalog.GetCity(def.OriginCity).DisplayName;
            string destName = KingdomCatalog.GetCity(def.DestinationCity).DisplayName;
            string routeLabel = $"{origName.ToUpperInvariant()} -> {destName.ToUpperInvariant()}";

            if (st.Status == MissionStatus.Failed)
            {
                return new ObjectiveStepInfo(
                    hasActiveMission: true,
                    allMissionsCompleted: false,
                    missionId: def.Id,
                    missionTitle: def.Title,
                    routeLabel: routeLabel,
                    stepText: $"Contract expired! Open {origName} or {destName} Mission Board to retry.",
                    currentProgress: st.DeliveredPrimary,
                    targetProgress: def.PrimaryTargetQty,
                    secondaryProgressText: string.Empty,
                    rewardDeben: def.RewardDeben,
                    remainingSeconds: 0f,
                    isTimed: def.TimeLimitSeconds > 0f,
                    isFailed: true,
                    targetCity: currentCity,
                    targetStation: ObjectiveStationTarget.MissionBoard);
            }

            string pName = KingdomCatalog.GetCargoInfo(def.PrimaryCargo).DisplayName;
            int remPrimary = Math.Max(0, def.PrimaryTargetQty - st.DeliveredPrimary);
            int ownedPrimary = GetTotalOwnedCount(def.PrimaryCargo);
            int remSec = def.SecondaryCargo.HasValue ? Math.Max(0, def.SecondaryTargetQty - st.DeliveredSecondary) : 0;
            int ownedSec = def.SecondaryCargo.HasValue ? GetTotalOwnedCount(def.SecondaryCargo.Value) : 0;

            string secText = string.Empty;
            if (def.SecondaryCargo.HasValue)
            {
                string sName = KingdomCatalog.GetCargoInfo(def.SecondaryCargo.Value).DisplayName;
                secText = $"Copper/Sec: {st.DeliveredSecondary}/{def.SecondaryTargetQty} {sName} (Aboard: {ownedSec})";
            }

            CityId targetCity = def.DestinationCity;
            ObjectiveStationTarget targetStation = ObjectiveStationTarget.WarehouseDelivery;
            string stepText;
            int curProg = st.DeliveredPrimary;
            int maxProg = def.PrimaryTargetQty;

            if (def.Type == MissionType.MarketProcurement)
            {
                targetCity = def.DestinationCity;
                targetStation = ObjectiveStationTarget.CityMarket;
                stepText = $"Visit {destName} Market and purchase {remPrimary} {pName}.";
            }
            else if (remPrimary > 0 && ownedPrimary < remPrimary)
            {
                targetCity = def.OriginCity;
                int needBuy = remPrimary - ownedPrimary;
                switch (def.Type)
                {
                    case MissionType.LivestockTransport:
                        targetStation = ObjectiveStationTarget.LivestockPen;
                        stepText = $"Collect {needBuy} Livestock at {origName} Pen onto Ox-Cart.";
                        break;
                    case MissionType.MilitaryReinforcement:
                        targetStation = ObjectiveStationTarget.MilitaryPost;
                        stepText = $"Muster {needBuy} Soldiers at {origName} Barracks onto Cart/Boat.";
                        break;
                    default:
                        targetStation = ObjectiveStationTarget.CityMarket;
                        stepText = $"Acquire {needBuy} more {pName} at {origName} Market.";
                        break;
                }
                curProg = Math.Min(def.PrimaryTargetQty, st.DeliveredPrimary + ownedPrimary);
            }
            else if (remSec > 0 && ownedSec < remSec)
            {
                targetCity = def.OriginCity;
                targetStation = ObjectiveStationTarget.CityMarket;
                string sName = KingdomCatalog.GetCargoInfo(def.SecondaryCargo.Value).DisplayName;
                stepText = $"Buy {remSec - ownedSec} {sName} at {origName} Market.";
                curProg = Math.Min(def.SecondaryTargetQty, st.DeliveredSecondary + ownedSec);
                maxProg = def.SecondaryTargetQty;
            }
            else
            {
                targetCity = def.DestinationCity;
                switch (def.Type)
                {
                    case MissionType.LivestockTransport:
                        targetStation = ObjectiveStationTarget.LivestockPen;
                        stepText = $"Deliver {remPrimary} Livestock to {destName} Livestock Yard.";
                        break;
                    case MissionType.MilitaryReinforcement:
                        targetStation = ObjectiveStationTarget.MilitaryPost;
                        stepText = $"Deploy {remPrimary} Soldiers at {destName} Garrison.";
                        break;
                    case MissionType.TimberCopperTrade:
                        targetStation = ObjectiveStationTarget.CityMarket;
                        stepText = $"Sell {remPrimary} {pName} & {remSec} Copper at {destName} Market.";
                        break;
                    default:
                        targetStation = ObjectiveStationTarget.WarehouseDelivery;
                        stepText = $"Deliver {remPrimary} {pName} to {destName} Warehouse.";
                        break;
                }
            }

            return new ObjectiveStepInfo(
                hasActiveMission: true,
                allMissionsCompleted: allDone,
                missionId: def.Id,
                missionTitle: def.Title,
                routeLabel: routeLabel,
                stepText: stepText,
                currentProgress: curProg,
                targetProgress: maxProg,
                secondaryProgressText: secText,
                rewardDeben: def.RewardDeben,
                remainingSeconds: st.RemainingSeconds,
                isTimed: def.TimeLimitSeconds > 0f,
                isFailed: false,
                targetCity: targetCity,
                targetStation: targetStation);
        }

        public SessionSnapshot ExportSnapshot(
            float px = 0f, float py = 0f, float pz = 0f, float pyaw = 0f,
            float cx = 0f, float cy = 0f, float cz = 0f, float cyaw = 0f,
            float bx = 0f, float by = 0f, float bz = 0f, float byaw = 0f)
        {
            var snap = new SessionSnapshot
            {
                MoneyDeben = MoneyDeben,
                TotalSpentDeben = TotalSpentDeben,
                TotalEarnedDeben = TotalEarnedDeben,
                TotalDeliveredUnits = TotalDeliveredUnits,
                TotalSoldUnits = TotalSoldUnits,
                ActiveMissionId = ActiveMissionId ?? string.Empty,
                PlayerX = px, PlayerY = py, PlayerZ = pz, PlayerYaw = pyaw,
                CartX = cx, CartY = cy, CartZ = cz, CartYaw = cyaw,
                BoatX = bx, BoatY = by, BoatZ = bz, BoatYaw = byaw
            };

            for (int i = 0; i < 5; i++)
            {
                var c = (CargoType)i;
                snap.SatchelCounts[i] = Satchel.GetQuantity(c);
                snap.CartCounts[i] = CartHold.GetQuantity(c);
                snap.BoatCounts[i] = BoatHold.GetQuantity(c);
                snap.DeliveredByCargo[i] = _deliveredByCargo[i];
            }

            int mask = 0;
            foreach (var city in _completedDestinations) mask |= (1 << (int)city);
            snap.CompletedDestinationMask = mask;

            int count = MissionBoardCatalog.All.Count;
            snap.MissionIds = new string[count];
            snap.MissionStatuses = new int[count];
            snap.MissionRemainingSeconds = new float[count];
            snap.MissionDeliveredPrimary = new int[count];
            snap.MissionDeliveredSecondary = new int[count];
            snap.MissionHarborArrived = new bool[count];
            snap.MissionRewardPaid = new bool[count];

            for (int i = 0; i < count; i++)
            {
                var def = MissionBoardCatalog.All[i];
                var st = _missionStates[def.Id];
                snap.MissionIds[i] = def.Id;
                snap.MissionStatuses[i] = (int)st.Status;
                snap.MissionRemainingSeconds[i] = st.RemainingSeconds;
                snap.MissionDeliveredPrimary[i] = st.DeliveredPrimary;
                snap.MissionDeliveredSecondary[i] = st.DeliveredSecondary;
                snap.MissionHarborArrived[i] = st.HarborArrived;
                snap.MissionRewardPaid[i] = st.RewardPaid;
            }
            return snap;
        }

        public bool RestoreFromSnapshot(SessionSnapshot snap)
        {
            if (snap == null) return false;

            MoneyDeben = Math.Max(0, snap.MoneyDeben);
            TotalSpentDeben = Math.Max(0, snap.TotalSpentDeben);
            TotalEarnedDeben = Math.Max(0, snap.TotalEarnedDeben);
            TotalDeliveredUnits = Math.Max(0, snap.TotalDeliveredUnits);
            TotalSoldUnits = Math.Max(0, snap.TotalSoldUnits);

            Satchel.Clear();
            CartHold.Clear();
            BoatHold.Clear();
            Array.Clear(_deliveredByCargo, 0, _deliveredByCargo.Length);
            _completedDestinations.Clear();
            _paidMissionRewards.Clear();

            for (int i = 0; i < 5; i++)
            {
                var cargo = (CargoType)i;
                if (snap.SatchelCounts != null && i < snap.SatchelCounts.Length && snap.SatchelCounts[i] > 0)
                    Satchel.TryAdd(cargo, snap.SatchelCounts[i]);
                if (snap.CartCounts != null && i < snap.CartCounts.Length && snap.CartCounts[i] > 0)
                    CartHold.TryAdd(cargo, snap.CartCounts[i]);
                if (snap.BoatCounts != null && i < snap.BoatCounts.Length && snap.BoatCounts[i] > 0)
                    BoatHold.TryAdd(cargo, snap.BoatCounts[i]);
                if (snap.DeliveredByCargo != null && i < snap.DeliveredByCargo.Length && snap.DeliveredByCargo[i] > 0)
                    _deliveredByCargo[i] = snap.DeliveredByCargo[i];
            }

            foreach (var city in KingdomCatalog.AllCities)
            {
                if ((snap.CompletedDestinationMask & (1 << (int)city.Id)) != 0)
                {
                    _completedDestinations.Add(city.Id);
                }
            }

            foreach (var def in MissionBoardCatalog.All)
            {
                if (_missionStates.TryGetValue(def.Id, out var existing)) existing.Reset(def);
                else _missionStates[def.Id] = new MissionProgressState(def);
            }

            if (snap.MissionIds != null)
            {
                for (int i = 0; i < snap.MissionIds.Length; i++)
                {
                    string id = snap.MissionIds[i];
                    if (string.IsNullOrEmpty(id) || !_missionStates.TryGetValue(id, out var st)) continue;
                    if (snap.MissionStatuses != null && i < snap.MissionStatuses.Length)
                        st.Status = (MissionStatus)snap.MissionStatuses[i];
                    if (snap.MissionRemainingSeconds != null && i < snap.MissionRemainingSeconds.Length)
                        st.RemainingSeconds = snap.MissionRemainingSeconds[i];
                    if (snap.MissionDeliveredPrimary != null && i < snap.MissionDeliveredPrimary.Length)
                        st.DeliveredPrimary = snap.MissionDeliveredPrimary[i];
                    if (snap.MissionDeliveredSecondary != null && i < snap.MissionDeliveredSecondary.Length)
                        st.DeliveredSecondary = snap.MissionDeliveredSecondary[i];
                    if (snap.MissionHarborArrived != null && i < snap.MissionHarborArrived.Length)
                        st.HarborArrived = snap.MissionHarborArrived[i];
                    if (snap.MissionRewardPaid != null && i < snap.MissionRewardPaid.Length)
                    {
                        st.RewardPaid = snap.MissionRewardPaid[i];
                        if (st.RewardPaid) _paidMissionRewards.Add(id);
                    }
                    if (st.Status == MissionStatus.Completed)
                    {
                        _completedDestinations.Add(MissionBoardCatalog.GetById(id).DestinationCity);
                    }
                }
            }

            ActiveMissionId = !string.IsNullOrEmpty(snap.ActiveMissionId) && _missionStates.ContainsKey(snap.ActiveMissionId)
                ? snap.ActiveMissionId
                : string.Empty;

            NotifyChanged();
            return true;
        }

        private void NotifyChanged()
        {
            StateVersion++;
            OnStateChanged?.Invoke();
        }
    }
}
