# Kill / Shot 战斗目标实现说明

更新时间：2026-09-14。战斗预览首版对应 0.5.3，当前项目版本：0.26.2。

## 当前覆盖

当前 SPT 4.1.3 `quests.json` 中统计到 `Kills` 283 条、`Shots` 3 条。二者在客户端均落到 `ConditionHit` 系列：`ConditionShots` 分类为 Shot，其他 `ConditionHit` 分类为 Kill。

分类器会先递归展开 `ConditionCounterCreator.Conditions` 和 `ChildConditions` 寻找战斗核心条件，再判断 Item/Map。因此一个同时含 `Kills + Location` 的目标会显示为 Kill，并把 Location 视为任务文字中的范围限制，不会误显示成纯地图按钮。

当前抽取到 `CombatObjectivePreview` 的字段：

- `target`、`savageRole`、目标数量；
- `bodyPart`；
- `distance.value` 与 `distance.compareMethod`；
- `weapon`、`weaponCategories`，以及反射读取的可选 `weaponCaliber`；
- `weaponModsInclusive` / `weaponModsExclusive` 的完整模板 ID 组合；
- `enemyEquipmentInclusive` / `enemyEquipmentExclusive` 组数；
- `enemyHealthEffects` 数量；
- `daytime.from/to` 与 `resetOnSessionEnd`。

目前 Tooltip 会展开玩家自身装备与武器配件；敌人装备和健康效果仍只显示限制组数。原版本地化 `FormattedDescription` 始终附在底部作为准确性兜底。

## Kill 表现

- 任务目标原图标左侧显示独立入口，不占用原图标；入口优先使用跳蚤市场/手册根武器分类的原生 Sprite，无法加载时才显示深红色 `K`；
- 当 `bodyPart` 非空时，入口按 F12“缩略图轮换间隔”在武器分类图和红绿人体图之间轮换；身体素材暂不可用时保留武器分类图，不影响目标行；
- 鼠标进入时创建 `ObjectsPreview.CombatTooltip`，离开、任务行回收、F12 刷新或插件卸载时销毁；
- 左侧通常显示角色图；有 `bodyPart` 限制时追加“要求命中部位”人体页，并与区域图、原生自身状态图标页轮换。状态条件的 `BodyParts` 只作为文字说明，不再额外生成容易混淆的状态人体页；
- 有明确 `weapon` 模板时，底部通过 `ItemFactory.GetPresetItem` 获取游戏默认预设的克隆，再用 `ItemViewFactory.GetItemSpriteAsync` 显示完整武器图标；每页最多四个 84px 槽位，超过四个时分页轮换；没有默认预设时游戏会自动回退到基础模板；
- 武器配件限制按原版“组内全部满足、组间任选一组”语义显示；必须/禁止配件均有本地化文字与每页四格缩略图，禁止项带红叉；163 个原版任务引用的配件 ID 均已核对为有效物品模板；
- 缺失角色清单或 PNG 时显示 `KILL` 文字降级，不影响任务页。
- `target=Any` 且没有 savageRole 限制时，文字本地化为“任意”，左侧每个轮换周期随机换一张人物示意图；具体角色目标不参与随机轮换。

`Data/combat_portraits.jsonc` 是外置映射清单。查询优先级为 `savageRole`，其次为 `target`。一个角色的 `images` 可以配置多个通用文件；当前实现根据 `conditionId|weaponTemplateIds` 的稳定哈希选择，因此相同任务始终显示同一变体。清单还支持 `variants`，每项可用 `weaponTemplateIds` 或 `weaponCategoryIds` 绑定图片；命中任务武器规则的变体优先于通用图片。以后取得同一 Boss 持不同武器的合法图片时只需更新清单和 PNG，不需要重新编译 DLL。

当前资源覆盖 PMC、Scav、Rogue、Raider、主要 Boss，以及资料页提供了独立图片的多类 Boss 随从。维护脚本为 `tools/fetch_combat_portraits.py`。图片版权与分发注意事项见 `Data/portraits/NOTICE.md`；公开打包前必须重新核对授权。

## Shot 表现

- 30px 入口直接显示身体部位概览；
- 悬停面板显示更大的身体图和完整条件；
- 从战局 HUD 的 `EFT.UI.CharacterHealthPanel` 只取得七个 `BodyPartImage._bodyPartImage` 原生 Sprite，不复制 `_background`；
- 用七个部位的联合边界重新归一化坐标，避免底图与部位图外观、位置不匹配；
- 要求命中的部位固定使用红色，其余部位固定使用绿色，无视玩家健康配色设置；
- 原生健康面板/Sprite 尚未加载时使用内置七部位备用图，原生素材可用后继续复用 HUD Sprite；
- `Common` 按“任意部位”处理并将全部部位标红；空 `bodyPart` 表示没有指定命中部位，保持全部绿色。

## 关键文件

- `Models/ObjectivePreviewModel.cs`：`Kill`、`Shot` 与 `CombatObjectivePreview`；
- `Conditions/ObjectiveClassifier.cs`：递归发现 `ConditionHit` 并抽取限制；
- `UI/ObjectivePreviewController.cs`：战斗入口及悬停事件接线；
- `UI/CombatObjectiveTooltip.cs`：面板、武器图标、身体图；
- `Integrations/CombatPortraitProvider.cs`：清单、外置纹理和变体选择；
- `Data/combat_portraits.jsonc`：角色/目标/图片映射；
- `Data/portraits/`：外置 PNG 与来源声明；
- `tools/fetch_combat_portraits.py`：资源维护脚本。

## 游戏内回归矩阵

至少覆盖以下场景：

1. 普通 Scav、任意 PMC、指定 USEC/BEAR；
2. Boss 本人、Boss 随从、Rogue、Raider、邪教徒；
3. 指定武器、多把可选武器、仅武器类别；
4. 头部、多部位与无部位限制的 Kill；确认仅前两者在任务行的武器分类图和人体图之间轮换，Tooltip 左侧也加入人体页；
5. 头部、左右手、左右腿、多部位与无部位限制的 Shot；
6. 最小/最大距离、昼夜、单局完成和敌方装备限制；
7. 连续快速切换任务、关闭商人、F12 刷新，确认没有残留 Tooltip 或异步武器图标串到新任务；
8. 未打开过“健康”页与打开过“健康”页各测试一次，记录 Shot 使用原生图还是降级图；
9. 临时移走一个角色 PNG，确认只降级为文字且后台没有重复刷屏；
10. Fika 房主与客户端分别回归一次。

## 已知边界

- 这是首版运行时实现，已通过编译和资源一致性检查，但必须经过游戏内 UI 回归；
- 对复合条件只抽取第一个 `ConditionHit` 作为核心动作；如果 Mod 自定义任务在同一目标里放入多个独立击杀核心，需要扩展模型为列表；
- `Any` 目标使用随机人物示意图而不是绑定某个角色；清单完全不可用时才退回 `KILL` 文字。
- 角色名称目前来自清单，尚未接入游戏本地化；
- 只有写入 `variants` 武器规则的图片才会保证与任务武器语义匹配；普通 `images` 数组仍只是按任务与武器集合稳定选图。
