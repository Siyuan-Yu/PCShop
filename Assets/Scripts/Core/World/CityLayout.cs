using System;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Shop;

namespace PCShopSell.Core.World
{
    /// <summary>城市布局的数据文件格式（JSON）。字段名与 JSON 键一致，保持小写开头。</summary>
    [Serializable]
    public sealed class CityLayoutData
    {
        public int layoutVersion;
        public bool lakeCity;
        public double lakeSceneScale=1;
        /// <summary>Authored city positions already include this expansion; procedural race locations use it once.</summary>
        public double expansionScale=1;
        public LayoutLakeParcel[] lakeParcels;
        public LayoutLakePoint[] lakeShore;
        public LayoutLakeBridge[] lakeBridges;
        public string lakeSouthNode, lakeNorthNode;
        public LayoutAgencyDistrictData[] agencyDistricts;
        public LayoutPlaceAliasData[] placeAliases;
        public LayoutBlockData[] blocks;
        public LayoutResidentData[] expansionResidents;
        public LayoutStreetData[] streets;
        /// <summary>
        /// 画面距离换算成游戏内距离的倍率。画面里的城市是缩小的：
        /// 画面上 1 米按 distanceScale 米计算行走距离和耗时。
        /// </summary>
        public double distanceScale = 1;
        // Optional common road-distance multiplier. Zero preserves legacy/custom map lengths.
        public double uniformRoadScale;

        public LayoutNodeData[] nodes;
        public LayoutEdgeData[] edges;
        public LayoutPlaceData[] places;
        public LayoutPatrolData[] patrols;
    }

    [Serializable] public sealed class LayoutLakePoint { public double x,y; }
    [Serializable] public sealed class LayoutLakeParcel
    {
        public double x,y,width,depth,heading;
        public string kind;
    }
    [Serializable] public sealed class LayoutLakeBridge
    {
        public string id,name;
        public int requiredTier;
        public LayoutLakePoint[] points;
    }
    [Serializable] public sealed class LayoutAgencyDistrictData
    {
        public string id,name,agencyId;
        public string[] streets;
    }
    [Serializable] public sealed class LayoutPlaceAliasData { public string from,to; }
    [Serializable] public sealed class LayoutResidentData { public string id, name, homeId, workId; }
    [Serializable]
    public sealed class LayoutBlockData
    {
        public bool initiallyVacant;
        public string street, model, homeId, entranceNode, residenceForm;
        public int homeNumber;
        public double x,y,width,depth,height,heading;
        public int variant;
        public int tier,columns=1,rows=1;
    }

    [Serializable]
    public sealed class LayoutStreetData
    {
        public string id, name, purpose;
    }

    [Serializable]
    public sealed class LayoutNodeData
    {
        public string id;
        public double x;
        public double y;
    }

    [Serializable]
    public sealed class LayoutEdgeData
    {
        public string a;
        public string b;

        /// <summary>实际路程（画面米，乘 distanceScale 前）；0 表示取直线距离。用于把很长的连接路在画面上压缩。</summary>
        public double length;
    }

    /// <summary>交警巡逻路线：沿节点来回走。</summary>
    [Serializable]
    public sealed class LayoutPatrolData
    {
        public string id;
        public string[] nodes;
    }

    [Serializable]
    public sealed class LayoutPlaceData
    {
        public bool initiallyVacant;
        public string model, residenceForm;
        public int tier;
        public string street;
        public bool explicitEntrance, tradable;
        public double entranceX, entranceY, width, depth, heading;
        public int openMinute, closeMinute, doorNumber;
        public int sponsorFamiliarity;
        public string id;
        public string name;

        /// <summary>shop / home / wholesaler / station / dealer / agency（房产中介）。</summary>
        public string kind;

        /// <summary>入口所在的路径图节点。</summary>
        public string node;

        /// <summary>店铺规格：small / medium / large。</summary>
        public string size;

        /// <summary>业态（电脑、奶茶、服装……），仅用于显示。</summary>
        public string business;

        /// <summary>是否为玩家的店。</summary>
        public bool player;

        /// <summary>档口卖的品类，逗号分隔（Cpu,Gpu…）。</summary>
        public string sells;
    }

    public enum PlaceCategory { None, Home, Shop, Wholesale, Agency, Leisure, Service, Station, Garage, Retail, Office }

    public enum ResidenceForm { Standard, LaneHouse, Walkup }

