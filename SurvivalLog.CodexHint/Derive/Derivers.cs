using System.Collections.Generic;
using System.Linq;
using SurvivalLog.CodexHint.Derive.Model;

namespace SurvivalLog.CodexHint.Derive;

/// <summary>菜肴：sourceId=配方 ID（IsInCodex case2 汇编实证），配方即方案。
/// SpecificItems 非空=固定食材；否则按食材标签随机组合。</summary>
public static class DishDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var r = src.Rows<RecipeRow>().FirstOrDefault(x => x.ID == sourceId);
        if (r == null || string.IsNullOrEmpty(r.Name)) return Empty;
        var steps = new List<UnlockStep>
        {
            new("烹饪", $"烹饪「{r.Name}」（需烹饪等级 {r.MinLevel}）"),
        };
        if (r.SpecificItems.Count > 0)
        {
            var names = r.SpecificItems.Select(id => itemSrc.NameOf(id)).Where(n => n != "" && !n.Contains("测试")).ToList();
            if (names.Count > 0) steps.Add(new("烹饪", $"固定食材：{string.Join("、", names)}"));
        }
        else
        {
            steps.Add(new("烹饪", "食材按标签随机搭配（满足标签的食材皆可）"));
        }
        return steps;
    }

    internal static readonly IReadOnlyList<UnlockStep> Empty = new UnlockStep[0];
}

/// <summary>制造：sourceId=配方 ID（ProductionList.InCodex），材料×数量 + 等级门槛。</summary>
public static class CraftDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var p = src.Rows<ProductionRow>().FirstOrDefault(x => x.ID == sourceId);
        if (p == null || string.IsNullOrEmpty(p.Name)) return DishDeriver.Empty;
        var mats = p.MaterialList
            .GroupBy(id => id)
            .Select(g => (name: itemSrc.NameOf(g.Key), count: g.Count()))
            .Where(m => m.name != "")
            .Select(m => m.count > 1 ? $"{m.name}×{m.count}" : m.name)
            .ToList();
        var matText = mats.Count > 0 ? $"：{string.Join(" ", mats)}" : "";
        var lvText = p.CraftLevel > 0 ? $"（需制造等级 {p.CraftLevel}）" : "";
        return new[] { new UnlockStep("制造", $"制造「{p.Name}」{matText}{lvText}") };
    }
}

/// <summary>装修：sourceId=styleId。物品来源链（获得装修道具后使用）+ 官方 SourceText 补充。</summary>
public static class RenovationDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var r = src.Rows<RenoRow>().FirstOrDefault(x => x.ID == sourceId);
        if (r == null) return DishDeriver.Empty;
        var steps = new List<UnlockStep>();
        var itemName = itemSrc.NameOf(r.ItemId);
        if (r.ItemId > 0 && itemName != "")
        {
            foreach (var s in itemSrc[r.ItemId])
            {
                var folded = s.Text == $"制造「{itemName}」";
                steps.Add(new UnlockStep(s.Tag, folded
                    ? $"{s.Text}后使用"
                    : $"获得装修道具「{itemName}」（{s.Text}）后使用"));
            }
        }
        if (steps.Count == 0 && !string.IsNullOrEmpty(r.SourceText) && r.SourceText != "可在工作台制造")
            steps.Add(new UnlockStep("直出", r.SourceText));
        foreach (var d in src.Rows<DlcRow>())
        {
            if (string.IsNullOrEmpty(d.Name) || d.Name.Contains("测试")) continue;
            if (!d.RenovationStyleIds.Contains(sourceId)) continue;
            var text = $"拥有 DLC「{d.Name}」领取";
            if (!steps.Exists(s => s.Tag == "DLC" && s.Text == text))
                steps.Add(new UnlockStep("DLC", text));
        }
        return steps;
    }
}

/// <summary>猎物：sourceId=猎物 item。陷阱可捕（Config_Trap.PreyIds）+ 地图随机遭遇（SceneRat）。
/// 诱饵表（2235 行×全猎物）信息冗余，不展开。</summary>
public static class PreyDeriver
{
    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var steps = new List<UnlockStep>();
        foreach (var t in src.Rows<TrapRow>())
        {
            if (string.IsNullOrEmpty(t.Name) || !t.PreyIds.Contains(sourceId)) continue;
            steps.Add(new("陷阱", $"放置陷阱「{t.Name}」可捕获"));
        }
        foreach (var rat in src.Rows<SceneRatRow>())
        {
            if (rat.PreyItemId == sourceId && !string.IsNullOrEmpty(rat.Name))
                steps.Add(new("遭遇", $"地图随机遇到「{rat.Name}」"));
        }
        return steps;
    }
}

/// <summary>饲料（分类 8）：sourceId=itemId（Item.Category==23 && InCodex）。
/// 优先读 Config_GlobalSetting["FeedMill_Recipe_<id>"].Params3，回退 FeedMillConfig.DefaultRecipes。</summary>
public static class FeedDeriver
{
    private static readonly Dictionary<int, int[]> DefaultRecipes = new()
    {
        { 30070, new[] { 1, 5 } },
        { 30071, new[] { 2, 5 } },
        { 30072, new[] { 1, 6 } },
        { 30073, new[] { 5 } },
        { 30074, new[] { 5, 6 } },
        { 30075, new[] { 5, 3 } },
        { 30076, new[] { 5, 11 } },
        { 30077, new[] { 1, 2 } },
    };

