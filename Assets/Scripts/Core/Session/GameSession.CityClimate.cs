using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private int _weatherSeed=173971, _climateMoodDay=-1;
        private int _fixedFacilityFeesFromDay;
        private int _residenceSleepStaminaTenths;
        public const int ResidenceSleepMinutes = 360;
        public const int ResidenceDiscomfortMinutes = 120;
        public const int ResidenceExtremeMinutes = 240;
        public const int ResidenceColdThreshold = 14;
        public const int ResidenceHotThreshold = 29;
        public const int ResidenceExtremeColdThreshold = 10;
        public const int ResidenceExtremeHotThreshold = 34;
        // Compatibility surface only. No zones, meters, controllers or thermal state exist at runtime.
        public IReadOnlyCollection<CityClimateZone> CityClimateZones => Array.Empty<CityClimateZone>();
        public Money CityClimateAccrued => Money.Zero;
        public Money CityClimatePaymentsWithin(int days=7) => Money.Zero;
        public double CityOutdoorTemperature(long minute) => CityWeather.Temperature(_weatherSeed,minute);
        public double CityAirTemperature => CityOutdoorTemperature(Clock.Now.TotalMinutes);
        public double CityFeltTemperature => SimpleFeltAt(CurrentPlace?.Id,CityAirTemperature);
        public string WeatherSummary => CityWeather.Season(Clock.Now.TotalMinutes)+" · "+(CityIsRaining?"小雨 · ":"晴 · ")+CityAirTemperature.ToString("0")+"℃";
        public string CityComfortSummary => SimpleComfortAt(CurrentPlace?.Id,OutfitComfortMin,OutfitComfortMax);
        public double CitySleepComfortFactor => 1;
        public bool HasSeasonalFan(string placeId) => FacilityFurniture(placeId).Any(p=>p.Id=="fan_fixed"||p.Id=="fan_new");
        public bool HasSeasonalAircon(string placeId)
        {
            if(string.IsNullOrEmpty(placeId))return false;
            var shop=ShopAt(placeId);
            if(shop?.Rented==true&&shop.Upgrades.Contains(ShopUpgrades.AirCon))return true;
            if(FacilityFurniture(placeId).Any(p=>p.Id=="aircon"||p.Id=="aircon_large"))return true;
            return City.HasPlace(placeId)&&new[]{"venue_restaurant","venue_ktv","venue_bar","venue_expo"}.Contains(City.GetPlace(placeId).Business);
        }
        private IEnumerable<PlacedFurniture> FacilityFurniture(string placeId)
        {
            if(string.IsNullOrEmpty(placeId))return Array.Empty<PlacedFurniture>();
            if(placeId==Home.Id)return _homeLayout;
            if (HasSecondaryResidenceWarehouse && placeId == CurrentPlace.Id) return SecondaryLayoutHere();
            var shop=ShopAt(placeId);return shop?.Rented==true?(IEnumerable<PlacedFurniture>)shop.Layout:Array.Empty<PlacedFurniture>();
        }
        private double SimpleFeltAt(string placeId,double outdoor)
        {
            if(string.IsNullOrEmpty(placeId))return outdoor;
            return FeltTemperature(outdoor, HasSeasonalAircon(placeId), HasSeasonalFan(placeId));
        }
        private static double FeltTemperature(double outdoor, bool aircon, bool fan)
        {
            if (aircon) return Math.Max(20, Math.Min(26, outdoor));
            if (fan && outdoor > 26) return outdoor - Math.Min(2.5, outdoor - 25);
            return outdoor;
        }
        private string SimpleComfortAt(string placeId,double minimum,double maximum)
        {
            double felt=SimpleFeltAt(placeId,CityAirTemperature);
            return felt<minimum-1?"偏冷：普通厚衣更合适":felt>maximum+1?"偏热：轻薄衣物更合适":"体感舒适";
        }
        public string CityShopClimateSummary(string placeId, Func<string, string> translate = null)
        {
            bool ac=HasSeasonalAircon(placeId),fan=HasSeasonalFan(placeId);
            string equipment = ac ? "空调改善室内冷暖" : fan ? "风扇热天改善舒适" : "设施随季节发挥作用";
            string comfort = SimpleComfortAt(placeId, 18, 29);
            return translate == null ? equipment + " · " + comfort : translate(equipment) + " · " + translate(comfort);
        }
        private double SeasonalSleepFacilityBonus(string placeId)
        {
            double outdoor = CityAirTemperature;
            return HasSeasonalAircon(placeId) && (outdoor < 18 || outdoor > 27) ? .12
                : outdoor > 27 && HasSeasonalFan(placeId) ? .05 : 0;
        }
        public void InitializeCityClimate() { } // Legacy callers only; deliberately no simulation.
        public bool SetCityClimateDevice(string placeId,string deviceId,CityClimateMode mode,double setpoint) => false;
        public string CityWeatherForecast => FormatCityWeatherForecast();

        public string FormatCityWeatherForecast(Func<string, FormattableString, string> render = null)
        {
            var lines = new List<string>();
            string[] dates = { "今天", "明天", "后天" };
            for (int day = 0; day < dates.Length; day++)
            {
                long start = (Clock.Now.TotalMinutes / 1440 + day) * 1440;
                var temperatures = Enumerable.Range(0, 24).Select(hour => CityOutdoorTemperature(start + hour * 60)).ToArray();
                double minimum = temperatures.Min(), maximum = temperatures.Max();
                string advice = maximum > 27 ? "推荐轻薄衣物" : minimum < 15 ? "推荐普通保暖衣物" : "普通换季衣物";
                FormattableString line = $"{dates[day]} {minimum:0}—{maximum:0}℃ · {advice}";
                lines.Add(render == null ? line.ToString() : render(line.ToString(), line));
            }
            return string.Join("\n", lines);
        }
        public void TickCityClimate(long from,long to)
        {
            if(to<=from)return;
            // Only a lightweight seasonal facility query for customer patience; no room integration.
            double outdoor=CityAirTemperature;
            foreach(var shop in _shops.Where(s=>s.Rented))
            {
                int basic=_basePatience+shop.Layout.Select(p=>FurnitureCatalog.Get(p.Id)?.PatienceBonus??0).Sum();
                double felt=SimpleFeltAt(shop.Place.Id,outdoor);bool suitable=felt>=18&&felt<=29;
                shop.Sim.Settings.PatienceMinutes=basic+(suitable&&HasSeasonalAircon(shop.Place.Id)&&(outdoor<18||outdoor>27)?5:!suitable?-(int)Math.Floor(basic*.1):0);
            }
        }
        public void SaveCityClimate(SaveData d)
        {
            d.cityTimeFraction=Time.FractionalMinute;d.cityClimateVersion=2;d.cityWeatherSeed=_weatherSeed;
            d.cityClimateMoodDay=_climateMoodDay;d.cityFixedFacilityFeesFromDay=_fixedFacilityFeesFromDay;
            d.residenceSleepStaminaTenths = _residenceSleepStaminaTenths;
            d.cityClimateZones=Array.Empty<CityClimateZone>(); // old readings remain in historical ledger, not replayable meters.
        }
        public void LoadCityClimate(SaveData d)
        {
            Time.RestoreFractionalMinute(d.cityTimeFraction);
            _weatherSeed=d.cityClimateVersion>0?d.cityWeatherSeed:173971;_climateMoodDay=d.cityClimateMoodDay;
            _residenceSleepStaminaTenths = Math.Max(0, Math.Min(9, d.residenceSleepStaminaTenths));
            _fixedFacilityFeesFromDay=d.cityClimateVersion==1?(Clock.Today.TotalDays/30+1)*30:Math.Max(0,d.cityFixedFacilityFeesFromDay);
        }
        public enum ResidenceComfort { Cold, Comfortable, Hot }

        public (double Indoor, double Felt, ResidenceComfort Comfort, bool Aircon, bool Fan, bool BrokenFan) ResidenceEnvironment()
        {
            string placeId = CurrentPlace?.Id;
            double outdoor = CityAirTemperature;
            bool aircon = HasSeasonalAircon(placeId), fan = HasSeasonalFan(placeId);
            double felt = FeltTemperature(outdoor, aircon, fan);
            bool brokenFan = FacilityFurniture(placeId).Any(furniture => furniture.Id == "fan_broken");
            return (aircon ? felt : outdoor, felt, ComfortFor(felt), aircon, fan, brokenFan);
        }

        private static ResidenceComfort ComfortFor(double temperature) =>
            temperature < ResidenceColdThreshold ? ResidenceComfort.Cold :
            temperature >= ResidenceHotThreshold ? ResidenceComfort.Hot : ResidenceComfort.Comfortable;

        private FurnitureDef BestResidenceBed() => PlacedDefs(CurrentResidenceLayout)
            .Where(def => def.Role == FurnitureRole.Bed).OrderByDescending(def => def.BedQuality).FirstOrDefault();

        public int ResidenceSleepStaminaTenths => Player.Stamina < 100 ? _residenceSleepStaminaTenths : 0;

        public ResidenceSleepEffects ForecastResidenceSleep() =>
            EvaluateResidenceSleep(CurrentPlace, Clock.Now.TotalMinutes, ResidenceSleepMinutes);

        public readonly struct ResidenceSleepEffects
        {
            public readonly int ClimateStress, BedStress, Mood, Health, StaminaTenths;
            public readonly bool AlreadySettled, OnFloor, Extreme;
            public readonly ResidenceComfort Comfort;
            public int Stress => ClimateStress + BedStress;

            internal ResidenceSleepEffects(int climateStress, int bedStress, int mood, int health, int staminaTenths,
                bool alreadySettled, bool onFloor, bool extreme, ResidenceComfort comfort)
            {
                ClimateStress = climateStress;
                BedStress = bedStress;
                Mood = mood;
                Health = health;
                StaminaTenths = staminaTenths;
                AlreadySettled = alreadySettled;
                OnFloor = onFloor;
                Extreme = extreme;
                Comfort = comfort;
            }
        }

        private ResidenceSleepEffects EvaluateResidenceSleep(Place residence, long start, long minutes)
        {
            if (minutes < ResidenceSleepMinutes || !CanSleepAt(residence)) return default;
            if ((start + minutes) / GameTimestamp.MinutesPerDay == _climateMoodDay)
                return new ResidenceSleepEffects(0, 0, 0, 0, 0, true, false, false, ResidenceComfort.Comfortable);

            bool aircon = HasSeasonalAircon(residence.Id), fan = HasSeasonalFan(residence.Id);
            const int sampleMinutes = 15;
            int hot = 0, cold = 0, extremeHot = 0, extremeCold = 0, comfortable = 0;
            int longestHot = 0, longestCold = 0, longestExtremeHot = 0, longestExtremeCold = 0;
            for (long elapsed = 0; elapsed < minutes; elapsed += sampleMinutes)
            {
                int span = (int)Math.Min(sampleMinutes, minutes - elapsed);
                double felt = FeltTemperature(CityOutdoorTemperature(start + elapsed + span / 2), aircon, fan);
                var comfort = ComfortFor(felt);
                hot = comfort == ResidenceComfort.Hot ? hot + span : 0;
                cold = comfort == ResidenceComfort.Cold ? cold + span : 0;
                extremeHot = felt >= ResidenceExtremeHotThreshold ? extremeHot + span : 0;
                extremeCold = felt < ResidenceExtremeColdThreshold ? extremeCold + span : 0;
                longestHot = Math.Max(hot, longestHot);
                longestCold = Math.Max(cold, longestCold);
                longestExtremeHot = Math.Max(extremeHot, longestExtremeHot);
                longestExtremeCold = Math.Max(extremeCold, longestExtremeCold);
                if (comfort == ResidenceComfort.Comfortable) comfortable += span;
            }

            var bed = BestResidenceBed();
            if (Math.Max(longestHot, longestCold) >= ResidenceDiscomfortMinutes)
            {
                bool extreme = Math.Max(longestExtremeHot, longestExtremeCold) >= ResidenceExtremeMinutes;
                bool isHot = extreme ? longestExtremeHot >= longestExtremeCold : longestHot >= longestCold;
                bool hardBed = bed == null || bed.Id == FurnitureCatalog.BedBoard;
                return new ResidenceSleepEffects(1, hardBed ? 1 : 0, -1, extreme ? -1 : 0, 0,
                    false, bed == null, extreme, isHot ? ResidenceComfort.Hot : ResidenceComfort.Cold);
            }

            bool restedComfortably = comfortable >= ResidenceSleepMinutes;
            int stamina = restedComfortably && Player.Stamina < 100
                ? (bed?.Id switch { "bed_spring" => 1, "bed_good" => 2, _ => 0 })
                : 0;
            return new ResidenceSleepEffects(restedComfortably ? -1 : 0, 0, restedComfortably ? 1 : 0, 0,
                stamina, false, bed == null, false, ResidenceComfort.Comfortable);
        }

        private void FinishResidenceSleep(Place residence, long start, long minutes)
        {
            if (minutes < ResidenceSleepMinutes) return;
            var effects = EvaluateResidenceSleep(residence, start, minutes);
            if (effects.AlreadySettled) return;
            _climateMoodDay = Clock.Today.TotalDays;
            Player.ChangeStress(effects.Stress);
            Player.Mood = Math.Max(0, Math.Min(100, Player.Mood + effects.Mood));
            Player.Health = Math.Max(0, Player.Health + effects.Health);
            _residenceSleepStaminaTenths += effects.StaminaTenths;
            if (_residenceSleepStaminaTenths >= 10)
            {
                Player.Stamina = Math.Min(100, Player.Stamina + 1);
                _residenceSleepStaminaTenths -= 10;
            }
        }
    }
}