    public enum PlaceKind
    {
        Other,
        Shop,
        Home,
        Wholesaler,
        Station,
        Dealer,
        Agency,
        Garage,
    }

    /// <summary>地点（店铺、住所、批发商、地铁站等），入口位于路径图的某个节点。</summary>
    public sealed class Place
    {
        public string Model { get; }
        public int Tier { get; }
        public ResidenceForm HousingForm { get; }
        public string StreetId { get; }
        public int DoorNumber { get; }
        public bool ExplicitEntrance { get; }
        public bool IsTradable { get; }
        public bool InitiallyVacant { get; }
        public double EntranceX { get; }
        public double EntranceY { get; }
        public double Width { get; }
        public double Depth { get; }
        public double ExteriorWidth => HousingForm == ResidenceForm.LaneHouse ? Math.Min(Width, 9.5) : Width;
        public double ExteriorDepth => HousingForm == ResidenceForm.LaneHouse ? Math.Min(Depth, 9.66) : Depth;
        public double Heading { get; }
        public int OpenMinute { get; }
        public int CloseMinute { get; }
        public int SponsorFamiliarity { get; }
        public string Id { get; }
        public string Name { get; }
        public PlaceKind Kind { get; }
        public string NodeId { get; }
        public ShopSize Size { get; }
        public string Business { get; }
        public bool IsPlayerShop { get; }
        public IReadOnlyList<PartCategory> Sells { get; }
        public bool IsElectronicsCounter => Kind == PlaceKind.Wholesaler && Model == "electronics_counter";

        public Place(string id, string name, PlaceKind kind, string nodeId,
            ShopSize size = ShopSize.Small, string business = null, bool isPlayerShop = false,
            IReadOnlyList<PartCategory> sells = null, string streetId = null, bool explicitEntrance = false,
            double entranceX = 0, double entranceY = 0, double width = 10, double depth = 9, double heading = 0,
            bool tradable = false, int openMinute = 0, int closeMinute = 0, string model = null, int tier = 0,
            bool initiallyVacant = false, string residenceForm = null, int doorNumber = 0, int sponsorFamiliarity = 0)
        {
            HousingForm = residenceForm == "walkup" ? ResidenceForm.Walkup
                : residenceForm == "lane" ? ResidenceForm.LaneHouse : ResidenceForm.Standard;
            Model = model; Tier = tier; DoorNumber = doorNumber;
            InitiallyVacant=initiallyVacant;
            Id = id;
            Name = name;
            Kind = kind;
            NodeId = nodeId;
            Size = size;
            Business = business;
            IsPlayerShop = isPlayerShop;
            Sells = sells ?? Array.Empty<PartCategory>();
            StreetId = streetId ?? (kind == PlaceKind.Wholesaler ? "s_electronics" : kind == PlaceKind.Home ? "s_oldhomes" : "s_start");
            ExplicitEntrance = explicitEntrance; EntranceX = entranceX; EntranceY = entranceY;
            Width = width > 0 ? width : 10; Depth = depth > 0 ? depth : 9; Heading = heading;
            IsTradable = id!="life_expo"&&(tradable || (!explicitEntrance && (kind == PlaceKind.Shop || kind == PlaceKind.Wholesaler)));
            OpenMinute = openMinute; CloseMinute = closeMinute;
            SponsorFamiliarity = sponsorFamiliarity;
        }
    }

    public sealed class PatrolRoute
    {
        public string Id { get; }
        public IReadOnlyList<string> NodeIds { get; }

        public PatrolRoute(string id, IReadOnlyList<string> nodeIds)
        {
            Id = id;
            NodeIds = nodeIds;
        }
    }

    /// <summary>
    /// 由数据文件构建的城市：路径图（游戏内距离）+ 地点。
    /// 布局坐标是画面坐标（米），路径图坐标 = 画面坐标 × DistanceScale。
    /// </summary>
    public sealed class CityLayout
    {
        private ShopFootfall _footfall;
        private int _footfallRevision = -1, _footfallPlaces = -1;
        internal ShopFootfall Footfall
        {
            get
            {
                if (_footfall == null || _footfallRevision != Map.Revision || _footfallPlaces != Places.Count)
                {
                    _footfall = new ShopFootfall(this);
                    _footfallRevision = Map.Revision;
                    _footfallPlaces = Places.Count;
                }
                return _footfall;
            }
        }
        private readonly Dictionary<string, Place> _places = new Dictionary<string, Place>();
        private readonly List<Place> _placeList = new List<Place>();
        private readonly List<PatrolRoute> _patrols = new List<PatrolRoute>();

