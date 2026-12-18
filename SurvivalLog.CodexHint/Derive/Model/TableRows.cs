using System.Collections.Generic;

namespace SurvivalLog.CodexHint.Derive.Model;

/// <summary>推导层表模型（POCO）：字段为 gamekb 镜像 JSON 列（去 _k__BackingField 后缀）
/// 经 JsonTableSource/GameTableSource 映射后的统一形态。列名映射见两处 Source 的映射表。
/// 仓库风格用 class（无 record 先例；本地 SDK 对 record 合成成员报 CS0656）。</summary>

// Config_Item：条目名/分类/图鉴标记/猎物稀有度/所属植物/放置目标家具（放置类物品→家具链）/切分产物/腐坏转化产物
public sealed class ItemRow
{
    public ItemRow(int id, string name, int category, bool inCodex, int preyRarity, int plant, int targetFurnitureId, int cutProductId = 0, List<int> rotProductIds = null)
    { ID = id; Name = name; Category = category; InCodex = inCodex; PreyRarity = preyRarity; Plant = plant; TargetFurnitureId = targetFurnitureId; CutProductId = cutProductId; RotProductIds = rotProductIds ?? new List<int>(); }
    public int ID { get; }
    public string Name { get; }
    public int Category { get; }
    public bool InCodex { get; }
    public int PreyRarity { get; }
    public int Plant { get; }
    public int TargetFurnitureId { get; }
    public int CutProductId { get; }
    public List<int> RotProductIds { get; }
}

// Config_CookingRecipe：菜肴配方（图鉴菜肴条目 sourceId 即其 ID）
public sealed class RecipeRow
{
    public RecipeRow(int id, string name, List<int> specificItems,
        int perfectItemID, int goodItemID, int normalItemID, int failItemID, int minLevel, int craftLevel)
    { ID = id; Name = name; SpecificItems = specificItems; PerfectItemID = perfectItemID; GoodItemID = goodItemID; NormalItemID = normalItemID; FailItemID = failItemID; MinLevel = minLevel; CraftLevel = craftLevel; }
    public int ID { get; }
    public string Name { get; }
    public List<int> SpecificItems { get; }
    public int PerfectItemID { get; }
    public int GoodItemID { get; }
    public int NormalItemID { get; }
    public int FailItemID { get; }
    public int MinLevel { get; }
    public int CraftLevel { get; }
}

// Config_ProductionList：制造配方（MaterialList 重复元素=数量；三个产出字段均为列表）
public sealed class ProductionRow
{
    public ProductionRow(int id, string name, List<int> materialList, List<int> productID,
        List<int> perfectItemId, List<int> failedID, int craftLevel, bool inCodex)
    { ID = id; Name = name; MaterialList = materialList; ProductID = productID; PerfectItemId = perfectItemId; FailedID = failedID; CraftLevel = craftLevel; InCodex = inCodex; }
    public int ID { get; }
    public string Name { get; }
    public List<int> MaterialList { get; }
    public List<int> ProductID { get; }
    public List<int> PerfectItemId { get; }
    public List<int> FailedID { get; }
    public int CraftLevel { get; }
    public bool InCodex { get; }
}

// Config_Shop
public sealed class ShopRow
{
    public ShopRow(int id, string name, List<int> fixedItemIds, List<int> randomGroupIds)
    { ID = id; Name = name; FixedItemIds = fixedItemIds; RandomGroupIds = randomGroupIds; }
    public int ID { get; }
    public string Name { get; }
    public List<int> FixedItemIds { get; }
    public List<int> RandomGroupIds { get; }
}

// Config_StrangerStock（ID=交易人编号，对应 SMSSender.ContactId）
public sealed class StrangerStockRow
{
    public StrangerStockRow(int id, List<int> itemIdList) { ID = id; ItemIdList = itemIdList; }
    public int ID { get; }
    public List<int> ItemIdList { get; }
}

// Config_SMS：短信（ShelfShopId=私人货架 901-908 挂在联系人交易短信上）
public sealed class SMSRow
{
    public SMSRow(int contactId, int shelfShopId) { ContactId = contactId; ShelfShopId = shelfShopId; }
    public int ContactId { get; }
    public int ShelfShopId { get; }
}

// Config_SMSSender：交易人编号 → 展示名（ContactType=1 的 NPC 即交易点）
public sealed class SMSSenderRow
{
    public SMSSenderRow(int contactId, string name) { ContactId = contactId; Name = name; }
    public int ContactId { get; }
    public string Name { get; }
}

