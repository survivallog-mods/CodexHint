using System.Linq;
using SurvivalLog.CodexHint.Derive;

namespace SurvivalLog.CodexHint.Game;

/// <summary>plan 数据构建入口：表就绪后构建一次全量 JSON，日志输出七分类覆盖数
/// （与离线门槛 525/191/38/23/164/111/24、零降级 对拍）。</summary>
public static class CodexData
{
    private static string _json;
    private static bool _built;

    public static bool IsBuilt => _built;
    public static string PlanJson => _json;

    /// <summary>表未就绪（核心表空/Dict 未加载）返回 false 待下轮重试；
    /// 15 张全非空才 build（防半载状态产出残废 plan——实机#1 教训）。</summary>
    public static bool EnsureBuilt()
    {
        if (_built) return true;
        var src = new GameTableSource();
        var cm = src.Cm();
        if (cm == null) return false;
        if (cm._Config_BartendRecipe_Dict == null || cm._Config_BartendIngredient_Dict == null ||
            cm._Config_BrewRecipe_Dict == null || cm._Config_Husbandry_Dict == null ||
            cm._Config_LogisticsShop_Dict == null || cm._Config_ShopFurniture_Dict == null ||
            cm._Config_TowerDevice_Dict == null || cm._Config_GlobalSetting_Dict == null ||
            cm._Config_Dlc_Dict == null || cm._Config_Pet_Dict == null ||
            cm._Config_PetFood_Dict == null)
            return false;
        if (src.Rows<Derive.Model.ItemRow>().Count < 1000) return false;        // 3899
        if (src.Rows<Derive.Model.ProductionRow>().Count == 0) return false;    // 838
        if (src.Rows<Derive.Model.PlantRow>().Count == 0) return false;         // 42
        if (src.Rows<Derive.Model.TrapRow>().Count == 0) return false;          // 5
        if (src.Rows<Derive.Model.RenoRow>().Count == 0) return false;          // 24
        if (src.Rows<Derive.Model.ShopRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.RandomGroupRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.PackageRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.StrangerStockRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.SceneRatRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.GroundLootRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.EventRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.RewardSetRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.RecipeRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.FurnitureRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.ItemSubCategoryRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.FurnitureFuncRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.ActionRow>().Count == 0) return false;
        if (src.Rows<Derive.Model.EffectRow>().Count == 0) return false;

        _json = new UnlockPlanBuilder(src).BuildJson();
        _built = true;
        LogCoverage(src);
        return true;
    }

    private static void LogCoverage(GameTableSource src)
    {
        var json = System.Text.Json.JsonDocument.Parse(_json).RootElement;
        var plans = json.GetProperty("plans");
        var degradedArr = json.GetProperty("degraded");
        var degraded = degradedArr.GetArrayLength();
        int Count(int cat) => plans.EnumerateObject().Count(p => p.Name.StartsWith(cat + ":"));
        CodexHintPlugin.Log?.LogInfo(
            $"[CodexHint] plan 就绪：食物{Count(1)} 菜肴{Count(2)} 植物{Count(3)} 猎物{Count(4)} " +
            $"制造{Count(5)} 家具{Count(6)} 装修{Count(7)} 饲料{Count(8)} 调酒{Count(9)} 降级{degraded}");
        if (degraded > 0)
        {
            var sample = string.Join(",", degradedArr.EnumerateArray().Take(30).Select(e =>
            {
                var k = e.GetString() ?? "";
                var nm = ResolveEntryName(src, k);
                var diag = DiagnoseDegraded(src, k);
                var head = nm != "" ? $"{k}({nm})" : k;
                return diag != "" ? $"{head}[{diag}]" : head;
            }));
            CodexHintPlugin.Log?.LogWarning($"[CodexHint] 降级条目：{sample}");
        }
    }

    private static string DiagnoseDegraded(GameTableSource src, string key)
    {
        var parts = key.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var sid) || sid <= 0) return "";
        var sidStr = sid.ToString();
        var rgHits = src.Rows<Derive.Model.RandomGroupRow>()
            .Where(g => g.ItemIds.Contains(sid)).Select(g => g.ID).Take(5).ToList();
        var gsHits = src.Rows<Derive.Model.GlobalSettingRow>()
            .Where(gs => gs.Params1 == sid || (!string.IsNullOrEmpty(gs.Params3) && gs.Params3.Contains(sidStr)))
            .Select(gs => gs.ID).Take(5).ToList();
        var tags = new System.Collections.Generic.List<string>();
        if (rgHits.Count > 0) tags.Add("rg=" + string.Join("/", rgHits));
        if (gsHits.Count > 0) tags.Add("gs=" + string.Join("/", gsHits));
        return string.Join(",", tags);
    }

    private static string ResolveEntryName(GameTableSource src, string key)
    {
        var parts = key.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var cat) || !int.TryParse(parts[1], out var sid))
            return "";
        return cat switch
        {
            1 or 4 or 8 => src.Rows<Derive.Model.ItemRow>().FirstOrDefault(x => x.ID == sid)?.Name ?? "",
            2 => src.Rows<Derive.Model.RecipeRow>().FirstOrDefault(x => x.ID == sid)?.Name ?? "",
            3 => src.Rows<Derive.Model.PlantRow>().FirstOrDefault(x => x.ID == sid)?.Name ?? "",
            5 => src.Rows<Derive.Model.ProductionRow>().FirstOrDefault(x => x.ID == sid)?.Name ?? "",
            6 => src.Rows<Derive.Model.FurnitureRow>().FirstOrDefault(x => x.ID == sid)?.Name ?? "",
            9 => src.Rows<Derive.Model.BartendRecipeRow>().FirstOrDefault(x => x.ID == sid)?.Name ?? "",
            _ => "",
        };
    }
}