        public int LayoutVersion { get; private set; }
        public bool IsLakeCity { get; private set; }
        public float LakeSceneScale { get; private set; }=1;
        public double ExpansionScale { get; private set; }=1;
        public IReadOnlyList<LayoutLakeParcel> LakeParcels { get; private set; }=Array.Empty<LayoutLakeParcel>();
        public IReadOnlyList<LayoutLakePoint> LakeShore { get; private set; } = Array.Empty<LayoutLakePoint>();
        public IReadOnlyList<LayoutLakeBridge> LakeBridges { get; private set; } = Array.Empty<LayoutLakeBridge>();
        public IReadOnlyList<LayoutAgencyDistrictData> AgencyDistricts { get; private set; } = Array.Empty<LayoutAgencyDistrictData>();
        private readonly Dictionary<string, LayoutAgencyDistrictData> _agencyByStreet = new Dictionary<string, LayoutAgencyDistrictData>(StringComparer.Ordinal);
        public string CanonicalPlaceId(string id) => HasPlace(id)?GetPlace(id).Id:id;
        public LayoutAgencyDistrictData AgencyDistrictFor(string street)
        {
            if (street != null && _agencyByStreet.TryGetValue(street, out var district)) return district;
            // Preserve the original first-match behavior, including unknown/null streets.
            foreach (var d in AgencyDistricts)
                if (Array.IndexOf(d.streets ?? Array.Empty<string>(), street) >= 0)
                {
                    if (street != null) _agencyByStreet[street] = d;
                    return d;
                }
            if (street != null) _agencyByStreet[street] = null;
            return null;
        }
        public string AgencyCoverageName(Place p)=>AgencyDistrictFor(p?.StreetId)?.name??StreetName(p?.StreetId);
        public IReadOnlyList<LayoutBlockData> Blocks { get; private set; } = Array.Empty<LayoutBlockData>();
        public IReadOnlyList<LayoutResidentData> ExpansionResidents { get; private set; } = Array.Empty<LayoutResidentData>();
        public WorldMap Map { get; }
        public double DistanceScale { get; }
        public bool HasUniformRoadScale { get; private set; }
        public double TravelDistanceScale { get; private set; }
        public IReadOnlyList<Place> Places => _placeList;
        /// <summary>街上可以独立进入的地点；电子市场里的档口共用市场入口。</summary>
        public IEnumerable<Place> PublicPlaces
        {
            get
            {
                foreach (Place place in _placeList)
                    if (!place.IsElectronicsCounter)
                        yield return place;
            }
        }
        public IReadOnlyList<PatrolRoute> Patrols => _patrols;
        public IReadOnlyList<LayoutStreetData> Streets { get; private set; } = Array.Empty<LayoutStreetData>();
        public string StreetName(string id)
        {
            foreach (var street in Streets) if (street.id == id) return street.name;
            return id == "s_electronics" ? "电子市场街" : id == "s_oldhomes" ? "老居民街" : "兴业街";
        }

        public string PlaceAddressCode(Place place)
        {
            if (place == null) return "";
            string street = StreetName(place.StreetId);
            if (street.Length < 2 || !char.IsDigit(street[0]) || !char.IsDigit(street[1]))
                return place.DoorNumber > 0 ? $"{place.DoorNumber}号" : street;
            string code = street.Substring(0, 2) + "街";
            return place.DoorNumber > 0 ? $"{code} {place.DoorNumber}号" : code;
        }

        public IEnumerable<Place> OfKind(PlaceKind kind)
        {
            foreach (Place p in _placeList)
            {
                if (p.Kind == kind) yield return p;
            }
        }

        /// <summary>入口在该节点上的地点；没有则返回 null。</summary>
        public Place PlaceAtNode(string nodeId)
        {
            foreach (Place p in PublicPlaces)
            {
                if (p.NodeId == nodeId) return p;
            }
            return null;
        }

        private CityLayout(WorldMap map, double distanceScale)
        {
            Map = map;
            DistanceScale = distanceScale;
            TravelDistanceScale = distanceScale;
        }

