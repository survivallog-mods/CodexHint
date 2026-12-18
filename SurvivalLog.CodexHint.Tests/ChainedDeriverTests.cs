using System.Linq;
using SurvivalLog.CodexHint.Derive;
using SurvivalLog.CodexHint.Derive.Model;
using Xunit;

namespace SurvivalLog.CodexHint.Tests;

public class ChainedDeriverTests
{
    private static ITableSource GameSrc()
    {
        var dir = TableSourceTests.GameTablesDir();
        return dir == null ? null : new JsonTableSource(dir);
    }

    [Fact]
    public void FoodCoverageGate()
    {
        // 覆盖率门槛（spec §8a-2）：表内可闭环 100%（含 2913 一杯热水交互产出）
        var src = GameSrc();
        if (src == null) return;
        var idx = new ItemSourceIndex(src);
        var foods = src.Rows<ItemRow>().Where(i => i.Category == 1 && i.InCodex).ToList();
        Assert.NotEmpty(foods);
        var noPlan = foods.Where(i => FoodDeriver.Derive(i.ID, src, idx).Count == 0).ToList();
        Assert.True(noPlan.Count == 0, $"食物缺口: {string.Join(",", noPlan.Select(i => i.ID + i.Name))}");
    }

    [Fact]
    public void FurnitureCoverageGate()
    {
        var src = GameSrc();
        if (src == null) return;
        var idx = new ItemSourceIndex(src);
        var furns = src.Rows<FurnitureRow>().Where(f => f.InCodex).ToList();
        Assert.NotEmpty(furns);
        foreach (var f in furns)
        {
            var steps = FurnitureDeriver.Derive(f.ID, src, idx);
            Assert.True(steps.Count > 0, $"家具 #{f.ID} {f.Name} 无来源");
        }
    }

    [Fact]
    public void PlantFullCoverage()
    {
        var src = GameSrc();
        if (src == null) return;
        var idx = new ItemSourceIndex(src);
        var plants = src.Rows<PlantRow>().Where(p => p.InCodex).ToList();
        Assert.NotEmpty(plants);
        foreach (var p in plants)
        {
            var steps = PlantDeriver.Derive(p.ID, src, idx);
            Assert.True(steps.Count > 0, $"植物 #{p.ID} {p.Name} 无来源");
        }
    }

    [Fact]
    public void FoodBingganHasEatPrefix()
    {
        var src = GameSrc();
        if (src == null) return;
        var idx = new ItemSourceIndex(src);
        var binggan = src.Rows<ItemRow>().First(i => i.Category == 1 && i.InCodex && i.Name.Contains("饼干"));
        var steps = FoodDeriver.Derive(binggan.ID, src, idx);
        Assert.NotEmpty(steps);
        Assert.All(steps, s => Assert.False(s.Text.StartsWith("食用解锁"), "前缀已废: " + s.Text));
    }

    [Fact]
    public void FurniturePlacedFromItem()
    {
        // 纪念杯：获得放置物品（TargetFurnitureID 反查）→ 事件奖励层闭环
        var src = GameSrc();
        if (src == null) return;
        var idx = new ItemSourceIndex(src);
        var steps = FurnitureDeriver.Derive(9300, src, idx);
        Assert.NotEmpty(steps);
        Assert.Contains(steps, s => s.Text.Contains("放置") || s.Text.Contains("事件"));
    }

    [Fact]
    public void PlantSeedChain()
    {
        var src = GameSrc();
        if (src == null) return;
        var idx = new ItemSourceIndex(src);
        var any = src.Rows<PlantRow>().First(p => p.InCodex && idx[SeedOf(src, p.ID)].Count > 0);
        var steps = PlantDeriver.Derive(any.ID, src, idx);
        Assert.Contains(steps, s => s.Text.Contains("种子"));
    }

    private static int SeedOf(ITableSource src, int plantId)
        => src.Rows<ItemRow>().FirstOrDefault(i => i.Plant == plantId)?.ID ?? 0;
}
