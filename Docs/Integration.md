# 第三方适配 / Integration

目标版本为 RimWorld 1.7，程序集和命名空间均为 `RimAccessories`。包标识为 `rimaccessories.core`。建议先试 XML，特殊身体逻辑可以另写独立适配程序集。不要复制本模组的 DLL。

## XML 适配

把 [Example.xml](Examples/Example.xml) 复制到独立适配模组的 `1.7/Defs/`，替换示例装备和种族的 defName。示例位于文档目录中，默认不会加载。适配模组需加载本模组及目标物品模组之后。独立硬依赖包可将下列节点合并进 About.xml 的 ModMetaData，并补上目标物品模组的依赖。

```xml
<modDependencies>
  <li>
    <packageId>rimaccessories.core</packageId>
    <displayName>RimAccessories-边缘饰品</displayName>
  </li>
</modDependencies>
<loadAfter><li>rimaccessories.core</li></loadAfter>
```

- `SlotDef` 的 defName 是稳定标识，label 用作显示名称。省略 part 表示通用槽，units 为总量。身体槽填 BodyPartDef 的 defName，如 `Arm`，limbs 表示最多计入的部位个数，units 表示每个部位最多提供几格。可用 child 限制下级部位，如 Hand 下的 Finger。没有显式手指记录的完整手按每手配置处理。
- `MappingDef.item` 填装备 defName。costs 可引用多个有效分类，每个分类填写一次。count 取 1～100，limit 取 0～100，0 表示不额外限制。append 为 true 时保留原有覆盖判定。较高 priority 的建议后写入，使用不同优先级避免同值争议。
- `RaceSlotDef` 的 race 填人形种族 ThingDef 的 defName。每个种族和槽位组合只提供一个默认值。已保存的数量及玩家明确恢复的全局继承优先。新建方案适合验证出厂值。
- 分类标识应使用自己的唯一前缀。升级时保留旧标识，显示名称可本地化。玩家删除的预设不会因重启再次添加。

| 内置 ID | 分类 | 部位 |
| --- | --- | --- |
| RA_Ring | 戒指 | Hand / Finger |
| RA_Wrist | 手镯 | Arm |
| RA_Ear | 耳饰 | Ear |
| RA_Head | 头饰 | Head |
| RA_Neck | 颈部 | Neck |
| RA_Face | 面饰 | Head |
| RA_Belt | 腰带 | Waist |
| RA_Pack | 背包 | Torso |
| RA_Shield | 盾牌 | Hand |

## C# API

在主线程、模组完成初始化后注册一次，例如在后加载的适配模组中排入 `LongEventHandler.ExecuteWhenFinished`。不要在每帧重新注册。使用 `RimAccessories.Api`。

```csharp
using System.Collections.Generic;
using RimAccessories;
using Verse;

public static class CharmAdapter
{
    public static void Register()
    {
        var belt = DefDatabase<ThingDef>.GetNamedSilentFail("Example_CharmBelt");
        if (belt == null) return;
        Api.RegisterMapping(belt, new Dictionary<string, int>
        {
            ["RA_Belt"] = 1,
            ["Example_Charm"] = 1
        }, append: true, limit: 1);
    }
}
```

| 成员 | 用途 |
| --- | --- |
| RegisterSlot(SlotDef d) | 加入新的非重复分类。相同 ID 不要同时通过 XML 注册 |
| RegisterMapping(ThingDef d, IDictionary<string,int> costs, bool append = false, int limit = 0) | 注册候选建议，装备须满足层筛选。API 建议优先于 XML 和覆盖部位推断 |
| RegisterCapacity(string slot, Func<Pawn,int,int,int> fn) | 参数依次是人物、单体格数、部位数，返回实际总数。覆盖该分类的内置身体计算，结果限于 0 和理论容量之间 |
| Capacity(Pawn p, string slot) | 实际格数 |
| Remaining(Pawn p, string slot) | 扣除已穿戴占用，最低为零。仍须另行检查装备限制 |
| Worn(Pawn p, string slot) | 返回关联装备快照，一件多格装备仅出现一次 |
| Invalidate(Pawn p) | 外部条件改变后让人物缓存失效 |
| GearChanged | Action&lt;Pawn, Apparel, bool&gt; 事件，true 表示穿上。卸载监听者时取消订阅 |

容量回调应无副作用，勿递归调用同一槽的 Capacity。每个分类只有一个容量回调，最后注册者生效。自定义种族使用特殊部位标识时，应自行识别有效肢体和义肢。常规穿戴、健康状态变化和方案切换已有失效处理。

### 覆盖分组与槽位推荐

`Coverage.Key` 使用排序去重后的覆盖组内部名，供筛选和库存分组使用。常规建议依次采用 API、XML、`Source/Reviewed.cs` 中的精确匹配和名称、装备层、覆盖部位综合判断。玩家规则和明确恢复记录在重新检测及应用推荐时保留。仅覆盖 Neck 且内置判断为颈饰的装备在检测时自动追加一格颈部，第三方建议由玩家确认。

内置表每条使用小写包名和保留大小写的 defName。槽位 ID 表示一格，Original 明确沿用原规则，Weapon 标识绮罗暗器特例。特例不接受槽位映射，运行时忽略原有占用。配对判断仅在受支持的人形角色穿戴流程中放行两种暗器之间及其与腰部配件的组合，不更改全局生成和身体部位、种族检查。普通装备可用 MappingDef 或 API 提供多槽位建议。

当前方案直接使用默认推荐。检测、展示和普通批量应用共用 PendingRecommendation 过滤已配置项和明确恢复记录。只有玩家通过编辑窗口确认「使用默认推荐」时才会替换选中装备的现有规则。没有有效建议的装备跳过，内置表明确标记 Original 的物品可恢复原穿戴规则。

## 方案与版本

导出格式 `RimAccessories version="1"` 与 Def XML 分离。装备键由来源模组的小写 PackageId、冒号及区分大小写的 defName 组成。导入创建新方案，无法识别的格式版本会被拒绝。缺少对应模组时保留装备规则，重新启用后再次检测。请勿依赖内部类或直接写入人物存档节点。

### English quick reference

Load your integration after both mods. Copy [the sample](Examples/Example.xml) into your own Defs directory, then replace the placeholder defNames. Leave part empty for a universal slot. For bound slots, use a BodyPartDef name, units per limb and a limb count. An optional child caps each limb separately. RaceSlotDef supplies defaults. MappingDef adds a suggestion, applied only after a player scans and accepts it. API mappings take priority over XML, reviewed IDs and generic heuristics. Saved overrides win on rescan. The two Kiiro throwing weapons are always slot-free. Defaults appear directly in the active profile. Only a confirmed editor action can replace saved assignments with their defaults.

Register once on the main thread after initialization. A capacity provider receives the pawn, units and limbs and returns the total available count, capped at the configured maximum. It replaces built-in anatomy logic for that slot. Call Invalidate after external state changes. GearChanged passes the pawn, apparel and whether it was put on. Keep IDs stable and do not bundle dependency DLLs.
