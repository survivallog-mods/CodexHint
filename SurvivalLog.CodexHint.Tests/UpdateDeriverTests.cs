using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SurvivalLog.CodexHint.Derive;
using SurvivalLog.CodexHint.Derive.Model;
using Xunit;

namespace SurvivalLog.CodexHint.Tests;

public class UpdateDeriverTests : IDisposable
{
    private readonly string _dir;

    public UpdateDeriverTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "codexhint-update-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private void Write(string table, string rowsJson)
        => File.WriteAllText(Path.Combine(_dir, table + ".json"),
            "{\"table\":\"" + table + "\",\"rows\":1,\"columns\":[],\"data\":[" + rowsJson + "]}");

    [Fact]
    public void FeedDeriver_GlobalSettingOverrideDefaultAndFallback()
    {
        Write("Config_Item",
            "{\"ID\":30070,\"ItemName_Local\":\"谷蔬混合饲料\",\"Category\":23,\"InCodex\":true}," +
            "{\"ID\":30071,\"ItemName_Local\":\"肉蔬饲料\",\"Category\":23,\"InCodex\":true}," +
            "{\"ID\":30099,\"ItemName_Local\":\"未知实验饲料\",\"Category\":23,\"InCodex\":true}");
        Write("Config_ItemSubCategory",
            "{\"ID\":1,\"Name_Local\":\"主食\"},{\"ID\":2,\"Name_Local\":\"肉类\"},{\"ID\":5,\"Name_Local\":\"蔬菜\"},{\"ID\":9,\"Name_Local\":\"软饮料\"}");
        Write("Config_GlobalSetting",
            "{\"ID\":\"FeedMill_Recipe_30070\",\"Params3\":\"1;9;1\"}");

        var src = new JsonTableSource(_dir);
        var idx = new ItemSourceIndex(src);

        // GlobalSetting 覆盖（去重保留顺序）
        var s1 = Assert.Single(FeedDeriver.Derive(30070, src, idx));
        Assert.Equal("研磨", s1.Tag);
        Assert.Equal("用饲料研磨机研磨「谷蔬混合饲料」：需主食、软饮料（每类至少 1 份）", s1.Text);

        // DefaultRecipes 回退
        var s2 = Assert.Single(FeedDeriver.Derive(30071, src, idx));
        Assert.Equal("研磨", s2.Tag);
        Assert.Equal("用饲料研磨机研磨「肉蔬饲料」：需肉类、蔬菜（每类至少 1 份）", s2.Text);

        // 未知饲料兜底
        var s3 = Assert.Single(FeedDeriver.Derive(30099, src, idx));
        Assert.Equal("用饲料研磨机研磨「未知实验饲料」", s3.Text);
    }

    [Fact]
    public void BartendDeriver_PartsFinishHintsAndFoodOutput()
    {
        Write("Config_Item",
            "{\"ID\":401,\"ItemName_Local\":\"金酒\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":402,\"ItemName_Local\":\"苹果汁\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":403,\"ItemName_Local\":\"橙汁\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":404,\"ItemName_Local\":\"莫吉托\",\"Category\":1,\"InCodex\":true}");
        Write("Config_BartendIngredient",
            "{\"ID\":10,\"Kind\":1,\"Name_Local\":\"金酒\",\"ItemIds\":[401]}," +
            "{\"ID\":11,\"Kind\":2,\"Name_Local\":\"果汁\",\"ItemIds\":[402,403]}");
        Write("Config_BartendRecipe",
            "{\"ID\":77,\"Name_Local\":\"莫吉托\",\"BaseId\":10,\"PartIds\":[10,11],\"PartCounts\":[1,2],\"Finish\":2,\"ProductIds\":[404]}");

        var src = new JsonTableSource(_dir);
        var idx = new ItemSourceIndex(src);

        var steps = BartendDeriver.Derive(77, src, idx);
        Assert.Equal(2, steps.Count);
        Assert.Equal("调酒", steps[0].Tag);
        Assert.Equal("在调酒台调制「莫吉托」：金酒 1份 + 果汁 2份（冰摇）", steps[0].Text);
        Assert.Equal("可用原料：果汁：苹果汁、橙汁", steps[1].Text);

        // ProductIds 反查进入食物来源
        Assert.Contains(idx[404], s => s.Tag == "调酒" && s.Text == "在调酒台调制「莫吉托」产出");
    }

