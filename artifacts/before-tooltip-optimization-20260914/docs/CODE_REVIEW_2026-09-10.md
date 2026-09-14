# 0.18.0 代码与文档审查

后续状态（2026-09-11）：以下六项优先问题已在 0.18.1 完成代码修复，等待实机确认，详见 [修复与验收记录](REGRESSION_0.18.1.md)。本报告保留审查时的证据和行号。

审查日期：2026-09-10。范围：项目源码、构建配置、维护脚本、README、docs、数据清单与资源引用；另以本机 SPT 4.1 客户端程序集、任务数据库和 Dynamic Maps 地图定义交叉核对。

结论：当前版本可正常构建，但存在需要修复的显示语义和生命周期缺陷。代码已经出现职责集中、重复实现和文档累积的问题，适合在修复缺陷后分步整理。没有依据认定需要整项目重写。

本轮只新增本报告，没有修改运行时代码、部署插件或启动游戏。下面区分实际方法调用验证、源码可确定的缺陷，以及需要实机确认的风险；构建通过不代表 UI 回归通过。

## 已执行的验证

| 项目 | 结果 |
| --- | --- |
| Debug 构建，`DeployToGame=false` | 0 warning / 0 error |
| Release 构建，`DeployToGame=false` | 0 warning / 0 error |
| 编译 DLL 的战斗比较符方法 | 确认 `LessOrEqual` 返回 `≥`，见问题 1 |
| 编译 DLL 的地图名称补全、转移名称匹配方法 | 确认起点与终点被混入同一候选集、反向转移名称也匹配，见问题 3 |
| 当前客户端 `ECompareMethod` 反编译 | JSON `<=` 映射为 `LessOrEqual`，确认问题 1 影响真实数据 |
| 5 个项目 JSONC 文件 | 均可解析 |
| 26 条推荐配装 | 任务 ID 和 RequiredParts 配件 ID 均存在于本机数据库；不等价于已验证整枪能够提交 |
| 角色清单 images 引用 | 缺失文件 0 |
| 地点数据 | 实际 595 条记录、453 个不同目标 ID、420 个非空 zone ID |
| 重复图片 SHA-256 比对 | Pic 中 35 张 PNG 与 Data/portraits 中同名文件完全相同，合计 8,859,040 字节 |
| 版本控制 | 当前目录不是 Git 仓库，无法提供基于提交历史的 diff 或回归定位 |

构建产物 SHA-256 与 HANDOFF 记录一致：

- Debug：`99B2B7C65C2F493315CD2B6B7D1A4FEF562BA2B625E4C3E9B5A0D178C7663548`
- Release：`D89569BF4F95ABAAA4D661DDB47C9D3EB1C9741BD9722CC915B04884107333D4`

## 优先修复的问题

### 1. P1：最大射击距离被显示为最小距离

位置：`UI/CombatObjectiveTooltip.cs:1950`；调用位置 `:1730`。

`CompareSymbol` 只处理 Less、Equal 及少数符号，其他全部回退到 `≥`。分类器传入的是 `ECompareMethod.ToString()`，所以 `LessOrEqual` 必然落入错误分支；Less、More、NotEqual 也没有保持原始比较语义。

直接调用当前 DLL 的实际输出：

| 输入 | 当前输出 | 应有输出 |
| --- | --- | --- |
| Less | ≤ | < |
| LessOrEqual | ≥ | ≤ |
| More | ≥ | > |
| MoreOrEqual | ≥ | ≥ |
| Equal | = | = |
| NotEqual | ≥ | ≠ |

真实受影响样本：The Tarkov Shooter - Part 3，目标 `5bc47e3e86f7741e6b2f3332`，要求 `<=25`；Decontamination Service，目标 `5c1b778286f774294438b536`，要求 `<=60`。当前结构化提示会引导玩家在错误距离执行任务。

建议：统一使用已经完整处理六种枚举的比较符实现，保留枚举语义；加入六种比较方式的表驱动测试，并回归上述两个任务。

### 2. P2：炮击跨地图导航持有会被任务行清空的列表

位置：`UI/ObjectivePreviewController.cs:2273`、`:2927`；`Integrations/DynamicMapsBridge.cs:588`、`:744`、`:2705`。

