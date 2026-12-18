using System.Collections.Generic;
using System.Linq;
using SurvivalLog.CodexHint.Derive.Model;

namespace SurvivalLog.CodexHint.Derive;

public sealed partial class ItemSourceIndex
{
    private List<string> ResolveItemNames(IEnumerable<int> ids, int limit = 4)
    {
        var list = new List<string>();
        foreach (var id in ids)
        {
            var nm = NameOf(id);
            if (nm == "" || IsTest(nm) || list.Contains(nm)) continue;
            list.Add(nm);
        }
        return list;
    }

    private static string FormatNameList(List<string> names, int limit)
    {
        if (names.Count <= limit) return string.Join("、", names);
        return string.Join("、", names.Take(limit)) + "等";
    }

    private void AddBrewing(ITableSource src)
    {
        foreach (var r in src.Rows<BrewRecipeRow>())
        {
            if (r.ProductItemId <= 0) continue;
            var aNames = ResolveItemNames(r.GroupA);
            var bNames = ResolveItemNames(r.GroupB);
            string text;
            if (r.RequireBoth && aNames.Count > 0 && bNames.Count > 0)
            {
                text = $"在酿酒桶放入「{FormatNameList(aNames, 4)}」与「{FormatNameList(bNames, 4)}」酿造";
            }
            else
            {
                var combined = ResolveItemNames(r.GroupA.Concat(r.GroupB));
                if (combined.Count > 0)
                    text = $"在酿酒桶放入「{FormatNameList(combined, 4)}」酿造";
                else if (!string.IsNullOrEmpty(r.Desc))
                    text = $"在酿酒桶酿造（{r.Desc}）";
                else
                    text = "在酿酒桶酿造获得";
            }
            Add(r.ProductItemId, "酿酒", text);
        }
    }

    private void AddBartending(ITableSource src)
    {
        foreach (var r in src.Rows<BartendRecipeRow>())
        {
            if (string.IsNullOrEmpty(r.Name) || IsTest(r.Name)) continue;
            foreach (var pid in r.ProductIds)
                Add(pid, "调酒", $"在调酒台调制「{r.Name}」产出");
        }
    }

    private void AddCutProducts(ITableSource src)
    {
        foreach (var it in src.Rows<ItemRow>())
        {
            if (it.CutProductId <= 0 || string.IsNullOrEmpty(it.Name) || IsTest(it.Name)) continue;
            Add(it.CutProductId, "切分", $"切开「{it.Name}」获得");
        }
    }

    private void AddHusbandry(ITableSource src)
    {
        foreach (var h in src.Rows<HusbandryRow>())
        {
            var animal = h.ItemIds.Select(NameOf).FirstOrDefault(n => n != "" && !IsTest(n));
            if (string.IsNullOrEmpty(animal)) animal = h.Note;
            if (string.IsNullOrEmpty(animal) || IsTest(animal)) continue;

            if (h.EggItemId > 0)
                Add(h.EggItemId, "养殖", $"养殖「{animal}」产蛋获得");

            if (h.BabyItemId > 0)
                Add(h.BabyItemId, "养殖", $"养殖「{animal}」繁殖获得");
            foreach (var id in h.BabyItemIds)
                if (id > 0) Add(id, "养殖", $"养殖「{animal}」繁殖获得");
            if (h.OffspringItemId > 0)
                Add(h.OffspringItemId, "养殖", $"养殖「{animal}」繁殖获得");

            foreach (var id in h.CorpseIds)
                if (id > 0) Add(id, "养殖", $"养殖「{animal}」获得");
            foreach (var id in h.BabyCorpseIds)
                if (id > 0) Add(id, "养殖", $"养殖「{animal}」获得");
        }
    }

    private void AddLogisticsShop(ITableSource src)
    {
        foreach (var r in src.Rows<LogisticsShopRow>())
        {
            if (r.ItemId <= 0) continue;
            var text = !string.IsNullOrEmpty(r.GroupName)
                ? $"在后勤电台「{r.GroupName}」兑换"
                : "在后勤电台兑换";
            Add(r.ItemId, "兑换", text);
        }
    }

