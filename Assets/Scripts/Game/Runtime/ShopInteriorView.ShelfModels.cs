using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class ShopInteriorView
    {
        // Allocate the same layout indices as the shelf detail page and the customer pickup simulation.
        private void RefreshShelfModels(ShopSimulation shop)
        {
            foreach (var group in _shelves.Where(sh => !sh.Unset && sh.Items.Count > 0).GroupBy(sh => sh.KindId))
            {
                var kind = ShelfKinds.Get(group.Key);
                if (kind == null) continue;
                var fills = shop.ShelfFillsByIndex(kind);
                var remaining = fills.Count == 0 ? ModelCounts(shop.ShelfFillOf(kind)) : null;
                foreach (var shelf in group.OrderByDescending(sh => sh.IsDisplay))
                {
                    Dictionary<string,int> counts;
                    if (fills.TryGetValue(shelf.LayoutIndex, out var fill)) counts = ModelCounts(fill);
                    else counts = remaining ?? new Dictionary<string,int>();
                    void Adjust(Visitor visitor, int change)
                    {
                        if (visitor.PickLayout != shelf.LayoutIndex || visitor.StockModel == null) return;
                        counts.TryGetValue(visitor.StockModel, out int have);
                        counts[visitor.StockModel] = Mathf.Max(0, have + change);
                    }
                    foreach (var v in _visitors.Values) if (v.Phase == 1) Adjust(v, 1);
                    foreach (var v in _leaving) if (v.DropFirst && !v.Dropped) Adjust(v, -1);
                    var ids = counts.Keys.ToArray();
                    int index = 0, capacity = Mathf.Min(shelf.Items.Count, shelf.MaxItems);
                    while (index < capacity)
                    {
                        int start = index;
                        foreach (string id in ids)
                        {
                            if (counts[id] <= 0) continue;
                            shelf.Items[index++].Show(id);
                            counts[id]--;
                            if (index == capacity) break;
                        }
                        if (start == index) break;
                    }
                    if (shelf.EmptyMark != null) shelf.EmptyMark.SetActive(index == 0);
                    while (index < shelf.Items.Count) shelf.Items[index++].Show(null);
                }
            }
        }

        private static Dictionary<string,int> ModelCounts(ShelfFill fill)
        {
            var counts = new Dictionary<string,int>();
            foreach (var line in fill.Parts) counts[line.Part.Id] = line.Count;
            foreach (var line in fill.Goods) counts[line.Key] = line.Value;
            foreach (var item in fill.Resale)
            {
                string id = ResaleModel(item.Portrait, item.Product);
                counts.TryGetValue(id, out int have);
                counts[id] = have + 1;
            }
            return counts;
        }

        private static string ResaleModel(string portrait, int product) =>
            portrait != null && portrait.StartsWith("oldmarket:", System.StringComparison.Ordinal)
                ? portrait : "used:" + Mathf.Clamp(product, 0, 7);
    }
}
