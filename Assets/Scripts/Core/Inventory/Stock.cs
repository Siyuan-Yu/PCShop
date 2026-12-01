using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Inventory
{
    [Serializable]
    public sealed class GoodsLot
    {
        public string Id;
        public int Count, ExpireDay;
        public bool Chilled;
        public GoodsLot Copy() => (GoodsLot)MemberwiseClone();
    }

    public readonly struct StockLine
    {
        public PartDef Part { get; }
        public int Count { get; }

        public StockLine(PartDef part, int count)
        {
            Part = part;
            Count = count;
        }
    }

    /// <summary>
    /// 有容量限制的库存（店铺货架、载具货箱）。容量单位为"格"：
    /// 配件每件占一格，再乘型号的大小倍率。
    /// </summary>
    public sealed class Stock
    {
        private const double Epsilon = 1e-9;
        private readonly Dictionary<string, int> _parts = new Dictionary<string, int>();

        /// <summary>杂货（烟酒、饮料、水果……礼品都能拿来卖）：礼品 id → 件数。</summary>
        private readonly Dictionary<string, int> _goods = new Dictionary<string, int>();
        private readonly List<GoodsLot> _goodsLots = new List<GoodsLot>();
        public IReadOnlyList<GoodsLot> GoodsLots => _goodsLots;
        public int GoodsExpiry(string id) => _goodsLots.Where(l => l.Id == id && l.Count > 0).Select(l => l.ExpireDay).DefaultIfEmpty(-1).Min();
        public bool GoodsChilled(string id) => _goodsLots.Where(l => l.Id == id && l.Count > 0).OrderBy(l => l.ExpireDay).FirstOrDefault()?.Chilled ?? false;
        public void RestoreGoodsLots(IEnumerable<GoodsLot> lots, int today)
        {
            _goodsLots.Clear();
            foreach (var lot in lots ?? Array.Empty<GoodsLot>())
            {
                if (lot == null || lot.Count <= 0 || string.IsNullOrEmpty(lot.Id) || Gifts.Get(lot.Id) == null || Gifts.Get(lot.Id).ShelfDays <= 0) continue;
                int left = GoodsCount(lot.Id) - _goodsLots.Where(l => l.Id == lot.Id).Sum(l => l.Count);
                if (left > 0) { var copy = lot.Copy(); copy.Count = Math.Min(left, copy.Count); _goodsLots.Add(copy); }
            }
            foreach (var pair in GoodsLines())
            {
                var def = Gifts.Get(pair.Key);
                int missing = pair.Value - _goodsLots.Where(l => l.Id == pair.Key).Sum(l => l.Count);
                if (def.ShelfDays > 0 && missing > 0) _goodsLots.Add(new GoodsLot { Id = pair.Key, Count = missing, ExpireDay = today + def.ShelfDays });
            }
            SpoilGoods(today);
        }
        public List<string> SpoilGoods(int today)
        {
            var lost = new List<string>();
            foreach (var lot in _goodsLots.Where(l => l.ExpireDay < today).ToArray())
            {
                int count = Math.Min(GoodsCount(lot.Id), lot.Count);
                if (count > 0) { _goods[lot.Id] = GoodsCount(lot.Id) - count; if (_goods[lot.Id] == 0) _goods.Remove(lot.Id); lost.Add(Gifts.Get(lot.Id).Name + "×" + count); }
                _goodsLots.Remove(lot);
            }
            return lost;
        }

        public double Capacity { get; set; }
        internal event Action<PartDef> PartAdded;

        public Stock(double capacity)
        {
            Capacity = capacity;
        }

        public static double SpaceOf(PartDef part, int count)
        {
            return count * part.SizeFactor;
        }

        public double UsedSpace
        {
            get
            {
                double used = 0;
                foreach (var kv in _parts) used += SpaceOf(PartCatalog.Get(kv.Key), kv.Value);
                foreach (var kv in _goods) used += GoodsSpace(kv.Key, kv.Value);
                return used;
            }
        }

        public double FreeSpace => Math.Max(0, Capacity - UsedSpace);

        public bool IsEmpty => _parts.Count == 0 && _goods.Count == 0;

        // ---------- 杂货 ----------

        /// <summary>一件杂货占几格：按重量算，1 格 = 2 千克，最少 0.1 格。</summary>
        public static double GoodsSpace(string id, int count)
        {
            double kg = Gifts.Get(id)?.WeightKg ?? 1.0;
            return count * Math.Max(0.1, kg / Backpack.KgPerSpace);
        }

        public int GoodsCount(string id) => _goods.TryGetValue(id, out int n) ? n : 0;

        public int GoodsTotal
        {
            get
            {
                int n = 0;
                foreach (var kv in _goods) n += kv.Value;
                return n;
            }
        }

        /// <summary>摆着的杂货（按礼品表的顺序）。</summary>
        public List<KeyValuePair<string, int>> GoodsLines()
        {
            var list = new List<KeyValuePair<string, int>>();
            foreach (GiftDef g in Gifts.All)
                if (GoodsCount(g.Id) > 0) list.Add(new KeyValuePair<string, int>(g.Id, GoodsCount(g.Id)));
            return list;
        }

        public bool CanAddGoods(string id, int count) =>
            Gifts.Get(id) != null && count > 0 && GoodsSpace(id, count) <= FreeSpace + Epsilon;

        public bool TryAddGoods(string id, int count)
        {
            if (!CanAddGoods(id, count)) return false;
            _goods[id] = GoodsCount(id) + count;
            return true;
        }

        /// <summary>不检查容量地放入杂货（读档、顾客放回用）。</summary>
        public void ForceAddGoods(string id, int count, int expireDay = -1, bool chilled = false)
        {
            if (count <= 0 || Gifts.Get(id) == null) return;
            _goods[id] = GoodsCount(id) + count;
            if (expireDay >= 0 && Gifts.Get(id).ShelfDays > 0) _goodsLots.Add(new GoodsLot { Id = id, Count = count, ExpireDay = expireDay, Chilled = chilled });
        }

        public bool TryRemoveGoods(string id, int count)
        {
            int have = GoodsCount(id);
            if (count <= 0 || have < count) return false;
            int left = count;
            foreach (var lot in _goodsLots.Where(l => l.Id == id).OrderBy(l => l.ExpireDay).ToArray())
            {
                int take = Math.Min(left, lot.Count); lot.Count -= take; left -= take;
                if (lot.Count == 0) _goodsLots.Remove(lot);
                if (left == 0) break;
            }
            if (have == count) _goods.Remove(id);
            else _goods[id] = have - count;
            return true;
        }

        public int Count(PartDef part)
        {
            return _parts.TryGetValue(part.Id, out int n) ? n : 0;
        }

        public int CountAll(PartDef part) => Count(part);

        public bool CanAdd(PartDef part, int count)
        {
            return count > 0 && SpaceOf(part, count) <= FreeSpace + Epsilon;
        }

        /// <summary>放得下多少件。</summary>
        public int MaxAddable(PartDef part)
        {
            double per = SpaceOf(part, 1);
            return (int)Math.Min(int.MaxValue,Math.Floor((FreeSpace + Epsilon) / per));
        }

        public bool TryAdd(PartDef part, int count)
        {
            if (!CanAdd(part, count)) return false;
            _parts[part.Id] = Count(part) + count;
            PartAdded?.Invoke(part);
            return true;
        }

        /// <summary>不检查容量地放入（读档用）。</summary>
        public void ForceAdd(PartDef part, int count)
        {
            if (count <= 0) return;
            _parts[part.Id] = Count(part) + count;
            PartAdded?.Invoke(part);
        }

        public bool TryRemove(PartDef part, int count)
        {
            int have = Count(part);
            if (count <= 0 || have < count) return false;
            if (have == count) _parts.Remove(part.Id);
            else _parts[part.Id] = have - count;
            return true;
        }

        public bool TakeOne(PartDef part) => TryRemove(part, 1);

        public List<StockLine> Lines()
        {
            var list = new List<StockLine>();
            foreach (PartDef p in PartCatalog.All)
            {
                int count = Count(p);
                if (count > 0) list.Add(new StockLine(p, count));
            }
            return list;
        }

        public void Clear()
        {
            _parts.Clear();
            _goods.Clear();
            _goodsLots.Clear();
        }
    }
}
