# SPT Objects Preview

当前版本：**0.26.2**（优化战斗 Tooltip 的武器、配件与装备缩略图加载优先级，并为武器轮播增加预取和就绪保护）。

本轮实现与实机操作见 [0.26.2 验收清单](docs/REGRESSION_0.26.2.md)。服务端设计与降级边界见 [服务端伴随组件](docs/SERVER_COMPANION.md)。旧清单保留此前记录。

为 SPT 任务界面增加“目标详情预览”的客户端 Mod。指定撤离目标会匹配 Dynamic Maps 静态撤离标记并精确居中；多候选物品 Tooltip 除左侧大图轮换外，还会显示四格一页的候选缩略条。战斗与安放目标可从本地化描述补全结构化条件遗漏的地图；只有区域 ID、尚无局外坐标的安放目标仍会提供地图入口，并在进入相应战局后使用实时坐标。WeaponAssembly 可从条件内明确配件生成通用推荐，额外 JSONC 配方覆盖只给参数、不指定配件的目标。

> 如果要让其他 AI 或开发者接手，请先阅读 [AI 接手指南](docs/HANDOFF.md)。其中包含当前真实代码结构、导航实现、测试清单、反射兼容点和下一步优先级。

## 当前结论

- 主体仍是 **BepInEx 客户端插件**；0.23.x 建立可选 SPT 服务端伴随组件、可靠传输与目标 ID/zone 绑定；0.24.0 增加公共区域源注册、框架无关公开方法发现和严格 JSON/JSONC 兜底；0.24.1 修复旅行点缩略图和关联任务头像。未安装服务端组件时客户端功能照常降级。
- SPT 4.1 客户端的 `EFT.UI.QuestObjectiveView.Show(...)` 已经收到当前 `EFT.Quests.Condition`，可直接读取本地化后的 `FormattedDescription`、物品模板 ID、目标数量和子条件。
- 物品图标可复用游戏自己的 `EFT.ItemFactory`、`ItemViewFactory` 或 `ItemIconView`，不需要自行解析 bundle。
- 游戏物品图标生成器共用同一预览相机；不同模板的实际渲染必须串行，避免多候选页出现有 Sprite 引用但像素为空的格子。
- 0.26.2 的串行图标队列会优先处理当前可见的战斗 Tooltip 缩略图，并低优先级预取下一页；武器页在图片就绪前显示本地化短名称，加载完成后再开始轮播计时，异常素材最迟 8 秒放行。
- 一个目标接受两种及以上物品时按 F12 配置的间隔自动轮换，悬停暂停；创建枪械预览时优先使用游戏默认预设，避免只显示枪身/机匣。
- 攻略文案、地点坐标和第三方覆盖当前可使用客户端 `data/*.jsonc`；第三方任务的精确区域若要免手工维护，应由可选服务端伴随组件从所有 Mod 加载完成后的最终任务/地点数据库导出，客户端保留现有降级路径。
- Dynamic Maps 联动只在检测到 `com.mpstark.dynamicmaps` 后启用；战局内优先读取已加载触发器的实时坐标，战局外使用内置离线坐标表，在地图界面显示临时任务标记并自动切换地图、楼层和居中。
- 任务到地图的页签切换直接调用原版 `TabGroup.SelectionChangedHandler`；地图页会显示“返回任务”，恢复来源商人、任务页签和任务选择。
- `Kills`/`Shots` 会优先于其内部的 `Location` 限制分类，避免战斗目标被误识别为纯地图目标；带 `bodyPart` 限制的 Kill 会在任务行的武器分类图与红绿人体图之间轮换，Tooltip 左侧也会在角色图与人体图之间轮换。Shot 继续直接显示人体图。已加载战局 HUD 时复制 `CharacterHealthPanel` 的七个原生 `BodyPartImage` Sprite；菜单尚无 HUD 素材时改用内置七部位备用图，保证人体页不会被删除。非目标固定绿色、目标固定红色。
- `WeaponAssembly` 在条件直接给出 `containsItems` 时自动生成推荐；只给参数的任务则从 `data/weapon_build_recommendations.jsonc` 读取配方。点击齿轮先检查工作台，再打开原版 `EditBuildScreen`；悬停从仓库同型号枪中选择达标项最多的一把并逐项标绿。只有通过原版完整装配判定的武器才计入“可提交”。当前数据覆盖 25 个原版枪匠任务与“人间地狱 - 1”，第三方任务可按任务 ID 与可选 condition ID 扩展。
- Kill/Shot 同级的 `ConditionEquipment` 会递归收集到战斗 Tooltip；必须/禁止组合以四格一页轮换，禁用页每格带红色叉号，状态直接调用原版 `ConditionEquipmentProgressChecker` 按玩家当前装备实时判断；不符合时列出冲突禁用装备或最接近组合缺少的装备。
- Kill/Shot 的 `weaponModsInclusive / weaponModsExclusive` 会保留完整组合；Tooltip 用本地化文字和每页四个原生配件缩略图展示，消音器等大量可选项自动轮换，需要同时安装的组合保持组内 AND，机械瞄具任务的禁用瞄具页带红叉。
- 战斗要求轮播格采用固定语义色：禁止为红色，唯一明确允许/要求为绿色，任选其一、多个可选组合或必须同时装备为黄色；当前装备是否达标则继续单独使用绿/红文字。
- `SellItemToTrader` 使用商人头像作为缩略图，叠加原版 Merchant 任务徽标和已出售/需求数量；Tooltip 显示指定商人、实时条件计数、任务接受模板规模，以及仓库内实际符合条件的物品与数量，不会把单个条件中数千个模板逐个轮播。
- F12 可独立调整进度类头像/图标方框大小（30–72，默认 46），不影响普通信息按钮与战斗缩略图。
- Mod 创建的物品、地图、动作、进度、出售、枪匠按钮和错误提示统一使用与 Kill/Shot 相同配色的大型深色面板并跟随鼠标；当前缩略图可用时会在面板左侧放大展示，原版游戏自身 Tooltip 不受影响。
- 0.26.0 将条件解析改为“主预览 + 条件模板组合”：33 种当前任务条件都有注册模板；复合目标自动显示简洁的条件组合、失败风险、解锁依赖和单局限制，任务原文退到末尾供核对。未知 Mod 条件会显式标出类型名，不会静默丢失。
- `Skill`、`TraderLoyalty`、`TraderStanding` 与 `HideoutArea` 使用独立进度预览：小格只放原版技能图标、商人头像或藏身处设施图标，悬停显示当前档案值、比较符号、要求值与达标状态。
- 顶层 `Quest` 完成条件显示关联任务名称、发布商人头像、当前/要求状态与实时符合结果；Arena 模式、对局名次和队内名次会从复合条件中提取为结构化说明。`UnderArtilleryFire` 与 `GlobalVariableValue` 也有专用进度格，不再退回通用 `i`。
- 任务级 `Fail` 条件会递归解析 `UseItem`、`Kills` 与 `ExitStatus`；医疗物品使用、击杀指定角色及异常离场等真实失败风险会显示在目标 Tooltip。
- 战斗文案提到“附近/周围/around/near”等具体区域、但条件没有 `ConditionInZone` 时，会明确提示游戏实际只判定整张地图，不生成伪造的区域缩略图。
- 自身状态要求优先使用 EFT 原生效果图标；状态作用部位不再生成独立人体轮播页，人体图只表达真正的命中部位。原版兴奋剂 Buff 名称从物品模板动态本地化。
- `UnderArtilleryFire` 会直接读取原版计划炮击配置，Tooltip 左侧轮换各地图的精确旋转边界；地图按钮可在 Dynamic Maps 整图上画出橙红色炮击区并依次切换地图。这类范围不依赖 Collider 学习。
- `data/objective_guides.jsonc` 允许玩家按任务 ID、可选目标 ID 追加或替换自定义说明/步骤，重开任务页即可重载，不需要服务端 Mod。
- `Kills`/`Shots` 中的 `ConditionInZone.zoneIds` 会保留到预览模型；安装 Dynamic Maps 时，左侧媒体区按 1.5 秒在人物/身体图和裁剪地图之间轮换。战局内从 `TriggerWithId` 的 Collider 投影真实边界并写入 `BepInEx/config/ObjectsPreview/area_geometry.learned.json`，之后局外使用同一边界；尚未学习的区域只显示橙色静态中心点并明确标注近似。
- 区域战斗目标的行缩略图带独立地图钉，点击后直接打开 Dynamic Maps、切换对应地图/楼层并居中区域。进入任意战局约 8 秒后会自动扫描当前地图中 38 个原版 Kill/Shot 区域 ID，无需接受或显示相应任务。
- 普通地图入口悬停时也会在 Tooltip 左侧显示裁剪地图和目标标点，多个地点自动轮播；地图、枪匠按钮与物品格横向分列，按钮之间留出间距。没有坐标或地图图片时保留原图标和文字。
- Kill 的 `Any` 显示为“任意”，并随机轮换角色图片；任务要求武器每页最多显示四个 84px 槽位，超过四个时轮换并显示当前范围/总数。
- Kill 入口优先通过 `RagfairIconsLoader` 使用 `/files/handbook/icon_weapons.png`；加载器尚未初始化时读取本机 SPT 自带的同一资源，均失败才回退为 `K`。
- `LeaveItemAtLocation` / `PlaceBeacon` 会显示目标物品、仓库持有数、操作时间和地图入口；持有物品不会被误判为已经完成放置。`LaunchFlare` 与撤离组合目标会显示专用动作入口和结构化 Tooltip。

