using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class WorkshopPack
    {
        public int format = 1, revision = 1;
        public string id, name, description, preview;
        public WorkshopShop[] shops;
        public WorkshopProduct[] products;
        public WorkshopPerson[] people;
        public WorkshopCar[] cars;

        public string Key(string localId) => "workshop:" + id + ":" + localId;

        public void Validate()
        {
            if (format != 1 || revision < 1 || !Identifier(id) || !Text(name, 64) || !OptionalText(description, 600)
                || !Asset(preview, ".png")) throw new InvalidDataException("作品信息或格式版本无效。");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            void Entry(string key, string label)
            {
                if (!Identifier(key) || !keys.Add(key) || !Text(label, 48))
                    throw new InvalidDataException("内容编号重复，或名称、编号无效。");
            }
            foreach (var product in Entries(products, 48))
            {
                Entry(product.id, product.name);
                if (product.price < 1 || product.price > 50000 || !Range(product.weight, .01, 25)
                    || !OptionalText(product.description, 240) || !Asset(product.model, ".glb") || !Asset(product.icon, ".png"))
                    throw new InvalidDataException("商品定义无效。");
            }
            foreach (var shop in Entries(shops, 8))
            {
                Entry(shop.id, shop.name);
                if (shop.baseKind != "models" && shop.baseKind != "clothing" && shop.baseKind != RetailShopTypes.Default)
                    throw new InvalidDataException("当前支持模型、服装、宠物用品的零售流程。");
                if (!OptionalText(shop.description, 240) || shop.products == null || shop.products.Length == 0
                    || shop.products.Length > 48 || shop.products.Any(p => !(products ?? Array.Empty<WorkshopProduct>()).Any(item => item.id == p)))
                    throw new InvalidDataException("店型必须引用本作品中的有效商品。");
            }
            foreach (var person in Entries(people, 12))
            {
                Entry(person.id, person.name);
                if (!Text(person.role, 28) || !OptionalText(person.interest, 80) || !OptionalText(person.firstEncounter, 200)
                    || !Asset(person.portrait, ".png") || !Asset(person.head, ".glb") || !Asset(person.torso, ".glb")
                    || !OptionalText(person.home, 72) || !OptionalText(person.work, 72)
                    || person.workStart < 0 || person.workEnd > 1440 || person.workEnd <= person.workStart
                    || (person.topics?.Length ?? 0) > 8 || (person.topics ?? Array.Empty<string>()).Any(t => !Text(t, 200)))
                    throw new InvalidDataException("居民资料或作息无效。");
            }
            foreach (var car in Entries(cars, 12))
            {
                Entry(car.id, car.name);
                if (!Asset(car.body, ".glb") || !Asset(car.wheel, ".glb") || !Asset(car.portrait, ".png") || string.IsNullOrEmpty(car.body)
                    || !WorkshopContent.BuiltInCar(car.baseCar) || car.price < 10000 || car.price > 10000000
                    || !Range(car.halfAxle, .7, 1.45) || !Range(car.halfWidth, .55, 1.1) || !Range(car.wheelRadius, .22, .4))
                    throw new InvalidDataException("汽车的车身、配置或轮心尺寸无效。");
            }
            if (keys.Count == 0) throw new InvalidDataException("作品没有可加载的内容。");
        }

        private static IEnumerable<T> Entries<T>(T[] source, int maximum) where T : class
        {
            if (source == null) return Array.Empty<T>();
            if (source.Length > maximum || source.Any(item => item == null)) throw new InvalidDataException("作品内容数量超限或存在空项。");
            return source;
        }

        private static bool Identifier(string value) => value != null && value.Length >= 1 && value.Length <= 48
            && value.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_' || c == '-');
        private static bool Text(string value, int limit) => !string.IsNullOrWhiteSpace(value) && value.Length <= limit
            && value.All(c => !char.IsControl(c) && c != '<' && c != '>');
        private static bool OptionalText(string value, int limit) => string.IsNullOrEmpty(value) || Text(value, limit);
        private static bool Range(double value, double min, double max) => value >= min && value <= max;
        private static bool Asset(string value, string extension) => string.IsNullOrEmpty(value)
            || value.Length <= 64 && value.EndsWith(extension, StringComparison.Ordinal)
            && Identifier(value.Substring(0, value.Length - extension.Length));
    }

    [Serializable] public sealed class WorkshopShop { public string id, name, description, baseKind; public string[] products; }
    [Serializable] public sealed class WorkshopProduct { public string id, name, description, model, icon; public int price; public float weight; }
    [Serializable] public sealed class WorkshopPerson
    {
        public string id, name, role, interest, firstEncounter, home, work, portrait, head, torso;
        public string[] topics;
        public int workStart = 540, workEnd = 1080;
        public bool clubDriver;
    }
    [Serializable] public sealed class WorkshopCar
    {
        public string id, name, baseCar, body, wheel, portrait;
        public int price;
        public float halfAxle = 1.04f, halfWidth = .82f, wheelRadius = .29f;
    }

    /// <summary>Definitions live with the save. Installation only changes which definitions can be used.</summary>
    public sealed class WorkshopContent
    {
        public const int MaxPacks = 24;
        public static readonly WorkshopContent Empty = new WorkshopContent(null, null, null);
        public static WorkshopContent Active { get; private set; } = Empty;
        public static void Activate(WorkshopContent content) => Active = content ?? Empty;

        public WorkshopPack[] Packs { get; }
        public string[] Selected { get; }
        private readonly HashSet<string> _enabled = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, GiftDef> _products = new Dictionary<string, GiftDef>();
        private readonly Dictionary<string, MotorModel> _cars = new Dictionary<string, MotorModel>();
        private readonly Dictionary<string, WorkshopShop> _shops = new Dictionary<string, WorkshopShop>();
        private readonly Dictionary<string, (WorkshopPack pack, string file)> _meshes = new Dictionary<string, (WorkshopPack, string)>();

        public WorkshopContent(IEnumerable<WorkshopPack> saved, IEnumerable<string> selected, IEnumerable<WorkshopPack> installed)
        {
            var records = (saved ?? Array.Empty<WorkshopPack>()).Take(MaxPacks + 1).ToArray();
            var requested = (selected ?? Array.Empty<string>()).Where(x => !string.IsNullOrEmpty(x)).Distinct().Take(MaxPacks + 1).ToArray();
            if (records.Length > MaxPacks || requested.Length > MaxPacks) throw new InvalidDataException("存档中的工坊作品过多。");
            var available = (installed ?? Array.Empty<WorkshopPack>()).ToDictionary(p => p.id, StringComparer.Ordinal);
            var packs = new Dictionary<string, WorkshopPack>(StringComparer.Ordinal);
            foreach (var pack in records)
            {
                if (pack == null) throw new InvalidDataException("存档中的工坊资料损坏。");
                pack.Validate();
                packs.Add(pack.id, pack);
            }
            foreach (string id in requested)
            {
                if (!available.TryGetValue(id, out var package)) continue;
                if (packs.TryGetValue(id, out var pinned) && !Compatible(pinned, package)) continue;
                package.Validate();
                packs[id] = package;
                _enabled.Add(id);
            }
            if (packs.Count > MaxPacks) throw new InvalidDataException("存档中的工坊作品过多。");
            Packs = packs.Values.ToArray();
            Selected = requested;
            foreach (var pack in Packs)
            {
                foreach (var product in pack.products ?? Array.Empty<WorkshopProduct>())
                {
                    string key = pack.Key(product.id);
                    _products.Add(key, new GiftDef(key, product.name, product.description ?? "", product.price, product.weight, ModelProducts.Business));
                    AddMesh(key, pack, product.model);
                }
                foreach (var shop in pack.shops ?? Array.Empty<WorkshopShop>()) _shops.Add(pack.Key(shop.id), shop);
                foreach (var car in pack.cars ?? Array.Empty<WorkshopCar>())
                {
                    string key = pack.Key(car.id);
                    var style = MotorCatalog.All.First(m => m.Id == car.baseCar);
                    _cars.Add(key, new MotorModel(key, car.name, VehicleKind.Car, car.price, style.Speed, style.Acceleration,
                        style.Grip, style.Handling, style.Braking, style.Stability));
                    AddMesh(key, pack, car.body);
                    AddMesh(key + ":wheel", pack, car.wheel);
                }
                foreach (var person in pack.people ?? Array.Empty<WorkshopPerson>())
                {
                    AddMesh(pack.Key(person.id) + ":head", pack, person.head);
                    AddMesh(pack.Key(person.id) + ":torso", pack, person.torso);
                }
            }
            void AddMesh(string key, WorkshopPack pack, string file)
            {
                if (!string.IsNullOrEmpty(file)) _meshes.Add(key, (pack, file));
            }
        }

        public static bool BuiltInCar(string id) => MotorCatalog.All.Any(m => m.Id == id && m.Kind == VehicleKind.Car);
        public static bool Compatible(WorkshopPack saved, WorkshopPack update)
        {
            bool Contains<T>(T[] before, T[] after, Func<T, string> id) => (before ?? Array.Empty<T>()).All(item =>
                (after ?? Array.Empty<T>()).Any(next => id(next) == id(item)));
            return saved.id == update.id && saved.format == update.format && saved.revision <= update.revision
                && Contains(saved.products, update.products, x => x.id)
                && Contains(saved.shops, update.shops, x => x.id)
                && Contains(saved.people, update.people, x => x.id)
                && Contains(saved.cars, update.cars, x => x.id);
        }
        public static bool IsCustom(string key) => key != null && key.StartsWith("workshop:", StringComparison.Ordinal);
        public bool IsEnabled(string packId) => _enabled.Contains(packId);
        public bool Usable(string key)
        {
            if (!IsCustom(key)) return true;
            int end = key.IndexOf(':', 9);
            return end > 9 && _enabled.Contains(key.Substring(9, end - 9));
        }
        public bool AllAvailable => Selected.All(IsEnabled);
        public GiftDef Product(string key) => key != null && _products.TryGetValue(key, out var product) ? product : null;
        public MotorModel Car(string key) => key != null && _cars.TryGetValue(key, out var car) ? car : null;
        public WorkshopCar CarAppearance(string key) => !IsCustom(key) ? null : Packs.SelectMany(p =>
            (p.cars ?? Array.Empty<WorkshopCar>()).Where(c => p.Key(c.id) == key)).FirstOrDefault();
        public WorkshopShop Shop(string key) => key != null && _shops.TryGetValue(key, out var shop) ? shop : null;
        public IEnumerable<GiftDef> AvailableProducts => _products.Values.Where(p => Usable(p.Id));
        public IEnumerable<MotorModel> AvailableCars => _cars.Values.Where(c => Usable(c.Id));
        public IEnumerable<string> AvailableShops => _shops.Keys.Where(Usable);
        public bool ShopStocks(string shopId, string productId) => Shop(shopId)?.products.Any(p =>
            productId == shopId.Substring(0, shopId.LastIndexOf(':') + 1) + p) == true;
        public IEnumerable<string> ClubDrivers => Packs.Where(p => IsEnabled(p.id)).SelectMany(p =>
            (p.people ?? Array.Empty<WorkshopPerson>()).Where(person => person.clubDriver).Select(person => p.Key(person.id)));
        public bool KnowsClubDriver(string id) => IsCustom(id) && Residents.Any(pair => pair.Person.clubDriver && pair.Pack.Key(pair.Person.id) == id);
        public bool MeshFile(string key, out (WorkshopPack Pack, string File) asset) => _meshes.TryGetValue(key, out asset) && Usable(key);
        public IEnumerable<(WorkshopPack Pack, WorkshopPerson Person)> Residents => Packs.SelectMany(pack =>
            (pack.people ?? Array.Empty<WorkshopPerson>()).Select(person => (pack, person)));
    }

    public sealed partial class SaveData
    {
        public WorkshopPack[] workshopPacks;
        public string[] workshopSelected;
        public string shopWorkshopKind;
    }

    public sealed partial class GameSession
    {
        public WorkshopContent Workshop { get; private set; } = WorkshopContent.Empty;

        public void SetWorkshopForNewGame(WorkshopContent profile)
        {
            Workshop = profile ?? WorkshopContent.Empty;
            WorkshopContent.Activate(Workshop);
            InitializeWorkshopPeople();
        }

        private void InitializeWorkshopPeople()
        {
            foreach (var (pack, person) in Workshop.Residents)
            {
                var id = pack.Key(person.id);
                string home = City.HasPlace(person.home) && City.GetPlace(person.home).Kind == PlaceKind.Home ? person.home : Home.Id;
                string work = City.HasPlace(person.work) ? person.work : null;
                _cityExtraDefinitions[id] = new CityPersonDefinition
                {
                    Id = id, Name = person.name, Role = person.role, HomeId = home, WorkId = work,
                    Interest = person.interest, FirstEncounter = person.firstEncounter,
                    Topics = person.topics ?? Array.Empty<string>(), WorkStart = person.workStart, WorkEnd = person.workEnd,
                };
                if (!Workshop.IsEnabled(pack.id) || _cityPeople.ContainsKey(id)) continue;
                var at = StandOf(City.GetPlace(home));
                _cityPeople.Add(id, new CityPersonState
                {
                    PersonId = id, HomePlaceId = home, Address = City.GetPlace(home).Name,
                    LocationPlaceId = home, WorkPlaceId = CityNpcWorkplace(_cityExtraDefinitions[id], home),
                    Task = CityPersonTask.Home, X = at.X, Y = at.Y,
                });
            }
        }

        public bool WorkshopShopAvailable(OwnedShop shop) => !WorkshopContent.IsCustom(shop?.WorkshopKind)
            || Workshop.Shop(shop.WorkshopKind) != null && Workshop.Usable(shop.WorkshopKind);
    }
}