// Config_RandomGroup（物品列 = IdList）
public sealed class RandomGroupRow
{
    public RandomGroupRow(int id, List<int> itemIds) { ID = id; ItemIds = itemIds; }
    public int ID { get; }
    public List<int> ItemIds { get; }
}

// Config_GroundLoot
public sealed class GroundLootRow
{
    public GroundLootRow(int randomGroupId, string positionName, int id = 0) { RandomGroupId = randomGroupId; PositionName = positionName; ID = id; }
    public int ID { get; }
    public int RandomGroupId { get; }
    public string PositionName { get; }
}

// Config_Package
public sealed class PackageRow
{
    public PackageRow(int id, string name, List<int> fixedItemIds, List<int> randomGroupIds)
    { ID = id; Name = name; FixedItemIds = fixedItemIds; RandomGroupIds = randomGroupIds; }
    public int ID { get; }
    public string Name { get; }
    public List<int> FixedItemIds { get; }
    public List<int> RandomGroupIds { get; }
}

// Config_Plant：四类收获物均为列表
public sealed class PlantRow
{
    public PlantRow(int id, string name, bool inCodex,
        List<int> gain, List<int> perfectGain, List<int> gainSeed, List<int> witheredGain)
    { ID = id; Name = name; InCodex = inCodex; Gain = gain; PerfectGain = perfectGain; GainSeed = gainSeed; WitheredGain = witheredGain; }
    public int ID { get; }
    public string Name { get; }
    public bool InCodex { get; }
    public List<int> Gain { get; }
    public List<int> PerfectGain { get; }
    public List<int> GainSeed { get; }
    public List<int> WitheredGain { get; }
}

// Config_Trap（名称列 = Name_Local；可捕猎物 = Prey_Id 列表）
public sealed class TrapRow
{
    public TrapRow(int id, string name, List<int> preyIds) { ID = id; Name = name; PreyIds = preyIds; }
    public int ID { get; }
    public string Name { get; }
    public List<int> PreyIds { get; }
}

// Config_SceneRat
public sealed class SceneRatRow
{
    public SceneRatRow(string name, int preyItemId) { Name = name; PreyItemId = preyItemId; }
    public string Name { get; }
    public int PreyItemId { get; }
}

// Config_Furniture
public sealed class FurnitureRow
{
    public FurnitureRow(int id, string name, bool inCodex, int shopPage, List<int> furnitureFuncs = null,
        List<int> rotProductOverride = null, List<int> lootRandomGroupIds = null)
    {
        ID = id; Name = name; InCodex = inCodex; ShopPage = shopPage;
        FurnitureFuncs = furnitureFuncs ?? new List<int>();
        RotProductOverride = rotProductOverride ?? new List<int>();
        LootRandomGroupIds = lootRandomGroupIds ?? new List<int>();
    }
    public int ID { get; }
    public string Name { get; }
    public bool InCodex { get; }
    public int ShopPage { get; }
    public List<int> FurnitureFuncs { get; }
    public List<int> RotProductOverride { get; }
    public List<int> LootRandomGroupIds { get; }
}

// Config_RenovationStyle（SourceText 取 SourceText_Local，空则回退 SourceText；ItemId=装修道具）
public sealed class RenoRow
{
    public RenoRow(int id, string sourceText, int itemId) { ID = id; SourceText = sourceText; ItemId = itemId; }
    public int ID { get; }
    public string SourceText { get; }
    public int ItemId { get; }
}

// Config_MapPoint：场景点位 → 中文地图名（拾取点位名翻译；ID 供货架/容器定位 join）
public sealed class MapPointRow
{
    public MapPointRow(int id, string positionName, string name, bool isUnlock,
        List<int> groundLootAnchors = null, List<int> petDigAnchors = null, int riotChaosLootGroupId = 0)
    {
        ID = id; PositionName = positionName; Name = name; IsUnlock = isUnlock;
        GroundLootAnchors = groundLootAnchors ?? new List<int>();
        PetDigAnchors = petDigAnchors ?? new List<int>();
        RiotChaosLootGroupId = riotChaosLootGroupId;
    }
    public int ID { get; }
    public string PositionName { get; }
    public string Name { get; }
    public bool IsUnlock { get; } // True=初始可去（灾前）；False=后续解锁（灾后探索）
    public List<int> GroundLootAnchors { get; }
    public List<int> PetDigAnchors { get; }
    public int RiotChaosLootGroupId { get; }
}