    private void AddFurnitureActions(ITableSource src)
    {
        var funcs = new Dictionary<int, FurnitureFuncRow>();
        foreach (var f in src.Rows<FurnitureFuncRow>()) funcs[f.ID] = f;
        var actions = new Dictionary<int, ActionRow>();
        foreach (var a in src.Rows<ActionRow>()) actions[a.ID] = a;
        var effects = new Dictionary<int, EffectRow>();
        foreach (var e in src.Rows<EffectRow>()) effects[e.ID] = e;
        var pkgs = new Dictionary<int, PackageRow>();
        foreach (var p in src.Rows<PackageRow>()) pkgs[p.ID] = p;

        var grouped = new Dictionary<(int itemId, string btnName), List<string>>();
        foreach (var fu in src.Rows<FurnitureRow>())
        {
            if (string.IsNullOrEmpty(fu.Name) || IsTest(fu.Name) || fu.FurnitureFuncs.Count == 0) continue;
            foreach (var fid in fu.FurnitureFuncs)
            {
                if (!funcs.TryGetValue(fid, out var fn)) continue;
                if (string.IsNullOrEmpty(fn.BtnName) || IsTest(fn.BtnName)) continue;
                foreach (var aid in fn.ActionIds)
                {
                    if (!actions.TryGetValue(aid, out var act) || act.EffectConfigId <= 0) continue;
                    if (!effects.TryGetValue(act.EffectConfigId, out var eff)) continue;
                    foreach (var pkgId in eff.ItemGetEnd)
                    {
                        if (!pkgs.TryGetValue(pkgId, out var pkg)) continue;
                        foreach (var itemId in pkg.FixedItemIds)
                        {
                            if (itemId <= 0) continue;
                            var key = (itemId, fn.BtnName);
                            if (!grouped.TryGetValue(key, out var furnNames))
                                grouped[key] = furnNames = new List<string>();
                            if (!furnNames.Contains(fu.Name)) furnNames.Add(fu.Name);
                        }
                    }
                }
            }
        }

        foreach (var kv in grouped)
        {
            var furnLabel = FormatNameList(kv.Value, 3);
            Add(kv.Key.itemId, "交互", $"在「{furnLabel}」执行「{kv.Key.btnName}」获得");
        }
    }

    private void AddDlcItems(ITableSource src)
    {
        foreach (var d in src.Rows<DlcRow>())
        {
            if (string.IsNullOrEmpty(d.Name) || IsTest(d.Name)) continue;
            foreach (var id in d.ItemIds)
                Add(id, "DLC", $"拥有 DLC「{d.Name}」领取");
        }
    }

    private void AddPlantPestDrops(ITableSource src)
    {
        var gs = src.Rows<GlobalSettingRow>().FirstOrDefault(x => x.ID == "PlantPest_BugDropItem");
        if (gs != null && gs.Params1 > 0)
            Add(gs.Params1, "种植", "给盆栽除虫时概率获得");
    }

    private void AddPetSources(ITableSource src)
    {
        var groups = new Dictionary<int, List<int>>();
        foreach (var g in src.Rows<RandomGroupRow>()) groups[g.ID] = g.ItemIds;

        foreach (var gid in new[] { 7031, 7032 })
        {
            if (!groups.TryGetValue(gid, out var items)) continue;
            foreach (var id in items)
                Add(id, "宠物", "宠物外出溜达有几率带回");
        }

        var catLoot = src.Rows<GlobalSettingRow>().FirstOrDefault(x => x.ID == "CatEpisode_LootGroup");
        if (catLoot != null && catLoot.Params1 > 0 && groups.TryGetValue(catLoot.Params1, out var catItems))
        {
            foreach (var id in catItems)
                Add(id, "宠物", "宠物事件或外出有几率带回");
        }

        var speciesName = new Dictionary<int, string>();
        foreach (var pet in src.Rows<PetRow>())
        {
            if (IsTest(pet.Name)) continue;
            var petName = string.IsNullOrEmpty(pet.Name) ? "宠物" : pet.Name;
            if (!speciesName.ContainsKey(pet.Species) && !string.IsNullOrEmpty(pet.Name))
                speciesName[pet.Species] = pet.Name;

            if (pet.ExploreDigRareGroup > 0 && groups.TryGetValue(pet.ExploreDigRareGroup, out var digItems))
            {
                foreach (var id in digItems)
                    Add(id, "宠物", $"带「{petName}」野外探险挖地有几率获得");
            }
        }

        foreach (var pf in src.Rows<PetFoodRow>())
        {
            if (pf.OutputItemId <= 0) continue;
            var petName = speciesName.TryGetValue(pf.Species, out var pn) ? pn : "宠物";
            var foods = ResolveItemNames(pf.ItemIds);
            var text = foods.Count > 0
                ? $"给「{petName}」喂食「{FormatNameList(foods, 3)}」后产出"
                : $"喂养「{petName}」后产出";
            Add(pf.OutputItemId, "宠物", text);
        }

        var groundLoots = new Dictionary<int, int>();
        foreach (var gl in src.Rows<GroundLootRow>())
            if (gl.ID > 0 && gl.RandomGroupId > 0) groundLoots[gl.ID] = gl.RandomGroupId;

        foreach (var mp in src.Rows<MapPointRow>())
        {
            var mapName = Clean(mp.Name);
            if (string.IsNullOrEmpty(mapName) || IsTest(mapName) || mp.PetDigAnchors.Count == 0) continue;
            var phase = mp.IsUnlock ? "灾前" : "野外探险";
            foreach (var anchorId in mp.PetDigAnchors)
            {
                if (!groundLoots.TryGetValue(anchorId, out var rgId) || !groups.TryGetValue(rgId, out var digItems)) continue;
                foreach (var id in digItems)
                    Add(id, "宠物", $"带宠物在{phase}{mapName}刨地有几率获得");
            }
        }
    }