        public static CityLayout FromData(CityLayoutData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.distanceScale <= 0)
                throw new ArgumentException("distanceScale 必须为正。", nameof(data));
            if (data.nodes == null || data.nodes.Length == 0)
                throw new ArgumentException("布局至少需要一个节点。", nameof(data));

            var map = new WorldMap();
            foreach (LayoutNodeData n in data.nodes)
                map.AddNode(n.id, n.x * data.distanceScale, n.y * data.distanceScale);

            if (data.edges != null)
            {
                foreach (LayoutEdgeData e in data.edges)
                {
                    // The current city uses one physical distance per displayed meter, on every road.
                    // Keep the coordinate scale separate: map/UI positions must not move.
                    double? len = data.uniformRoadScale > 0
                        ? map.StraightDistance(e.a, e.b) * data.uniformRoadScale
                        : e.length > 0 ? e.length * data.distanceScale : (double?)null;
                    if (len.HasValue && len.Value < map.StraightDistance(e.a, e.b))
                        len = null;
                    map.AddEdge(e.a, e.b, len);
                }
            }

            var layout = new CityLayout(map, data.distanceScale);
            layout.HasUniformRoadScale = data.uniformRoadScale > 0;
            layout.TravelDistanceScale = data.distanceScale * (layout.HasUniformRoadScale ? data.uniformRoadScale : 1);
            layout.AgencyDistricts=data.agencyDistricts??Array.Empty<LayoutAgencyDistrictData>();
            layout.LayoutVersion=data.layoutVersion; layout.Blocks=data.blocks??Array.Empty<LayoutBlockData>();
            layout.ExpansionResidents = data.expansionResidents ?? Array.Empty<LayoutResidentData>();
            layout.IsLakeCity=data.lakeCity;layout.LakeShore=data.lakeShore??Array.Empty<LayoutLakePoint>();
            layout.LakeSceneScale=data.lakeSceneScale>0?(float)data.lakeSceneScale:1;layout.LakeParcels=data.lakeParcels??Array.Empty<LayoutLakeParcel>();
            layout.ExpansionScale=data.expansionScale>0?data.expansionScale:1;
            layout.LakeBridges=data.lakeBridges??Array.Empty<LayoutLakeBridge>();
            layout.Streets = data.streets ?? Array.Empty<LayoutStreetData>();
            if (data.patrols != null)
            {
                foreach (LayoutPatrolData pr in data.patrols)
                {
                    if (pr.nodes == null || pr.nodes.Length < 2)
                        throw new ArgumentException($"巡逻路线 {pr.id} 至少需要两个节点。");
                    foreach (string n in pr.nodes)
                    {
                        if (!map.HasNode(n)) throw new ArgumentException($"巡逻路线 {pr.id} 的节点不存在：{n}");
                    }
                    layout._patrols.Add(new PatrolRoute(pr.id, pr.nodes));
                }
            }
            if (data.places != null)
            {
                foreach (LayoutPlaceData p in data.places)
                {
                    if (string.IsNullOrEmpty(p.id))
                        throw new ArgumentException("地点 ID 不能为空。");
                    if (layout._places.ContainsKey(p.id))
                        throw new ArgumentException($"地点已存在：{p.id}");
                    if (!map.HasNode(p.node))
                        throw new ArgumentException($"地点 {p.id} 的入口节点不存在：{p.node}");

                    var place = new Place(p.id, p.name ?? p.id, ParseKind(p.kind), p.node,
                        ParseSize(p.size), p.business, p.player, ParseSells(p.sells), p.street, p.explicitEntrance,
                        p.entranceX, p.entranceY, p.width, p.depth, p.heading, p.tradable, p.openMinute, p.closeMinute,
                        p.model, p.tier, p.initiallyVacant, p.residenceForm, p.doorNumber, p.sponsorFamiliarity);
                    layout._places.Add(place.Id, place);
                    layout._placeList.Add(place);
                }
            }
            foreach (var block in layout.Blocks)
            {
                if (string.IsNullOrEmpty(block.homeId)) continue;
                if (!map.HasNode(block.entranceNode))
                    throw new ArgumentException($"住宅 {block.homeId} 的入口节点不存在：{block.entranceNode}");
                var node = layout.ViewPosition(block.entranceNode);
                string name = layout.StreetName(block.street) + " · " + block.homeNumber + "号住宅";
                var residence = new Place(block.homeId, name, PlaceKind.Home, block.entranceNode,
                    streetId: block.street, explicitEntrance: true, entranceX: block.x - node.X,
                    entranceY: block.y - node.Y, width: block.width, depth: block.depth, heading: block.heading,
                    model: block.model, tier: block.tier, initiallyVacant: block.initiallyVacant, residenceForm: block.residenceForm,
                    doorNumber: block.homeNumber);
                layout._places.Add(residence.Id, residence);
                layout._placeList.Add(residence);
            }
            foreach(var alias in data.placeAliases??Array.Empty<LayoutPlaceAliasData>())
            {
                if(alias.from==null||layout._places.ContainsKey(alias.from)||!layout._places.ContainsKey(alias.to))continue;
                layout._places.Add(alias.from,layout._places[alias.to]);
            }
            return layout;
        }