// Config_GuidanceFurniture：地图预置家具（ShopID/BuildShopID=灾前货架定位；PackageID=可搜容器）
public sealed class GuidanceFurnitureRow
{
    public GuidanceFurnitureRow(int furnitureId, int mapPointId, int shopId, int buildShopId, int packageId)
    { FurnitureId = furnitureId; MapPointId = mapPointId; ShopId = shopId; BuildShopId = buildShopId; PackageId = packageId; }
    public int FurnitureId { get; }
    public int MapPointId { get; }
    public int ShopId { get; }
    public int BuildShopId { get; }
    public int PackageId { get; }
}

// Config_GuidanceNpc：地图预置 NPC（摆摊者，ShopID 定位购物中心货架/种子商店等）
public sealed class GuidanceNpcRow
{
    public GuidanceNpcRow(int mapPointId, int shopId) { MapPointId = mapPointId; ShopId = shopId; }
    public int MapPointId { get; }
    public int ShopId { get; }
}

// Config_AidCommission：援助委托奖励物品（图级池包裹等）
public sealed class AidCommissionRow
{
    public AidCommissionRow(List<int> rewardItemIds) { RewardItemIds = rewardItemIds; }
    public List<int> RewardItemIds { get; }
}

// Config_Event：事件名 + 三个奖励集引用（奖励集 → 物品/家具/随机组）
public sealed class EventRow
{
    public EventRow(int id, string name, int startRewardSetId, int rewardSetId, int expiredRewardSetId)
    { ID = id; Name = name; StartRewardSetId = startRewardSetId; RewardSetId = rewardSetId; ExpiredRewardSetId = expiredRewardSetId; }
    public int ID { get; }
    public string Name { get; }
    public int StartRewardSetId { get; }
    public int RewardSetId { get; }
    public int ExpiredRewardSetId { get; }
}

// Config_RewardSet：物品奖励三通道（ItemChange/ItemPackage/RandomGroupId 标量）
public sealed class RewardSetRow
{
    public RewardSetRow(int id, List<int> itemChange, List<int> itemPackage, int randomGroupId)
    { ID = id; ItemChange = itemChange; ItemPackage = itemPackage; RandomGroupId = randomGroupId; }
    public int ID { get; }
    public List<int> ItemChange { get; }
    public List<int> ItemPackage { get; }
    public int RandomGroupId { get; }
}

// Config_GlobalSetting：全局设置（含 FeedMill_Recipe_<id> / PlantPest_BugDropItem / Compost_TierProducts 等）
public sealed class GlobalSettingRow
{
    public GlobalSettingRow(string id, string params3, int params1 = 0) { ID = id; Params3 = params3; Params1 = params1; }
    public string ID { get; }
    public string Params3 { get; }
    public int Params1 { get; }
}

// Config_ItemSubCategory：物品子分类中文名
public sealed class ItemSubCategoryRow
{
    public ItemSubCategoryRow(int id, string name) { ID = id; Name = name; }
    public int ID { get; }
    public string Name { get; }
}

// Config_BartendRecipe：调酒配方（图鉴分类 9 条目 sourceId 即其 ID）
public sealed class BartendRecipeRow
{
    public BartendRecipeRow(int id, string name, int baseId, List<int> partIds, List<int> partCounts, int finish, List<int> productIds, string desc)
    { ID = id; Name = name; BaseId = baseId; PartIds = partIds; PartCounts = partCounts; Finish = finish; ProductIds = productIds; Desc = desc; }
    public int ID { get; }
    public string Name { get; }
    public int BaseId { get; }
    public List<int> PartIds { get; }
    public List<int> PartCounts { get; }
    public int Finish { get; }
    public List<int> ProductIds { get; }
    public string Desc { get; }
}

// Config_BartendIngredient：调酒原料分组
public sealed class BartendIngredientRow
{
    public BartendIngredientRow(int id, int kind, string name, List<int> itemIds)
    { ID = id; Kind = kind; Name = name; ItemIds = itemIds; }
    public int ID { get; }
    public int Kind { get; }
    public string Name { get; }
    public List<int> ItemIds { get; }
}

// Config_BrewRecipe：酿酒配方
public sealed class BrewRecipeRow
{
    public BrewRecipeRow(int id, int productItemId, List<int> groupA, List<int> groupB, bool requireBoth, string desc)
    { ID = id; ProductItemId = productItemId; GroupA = groupA; GroupB = groupB; RequireBoth = requireBoth; Desc = desc; }
    public int ID { get; }
    public int ProductItemId { get; }
    public List<int> GroupA { get; }
    public List<int> GroupB { get; }
    public bool RequireBoth { get; }
    public string Desc { get; }
}