    private void AddRotProducts(ITableSource src)
    {
        var byTarget = new Dictionary<int, List<string>>();
        foreach (var it in src.Rows<ItemRow>())
        {
            if (string.IsNullOrEmpty(it.Name) || IsTest(it.Name) || it.RotProductIds.Count == 0) continue;
            foreach (var rid in it.RotProductIds)
            {
                if (rid <= 0) continue;
                if (!byTarget.TryGetValue(rid, out var sources))
                    byTarget[rid] = sources = new List<string>();
                if (!sources.Contains(it.Name)) sources.Add(it.Name);
            }
        }
        foreach (var kv in byTarget)
            Add(kv.Key, "转化", $"将「{FormatNameList(kv.Value, 3)}」放置腐坏获得");

        foreach (var fu in src.Rows<FurnitureRow>())
        {
            if (string.IsNullOrEmpty(fu.Name) || IsTest(fu.Name) || fu.RotProductOverride.Count == 0) continue;
            foreach (var rid in fu.RotProductOverride)
                if (rid > 0) Add(rid, "转化", $"在「{fu.Name}」中发酵或腐坏获得");
        }
    }

    private void AddCompostProducts(ITableSource src)
    {
        var gs = src.Rows<GlobalSettingRow>().FirstOrDefault(x => x.ID == "Compost_TierProducts");
        if (gs == null || string.IsNullOrEmpty(gs.Params3)) return;
        foreach (var part in gs.Params3.Split(';', ','))
        {
            if (int.TryParse(part.Trim(), out var id) && id > 0)
                Add(id, "堆肥", "在堆肥箱堆肥获得");
        }
    }

    private void AddFurnitureLootContainers(ITableSource src)
    {
        var mapInfo = new Dictionary<int, (string name, string phase)>();
        foreach (var m in src.Rows<MapPointRow>())
        {
            var nm = Clean(m.Name);
            if (!string.IsNullOrEmpty(nm) && !IsTest(nm))
                mapInfo[m.ID] = (nm, m.IsUnlock ? "灾前" : "野外探险");
        }
        var furns = new Dictionary<int, FurnitureRow>();
        foreach (var f in src.Rows<FurnitureRow>()) furns[f.ID] = f;
        var groups = new Dictionary<int, List<int>>();
        foreach (var g in src.Rows<RandomGroupRow>()) groups[g.ID] = g.ItemIds;

        foreach (var gf in src.Rows<GuidanceFurnitureRow>())
        {
            if (gf.FurnitureId <= 0 || gf.MapPointId <= 0) continue;
            if (!mapInfo.TryGetValue(gf.MapPointId, out var mp)) continue;
            if (!furns.TryGetValue(gf.FurnitureId, out var fu) || fu.LootRandomGroupIds.Count == 0) continue;
            foreach (var rgId in fu.LootRandomGroupIds)
            {
                if (!groups.TryGetValue(rgId, out var items)) continue;
                foreach (var id in items)
                    Add(id, "搜刮", $"{mp.phase}「{mp.name}」搜刮容器有几率开出");
            }
        }
    }
}
