# RimWorld 1.7 模组列表与加载顺序

[查看原始 1.7.xml](1.7.xml) · [按加载顺序查看工坊条目](Workshop.md) · [返回边缘饰品](../../README.md)

这是我实际运行《边缘世界》时使用的模组列表，供大家对照加载顺序和排查兼容性问题。**使用边缘饰品只需游戏本体和 [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)，无需安装整份列表。**

我自己编写了部分本地补丁。除本地项目、游戏本体和官方 DLC 外，其余 681 项来自 Steam 创意工坊，可通过上方索引查找和订阅。工坊作者可能更新或下架条目。下表列出了所有本地项目，除了边缘饰品本身，其他项目的文件均未随本仓库提供。

## 本地项目 / Local entries

| 顺序 / Order | 名称 / Name | Package ID |
| ---: | --- | --- |
| 339 | GodHand AssetReload Fix [experiment] | `dafeiyu.godhand.assetfix` |
| 415 | RimAccessories-边缘饰品 | `rimaccessories.core` |
| 470 | Tip Fix (GameplayTipWindow DivideByZero) | `local.rimworld.tipfix` |
| 553 | Vanilla Gravship Expanded - Chapter 1 & 2 简体中文汉化 | `local.vanillaexpanded.gravship.chinesesimplified` |
| 603 | 工作面板加速 · WorkTab Fast Open | `local.rimworld.worktabfastopen` |
| 605 | 建造分工 · 品质开关 | `local.rimworld.qualitybuildtoggle` |
| 615 | 环世界 1.7 本地兼容修复 | `local.rimworld.compat170` |

## 使用说明

- XML 记录了 694 个启用条目，含本体、5 个官方 DLC、7 个本地项目和 681 个工坊项目。文件中的原始版本字段为 `1.7.5011 rev24`。
- XML 只保存启用项目和顺序，没有包含模组文件、模组设置或存档。不同版本、缺失的补丁和 DLC 都可能影响结果。
- 请先备份自己的模组列表与存档。建议在单独的测试配置中参考这份顺序，避免直接覆盖正在使用的配置。

## English

[Original XML](1.7.xml) · [Steam Workshop index in load order](Workshop.md)

This is the load order I use when playing RimWorld. **RimAccessories only requires RimWorld and Harmony.** You do not need this entire list to use the mod.

I wrote some of the local patches myself. The table above lists all seven local entries, including RimAccessories. The other six are not bundled here. Apart from those local entries, the base game and five official expansions, the remaining 681 entries come from the Steam Workshop. Use the index to find and subscribe to them. Listings can change or be removed.

The XML contains 694 active package IDs in order. It does not include mod files, settings or saves. Back up your own list and saves first, and use a separate test profile. Different versions, missing patches or DLC may affect compatibility.