    [Fact]
    public void ItemSources_BrewCutHusbandryLogisticsFurnitureActionsAndDlc()
    {
        Write("Config_Item",
            "{\"ID\":101,\"ItemName_Local\":\"麦芽\",\"Category\":1,\"InCodex\":false}," +
            "{\"ID\":102,\"ItemName_Local\":\"酵母\",\"Category\":1,\"InCodex\":false}," +
            "{\"ID\":103,\"ItemName_Local\":\"啤酒\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":104,\"ItemName_Local\":\"苹果酒\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":201,\"ItemName_Local\":\"整块牛排\",\"Category\":1,\"InCodex\":false,\"CutProductId\":202}," +
            "{\"ID\":202,\"ItemName_Local\":\"切块牛排\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":301,\"ItemName_Local\":\"母鸡\",\"Category\":0,\"InCodex\":false}," +
            "{\"ID\":302,\"ItemName_Local\":\"鸡蛋\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":303,\"ItemName_Local\":\"雏鸡\",\"Category\":0,\"InCodex\":false}," +
            "{\"ID\":304,\"ItemName_Local\":\"鸡肉\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":401,\"ItemName_Local\":\"军用口粮\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":2913,\"ItemName_Local\":\"一杯热水\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":501,\"ItemName_Local\":\"限定蛋糕\",\"Category\":1,\"InCodex\":true}");
        Write("Config_BrewRecipe",
            "{\"ID\":1,\"ProductItemId\":103,\"GroupA\":[101],\"GroupB\":[102],\"RequireBoth\":true}," +
            "{\"ID\":2,\"ProductItemId\":104,\"GroupA\":[101],\"GroupB\":[],\"RequireBoth\":false}");
        Write("Config_Husbandry",
            "{\"ID\":1,\"Note\":\"鸡\",\"ItemIds\":[301],\"EggItemId\":302,\"BabyItemId\":303,\"CorpseIds\":[304]}");
        Write("Config_LogisticsShop",
            "{\"ID\":1,\"GroupName_Local\":\"应急补给\",\"ItemId\":401}");
        Write("Config_Furniture",
            "{\"ID\":900,\"Name_Local\":\"热水壶\",\"InCodex\":false,\"FurnitureFunc\":[10]}");
        Write("Config_FurnitureFunc",
            "{\"ID\":10,\"BtnName_Local\":\"烧水\",\"ActionIds\":[20]}");
        Write("Config_Action",
            "{\"ID\":20,\"EffectConfigID\":30}");
        Write("Config_Effect",
            "{\"ID\":30,\"ItemGetEnd\":[40]}");
        Write("Config_Package",
            "{\"ID\":40,\"PackageName_Local\":\"\",\"ItemIdList\":[2913],\"RandomID\":[]}");
        Write("Config_Dlc",
            "{\"ID\":1,\"Name_Local\":\"周年庆典\",\"ItemIds\":[501]}");

        var idx = new ItemSourceIndex(new JsonTableSource(_dir));
        Assert.Contains(idx[103], s => s.Tag == "酿酒" && s.Text == "在酿酒桶放入「麦芽」与「酵母」酿造");
        Assert.Contains(idx[104], s => s.Tag == "酿酒" && s.Text == "在酿酒桶放入「麦芽」酿造");
        Assert.Contains(idx[202], s => s.Tag == "切分" && s.Text == "切开「整块牛排」获得");
        Assert.Contains(idx[302], s => s.Tag == "养殖" && s.Text == "养殖「母鸡」产蛋获得");
        Assert.Contains(idx[303], s => s.Tag == "养殖" && s.Text == "养殖「母鸡」繁殖获得");
        Assert.Contains(idx[304], s => s.Tag == "养殖" && s.Text == "养殖「母鸡」获得");
        Assert.Contains(idx[401], s => s.Tag == "兑换" && s.Text == "在后勤电台「应急补给」兑换");
        Assert.Contains(idx[2913], s => s.Tag == "交互" && s.Text == "在「热水壶」执行「烧水」获得");
        Assert.Contains(idx[501], s => s.Tag == "DLC" && s.Text == "拥有 DLC「周年庆典」领取");
    }