`FocusMap` 把 `_artilleryAreas` 原列表传给 `TryFocusAreas`，后者又将同一引用交给切页协程。任务页关闭后，Close Patch 调用 `ResetPresentation`，其中 `_artilleryAreas.Clear()` 会清空这份列表。地图会话直到协程完成切页后才复制候选，复制时已可能没有任何元素，只能回退到 initialArea。

结果：第一张图仍可能出现边界，但“下一炮击地图”不出现，手动切到其他炮击地图后没有对应范围。另一个需要核对的时序是页面同步关闭：`TryFocusAreas` 返回前还使用 `areas.Count` 求模，列表此时若已清空会出现除零风险。

建议：在任何切页操作之前建立导航请求快照，复制区域列表并固定数量、索引；随后协程与地图会话只使用快照。实机分别测试商人任务页和角色任务页进入“赴汤蹈火”地图，再浏览全部炮击地图。

### 3. P2：转移点把起点和终点混为允许地图，可选中反向路线

位置：`Conditions/ObjectiveClassifier.cs:36`、`:890`；`Integrations/DynamicMapsBridge.cs:1309`、`:1483`。

对包含 Extraction 动作的条件，分类器也无条件把描述中的所有地图名称并入 MapInternalNames。转移条件描述同时包含起点和终点，而 `TryResolveTransitMarker` 会遍历这两张地图；`TransitMarkerMatchesDescription` 只判断标记终点名称是否出现在整句描述中。

直接调用 DLL 验证：

- 结构化起点 Woods + “使用转移功能从森林转移到储备站”，候选地图变成 Woods、RezervBase。
- `TransitMarkerMatchesDescription("Transit to Woods", "从森林转移至储备站")` 返回 true。
- 本机储备站地图确实有 `Transit to Woods` 标记。因此若先枚举到终点地图，可定位到反向转移点。

本机真实目标包括 Special Comms 的 `66ab970848ddbe9d4a0c49ab`、Inevitable Response 的 `67499a4f03b8295863172dea`。其他双向路线也受同样逻辑影响；具体误选取决于地图定义枚举顺序。

建议：将“任务展示用地图”“转移起点”“转移终点”分开；结构化 Location 约束起点，只在起点地图内匹配终点标记。无结构化起点时不能把整句出现的所有地图直接当起点。

### 4. P2：自定义说明在普通物品和枪匠 Tooltip 中丢失

位置：`Integrations/ObjectiveGuideProvider.cs:56`；`UI/ObjectivePreviewController.cs:2336`、`:2423`。

GuideProvider 已把追加或替换后的说明写入 `_model.Description`，但正常物品 Tooltip 只拼接名称、动作、计数和 FIR；枪匠分支只拼接参数检查，也不使用这份 Description。只有物品创建失败或其他降级分支才可能看到说明。

触发方法：为有效 FindItem、HandoverItem 或 WeaponAssembly 条件配置 title、description、steps，保存后重开任务页。即使加载成功，正常预览仍不展示这些内容。这与文档宣称的通用说明接口不一致。

建议：统一 Tooltip 的说明输出入口，或把原文和自定义攻略作为明确字段传入视图，避免每个类型自行决定是否遗漏。回归追加、替换、任务级后备和 conditionId 精确匹配四种情况。

### 5. P2：Kill 图标异步回调缺少绑定版本校验，可串到复用后的任务行

位置：`UI/ObjectivePreviewController.cs:1641`；对照普通物品图标回调 `:548`。

普通物品图标使用 `_bindVersion` 拒绝旧请求，而 Kill 图标直接传 `OnKillIconLoaded`；回调只检查当前 Kind 仍为 Kill。KillIconResolver 现在会按武器条件选择不同子类别图标，所以两个 Kill 目标不一定使用同一张图。

触发条件：A 任务图标请求尚未完成，目标行被复用绑定到武器类别不同的 B；B 图标先返回、A 后返回时，旧图标会覆盖 B，同时将 `_killIconPending` 设为 false，停止后续纠正。

建议：请求时捕获 `_bindVersion` 和目标身份，回调一致时才应用；KillIconResolver.Reset 也应采用与 ItemIconCache 相同的代次令牌，拒绝卸载后的旧请求。以可控回调顺序验证 A/B 乱序返回。

