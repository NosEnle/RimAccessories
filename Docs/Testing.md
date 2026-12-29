# 测试与发布 / Testing and release

## 可重复构建

在仓库根目录用 PowerShell 7 运行。构建使用 PowerShell 自带的 Roslyn 和游戏目录中的 .NET 引用。本次使用 PowerShell 7.7、RimWorld 1.7.5041 rev1065、1.7 版 Harmony。测试另需 .NET 10 运行时和 Mono.Cecil。玩家无需安装这些开发工具。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\RimWorld'
$workshop = 'D:\SteamLibrary\steamapps\workshop\content\294100'
./Source/Build.ps1 -Game $game -Harmony "$workshop\2009463077\1.7\Assemblies\0Harmony.dll" -Test -Cecil "$workshop\839005762\1.2\Assemblies\Mono.Cecil.dll"
```

路径均为示例。仅构建时去掉 `-Test` 与 `-Cecil`。如果程序集中找不到依赖，检查游戏版本、模组路径以及使用的 PowerShell 版本。测试脚本仅在临时目录的游戏程序集副本中跳过 ModsConfig 与 UnityData 静态初始化，避免启动渲染器和读取玩家配置。它不会写入游戏安装目录。请勿分发临时目录。

## 0.1.7 自动检查范围

- 调用原版服装方案的物品筛选器，检查禁止自动穿戴、手动指令、替他人穿戴、任务途中切换方案、同类物品不同品质和耐久下限。耐久测试仅在临时程序集副本上禁止最大耐久读取方法内联，测试时将最大耐久固定为 100。

- 使用原生 LetterMaker 生成中性信件，检查发送次数、设置持久化和方案导出隔离。未启动完整游戏信件界面。
- 使用原版地图网格和两个存储区测试跨区查询、同物去重、部位筛选和装备架。检测到魔法存储时，另用实际储存单元类测试未生成在地图上的物品。未启动完整模组的网络服务。
- 通过 Harmony 绑定目标和原穿戴选项，调用游戏判定检查同层重叠、不同区域、追加及替代模式。
- 读取原版 Human 身体 XML，检查九类默认值、手指独立计数、整臂缺失、义肢与再生，验证自定义种族数量和通用槽。
- 检查多项占用、重复上限、后戴先卸、锁定保护、同一装备实例转入背包、避免重复转移。
- 通过 Verse Scribe 往返保存设置、穿戴历史和待卸货记录。测试导入导出、版本拒绝、分类删除及暂时缺失的装备。
- 若检测到 AlienRace 1.7，测试通过轻量适配调用其真实种族限制方法，验证允许与拒绝。没有启动完整 HAR 框架。
- 本地开发另用 2,863 条装备定义的层信息复查筛选，666 条候选，2,197 条排除。候选按覆盖信息分为 38 组，总数保持 666。此快照来自特定模组列表，不随仓库分发，也不代表游戏运行中动态补丁处理后的最终数量。

完整本地检查 127 项。包括 666 条定义的默认推荐和 XML 往返、现有方案反复检测与应用推荐、绮罗暗器和腰部配件按不同顺序穿戴的判定。公开源码跳过本地快照与配置副本专用的 6 项，在相同环境下执行 121 项。无界面检查不覆盖实际渲染、完整读档和长期运行。

## 发布前实机验收

请用测试存档逐项确认。以下尚未在游戏内验收。

- [ ] 让小人留有空槽，在原版服装方案中禁用对应饰品。检查不会自动穿戴。允许后让小人前往取物，途中再禁用，确认任务取消。检查同款饰品的品质、耐久和污染筛选，并测试手动强制穿戴与撤销强制。

- [ ] 在当前方案检测并应用推荐，检查箭袋和弹药配件推荐腰带、额头款眼镜推荐头饰、普通眼镜推荐面饰。确认没有创建或切换方案。
- [ ] 设置自定义多槽占用、重复上限，并对另一件装备恢复原规则。重复检测并应用推荐，检查上述设置保持不变。只勾选一件已配置装备，使用「编辑已选 → 使用默认推荐」，分别测试取消和确认。
- [ ] 选择符合种族条件的角色，分三种顺序穿戴绮罗暗器飞镖、飞刀和护盾腰带。确认只有腰带消耗一格，面板没有错误冲突。存档读回后复查。

- [ ] 验证首次进入新局或载入已有存档时收到引导信。检查中英文文案。切换存档或方案、重启游戏后应不再发送。
- [ ] 只启用 Core、Harmony 和本模组。进入主菜单无新增红字。首次打开装备页有检测提示。
- [ ] 展开两格耳饰，后续头饰与颈部应在下一行。种族列表应隐藏尸体和异常尸体。检测后确认鼠族围巾、心灵水晶进入颈部分类，重复检测保留手动修改。
- [ ] 检测后关闭并重启。确认没有自动应用推荐。给两件相互冲突的配件试用追加、替代，确认原版限制和种族规则。
- [ ] 加入 RPG Style Inventory 等界面模组。切换人物和标签，在不同分辨率、语言及缩放下检查右侧跟随、滚动、折叠、点击与提示。
- [ ] 测试腰部、颈部、眼部和口部等筛选。相同覆盖组合换序或跨层仍归入同组，多部位物品在任一相关部位筛选下都只显示一次。
- [ ] 在两个储区分别存放同款饰品，并在货架、装备架、魔法存储和地面放置物品。比较「查库存」与空槽选单，检查搜索、坐标、详情、刷新和取出提示。
- [ ] 点击空格发起任务。分别测试被禁止、不可达、地图迷雾、年龄或种族不符的物品，检查人物不会隔空获得物品。
- [ ] 逐次佩戴并保存重载，征召后调低数量。核对红色提示、属性保留、解除征召后卸装次序、背包与落地件数。将所有物品强制穿戴再复测。
- [ ] 测试单指、整手、整臂缺失和义肢。验证再生后仅恢复格子。测试访客、敌人和非人形角色的自动卸装边界。
- [ ] 复制全局值至种族方案，导出后在不同模组组合下导入，停用再启用装备来源并重新检测。
- [ ] 使用实际整合包进行长期测试，尤其检查同样修改穿戴任务、换装策略和装备窗口的模组。若发生冲突，请记录最少复现组合。

## 发布清单

1. 确认 About.xml 中的作者、唯一 packageId、依赖、版本与预览图。公开后尽量保持 packageId 稳定。
2. GitHub 使用完整仓库目录，保留 MIT 声明、源码、测试和适配示例。不要提交本机测试清单、存档和工坊发布 ID。
3. Steam 使用安装包中的 RimAccessories 目录，搭配 [中文介绍](Steam-zh-CN.txt) 和 [English description](Steam-en.txt)。发布页添加 Harmony 为必要依赖。
4. 版本更新时同步 About.xml、程序集版本和更新记录。保留已发布模组的本地 PublishedFileId.txt 供后续原条目更新，避免随下载包分发。

## English

Run the build above in PowerShell 7. Use your own game and dependency paths. Omit -Test and -Cecil for a normal build. Tests use the .NET 10 runtime and a temporary assembly copy with two static initializers disabled. The public suite runs 105 checks plus two optional AlienRace checks and one optional Magic Storage check. The local layer snapshot is omitted.

Before publishing, test the real Gear tab on multiple UI scales, a full save/load cycle, a restricted item, lost limbs and prosthetics, drafted overflow and locked items, inventory transfers and reactivation of missing mods. Never publish game assemblies, local fixtures or the Steam publication ID.
