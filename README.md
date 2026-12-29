# RimAccessories-边缘饰品

<img src="About/Preview.png" alt="RimAccessories-边缘饰品" width="288" align="right">

**RimWorld 1.7 · 0.1.7 Beta · [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) · [MIT](LICENSE)**

在人物「装备」页右侧查看配件。哪些格子被占用、还能戴几枚戒指、为什么某个槽位失效，都可以在这里查看。玩家可以为现有装备重设槽位，或继续沿用原有规则。

**AI 辅助说明**　我设计了模组功能和穿戴规则，并使用 OpenAI Codex 辅助编写代码、测试和中英文文档。

[English guide](#english) · [适配接口](Docs/Integration.md) · [测试与发布](Docs/Testing.md) · [更新记录](CHANGELOG.md)

[我的 RimWorld 1.7 模组列表与加载顺序](Docs/ModList/README.md) · [原始 XML](Docs/ModList/1.7.xml)

我自己编写了部分本地补丁。除本地项目、游戏本体和官方 DLC 外，其余模组可在 Steam 创意工坊订阅。列表仅供参考，使用边缘饰品无需安装整套模组。

## 开始使用

首次进入新游戏或加载已有存档时，游戏会送达一封「设置边缘饰品」引导信。提示记录由同一份模组设置下的所有存档共用。旧版升级后会补发一次。信件不会自动扫描或修改装备。

1. 备份存档。将安装包中的整个 `RimAccessories` 文件夹放进游戏的 `Mods`，确认存在 `Mods/RimAccessories/About/About.xml`。启用 Harmony 和本模组，避免同时启用本地版与工坊版。
2. 打开 **模组设置 → RimAccessories-边缘饰品 → 装备管理 → 检测装备**。只有点检测才全量读取装备定义。调整模组列表后请再次检测。
3. 搜索名称或 `defName`，可按模组、层和覆盖区域筛选。蓝色表示待确认建议，绿色表示已配置。建议优先读取第三方适配表，其余优先使用内置复核表，未收录的装备结合名称、装备层和覆盖部位判断。先勾选少数熟悉的物品，再点「应用推荐」。未勾选时，建议作用于当前筛选范围内的待确认项。
4. 选中人物，打开「装备」。点分类展开重复槽，点可用空格选择地图上的可穿戴物品，点物品查看详情、强制穿戴、卸入背包或丢弃。具体操作取决于人物状态和物品锁定情况。

> 检测会把只覆盖颈部且判定为颈饰的装备自动分配到「颈部」，包括鼠族围巾和心灵水晶。采用追加模式，保留原覆盖限制。不会覆盖手动配置或明确恢复过的规则。多部位装备仍需确认推荐或自行编辑。已穿戴但未配置的物品在「其他配件」中按覆盖部位分组。不会自动把目录里的所有戒指或背包改成新规则。

## 装备按覆盖部位分类

「装备管理」「查库存」和人物面板的「其他配件」都按物品定义中的 `apparel.bodyPartGroups` 分组。装备层仍用于入选筛查和原有冲突判定。相同覆盖组合只分为一组，部位顺序、重复记录、模组来源或翻译不影响分组。多部位装备在列表中只显示一次，按任一部位筛选均能找到。未提供部位的物品单列，不按名称猜测。

烟罐背包仍在腰部组，推荐背包槽。宠爱戒指仍在颈部组，推荐戒指槽。护盾腰带、护盾背包和塔盾分别推荐腰带、背包和盾牌。多部位装备的内置建议最多占一种槽位，采用追加模式保留原覆盖限制。玩家仍可手动设置多槽占用。

### 默认推荐与旧版升级

在「装备管理」点击「检测装备」即可在当前方案查看默认推荐。蓝色箭头表示可应用的槽位建议。点「应用推荐」只处理筛选范围内尚未配置的物品。有勾选时只处理其中选中的装备。单独覆盖颈部且识别为颈饰的装备继续在检测时自动追加一格颈部。

重新检测和普通「应用推荐」会保留已保存的占用、穿戴模式、重复上限和明确恢复原规则的选择。旧版保存的推荐与手动编辑没有来源标记，两者都保留。已有方案继续可用，包括 0.1.5 创建的方案。

想更新已配置的装备时，打开「编辑」，或勾选后点「编辑已选」。点击「使用默认推荐」并确认，每件匹配的装备会单独采用自己的推荐，包括明确建议沿用原规则的装备。未匹配、缺少目标槽位的装备将跳过。此操作会覆盖选中且匹配的装备设置，切换前请检查容量。

内置表按来源包和装备内部名匹配，共 666 条。其中 338 条建议占用饰品槽，326 条沿用游戏及来源模组的穿戴规则，2 条是绮罗暗器。方块箭袋、黑桃弹药袋、红桃弹夹和一大袋巡林者箭都使用腰带槽。绮罗暗器飞镖和飞刀可以一起佩戴，也可与其他腰部配件共存，不占槽。两件暗器在旧方案中的占用记录不会生效。种族和身体部位条件仍由游戏与来源模组检查。

## 查看殖民地库存

游戏内打开人物饰品面板或「模组设置 → 装备管理」，点击「查库存」。它会按需读取当前地图所有储区、货架及支持的储物容器，包括装备架和魔法存储单元。只列出符合本模组识别范围的衣着，未分配自定义槽位的物品也能查看。同一件装备只显示一次，名称相同的不同装备分别列出。可按覆盖部位筛选，或搜索名称、defName、储区名和部位名，查看物品属性、数量和所在坐标。

从人物面板可以下达穿戴命令。点击空槽时，还会包含地图上可见的散落物品，按指定槽位筛选。只能查看的容器会标记「请先取出」，需先按来源模组的方式出库。禁用、不可达和不符合穿戴要求的装备不能直接穿戴。库存窗口只在打开和点击「刷新」时读取物品，不会触发全量装备定义检测。

## 看懂方格

| 标记 | 含义 |
| --- | --- |
| 2/5 | 已用两格，当前共可用五格 |
| 品质色边框、底部短条 | 品质与剩余耐久 |
| F / L / † / ! | 强制穿戴、锁定、死人衣物、燃烧 |
| ↗ | 同一件装备还占用了其他格子，点击仍可操作原物品 |
| 红框或红色分类 | 超额或冲突，顶部提示具体原因 |
| 肢体残缺 | 该格因身体状态暂不可用 |

每行最多五格。在「槽位管理」调整宽度和方格尺寸。超出区域可以滚动。重复槽初始折叠，展开状态在所有人物之间共用。没有拖放操作。

## 配置规则

- **追加** 保留原来的层与覆盖判定，额外检查指定槽位。**替代** 使用自定义槽位取代原覆盖判定。种族、年龄等独立穿戴限制仍需通过。手动编辑新规则默认采用替代。
- 每件物品可占多个分类、每类多格。若背包还占一格肩部，删除背包分类后仍占肩部。最后一项占用被删除时恢复原有穿戴规则。相同装备上限设为 0 表示不额外限制。
- 「编辑已选」会整批覆盖所选规则。选择可以跨筛选保留，操作前请检查数量。「恢复已选」明确保留原规则，批量推荐会跳过这些物品。如需再次配置，请用「编辑」。
- 「槽位管理」可新建、修改、删除、排序或补回预设。通用槽的总量为 0～10。身体槽的部位数量为 0～10，戒指每只手 0～5 格，其他每个部位 0～3 格。乘积不再封顶为 10。
- 「种族设置」可直接修改全局值。新种族默认继承全局。独立编辑后可复制、粘贴或恢复继承。实际容量还取决于种族身体定义和伤势。

| 预设 | 身体部位 | 默认值 |
| --- | --- | --- |
| 戒指 | 手，逐只按可用手指数限制 | 1 × 1 |
| 手镯、耳饰、盾牌 | 分别为手臂、耳朵、手 | 各 1 × 1 |
| 头饰、颈部、面饰、腰带、背包 | 分别为头、颈、头、腰、躯干 | 各 1 × 1 |

例如每只手配置 3 格，左手剩 2 指、右手剩 5 指时，可戴 2 + 3 = 5 枚。失去左臂后仅余右手 3 格，不重复扣除左手和手指。义肢默认按完整部位恢复，肢体再生也会恢复容量。是否重新穿戴由玩家或原服装策略决定。

### 超额时会发生什么

在卸下前，超额装备继续提供效果。可管理角色解除征召、清醒且可以行动时，优先卸下最后佩戴的未锁定装备。物品先进入背包，之后在允许行动的检查周期放到附近地面，交由正常搬运。不会一次清空背包。锁定、强制穿戴和丢弃即销毁的装备受到保护。无法安全卸下时会提示。

### 方案与存档

「配置方案」支持新建、复制、重命名、切换和分享。点击「导出当前」后，从页面显示的 `Config/RimAccessories/` 取出 XML。导入时将文件放入同一目录并点击「导入 XML」。确认后切换至新增方案。

方案由所有存档共享，包含槽位标识、顺序、数量、装备规则、重复上限、种族值和版本。导出不含人物数据、穿戴顺序、路径、面板尺寸和折叠状态。停用模组后失效的装备条目隐藏，规则保留。恢复模组后重新检测即可。旧档首次按当前衣着列表建立顺序，此后顺序随存档保存。

## 兼容边界

- 支持人形角色的分层衣着。仅覆盖颈部的物品可以跨层识别。其余装备只要包含原版层 `Overhead`、`Shell`、`OnSkin`、`Middle` 之一就排除，按内部标识区分同名模组层。头饰预设用于其他层的配件。普通手持武器、动物及机械体不在范围内。
- 自动穿戴遵循小人当前的原版服装方案。即使有空槽，方案禁用的装备、品质或耐久不符合要求的物品也不会自动穿戴。途中更改方案，已不符合条件的自动穿戴任务会停止。玩家仍可手动强制穿戴，槽位、重复数量和种族限制照常生效。
- 容量与冲突检查适用于符合条件的人形角色。自动卸装限可管理人物，不主动改变敌人和访客生成。
- 独立面板跟随装备页边界。完全替换装备页、穿戴流程或使用特殊身体结构的模组可能需要额外适配。右侧极窄时，会将可滚动的窄面板放在屏幕右缘，可能覆盖装备页一小部分。
- 测试版。卸载前先备份，在模组启用时手动解除超出原规则的搭配并另存。关闭本模组后，游戏和其他模组会重新决定合法的穿戴组合。

## English

RimAccessories adds a separate panel next to a humanlike pawn’s Gear tab. Inspect slots, adjust capacity by race and body part, and decide which existing apparel uses each slot. No new items are required.

**AI assistance**　I designed the features and equipment rules and used OpenAI Codex to help write the code, tests, and documentation in English and Chinese.

[My RimWorld 1.7 mod list and load order](Docs/ModList/README.md) · [Original XML](Docs/ModList/1.7.xml)

I wrote some local patches myself. Apart from local projects, RimWorld and official DLC, the other mods are available on the Steam Workshop. This list is for reference only. You do not need the full collection to use RimAccessories.

On first entering a new or existing game, a one-time letter explains setup. The receipt is shared across saves and stays out of exported profiles.

1. Back up your save. Extract the whole `RimAccessories` directory into `Mods`. Enable Harmony first, then this mod. Use only one installation.
2. Open **Mod settings → RimAccessories → Gear → Scan gear**. Repeat after changing your mod list. Only the button runs a full scan. Previously edited rules survive rescans.
3. Search by label or defName. Filter by source mod, layer and body region. Review the blue suggestions. Select a few items and click **Apply suggested** or edit them individually. Without a selection, suggestions apply to the current filter. Unedited items retain their original behavior under **Other gear**.
4. Open Gear. Expand groups, click an empty cell to choose available apparel on the map or click an item to inspect, force, remove or drop it. No dragging is required or supported.

Gear, Stock and Other gear group items by actual body coverage. Items appear once per combination of regions and match filters for each covered region. An item with no coverage stays unclassified. Suggestions use reviewed package and item IDs, then names, layers and coverage for unfamiliar gear. Existing profiles are preserved.

Choose **Gear → Scan gear** to see defaults in your current profile. **Apply suggested** only processes unconfigured gear. Rescanning preserves saved assignments, explicit resets and previously accepted suggestions. Existing profiles stay available.

To change an existing rule, use **Edit** or **Edit selected → Use default recommendation**. Confirm to replace matching items individually, including those recommended to use their original rules. Missing target slots are skipped. Check capacities before changing rules.

The catalog includes 338 slot assignments, 326 items using native rules and two Kiiro throwing weapons. Darts and throwing knives coexist with each other and other waist accessories. Neither consumes a slot, even in profiles with legacy belt assignments. Race and body requirements still apply.

Click **Stock** in the side panel or in-game Gear settings to search all stockpiles, shelves, outfit stands and supported storage containers on the current map. Search by item name, defName or storage area. The slot picker also shows loose items. Magic Storage units are readable. Withdraw items from containers without a wear interface before wearing them. Stock is read on opening and on manual refresh.

**Append** retains original coverage and adds slot costs. **Replace** substitutes slot costs for that coverage. Separate race and age checks still apply. The copy limit defaults to zero for no extra limit. Multi-slot items must fit all costs. A linked cell points to the same item.

All nine built-in categories start at one slot on one part. In **Slots**, create a category, reorder it or change the panel and cell sizes. In **Races**, edit global values or copy them to an independent race profile. Rings allow 0–5 per hand, other bound slots 0–3 per part, parts 0–10 and universal slots 0–10. Capacity is calculated separately for each limb. Prosthetics and regeneration restore space without re-equipping items.

Excess gear remains effective until removed. A free, managed pawn moves the newest unprotected excess item to inventory first, then drops it nearby for hauling. Locked, forced and destroy-on-drop items are protected. Profiles are shared across saves. Exchange XML files through the folder shown under **Profiles**. Wearing order is saved per pawn.

Scan gear assigns recognized neckwear covering only the neck in Append mode unless already configured, reset or mapped by another mod. Multi-region items still require review. Other apparel using Overhead, Shell, OnSkin or Middle is excluded. Other layers with similar translated labels can qualify. Ordinary weapons, animals and mechanoids are outside the scope. Replacement gear tabs and custom bodies may need integration. This beta has headless checks and still needs in-game testing with your mod list.

Automatic wear follows the pawn’s current apparel policy, including quality, durability and special filters. Changing the policy can stop an automatic wear job already in progress. You can still force wear manually, subject to slot, copy and race restrictions.

## Build and contribute

Use PowerShell 7 with bundled Roslyn and local RimWorld 1.7 and Harmony assemblies. Run from the repository root.

```powershell
$env:RIMWORLD_DIR = 'D:\SteamLibrary\steamapps\common\RimWorld'
./Source/Build.ps1
```

Pass `-Harmony` to specify a different 0Harmony.dll. The output is `1.7/Assemblies/RimAccessories.dll`. See [Testing](Docs/Testing.md) for test dependencies. Submit reproducible reports with versions, item defNames and relevant log excerpts. Remove personal data first.

Original mod code and documentation are available under the [MIT License](LICENSE). RimWorld, Harmony and other mods remain the property of their respective owners. Their assemblies are not included.
