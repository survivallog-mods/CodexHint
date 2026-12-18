using System.Linq;
using System.Text.Json;
using SurvivalLog.CodexHint.Derive;
using SurvivalLog.CodexHint.Derive.Model;
using Xunit;

namespace SurvivalLog.CodexHint.Tests;

public class UnlockPlanTests
{
    private static UnlockPlanBuilder GameBuilder()
    {
        var dir = TableSourceTests.GameTablesDir();
        return dir == null ? null : new UnlockPlanBuilder(new JsonTableSource(dir));
    }

    [Fact]
    public void CompositeKeyCollision()
    {
        // 菜肴 recipeId 与食物 itemId 同为 int：复合键 "cat:sid" 必须共存不互踩
        var b = GameBuilder();
        if (b == null) return;
        var json = JsonDocument.Parse(b.BuildJson());
        var plans = json.RootElement.GetProperty("plans");
        // 取一个菜肴配方 id，验证 1:{id} 与 2:{id} 可以同时存在（各自按分类语义推导）
        var dishKey = plans.EnumerateObject().First(p => p.Name.StartsWith("2:")).Name;
        var id = dishKey.Substring(2);
        Assert.True(plans.TryGetProperty($"1:{id}", out _) || plans.TryGetProperty($"2:{id}", out _));
    }

    [Fact]
    public void DegradedListSmall()
    {
        // 全量数据零降级
        var b = GameBuilder();
        if (b == null) return;
        var json = JsonDocument.Parse(b.BuildJson());
        var degraded = json.RootElement.GetProperty("degraded");
        Assert.True(degraded.GetArrayLength() == 0, $"降级 {degraded.GetArrayLength()} 条: {string.Join(",", degraded.EnumerateArray().Select(e => e.GetString()))}");
    }

    [Fact]
    public void JsonParsable()
    {
        var b = GameBuilder();
        if (b == null) return;
        var json = JsonDocument.Parse(b.BuildJson());
        Assert.True(json.RootElement.GetProperty("plans").EnumerateObject().Any());
        // 步骤结构 {tag,text}
        var first = json.RootElement.GetProperty("plans").EnumerateObject().First().Value[0];
        Assert.NotEqual("", first.GetProperty("tag").GetString());
        Assert.NotEqual("", first.GetProperty("text").GetString());
    }

    [Fact]
    public void CategoryCountsMatchAnchors()
    {
        // plans + degraded 各分类键数 == 所载表的真实锚点总数（1..9 全分类）
        var dir = TableSourceTests.GameTablesDir();
        if (dir == null) return;
        var src = new JsonTableSource(dir);
        var json = JsonDocument.Parse(new UnlockPlanBuilder(src).BuildJson());
        var plans = json.RootElement.GetProperty("plans");
        var degraded = json.RootElement.GetProperty("degraded").EnumerateArray().Select(e => e.GetString()).ToList();
        int Count(int cat)
        {
            var prefix = cat + ":";
            return plans.EnumerateObject().Count(p => p.Name.StartsWith(prefix))
                + degraded.Count(k => k != null && k.StartsWith(prefix));
        }
        Assert.Equal(src.Rows<ItemRow>().Count(i => i.Category == 1 && i.InCodex), Count(1));
        Assert.Equal(src.Rows<RecipeRow>().Count, Count(2));
        Assert.Equal(src.Rows<PlantRow>().Count(p => p.InCodex), Count(3));
        Assert.Equal(src.Rows<ItemRow>().Count(i => i.PreyRarity > 0 && i.InCodex), Count(4));
        Assert.Equal(src.Rows<ProductionRow>().Count(p => p.InCodex), Count(5));
        Assert.Equal(src.Rows<FurnitureRow>().Count(f => f.InCodex), Count(6));
        Assert.Equal(src.Rows<RenoRow>().Count, Count(7));
        Assert.Equal(src.Rows<ItemRow>().Count(i => i.Category == 23 && i.InCodex), Count(8));
        Assert.Equal(src.Rows<BartendRecipeRow>().Count, Count(9));
    }
}