    private static readonly Dictionary<int, string> DefaultSubCategories = new()
    {
        { 1, "主食" }, { 2, "肉类" }, { 3, "蛋奶" }, { 4, "鱼" },
        { 5, "蔬菜" }, { 6, "水果" }, { 7, "零食" }, { 8, "调味品" },
        { 9, "软饮料" }, { 10, "酒" }, { 11, "菌菇" },
    };

    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var name = itemSrc.NameOf(sourceId);
        if (string.IsNullOrEmpty(name)) return DishDeriver.Empty;

        var subIds = ReadRecipe(sourceId, src);
        var subNames = BuildSubCategoryMap(src);
        var labels = subIds
            .Select(id => subNames.TryGetValue(id, out var n) && !string.IsNullOrEmpty(n) ? n : "")
            .Where(n => n != "")
            .ToList();

        var text = labels.Count > 0
            ? $"用饲料研磨机研磨「{name}」：需{string.Join("、", labels)}（每类至少 1 份）"
            : $"用饲料研磨机研磨「{name}」";
        return new[] { new UnlockStep("研磨", text) };
    }

    private static List<int> ReadRecipe(int itemId, ITableSource src)
    {
        var key = "FeedMill_Recipe_" + itemId;
        var gs = src.Rows<GlobalSettingRow>().FirstOrDefault(x => x.ID == key);
        if (gs != null && !string.IsNullOrEmpty(gs.Params3))
        {
            var list = new List<int>();
            foreach (var part in gs.Params3.Split(';'))
            {
                if (int.TryParse(part.Trim(), out var subId) && subId > 0 && !list.Contains(subId))
                    list.Add(subId);
            }
            if (list.Count > 0) return list;
        }
        return DefaultRecipes.TryGetValue(itemId, out var def) ? def.ToList() : new List<int>();
    }

    private static Dictionary<int, string> BuildSubCategoryMap(ITableSource src)
    {
        var map = new Dictionary<int, string>(DefaultSubCategories);
        foreach (var row in src.Rows<ItemSubCategoryRow>())
            if (row.ID > 0 && !string.IsNullOrEmpty(row.Name)) map[row.ID] = row.Name;
        return map;
    }
}

/// <summary>调酒（分类 9）：sourceId=BartendRecipe.ID。配料份数 + 收尾方式 + 可选原料提示。</summary>
public static class BartendDeriver
{
    private static readonly string[] FinishLabels = { "直饮", "加冰", "冰摇", "温热" };

    public static IReadOnlyList<UnlockStep> Derive(int sourceId, ITableSource src, ItemSourceIndex itemSrc)
    {
        var r = src.Rows<BartendRecipeRow>().FirstOrDefault(x => x.ID == sourceId);
        if (r == null || string.IsNullOrEmpty(r.Name) || r.Name.Contains("测试")) return DishDeriver.Empty;

        var ings = new Dictionary<int, BartendIngredientRow>();
        foreach (var ing in src.Rows<BartendIngredientRow>()) ings[ing.ID] = ing;

        var parts = new List<string>();
        var hints = new List<string>();
        var seenHintIng = new HashSet<int>();

        for (var i = 0; i < r.PartIds.Count; i++)
        {
            var pid = r.PartIds[i];
            if (!ings.TryGetValue(pid, out var ing) || string.IsNullOrEmpty(ing.Name) || ing.Name.Contains("测试"))
                continue;
            var cnt = i < r.PartCounts.Count && r.PartCounts[i] > 0 ? r.PartCounts[i] : 1;
            parts.Add($"{ing.Name} {cnt}份");

            if (!seenHintIng.Add(pid)) continue;
            var itemNames = new List<string>();
            foreach (var itemId in ing.ItemIds)
            {
                var nm = itemSrc.NameOf(itemId);
                if (nm == "" || nm.Contains("测试") || nm == ing.Name || itemNames.Contains(nm)) continue;
                itemNames.Add(nm);
            }
            if (itemNames.Count > 0)
            {
                var shown = itemNames.Count <= 3
                    ? string.Join("、", itemNames)
                    : string.Join("、", itemNames.Take(3)) + "等";
                hints.Add($"{ing.Name}：{shown}");
            }
        }

        var finishText = r.Finish >= 0 && r.Finish < FinishLabels.Length ? FinishLabels[r.Finish] : "调制";
        var mainText = parts.Count > 0
            ? $"在调酒台调制「{r.Name}」：{string.Join(" + ", parts)}（{finishText}）"
            : $"在调酒台调制「{r.Name}」（{finishText}）";

        var steps = new List<UnlockStep> { new("调酒", mainText) };
        if (hints.Count > 0)
            steps.Add(new("调酒", $"可用原料：{string.Join("；", hints)}"));
        return steps;
    }
}