    [Fact]
    public void FurnitureAndRenovation_ShopTowerAndDlc()
    {
        Write("Config_Item",
            "{\"ID\":601,\"ItemName_Local\":\"零件\",\"Category\":0,\"InCodex\":false}");
        Write("Config_MapPoint",
            "{\"ID\":5,\"Name_Local\":\"装修公司\",\"PositionName\":\"RenoStart\"}");
        Write("Config_GuidanceFurniture",
            "{\"FurnitureId\":0,\"MapPointID\":5,\"ShopID\":0,\"BuildShopID\":1,\"PackageID\":0}");
        Write("Config_ShopFurniture",
            "{\"ID\":1,\"ShopName_Local\":\"经典家具综合\",\"ItemIdList\":[1001],\"RandomID\":[80]}");
        Write("Config_RandomGroup",
            "{\"ID\":80,\"IdList\":[1002]}");
        Write("Config_Furniture",
            "{\"ID\":1001,\"Name_Local\":\"木栅栏\",\"InCodex\":true,\"ShopPage\":0}," +
            "{\"ID\":1002,\"Name_Local\":\"强化铁栅栏\",\"InCodex\":true,\"ShopPage\":0}");
        Write("Config_TowerDevice",
            "{\"ID\":1001,\"UpgradeToId\":1002,\"UpgradeMaterials\":[601,601]}");
        Write("Config_RenovationStyle",
            "{\"ID\":88,\"SourceText_Local\":\"\",\"ItemId\":0}");
        Write("Config_Dlc",
            "{\"ID\":2,\"Name_Local\":\"温馨家园\",\"FurnitureIds\":[1002],\"RenovationStyleIds\":[88],\"ItemIds\":[]}");

        var src = new JsonTableSource(_dir);
        var idx = new ItemSourceIndex(src);

        var f1 = FurnitureDeriver.Derive(1001, src, idx);
        Assert.Contains(f1, s => s.Tag == "商店" && s.Text == "灾前「装修公司」经典家具综合购买");

        var f2 = FurnitureDeriver.Derive(1002, src, idx);
        Assert.Contains(f2, s => s.Tag == "商店" && s.Text == "灾前「装修公司」经典家具综合有几率上架");
        Assert.Contains(f2, s => s.Tag == "升级" && s.Text == "由「木栅栏」升级获得（材料：零件×2）");
        Assert.Contains(f2, s => s.Tag == "DLC" && s.Text == "拥有 DLC「温馨家园」领取");

        var r1 = RenovationDeriver.Derive(88, src, idx);
        Assert.Contains(r1, s => s.Tag == "DLC" && s.Text == "拥有 DLC「温馨家园」领取");
    }

    [Fact]
    public void UnlockPlanBuilder_IncludesCat8AndCat9AndOrdersTags()
    {
        Write("Config_Item",
            "{\"ID\":30070,\"ItemName_Local\":\"标准饲料\",\"Category\":23,\"InCodex\":true}");
        Write("Config_BartendRecipe",
            "{\"ID\":5,\"Name_Local\":\"长岛冰茶\",\"BaseId\":0,\"PartIds\":[],\"PartCounts\":[],\"Finish\":0,\"ProductIds\":[]}");

        var src = new JsonTableSource(_dir);
        var json = JsonDocument.Parse(new UnlockPlanBuilder(src).BuildJson());
        var plans = json.RootElement.GetProperty("plans");
        Assert.True(plans.TryGetProperty("8:30070", out _));
        Assert.True(plans.TryGetProperty("9:5", out _));

        var ordered = UnlockPlanBuilder.CapSteps(new[]
        {
            new UnlockStep("拾取", "a"),
            new UnlockStep("养殖", "b"),
            new UnlockStep("调酒", "c"),
            new UnlockStep("DLC", "d"),
        });
        Assert.Equal(new[] { "调酒", "DLC", "养殖", "拾取" }, ordered.Select(s => s.Tag).ToArray());
    }