### 6. P2：多区域目标只要部分命中缓存，就丢弃其他未学习区域

位置：`Integrations/AreaGeometryProvider.cs:119`、`:133`、`:150`。

`TryResolve` 收集到任意缓存区域后立即返回 BuildLearnedPreview，不再为其他 zone 查询静态位置。只学习到一部分区域时，Tooltip 会只画这些区域，且在它们都是 BoxCollider 时仍标为精确边界，没有提示遗漏。

真实多区域样本：Pest Control 有 2 个 zone；Long Line 有 7 个 zone。部分缓存、部分场景触发器未捕获等情况会触发该分支。

另外，BuildLearnedPreview 使用第一条记录的地图名，却没有按地图分组再合并形状；第三方跨地图 zone 目标可能把不同地图的坐标画到同一图。GeometryEquals 也不比较 CenterY，只有高度改变时不会更新选层中心。

建议：按 map + zone 逐项解析，允许同一请求同时包含精确区域与近似位置，明确未解析项；按地图分组输出，几何变更判断包含高度。用“7 个 zone 仅缓存 1 个”和“相同平面坐标、不同高度”作为独立测试。

## 需要实机或兼容环境确认的风险

这些没有被本轮证明为当前正常游戏流程必然发生的故障，不能当作已经复现的崩溃。

- **宿主销毁清理不完整**：Controller.OnDestroy 只移除 Instances；库存事件退订依赖 Close/ResetPresentation。若 UI 直接销毁而未调用 Close，事件可能继续持有旧控制器。建议把自身资源释放做成可重复调用的清理方法，由 Close 和 OnDestroy 共用；关闭单个行时也不宜无条件关闭其他行拥有的全局 Tooltip。
- **工作台状态读取失败时放行**：WeaponBuildLauncher.cs:34 仅在“成功读取且未解锁”时拒绝；找不到有效 TaskBar 或字段变化时继续打开构建页。建议优先使用当前档案/原版能力判断，读取失败显示未准备好，避免依赖失效 UI 实例。
- **导航协程没有统一取消机制**：地图、商人和藏身处跳转使用多组按帧重试。快速重复操作、手动返回或关闭模组后，旧协程可能继续执行；超时也未总是阻止后续步骤。建议导航请求代次、以真实时间计时、明确结束状态，并在每次等待后校验请求仍有效。
- **长说明无法完整阅读**：统一和战斗 Tooltip 使用 Ellipsis，无滚动正文或展开入口；统一面板高度以固定字符数估算，与实际字体、可用宽度及富文本不一致。建议用 TMP 实际排版测量，超长正文提供可读的展开方式，分别检查中文、英文和 UI 缩放。
- **实时位置缺少所属地图**：TryResolvePositions 将运行时位置写成 MapInternalName=null，后续只在候选地图列表为空时使用当前战局地图。多地图条件可能在另一候选地图上应用本局坐标。建议在解析实时位置时直接携带当前战局地图，并验证跨地图任务。

## 代码体量与优化方向

统计包含空行、注释，共 33 个 C# 文件、15,625 行。

| 文件 | 行数 | 当前聚集的职责 |
| --- | ---: | --- |
| UI/ObjectivePreviewController.cs | 2,979 | 行生命周期、各种按钮、异步图标、库存计数、枪匠评估、说明格式化、导航发起 |
| Integrations/DynamicMapsBridge.cs | 2,949 | 软依赖反射、坐标解析、撤离与转移匹配、页面导航、返回任务、地图覆盖层 |
| UI/CombatObjectiveTooltip.cs | 2,204 | 战斗布局、装备判定、配件分页、角色轮换、身体图、说明格式化 |
| Conditions/ObjectiveClassifier.cs | 1,008 | 分类优先级和多套重复条件树遍历 |
| UI/UnifiedObjectiveTooltip.cs | 890 | 文本解析、布局、图标、分页、指针定位 |

前三个文件合计 8,132 行，占 52.0%。问题主要是职责和重复逻辑，并非行数本身。比如比较符已有多份实现，其中恰好一份出现语义错误；分页和 UI 基础控件的重复也增加了同步修复成本。

建议按以下次序做小步优化：

