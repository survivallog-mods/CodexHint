using System.Collections.Generic;
using System.Linq;
using SurvivalLog.CodexHint.Derive.Model;

namespace SurvivalLog.CodexHint.Derive;

/// <summary>食物：sourceId=itemId，来源层全链前缀「食用解锁」。</summary>
public static class FoodDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        // 面板上方官方提示已是"尝试食用"，方案不再加"食用解锁"前缀（文案治理二轮）
        return itemSrc[sourceId].Select(s => s).ToList();
    }
}

/// <summary>植物：sourceId=plantId。种子物品（Item.Plant 反查）→ 种子来源链；
/// 无种子来源（藤蔓类代码级发现）则降级为空。</summary>
public static class PlantDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var plant = src.Rows<PlantRow>().FirstOrDefault(p => p.ID == sourceId);
        if (plant == null) return DishDeriver.Empty;
        var seeds = src.Rows<ItemRow>().Where(i => i.Plant == sourceId).Select(i => i.ID).ToList();
        var steps = new List<UnlockStep>();
        foreach (var seed in seeds)
        {
            var seedName = itemSrc.NameOf(seed);
            foreach (var s in itemSrc[seed])
            {
                if (s.Text.Contains("种植「" + plant.Name + "」")) { steps.Add(s); continue; } // 自身回收循环不加链
                steps.Add(new UnlockStep(s.Tag, $"获得「{seedName}」（{s.Text}）并种植收获"));
            }
        }
        return steps.Count > 0 ? steps : DishDeriver.Empty;
    }
}

/// <summary>家具：sourceId=furnitureId。商店页 ∪ 放置物品来源链（Item.TargetFurnitureID 反查）。
/// 制造来源与物品同名时折叠（获得「X」（制造「X」产出）后放置 → 制造「X」后放置）。</summary>
public static class FurnitureDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var furn = src.Rows<FurnitureRow>().FirstOrDefault(f => f.ID == sourceId);
        if (furn == null) return DishDeriver.Empty;
        var steps = new List<UnlockStep>();
        void AddStep(string tag, string text)
        {
            if (!steps.Exists(s => s.Tag == tag && s.Text == text))
                steps.Add(new UnlockStep(tag, text));
        }

        if (furn.ShopPage > 0)
            AddStep("商店", $"在家具商店第 {furn.ShopPage} 页购买");

        AddShopFurnitureSteps(sourceId, src, AddStep);
        AddTowerUpgradeSteps(sourceId, src, itemSrc, AddStep);
        AddDlcFurnitureSteps(sourceId, src, AddStep);

        foreach (var item in src.Rows<ItemRow>().Where(i => i.TargetFurnitureId == sourceId))
        {
            foreach (var s in itemSrc[item.ID])
            {
                // 同名折叠：制造来源文案以物品名开头时不再重复「获得…（…）」包装
                var folded = s.Tag == "制造" && s.Text == $"制造「{item.Name}」";
                AddStep(s.Tag, folded
                    ? $"{s.Text}后放置"
                    : $"获得「{item.Name}」（{s.Text}）后放置");
            }
        }
        return steps;
    }

    private static void AddShopFurnitureSteps(int furnitureId, ITableSource src, System.Action<string, string> addStep)
    {
        var mapNames = new Dictionary<int, string>();
        foreach (var m in src.Rows<MapPointRow>())
            if (!string.IsNullOrEmpty(m.Name)) mapNames[m.ID] = m.Name.Replace("\u200b", "");

        var shopMaps = new Dictionary<int, List<string>>();
        foreach (var gf in src.Rows<GuidanceFurnitureRow>())
        {
            if (gf.BuildShopId <= 0 || !mapNames.TryGetValue(gf.MapPointId, out var mn)) continue;
            if (!shopMaps.TryGetValue(gf.BuildShopId, out var list)) shopMaps[gf.BuildShopId] = list = new List<string>();
            if (!list.Contains(mn)) list.Add(mn);
        }

        var groups = new Dictionary<int, List<int>>();
        foreach (var g in src.Rows<RandomGroupRow>()) groups[g.ID] = g.ItemIds;

        foreach (var sf in src.Rows<ShopFurnitureRow>())
        {
            if (string.IsNullOrEmpty(sf.Name) || sf.Name.Contains("测试")) continue;
            var hasMaps = shopMaps.TryGetValue(sf.ID, out var maps) && maps.Count > 0;
            var prefix = hasMaps ? $"灾前「{string.Join("、", maps)}」{sf.Name}" : $"家具商店「{sf.Name}」";

            if (sf.ItemIdList.Contains(furnitureId))
                addStep("商店", $"{prefix}购买");

            foreach (var gid in sf.RandomGroupIds)
            {
                if (groups.TryGetValue(gid, out var items) && items.Contains(furnitureId))
                {
                    addStep("商店", $"{prefix}有几率上架");
                    break;
                }
            }
        }
    }

    private static void AddTowerUpgradeSteps(int furnitureId, ITableSource src, ItemSourceIndex itemSrc, System.Action<string, string> addStep)
    {
        var furnNames = new Dictionary<int, string>();
        foreach (var f in src.Rows<FurnitureRow>())
            if (!string.IsNullOrEmpty(f.Name)) furnNames[f.ID] = f.Name;

        foreach (var td in src.Rows<TowerDeviceRow>())
        {
            if (td.UpgradeToId != furnitureId) continue;
            if (!furnNames.TryGetValue(td.ID, out var prevName) || string.IsNullOrEmpty(prevName) || prevName.Contains("测试"))
                continue;
            var mats = td.UpgradeMaterials
                .GroupBy(id => id)
                .Select(g => (name: itemSrc.NameOf(g.Key), count: g.Count()))
                .Where(m => m.name != "" && !m.name.Contains("测试"))
                .Select(m => m.count > 1 ? $"{m.name}×{m.count}" : m.name)
                .ToList();
            var matText = mats.Count > 0 ? $"（材料：{string.Join(" ", mats)}）" : "";
            addStep("升级", $"由「{prevName}」升级获得{matText}");
        }
    }

    private static void AddDlcFurnitureSteps(int furnitureId, ITableSource src, System.Action<string, string> addStep)
    {
        foreach (var d in src.Rows<DlcRow>())
        {
            if (string.IsNullOrEmpty(d.Name) || d.Name.Contains("测试")) continue;
            if (d.FurnitureIds.Contains(furnitureId))
                addStep("DLC", $"拥有 DLC「{d.Name}」领取");
        }
    }
}