        public bool HasPlace(string id) => id != null && _places.ContainsKey(id);

        public Place GetPlace(string id)
        {
            if (id != null && _places.TryGetValue(id, out var place)) return place;
            throw new KeyNotFoundException($"地点不存在：{id}");
        }

        /// <summary>第一个指定类型的地点；没有则返回 null。</summary>
        public Place FirstOfKind(PlaceKind kind)
        {
            for (int i = 0; i < _placeList.Count; i++)
            {
                if (_placeList[i].Kind == kind) return _placeList[i];
            }
            return null;
        }

        /// <summary>离画面坐标 (x, y) 最近的节点。</summary>
        private readonly Dictionary<(double x, double y), string> _nearestNodeCache = new Dictionary<(double, double), string>();
        private readonly Queue<(double x, double y)> _nearestNodeOrder = new();
        private int _nearestNodeCount = -1;
        public string NearestNode(double viewX, double viewY)
        {
            // NPC commute estimates repeatedly ask about exactly the same doorway.
            // Exact coordinates preserve tie-breaking; bound moving-position entries.
            if (_nearestNodeCount != Map.NodeCount)
            { _nearestNodeCache.Clear(); _nearestNodeOrder.Clear(); _nearestNodeCount = Map.NodeCount; }
            var key = (viewX, viewY);
            if (_nearestNodeCache.TryGetValue(key, out string cached)) return cached;
            string best = null;
            double bestDist = double.MaxValue;
            double mx = viewX * DistanceScale;
            double my = viewY * DistanceScale;
            foreach (WorldNode n in Map.Nodes)
            {
                double dx = n.X - mx;
                double dy = n.Y - my;
                double d = dx * dx + dy * dy;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = n.Id;
                }
            }
            if (_nearestNodeCache.Count >= 4096) _nearestNodeCache.Remove(_nearestNodeOrder.Dequeue());
            _nearestNodeCache[key] = best;
            _nearestNodeOrder.Enqueue(key);
            return best;
        }

        /// <summary>节点的画面坐标。</summary>
        public MapPoint ViewPosition(string nodeId)
        {
            WorldNode n = Map.GetNode(nodeId);
            return new MapPoint(n.X / DistanceScale, n.Y / DistanceScale);
        }

        /// <summary>玩家的店；没有则返回 null。</summary>
        public Place PlayerShop()
        {
            for (int i = 0; i < _placeList.Count; i++)
            {
                if (_placeList[i].IsPlayerShop) return _placeList[i];
            }
            return null;
        }

        private static PlaceKind ParseKind(string kind)
        {
            switch (kind)
            {
                case "shop": return PlaceKind.Shop;
                case "home": return PlaceKind.Home;
                case "wholesaler": return PlaceKind.Wholesaler;
                case "station": return PlaceKind.Station;
                case "dealer": return PlaceKind.Dealer;
                case "agency": return PlaceKind.Agency;
                case "garage": return PlaceKind.Garage;
                default: return PlaceKind.Other;
            }
        }

        private static IReadOnlyList<PartCategory> ParseSells(string sells)
        {
            var list = new List<PartCategory>();
            if (string.IsNullOrEmpty(sells)) return list;
            foreach (string s in sells.Split(','))
            {
                if (Enum.TryParse(s.Trim(), true, out PartCategory c)) list.Add(c);
                else throw new ArgumentException($"未知的配件品类：{s}");
            }
            return list;
        }

        private static ShopSize ParseSize(string size)
        {
            switch (size)
            {
                case "medium": return ShopSize.Medium;
                case "large": return ShopSize.Large;
                default: return ShopSize.Small;
            }
        }
    }
}