1. **先提取规则与状态逻辑**：比较符、条件树访问器、库存匹配、枪匠参数评估。让 Controller 只协调绑定和展示，纯逻辑能够脱离 Unity 场景测试。
2. **拆分地图联动职责**：独立坐标解析、Dynamic Maps 反射适配、页面导航会话、覆盖层会话；商人/藏身处的返回导航不应继续借用地图类作为通用工具箱。
3. **合并重复的分页与 UI 工厂**：装备页和武器配件页可共享数据结构与分页槽位控件；统一颜色、边框、文本和 Image 创建。保留战斗和普通 Tooltip 各自有意义的内容布局。
4. **减少不必要的重建**：OnSettingChanged 对任何设置都重建隐藏目标和全部预览，包括只开关详细日志。按设置种类定向刷新；已关闭的对象池行不应被 RefreshAll 重新绑定并订阅库存事件。
5. **优化明确的热点**：库存三个事件目前对每个目标立即重算，可集中标脏并在一帧内合并；地图解析多处重复查找反射成员，可按程序集缓存；AreaGeometryProvider 在绑定、悬停、点击时都可能全场景扫描，应复用本局索引；TooltipPointerFollower 每帧创建 Vector3[4]，可改为实例缓存。收益应以 Profiler 测量，不预先承诺帧率提升。
6. **清理维护资源**：Pic 下 35 张完全重复 PNG 约 8.45 MiB，项目构建只使用 Data/portraits。确认没有外部维护流程依赖 Pic 后可移除重复源。下载脚本写死 ffmpeg 路径且另维护一份图片 URL 表，可改用参数/PATH 和统一清单。这些主要改善仓库体积与维护，不会直接减少当前运行时加载量。

已经合理的部分应保留：Harmony Patch 边界较薄；Dynamic Maps 是软依赖；物品图标已按模板去重并控制并发；普通图标已有绑定代次；多数关键条件计数复用原版判定；出售目标没有为数千模板生成 UI；自定义攻略部署有防覆盖保护。

## 文档应修正的地方

- HANDOFF.md:91 仍称多物品只显示首个和 +N，与当前四格分页缩略条矛盾。
- COMBAT_PREVIEW.md:3 仍称当前版本 0.12.0；HANDOFF.md:174 的“至多五个”也与四格实现不一致。
- HANDOFF.md:144、PROJECT_STATUS.md:22 等仍写 594 条位置、452 个目标；当前数据实际为 595 / 453。
- HANDOFF 与 PROJECT_STATUS 混放当前规则和已撤销的 0.13.5/0.13.6 FIR、Unicode 实验；“尚待验证”清单中同时保留互斥要求，接手者容易按旧行为验收。
- 当时的 `TECHNICAL_PLAN.md` 含大量已过期 MVP 描述，已在 0.25.0 文档整理中删除；当前约束以 `HANDOFF.md`、`PROJECT_STATUS.md`、`COMBAT_PREVIEW.md` 和 `SERVER_COMPANION.md` 为准。
- “全部稳定类型已分类”与“语义完整并已实测”要分开记录。敌人装备仍只保留组数等已知限制，应继续明确列出。
- 地点来源说明 Data/NOTICE.md 没有像 portraits/NOTICE.md 一样进入构建产物复制清单，发布打包时应补齐来源文件。

建议 README 保留安装、当前能力和边界；HANDOFF 只保留真实结构与当前约束；历史版本移到 CHANGELOG；将验收清单整理成独立矩阵，标记未测、通过、失败及对应版本。

## 建议执行顺序

第一批：修复距离比较符、炮击导航快照、转移方向、自定义说明和 Kill 图标回调；每项有对应回归样本。

第二批：修复部分区域缓存策略和清理/导航取消机制；补充边界输入测试与快速切页回归。

第三批：整理版本控制、现行文档和测试矩阵，再逐步拆分大类、统一组件、合并库存事件刷新。每次重构保持范围小，避免同时改变布局、条件规则与导航行为。

实机仍需覆盖 SPT 4.1.3、Dynamic Maps 开/关、商人/角色两种入口、Fika 房主/客户端、不同分辨率与 UI 缩放。本轮没有启动游戏，因此没有把这些项目标记为通过。
