using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed class MotorModel
    {
        public readonly string Id,Name; public readonly VehicleKind Kind; public readonly long Price;
        public readonly double Speed,Acceleration,Grip,Handling,Braking,Stability;
        public MotorModel(string id,string name,VehicleKind kind,long price,double speed,double acceleration,double grip,double handling,double braking,double stability)
        {Id=id;Name=name;Kind=kind;Price=price;Speed=speed;Acceleration=acceleration;Grip=grip;Handling=handling;Braking=braking;Stability=stability;}
    }
    [Serializable] public sealed class GarageVehicle
    {
        public string Id,ModelId,GarageId; public int Motor,Battery,Tyres,Steering; public double Condition=100;
        public bool Commuter,Impounded;
        public long ImpoundReleaseAt;
        public bool EventBatteryWorn;
        public int SponsorRacesRemaining;
        public GarageVehicle Copy()=>(GarageVehicle)MemberwiseClone();
    }
    public static class MotorCatalog
    {
        public static readonly MotorModel[] All={
            new MotorModel("e_city","顺风·轻行",VehicleKind.EBike,1800,80,7,72,88,68,70),
            new MotorModel("e_range","顺风·远行",VehicleKind.EBike,3200,96,7.6,80,75,76,84),
            new MotorModel("e_turn","顺风·灵燕",VehicleKind.EBike,5600,110,9.6,90,96,85,88),
            new MotorModel("e_dash","顺风·疾电",VehicleKind.EBike,9000,140,13,76,80,78,72),
            new MotorModel("e_race","顺风·逐风R",VehicleKind.EBike,16000,170,15,94,90,96,94),
            new MotorModel("t_cargo","丰运·载星",VehicleKind.Tricycle,2500,38,3,85,55,62,58),
            new MotorModel("t_sport","丰运·雷豹",VehicleKind.Tricycle,8800,65,5,90,68,80,72),
            new MotorModel("v_basic","五菱宏途",VehicleKind.Van,28000,110,3.8,62,57,65,66),
            new MotorModel("v_cargo","丰运·小货王",VehicleKind.Van,46000,120,4.2,68,60,74,75),
            new MotorModel("c_city","青禾·家悦",VehicleKind.Car,68000,150,5.2,75,76,78,82),
            new MotorModel("c_k27","宝玛 M27",VehicleKind.Car,428000,255,11.4,96,103,98,89),
            new MotorModel("c_gt62","奔仕 E62",VehicleKind.Car,990000,304,12.8,94,87,106,99),
            new MotorModel("c_r6","奥笛 R6",VehicleKind.Car,780000,278,12.1,100,86,98,107),
            new MotorModel("c_68","丰野·卡罗 68",VehicleKind.Car,160000,216,8.5,91,102,90,88),
            new MotorModel("c_redr","本町·思跃 R",VehicleKind.Car,285000,246,10.2,98,99,100,94),
            new MotorModel("c_streetgt","众禾·街锋 GT",VehicleKind.Car,106000,205,8.1,89,93,87,94),
            new MotorModel("c_su7","大米苏七",VehicleKind.Car,218000,230,9,83,82,91,89),
            new MotorModel("c_718","保时泰 718",VehicleKind.Car,580000,260,10,94,96,98,94),
            new MotorModel("c_921","保时泰 921",VehicleKind.Car,1280000,300,12,96,91,102,99),
            new MotorModel("c_lambo","蓝宝石基尼·星矢",VehicleKind.Car,2680000,330,14,91,86,96,88),
            new MotorModel("c_fa","法梭利·赤焰",VehicleKind.Car,3800000,350,15,98,94,105,101)
        };
        // Fixed club grids. Each venue sets its own benchmark before a player chooses a car.
        public static MotorModel ClubLeader(int tier)
        {
            var car = tier switch {
                0 => new GarageVehicle { ModelId="c_city" },
                1 => new GarageVehicle { ModelId="c_921", Motor=2, Battery=1, Tyres=2, Steering=2 },
                2 => new GarageVehicle { ModelId="c_gt62", Motor=3, Battery=2, Tyres=3, Steering=3 },
                3 => new GarageVehicle { ModelId="c_fa", Motor=2, Battery=2, Tyres=3, Steering=3 },
                _ => throw new ArgumentOutOfRangeException(nameof(tier))
            };
            return Performance(car);
        }

        public static MotorModel Get(string id)=>All.FirstOrDefault(m=>m.Id==id) ?? WorkshopContent.Active.Car(id);
        public static IEnumerable<MotorModel> Available => All.Concat(WorkshopContent.Active.AvailableCars);
        // Physical shape, racing category and dealer category are different concepts.
        // Adding a transport type must not silently classify it as a racing car.
        private sealed class Category
        {
            public readonly VehicleKind Kind;
            public readonly string Name, DefaultModel, Dealer;
            public readonly int Shape, Race, Sale;
            public Category(VehicleKind kind, string name, string model, string dealer, int shape, int race, int sale)
            { Kind=kind; Name=name; DefaultModel=model; Dealer=dealer; Shape=shape; Race=race; Sale=sale; }
        }
        private static readonly Category[] Categories = {
            new Category(VehicleKind.EBike,"小电驴","e_city","dealer",0,0,0),
            new Category(VehicleKind.Tricycle,"三轮车","t_cargo","dealer",1,1,1),
            new Category(VehicleKind.Van,"货车","v_cargo","motor_cars",2,-1,2),
            new Category(VehicleKind.Car,"轿车","c_city","motor_cars",2,2,3)
        };
        private static readonly Dictionary<string, VehicleSpec> CommuteSpecs = All.Where(m => CanRace(m.Kind))
            .ToDictionary(m => m.Id, m =>
            {
                var basic = Vehicles.Get(m.Kind);
                // City traffic compresses the gap between factory top speeds. Keep the class's starter pace.
                const double citySpeedShare = .35;
                double multiplier = 1 + (m.Speed / Legacy(m.Kind).Speed - 1) * citySpeedShare;
                return new VehicleSpec(m.Kind, m.Name, basic.SpeedPerMinute * multiplier, basic.CargoCapacity,
                    m.Price, basic.VisualSpeed * multiplier, basic.Illegal);
            });

        public static VehicleSpec CommuteSpec(string modelId) =>
            modelId != null && CommuteSpecs.TryGetValue(modelId, out var spec) ? spec : null;

        public static MotorModel Legacy(VehicleKind kind)=>Get(Categories.FirstOrDefault(c=>c.Kind==kind)?.DefaultModel);
        public static int ClassOf(VehicleKind kind)=>Categories.FirstOrDefault(c=>c.Kind==kind)?.Shape??-1;
        public static int RaceClass(VehicleKind kind)=>Categories.FirstOrDefault(c=>c.Kind==kind)?.Race??-1;
        public static string ClassName(int category)=>Categories.FirstOrDefault(c=>c.Race>=0&&c.Race==category)?.Name??"未知车型";
        public static bool CanRace(VehicleKind kind)=>RaceClass(kind)>=0;
        public static int DealerClass(VehicleKind kind)=>Categories.FirstOrDefault(c=>c.Kind==kind)?.Sale??-1;
        public static string DealerClassName(int category)=>Categories.FirstOrDefault(c=>c.Sale==category)?.Name??"未知车型";
        public static bool SoldBy(string dealer,VehicleKind kind) =>
            kind is VehicleKind.Car or VehicleKind.Van ? RegionalGarages.ForDealer(dealer) != null
                : dealer != null && Categories.Any(c => c.Kind == kind && c.Dealer == dealer);
        public static long ResaleValue(GarageVehicle vehicle)=>(long)(Get(vehicle.ModelId).Price*.6*Math.Max(0,Math.Min(100,vehicle.Condition))/100);
        public static MotorModel Performance(GarageVehicle v)
        {
            var m=Get(v.ModelId);double wear=(.75+.25*Math.Max(0,Math.Min(100,v.Condition))/100)*(v.EventBatteryWorn?.75:1);
            return new MotorModel(m.Id,m.Name,m.Kind,m.Price,m.Speed*(1+.07*v.Battery)*wear,m.Acceleration*(1+.13*v.Motor)*wear,
                Math.Min(125,m.Grip+8*v.Tyres),Math.Min(125,m.Handling+8*v.Steering),
                Math.Min(125,m.Braking+6*v.Tyres)*wear,Math.Min(125,m.Stability+6*v.Steering)*wear);
        }
        // Fixed shared scale: buying/upgrading another model never changes existing ratings.
        // All six values use 0..100; raw speed and acceleration remain visible beside the chart.
        public static double[] PerformanceRatings(MotorModel model)
        {
            return new[]{model.Speed/450,model.Acceleration/22,model.Grip/125,
                model.Handling/125,model.Braking/125,model.Stability/125}
                .Select(v=>Math.Max(0,Math.Min(100,v*100))).ToArray();
        }
        public static string PartName(GarageVehicle v,int part)=>new[]{ClassOf(Get(v.ModelId).Kind)==0?"电机":"动力总成",ClassOf(Get(v.ModelId).Kind)==0?"电池与电控":"传动系统","轮毂与轮胎","转向与悬挂"}[part];
        internal static void IncrementPart(GarageVehicle vehicle,int part)
        {
            switch(part)
            {
                case 0: vehicle.Motor++; break;
                case 1: vehicle.Battery++; break;
                case 2: vehicle.Tyres++; break;
                case 3: vehicle.Steering++; break;
                default: throw new ArgumentOutOfRangeException(nameof(part));
            }
        }
        public static GarageVehicle WithNextUpgrade(GarageVehicle vehicle,int part)
        {
            var preview=vehicle.Copy();
            if(Level(preview,part)<3) IncrementPart(preview,part);
            return preview;
        }
        public static int Level(GarageVehicle v,int part)=>part==0?v.Motor:part==1?v.Battery:part==2?v.Tyres:v.Steering;
        public static long UpgradePrice(GarageVehicle v,int part)=>(long)(Get(v.ModelId).Price*.12*(Level(v,part)+1))+100;
    }
    /// <summary>One tier definition shared by racing, parking and second-hand sourcing.</summary>
    public sealed class RacingTierRules
    {
        public readonly int RequiredWins, OpenMinute, CloseMinute;
        public readonly double HalfRoad;
        public readonly long ParkingRent, ParkingPrice, UsedVehicleCeiling;
        private RacingTierRules(int wins,double halfRoad,int open,int close,long rent,long price,long ceiling)
        { RequiredWins=wins; HalfRoad=halfRoad; OpenMinute=open; CloseMinute=close;
            ParkingRent=rent; ParkingPrice=price; UsedVehicleCeiling=ceiling; }
        private static readonly RacingTierRules[] All = {
            new RacingTierRules(0,10,0,1440,500,10000,100000),
            new RacingTierRules(1,14,540,1080,500,10000,600000),
            new RacingTierRules(3,14,540,1080,500,10000,1500000),
            new RacingTierRules(6,14,540,1080,500,10000,4000000)
        };
        public static RacingTierRules For(int tier)
        {
            if (tier < 0 || tier >= All.Length) throw new ArgumentOutOfRangeException(nameof(tier));
            return All[tier];
        }
    }
    public sealed class RaceTrack
    {
        public string Id,Name,Street,Npc; public int Tier; public double X,Y,Width,Depth; public MapPoint[] Points;
        public int CourseRevision = 1;
        public (int First, int Last, int Side)[] Kerbs = Array.Empty<(int, int, int)>();
        private RacingTierRules Rules=>RacingTierRules.For(Tier);
        public int Laps=>RacingSchedule.SessionLaps; public int Fee=>RacingSchedule.Fee(RaceMeeting.Small); public int RequiredWins=>Rules.RequiredWins;
        public double HalfRoad=>Rules.HalfRoad;
        public int OpenMinute=>Rules.OpenMinute;
        public int CloseMinute=>Rules.CloseMinute;
        public string OpeningHours=>OpenMinute==0&&CloseMinute==1440?"24小时全天开放":$"{OpenMinute/60}:{OpenMinute%60:00}—{CloseMinute/60}:{CloseMinute%60:00}";
        public bool IsOpenAt(int minute)=>minute>=OpenMinute&&minute<CloseMinute;
    }
    public static class RaceTracks
    {
        private const double CourseScale = 1.5;
        public static readonly RaceTrack[] All={
            MakeStarter(),
            Make(1,"桥东赛道","s_market",120,-128,170,120,new[] {
                -71d, -61,   72, -61,   100, -52,   109, -32,   100, -14,
                79, -8,   61, -14,   42, -4,   42, 23,   102, 49,
                50, 73,   26, 58,   1, 33,   -21, 33,   -49, 58,
                -68, 65,   -90, 60,   -105, 43,   -109, 23,   -99, 5,
                -78, -3,   -51, -15
            }),
            Make(2,"林荫里竞速场","s_sports",348,90,220,145,new[] {
                -105d, -77,   70, -79,   125, -61,   141, -25,   133, 0,
                108, 9,   81, 1,   54, 7,   56, 34,   90, 48,
                100, 68,   81, 83,   40, 82,   4, 65,   -40, 62,
                -93, 78,   -124, 61,   -136, 26,   -121, -18
            }),
            Make(3,"云庭赛道","s_night",70,418,270,165,new[] {
                -139d, -87,   139, -70,   166, -52,   158, -26,   126, -16,
                77, -27,   51, -13,   53, 14,   83, 32,   127, 35,
                151, 51,   141, 76,   111, 91,   70, 93,   31, 77,
                0, 57,   -35, 63,   -63, 88,   -99, 88,   -132, 65,
                -159, 36,   -164, 6,   -141, -9,   -108, -4,   -83, -18,
                -76, -40,   -100, -52,   -133, -47,   -157, -63
            })
        };
        private static RaceTrack Make(int tier,string name,string street,double x,double y,double width,double depth,double[] points)
        {
            // Control vertices are in island-local metres. Fillet adjacent straights with tangent arcs.
            int count = points.Length / 2;
            var vertices = Enumerable.Range(0, count)
                .Select(i => new Vector2((float)points[2*i], (float)points[2*i+1])).ToArray();
            var turns = new double[count];
            var tangents = new double[count];
            for (int i = 0; i < count; i++)
            {
                var incoming = vertices[i] - vertices[(i + count - 1) % count];
                var outgoing = vertices[(i + 1) % count] - vertices[i];
                turns[i] = Math.Atan2(incoming.X * outgoing.Y - incoming.Y * outgoing.X, Vector2.Dot(incoming, outgoing));
                tangents[i] = Math.Abs(Math.Tan(turns[i] / 2));
            }
            var line = new List<Vector2>();
            var kerbs = new List<(int First,int Last,int Side)>();
            for (int i = 0; i < count; i++)
            {
                int prev = (i + count - 1) % count, next = (i + 1) % count;
                var incoming = Vector2.Normalize(vertices[i] - vertices[prev]);
                double designRadius = tier switch {
                    1 => i >= 6 && i <= 12 ? 23 : 32,
                    2 => i >= 6 && i <= 11 ? 24 : 47,
                    _ => i >= 12 && i <= 20 ? 42 : 25
                };
                double radius = Math.Min(designRadius, Math.Min(AvailableRadius(prev, i), AvailableRadius(i, next)));
                var start = vertices[i] - incoming * (float)(radius * tangents[i]);
                var centre = start + new Vector2(-incoming.Y, incoming.X) * (float)(Math.Sign(turns[i]) * radius);
                double angle = Math.Atan2(start.Y - centre.Y, start.X - centre.X);
                int first = line.Count, steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(turns[i]) * radius / 2));
                for (int j = 0; j <= steps; j++)
                {
                    double a = angle + turns[i] * j / steps;
                    line.Add(centre + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * (float)radius);
                }
                if (Math.Abs(turns[i]) > .81) kerbs.Add((first, line.Count - 1, turns[i] > 0 ? -1 : 1));
            }
            double AvailableRadius(int a, int b) => .96 * Vector2.Distance(vertices[a], vertices[b]) / (tangents[a] + tangents[b] + .00001);
            int split = Enumerable.Range(0, line.Count).OrderByDescending(i =>
                Vector2.DistanceSquared(line[i], line[(i+1) % line.Count])).First();
            var grid = (line[split] + line[(split+1) % line.Count]) * .5f;
            var sampled = new List<MapPoint> { new MapPoint(grid.X, grid.Y) };
            var indices = new int[line.Count];
            var from = grid;
            for (int j = 1; j <= line.Count + 1; j++)
            {
                int i = (split+j) % line.Count;
                bool closing = j > line.Count;
                var to = closing ? grid : line[i];
                // Braking profiles and distance gates also need regularly sampled straights.
                int steps = Math.Max(1, (int)Math.Ceiling(Vector2.Distance(from, to) / 6));
                for (int k = 1; k <= steps && !(closing && k == steps); k++)
                {
                    var point = Vector2.Lerp(from, to, (float)k / steps);
                    sampled.Add(new MapPoint(point.X, point.Y));
                }
                if (!closing) indices[i] = sampled.Count-1;
                from = to;
            }
            var track = Create(tier, name, street, x, y, width, depth, sampled.ToArray());
            track.CourseRevision = 2;
            track.Kerbs = kerbs.Select(k => (indices[k.First], indices[k.Last], k.Side)).ToArray();
            return track;
        }

        private static RaceTrack MakeStarter()
        {
            // Coordinates are in world meters. The first point is the start line, with 39 m of straight behind it.
            var points = new List<MapPoint> { new MapPoint(-15, -47) };
            StraightTo(50, -47);
            int hairpin = points.Count - 1;
            BendTo(65, -47, 76, -36, 76, -22, 6);
            BendTo(76, -8, 65, 3, 50, 3, 6);
            int hairpinEnd = points.Count - 1;
            StraightTo(38, 3);
            int esses = points.Count - 1;
            BendTo(17, 3, 17, 42, -12, 42, 10);
            int essesEnd = points.Count - 1;
            StraightTo(-46, 42);
            BendTo(-64, 42, -76, 31, -76, 14, 6);
            StraightTo(-76, -24);
            BendTo(-76, -37, -66, -47, -54, -47, 5);
            StraightTo(-15, -47);
            points.RemoveAt(points.Count - 1);

            var track = Create(0, "旧塔试车场", "s_start", -437, -120, 130, 90, points.ToArray());
            track.CourseRevision = 2;
            int changeOfDirection = (esses + essesEnd) / 2;
            track.Kerbs = new[] { (hairpin, hairpinEnd, -1), (esses, changeOfDirection, 1), (changeOfDirection, essesEnd, -1) };
            return track;

            void StraightTo(double x, double y)
            {
                var start = points[points.Count - 1];
                int spans = (int)Math.Ceiling(RaceSimulation.Distance(start, new MapPoint(x, y)) / 10);
                for (int step = 1; step <= spans; step++)
                {
                    double t = step / (double)spans;
                    points.Add(new MapPoint(start.X + (x - start.X) * t, start.Y + (y - start.Y) * t));
                }
            }

            void BendTo(double x1, double y1, double x2, double y2, double x, double y, int spans)
            {
                var start = points[points.Count - 1];
                for (int step = 1; step <= spans; step++)
                {
                    double t = step / (double)spans, u = 1 - t;
                    double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                    points.Add(new MapPoint(a * start.X + b * x1 + c * x2 + d * x, a * start.Y + b * y1 + c * y2 + d * y));
                }
            }
        }

        private static RaceTrack Create(int tier, string name, string street, double x, double y, double width, double depth, MapPoint[] points) =>
            new RaceTrack { Id = "race_" + tier, Name = name, Street = street, Npc = "racer_" + tier, Tier = tier,
                X = x, Y = y, Width = width * CourseScale, Depth = depth * CourseScale, Points = points };

        public static RaceTrack Get(string id)=>All.FirstOrDefault(t=>t.Id==id);
        public static RaceTrack Get(string id,CityLayout city)
        {
            var track=Get(id);double scale=city?.ExpansionScale??1;
            if(track==null||Math.Abs(scale-1)<1e-9)return track;
            // The city expansion scale moves each circuit without changing its driving dimensions.
            return new RaceTrack {Id=track.Id,Name=track.Name,Street=track.Street,Npc=track.Npc,Tier=track.Tier,
                X=track.X*scale,Y=track.Y*scale,Width=track.Width,Depth=track.Depth,Points=track.Points,
                CourseRevision=track.CourseRevision,Kerbs=track.Kerbs};
        }
    }
}