## MVP 交互

1. 打开商人任务详情。
2. 每个可见目标左侧出现预览入口。
3. 物品目标显示类似任务奖励的物品格；多个可接受物品默认每 1.5 秒轮换并在悬停时暂停；鼠标悬停显示名称、数量、是否需战局中找到等，双击打开当前物品的原生详情。
4. 地点目标在安装 Dynamic Maps 时显示地图按钮；局外也可打开对应地图、显示临时任务标记并定位，且不会向战局 HUD 添加标记。
5. Kill 目标悬停显示角色图、数量和武器/距离/时间等限制；若指定击杀部位，任务行及 Tooltip 左侧会额外轮换红绿人体图。Shot 目标直接显示身体部位图，悬停展开完整条件。
6. 无法解析的 Mod 自定义条件仍显示原版目标文字，不影响任务接受、提交或完成。

## 文档入口

- [产品范围与验收标准](docs/PRODUCT_SPEC.md)
- [AI 接手指南](docs/HANDOFF.md)
- [开发路线图](docs/ROADMAP.md)
- [当前实现状态](docs/PROJECT_STATUS.md)
- [任务目标类型目录](docs/OBJECTIVE_TYPE_CATALOG.md)
- [Kill / Shot 实现与测试说明](docs/COMBAT_PREVIEW.md)
- [WeaponAssembly 推荐配装说明](docs/WEAPON_ASSEMBLY.md)
- [炮击区与自定义任务说明](docs/ARTILLERY_AND_OBJECTIVE_GUIDES.md)
- [可选服务端伴随组件](docs/SERVER_COMPANION.md)

## 当前开发方向

0.26.2 优先验收九种以上武器限制的战斗 Tooltip 首屏填充、后续页预取和循环稳定性，并继续检查 0.26.1 的混合撤离轮播。当前基线为 SPT 4.1.3、BepInEx 5.4.23.5、服务端 .NET 10。

## 构建

项目使用 .NET Framework 4.7.1，并默认指向同级开发环境中的 `EFToffline - 4.1debug`。Debug 与 Release 构建默认只生成产物，不自动安装：

```powershell
dotnet build ObjectsPreview.sln -c Debug -p:DeployToGame=false
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
```

如本机路径不同，将 `GamePaths.props.example` 复制为 `GamePaths.props` 并修改 `GamePath41`。确认需要部署到测试游戏时，可将 `DeployToGame` 设为 `true`。

本机当前测试插件位于 `V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\`（DLL、地点/战斗清单、`data\weapon_build_recommendations.jsonc` 与 `data\portraits\`）。部署后必须完整重启游戏客户端。