// Config_Husbandry：养殖配置
public sealed class HusbandryRow
{
    public HusbandryRow(int id, string note, List<int> itemIds, List<int> corpseIds, int babyItemId,
        List<int> babyItemIds, List<int> babyCorpseIds, int eggItemId, int offspringItemId)
    {
        ID = id; Note = note; ItemIds = itemIds; CorpseIds = corpseIds; BabyItemId = babyItemId;
        BabyItemIds = babyItemIds; BabyCorpseIds = babyCorpseIds; EggItemId = eggItemId; OffspringItemId = offspringItemId;
    }
    public int ID { get; }
    public string Note { get; }
    public List<int> ItemIds { get; }
    public List<int> CorpseIds { get; }
    public int BabyItemId { get; }
    public List<int> BabyItemIds { get; }
    public List<int> BabyCorpseIds { get; }
    public int EggItemId { get; }
    public int OffspringItemId { get; }
}

// Config_LogisticsShop：后勤电台兑换商店
public sealed class LogisticsShopRow
{
    public LogisticsShopRow(int id, string source, string groupName, int itemId)
    { ID = id; Source = source; GroupName = groupName; ItemId = itemId; }
    public int ID { get; }
    public string Source { get; }
    public string GroupName { get; }
    public int ItemId { get; }
}

// Config_ShopFurniture：家具商店（GuidanceFurniture.BuildShopID 定位）
public sealed class ShopFurnitureRow
{
    public ShopFurnitureRow(int id, string name, List<int> itemIdList, List<int> randomGroupIds)
    { ID = id; Name = name; ItemIdList = itemIdList; RandomGroupIds = randomGroupIds; }
    public int ID { get; }
    public string Name { get; }
    public List<int> ItemIdList { get; }
    public List<int> RandomGroupIds { get; }
}

// Config_TowerDevice：防御塔设备升级链
public sealed class TowerDeviceRow
{
    public TowerDeviceRow(int id, int upgradeToId, List<int> upgradeMaterials)
    { ID = id; UpgradeToId = upgradeToId; UpgradeMaterials = upgradeMaterials; }
    public int ID { get; }
    public int UpgradeToId { get; }
    public List<int> UpgradeMaterials { get; }
}

// Config_Dlc：DLC 专属家具/装修/物品
public sealed class DlcRow
{
    public DlcRow(int id, string name, List<int> furnitureIds, List<int> renovationStyleIds, List<int> itemIds)
    { ID = id; Name = name; FurnitureIds = furnitureIds; RenovationStyleIds = renovationStyleIds; ItemIds = itemIds; }
    public int ID { get; }
    public string Name { get; }
    public List<int> FurnitureIds { get; }
    public List<int> RenovationStyleIds { get; }
    public List<int> ItemIds { get; }
}

// Config_FurnitureFunc：家具交互功能
public sealed class FurnitureFuncRow
{
    public FurnitureFuncRow(int id, string btnName, List<int> actionIds)
    { ID = id; BtnName = btnName; ActionIds = actionIds; }
    public int ID { get; }
    public string BtnName { get; }
    public List<int> ActionIds { get; }
}

// Config_Action：动作到效果引用
public sealed class ActionRow
{
    public ActionRow(int id, int effectConfigId) { ID = id; EffectConfigId = effectConfigId; }
    public int ID { get; }
    public int EffectConfigId { get; }
}

// Config_Effect：效果完成时产出包裹列表
public sealed class EffectRow
{
    public EffectRow(int id, List<int> itemGetEnd) { ID = id; ItemGetEnd = itemGetEnd; }
    public int ID { get; }
    public List<int> ItemGetEnd { get; }
}

// Config_Pet：宠物（物种、探险挖地稀有随机组）
public sealed class PetRow
{
    public PetRow(int id, string name, int species, int exploreDigRareGroup)
    { ID = id; Name = name; Species = species; ExploreDigRareGroup = exploreDigRareGroup; }
    public int ID { get; }
    public string Name { get; }
    public int Species { get; }
    public int ExploreDigRareGroup { get; }
}

// Config_PetFood：宠物喂食产出
public sealed class PetFoodRow
{
    public PetFoodRow(int id, int species, List<int> itemIds, int outputItemId)
    { ID = id; Species = species; ItemIds = itemIds; OutputItemId = outputItemId; }
    public int ID { get; }
    public int Species { get; }
    public List<int> ItemIds { get; }
    public int OutputItemId { get; }
}
