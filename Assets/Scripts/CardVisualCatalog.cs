using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Centralized ScriptableObject holding direct serialized Sprite references for all 20
    /// Ancient Egyptian card illustrations (Merchants, Missions, Cargo, Cities), with safe
    /// Resources.Load fallback if a slot is unassigned.
    /// </summary>
    [CreateAssetMenu(fileName = "CardVisualCatalog", menuName = "Roads of the Pharaohs/Card Visual Catalog")]
    public sealed class CardVisualCatalog : ScriptableObject
    {
        private static CardVisualCatalog _cached;
        private static bool _searched;

        public static CardVisualCatalog Instance
        {
            get
            {
                if (_cached == null && !_searched)
                {
                    _searched = true;
                    _cached = Resources.Load<CardVisualCatalog>("CardVisualCatalog");
                }
                return _cached;
            }
        }

        [Header("Merchant Portraits")]
        public Sprite merchantGrain;
        public Sprite merchantLivestock;
        public Sprite merchantTimberCopper;
        public Sprite merchantGeneral;

        [Header("Mission Illustrations")]
        public Sprite missionGrainDelivery;
        public Sprite missionLivestockTransport;
        public Sprite missionTimberCopper;
        public Sprite missionMilitaryReinforcement;
        public Sprite missionUrgentDelivery;
        public Sprite missionMarketProcurement;

        [Header("Cargo Icons")]
        public Sprite cargoGrain;
        public Sprite cargoTimber;
        public Sprite cargoCopper;
        public Sprite cargoGoats;
        public Sprite cargoCattle;
        public Sprite cargoMilitary;

        [Header("Playable City Vistas")]
        public Sprite cityEdfu;
        public Sprite cityThebes;
        public Sprite cityAbydos;
        public Sprite cityMemphis;

        public Sprite GetMerchantSprite(CityId city, StationKind kind)
        {
            MerchantSpecialty spec = CardArtKeys.GetMerchantSpecialty(city, kind == StationKind.LivestockPen);
            Sprite direct = spec switch
            {
                MerchantSpecialty.GrainAgriculture => merchantGrain,
                MerchantSpecialty.Livestock => merchantLivestock,
                MerchantSpecialty.TimberCopper => merchantTimberCopper,
                _ => merchantGeneral
            };
            return direct != null ? direct : Resources.Load<Sprite>(CardArtKeys.GetMerchantArtKey(spec));
        }

        public Sprite GetMissionSprite(string missionId)
        {
            Sprite direct = missionId switch
            {
                "m_agri_abydos" => missionGrainDelivery,
                "m_livestock_edfu" => missionLivestockTransport,
                "m_trade_memphis" => missionTimberCopper,
                "m_military_memphis" => missionMilitaryReinforcement,
                "m_urgent_abydos" => missionUrgentDelivery,
                "m_procure_edfu" => missionMarketProcurement,
                _ => missionGrainDelivery
            };
            return direct != null ? direct : Resources.Load<Sprite>(CardArtKeys.GetMissionArtKey(missionId));
        }

        public Sprite GetCargoSprite(CargoType cargoType, bool alternateCattle = false)
        {
            Sprite direct = cargoType switch
            {
                CargoType.Grain => cargoGrain,
                CargoType.Timber => cargoTimber,
                CargoType.Copper => cargoCopper,
                CargoType.Livestock => alternateCattle ? cargoCattle : cargoGoats,
                CargoType.Soldiers => cargoMilitary,
                _ => cargoGrain
            };
            return direct != null ? direct : Resources.Load<Sprite>(CardArtKeys.GetCargoArtKey(cargoType, alternateCattle));
        }

        public Sprite GetCitySprite(CityId city)
        {
            Sprite direct = city switch
            {
                CityId.Edfu => cityEdfu,
                CityId.Thebes => cityThebes,
                CityId.Abydos => cityAbydos,
                CityId.Memphis => cityMemphis,
                _ => cityThebes
            };
            return direct != null ? direct : Resources.Load<Sprite>(CardArtKeys.GetCityArtKey(city));
        }

        public int CountLoadedSprites()
        {
            int count = 0;
            Sprite[] all =
            {
                merchantGrain, merchantLivestock, merchantTimberCopper, merchantGeneral,
                missionGrainDelivery, missionLivestockTransport, missionTimberCopper,
                missionMilitaryReinforcement, missionUrgentDelivery, missionMarketProcurement,
                cargoGrain, cargoTimber, cargoCopper, cargoGoats, cargoCattle, cargoMilitary,
                cityEdfu, cityThebes, cityAbydos, cityMemphis
            };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) count++;
            }
            return count;
        }
    }
}