    [Fact]
    public void PlantPestPetRotAndCompostSources()
    {
        Write("Config_Item",
            "{\"ID\":2918,\"ItemName_Local\":\"蜗牛\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":2919,\"ItemName_Local\":\"甲虫\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":2920,\"ItemName_Local\":\"猫粮零食\",\"Category\":1,\"InCodex\":false}," +
            "{\"ID\":2921,\"ItemName_Local\":\"金龟子\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":2922,\"ItemName_Local\":\"水果A\",\"Category\":1,\"InCodex\":false,\"It_Rot_Product_Id\":[2925]}," +
            "{\"ID\":2923,\"ItemName_Local\":\"蔬菜B\",\"Category\":1,\"InCodex\":false,\"It_Rot_Product_Id\":[2925]}," +
            "{\"ID\":2924,\"ItemName_Local\":\"未知肥料\",\"Category\":0,\"InCodex\":false}," +
            "{\"ID\":2925,\"ItemName_Local\":\"腐坏食团\",\"Category\":1,\"InCodex\":true}");
        Write("Config_GlobalSetting",
            "{\"ID\":\"PlantPest_BugDropItem\",\"Params1\":2919,\"Params3\":\"\"}," +
            "{\"ID\":\"CatEpisode_LootGroup\",\"Params1\":7033,\"Params3\":\"\"}," +
            "{\"ID\":\"Compost_TierProducts\",\"Params1\":0,\"Params3\":\"2924;2925\"}");
        Write("Config_RandomGroup",
            "{\"ID\":7031,\"IdList\":[2918]}," +
            "{\"ID\":7033,\"IdList\":[2921]}," +
            "{\"ID\":7034,\"IdList\":[2918]}");
        Write("Config_Pet",
            "{\"ID\":1,\"Name_Local\":\"橘猫\",\"Species\":1,\"ExploreDigRareGroup\":7034}");
        Write("Config_PetFood",
            "{\"ID\":1,\"Species\":1,\"ItemIds\":[2920],\"OutputItemId\":2921}");

        var idx = new ItemSourceIndex(new JsonTableSource(_dir));
        Assert.Contains(idx[2919], s => s.Tag == "种植" && s.Text == "给盆栽除虫时概率获得");
        Assert.Contains(idx[2918], s => s.Tag == "宠物" && s.Text == "宠物外出溜达有几率带回");
        Assert.Contains(idx[2918], s => s.Tag == "宠物" && s.Text == "带「橘猫」野外探险挖地有几率获得");
        Assert.Contains(idx[2921], s => s.Tag == "宠物" && s.Text == "宠物事件或外出有几率带回");
        Assert.Contains(idx[2921], s => s.Tag == "宠物" && s.Text == "给「橘猫」喂食「猫粮零食」后产出");
        Assert.Single(idx[2925].Where(s => s.Tag == "转化"));
        Assert.Contains(idx[2925], s => s.Tag == "转化" && s.Text == "将「水果A、蔬菜B」放置腐坏获得");
        Assert.Contains(idx[2925], s => s.Tag == "堆肥" && s.Text == "在堆肥箱堆肥获得");
    }

    [Fact]
    public void MapAnchorsRiotFurnitureLootAndRotOverride()
    {
        Write("Config_Item",
            "{\"ID\":2918,\"ItemName_Local\":\"活蚯蚓\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":3101,\"ItemName_Local\":\"野果\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":3102,\"ItemName_Local\":\"罐头\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":3103,\"ItemName_Local\":\"货箱物品\",\"Category\":1,\"InCodex\":true}," +
            "{\"ID\":15505,\"ItemName_Local\":\"劣质酒精\",\"Category\":1,\"InCodex\":true}");
        Write("Config_MapPoint",
            "{\"ID\":10,\"IsUnlock\":true,\"Name_Local\":\"河畔公园\",\"PositionName\":\"ParkStart\",\"GroundLootAnchors\":[501],\"PetDigAnchors\":[502],\"RiotChaosLootGroupId\":603}");
        Write("Config_GroundLoot",
            "{\"ID\":501,\"RandomGroupId\":601,\"PositionName\":\"Park_Anchor_1\"}," +
            "{\"ID\":502,\"RandomGroupId\":602,\"PositionName\":\"DogStash_1\"}");
        Write("Config_RandomGroup",
            "{\"ID\":601,\"IdList\":[3101]}," +
            "{\"ID\":602,\"IdList\":[2918]}," +
            "{\"ID\":603,\"IdList\":[3102]}," +
            "{\"ID\":604,\"IdList\":[3103]}");
        Write("Config_Furniture",
            "{\"ID\":66001,\"Name_Local\":\"酿酒桶\",\"InCodex\":true,\"RotProductOverride\":[15505]}," +
            "{\"ID\":882,\"Name_Local\":\"货车\",\"InCodex\":false,\"LootRandomGroupId\":604}");
        Write("Config_GuidanceFurniture",
            "{\"FurnitureId\":882,\"MapPointID\":10,\"ShopID\":0,\"BuildShopID\":0,\"PackageID\":0}");

        var idx = new ItemSourceIndex(new JsonTableSource(_dir));
        Assert.Contains(idx[2918], s => s.Tag == "宠物" && s.Text == "带宠物在灾前河畔公园刨地有几率获得");
        Assert.Contains(idx[3101], s => s.Tag == "拾取" && s.Text == "灾前 河畔公园·地图拾取");
        Assert.Contains(idx[3102], s => s.Tag == "拾取" && s.Text == "灾前 河畔公园·骚乱搜刮获得");
        Assert.Contains(idx[3103], s => s.Tag == "搜刮" && s.Text == "灾前「河畔公园」搜刮容器有几率开出");
        Assert.Contains(idx[15505], s => s.Tag == "转化" && s.Text == "在「酿酒桶」中发酵或腐坏获得");
    }
}
