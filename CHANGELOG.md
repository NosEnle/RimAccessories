# 更新记录 / Changelog

## 0.1.7 Beta

- 已检测配件在自动穿戴时遵循穿戴者当前的原版服装方案。原版筛选器检查具体物品，包括品质、耐久和特殊筛选条件。
- 途中切换或修改方案后，已不符合条件的自动穿戴任务会停止。手动强制穿戴保留原有槽位、数量和种族检查。

Automatic wear now checks the wearer's current apparel policy for each detected accessory. An in-progress order stops if the item becomes ineligible. Manual force wear keeps the existing slot, copy and race restrictions.

## 0.1.6 Beta

- 复核后的分类直接作为当前方案的默认建议，移除单独创建复核方案的入口。保留所有已有方案。
- 重新检测和普通应用推荐会跳过已配置或已明确恢复的物品。要替换已有配置，可在编辑窗口确认「使用默认推荐」。
- 识别出的单颈部颈饰继续自动追加。绮罗暗器的免占槽规则保持不变。

Reviewed defaults now work in the active profile. Rescanning and applying recommendations preserve saved rules and explicit resets. To replace an existing assignment, confirm Use default recommendation in the editor. Existing profiles remain available.

## 0.1.5 Beta

- 综合名称、装备层与覆盖部位给出建议。内置 666 条结果，未收录的物品使用通用判断。仅识别为颈饰的单颈部装备自动加入颈部槽。
- 新增「按复核结果新建方案」，在副本中应用已检测的匹配项。原方案及容量设置保留。
- 四件箭袋与弹药配件归腰带。绮罗暗器飞镖、飞刀免占槽，可与彼此和其他腰部配件同时穿戴。

Added 666 reviewed outcomes and combined name, layer and coverage suggestions. Try reviewed rules in a separate profile. Four ammunition items use Belt. Kiiro darts and throwing knives coexist with waist accessories and consume no slots.

## 0.1.4 Beta

- 装备管理、库存和其他配件按实际覆盖部位组合分组。库存支持搜索部位名称和内部标识，也可按单一部位筛选。
- 槽位建议根据覆盖信息生成，不再依据装备名称猜测。已保存的穿戴规则保持不变。

Group gear by covered body regions and filter stock by any one of them. Coverage now drives suggestions without replacing saved rules.

## 0.1.3 Beta

- 人物饰品面板和游戏内「装备管理」增加「查库存」。按需检索当前地图的储区、货架、装备架及支持的储物容器。支持物品和储区搜索、坐标、详情与刷新。
- 空槽选单同时查看库存和地面物品。魔法存储单元中的装备可查询，穿戴前需先取出。

Search accessories in current-map storage. The slot picker also lists loose items. Magic Storage support is read-only.

## 0.1.2 Beta

- 九种内置分类的单体数量和部位数量均默认为 1。新方案及「重置预设数值」采用新值，已保存方案保持原样。
- 首次进入游戏时发送中英文设置引导信，说明如何检测装备、修改槽位和查看面板。旧版本升级后补发一次，同一份模组设置下切换存档或方案不会重复发送。

All nine presets now default to one slot on one part. A one-time setup letter now appears in new or existing games. The receipt is shared across saves and excluded from exported profiles.

## 0.1.1 Beta

- 展开的重复分类独占整行，后续单格饰品从下一行开始。
- 扫描和加载已有种族列表时都过滤普通尸体及异常尸体。
- 「项链」更名为「颈部」，保留 RA_Neck 标识及已有规则。请在当前方案重新检测一次。仅覆盖颈部的物品跨层识别，未自定义、未明确恢复的物品自动以追加模式占用一格颈部。多部位装备继续按原层筛选并提供建议。

Expanded groups now end on their own row. Corpse definitions are hidden from race settings. Scan again to assign neck-only items across layers to the renamed Neck category. Existing overrides remain intact.

## 0.1.0 Beta

首个测试包，面向 RimWorld 1.7。需求规格版本为 V1.4，分享方案格式为 1。

- 人物装备页右侧的独立饰品面板，支持方格操作、折叠、尺寸调整和滚动。
- 手动检测，按层和部位筛选，支持批量编辑、多槽占用和重复限制。
- 九类初始槽位，支持自定义分类、全局和种族数量、残缺及义肢恢复。
- 超额警示、锁定保护、按穿戴顺序卸入背包。
- XML 分享方案、简体中文、English、第三方 Def 和 C# 接口。

Initial beta for RimWorld 1.7 with a separate gear panel, configurable slots, anatomy-aware capacity, protected overflow handling, shareable profiles and integration hooks.
