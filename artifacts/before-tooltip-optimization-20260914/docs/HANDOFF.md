# AI 接手指南

更新时间：2026-09-14  
当前版本：0.26.2
当前基线：SPT 4.1.3、BepInEx 5.4.23.5、Fika 2.4.1、Dynamic Maps（插件 ID `com.mpstark.dynamicmaps`）

## 当前接手快照

- 0.26.2 重构公共 `ItemIconCache` 为可提升当前可见请求的显式串行队列，保持 EFT 共享预览相机单路渲染；战斗武器页增加本地化名称占位、下一页低优先级预取、加载完成后重新计时和 8 秒异常超时。配件/装备当前页同样使用高优先级。
- 0.26.1 区分 `ExitStatus=[Transit]` 与 `ExitStatus=[Survived, Transit]`：仅转移目标继续只显示定向转移点，混合目标恢复当前地图全部普通撤离点轮播，并在能解析目的地时追加转移点。
- 0.26.0 新增 33 种条件模板注册表与非互斥组合模型；完成、可见性、失败条件分别建树，Tooltip 将失败风险、组合摘要、解锁/单局限制置顶，原文移到末尾。最终 Mod 合并库 945 个任务已自动审计覆盖。
- 0.26.0 支持 `Level` / `PrestigeLevel` 完成目标进度格，统一 Tooltip 最大高度改为视口自适应；移除对 SPT 4.1 损坏的 `Condition.ChildConditions` 反射属性读取，避免任务页批量 Harmony 警告。
- 0.25.0 新增任务级失败规则模型，递归解析原版 `Fail` 下的 `ConditionUseItem`、`ConditionKills`、`ConditionExitStatus` 并按目标地图过滤显示；关联任务仅要求 `Started` 时解释其保持语义。
- 0.25.0 对“文案声称附近/周围、条件却没有 `ConditionInZone`”的战斗目标显示结构化数据缺失警告，不伪造坐标或区域图。
- 0.25.0 状态媒体改为原生 EffectIcon：状态作用部位不再参与人体轮播，真正的 Kill/Shot 命中部位人体图不受影响；战斗 Tooltip 右侧也附加原生状态小图标。原版刺激剂 Buff 名称从 `MedsTemplate.StimulatorBuffs` 反查本地化物品名。
- 0.24.2 修正夜间工厂地点 GUID 被映射为 `factory4_day` 的错误，客户端和服务端均保留 `factory4_day` / `factory4_night`；嵌套 `ConditionLocation` 优先于任务级地图回退，Tooltip 分别显示“工厂（白天）/工厂（夜间）”。见 [REGRESSION_0.24.2.md](REGRESSION_0.24.2.md)。
- 0.24.1 将所有 `Extraction` 动作统一纳入旅行点预览，不再排除 `Transit`；路线解析覆盖“使用 A 的转移功能前往 B”等中英俄句式，未知撤离 ID 可通过本地化名称/目标文案匹配 Dynamic Maps 标记。关联任务商人头像请求按 trader ID 合并和缓存；缺失目标任务模板时从已加载商人目录和文案作无歧义推断，加载期间使用目标任务/原生任务图标，彻底移除“链”文字占位。见 [REGRESSION_0.24.1.md](REGRESSION_0.24.1.md)。
- 0.24.0 将区域输入改为多源发现：公共 `IZoneMetadataSource` 注册、严格签名/对象形状的公开 `GetZones` 约定、结构化 JSON/JSONC 兜底及 WTT internal 兼容。EternalCycle 的公开 `QuestZoneUtils.GetZones(ICloner)` 可自动命中，不含任务级硬编码；客户端成功日志新增来源计数。见 [REGRESSION_0.24.0.md](REGRESSION_0.24.0.md)。
- 0.23.3 修复元数据端点响应的 Zlib 解压路径，服务端移除未使用的多态完成条件传输，首次失败进入常规日志。见 [REGRESSION_0.23.3.md](REGRESSION_0.23.3.md)。
- 0.23.2 增加后端就绪检测和退避重试；服务端额外导出最终任务目标 ID 与 WTT zone 的关联，客户端同时按目标 ID/zone ID 建立局外坐标索引。见 [REGRESSION_0.23.2.md](REGRESSION_0.23.2.md)。
- 0.23.1 补齐 SPT 4.1 服务端加载器强制要求的唯一公开 `IModMetadata` 实现，修复 0.23.0 在路由注册前报 `did you implement IModMetadata?` 的问题；WTT 仍为可选依赖。当时的构建与替换步骤见 [REGRESSION_0.23.1.md](REGRESSION_0.23.1.md)。
- 0.23.0 已实现可选 `ObjectsPreview.Server` 只读元数据端点，客户端异步读取最终任务地图、完成条件与 WTT 注册 zone，并将位置/旋转/尺寸转换为局外地图点和精确矩形边界；缺失服务端组件时仍完整保留旧客户端降级。人体图增加菜单可用的七部位备用图，修复识别到头部条件却没有轮换页。
- 0.22.0 已为带 `bodyPart` 限制的 Kill 增加行内“武器分类图 ↔ 人体图”轮换，并在战斗 Tooltip 左侧加入“角色图 ↔ 要求命中部位图”轮换；复用既有 HUD 七部位快照与 F12 间隔，不影响普通 Kill 和 Shot。待测项见 [REGRESSION_0.22.0.md](REGRESSION_0.22.0.md)。
- 0.21.0 已完成 Debug/Release 构建，均为 0 warning / 0 error；两种配置各通过 150 条离线断言，Debug 已部署。普通地图入口复用点/区域缩略图，辅助按钮改成物品格的同级控件，Tooltip 按当前来源关闭；实机验收和部署记录见 [REGRESSION_0.21.0.md](REGRESSION_0.21.0.md)。此前撤离点轮播清单保留在 [REGRESSION_0.20.0.md](REGRESSION_0.20.0.md)。
- 此前返回任务警告修复、枪匠诊断和实机步骤保留在 [REGRESSION_0.19.0.md](REGRESSION_0.19.0.md)；0.18.x 条目同样作为历史记录与未完成的实机回归。
- `weapon_build_recommendations.jsonc` 现有 26 条配方，所有引用配件 ID 均存在；“人间地狱 - 1”推荐理论人机为 43，要求为 >=42。
- 部署没有覆盖用户的 `objective_guides.jsonc`，旧散装 `BepInEx/plugins/ObjectsPreview.dll` 不存在。
- 0.26.2 Debug/Release 客户端各通过 265 条断言、服务端各通过 29 条断言，均 0 warning / 0 error；33 种条件模板审计通过，客户端与服务端 Release 已同步部署且哈希一致。下一步先按 `REGRESSION_0.26.2.md` 验收九种武器任务的首屏填充与连续轮播，再继续 `REGRESSION_0.26.1.md` 的混合撤离点轮播。

## 先读什么

接手后建议按以下顺序阅读：

1. 本文：项目状态、关键约束、构建和下一步；
2. `PROJECT_STATUS.md`：已完成项与尚待游戏内验证项；
3. `OBJECTIVE_TYPE_CATALOG.md`：最终任务库 33 类条件、模板与各自方案；
4. `COMBAT_PREVIEW.md`：战斗条件、身体部位、区域图和媒体轮换；
5. `SERVER_COMPANION.md`：可选服务端组件、元数据来源与客户端降级边界；
6. `ARTILLERY_AND_OBJECTIVE_GUIDES.md`：炮击区数据源、自定义说明 JSONC 与跨地图测试。

## 项目目标

在不改变任务规则、进度、奖励或玩家档案的前提下，为任务目标行增加可交互预览：

- 物品目标：奖励风格物品格、原生物品图标、FIR 图标、仓库符合数量/需求数量、完成覆盖勾、双击原生检视；
- 地点目标：安装 Dynamic Maps 时显示地图入口，支持局外打开地图、切换地图/楼层、创建临时任务标记并居中；
- 战斗目标：Kill 悬停显示角色全身图、所需武器和结构化限制；指定击杀部位时，行内和 Tooltip 左侧额外轮换战局 HUD 简化人体并将目标部位标红；Shot 直接使用同一人体图；
- 其他目标：当前安全降级为通用 `i` 按钮和原始本地化条件 Tooltip，后续逐类实现专用缩略图及结构化详情；
- 隐藏后续目标：由 F12 配置控制，默认关闭，避免默认剧透。

## 当前实现摘要

### 已经可用

- `QuestObjectiveView.Show/Close` 生命周期 Patch 已完成，目标行对象池复用时会重新绑定并恢复原状态；
- 预览控件位于原版任务小图标左侧，不占用或替换原图标；
- `FindItem`、`HandoverItem` 的主要物品预览已完成；物品格左上角有地图钉按钮（0.6.0 起），存在可用坐标时可跳图定位；
- `LeaveItemAtLocation`、`PlaceBeacon` 已使用复合动作模型：显示目标物品、仓库持有数、操作时间与地图钉；持有物品不会错误触发“已完成”覆盖勾；
- `LaunchFlare`、`ExitName + ExitStatus` 已使用动作入口和结构化 Tooltip；Dynamic Maps 可用时仍可点击定位，关闭联动时保留动作说明；
- 0.7.1 已把原版任务地点 GUID 映射为 Dynamic Maps 内部地图名，并补充 `Cease Fire` 的 Klimov Street 精确坐标；撤离入口优先使用原版成功/撤离 Sprite，未加载时用绿色勾降级；
- `WeaponAssembly` 已是独立类型：命中外置 JSONC 推荐时显示齿轮按钮，检查工作台后直接打开原版 `EditBuildScreen`；悬停时使用仓库中达标项最多的同型号枪逐项评估，已达标文字标绿；
- Kill/Shot 同级 `ConditionEquipment` 已递归进入战斗模型；Tooltip 以四格分页轮换必须/禁止装备，整条条件状态调用原版 `ConditionEquipmentProgressChecker`，不会自行猜测组合语义；
- 禁止装备页的每格都有红叉；装备条件失败时，详情会复现原版玩家装备取值和类别匹配语义，列出冲突禁用项或最接近允许组合的缺项；
- Kill/Shot 武器配件条件已保留完整 `weaponModsInclusive/Exclusive`；文字和四格轮换缩略图共同显示，禁止配件带红叉，163 个原版配件模板已全部通过存在性审计；
- 战斗要求格的边框/标签语义已统一：禁用红、唯一支持绿、任选/组合黄；不要再用当前达标状态覆盖边框语义；
- `SellItemToTrader` 已成为专用类型：主图为商人头像，角标复用原版 Merchant 图标，右下显示条件实时进度；原版单条件接受 95–4118 个模板，因此设计上不创建物品轮播；Tooltip 会用目标模板 HashSet 单次扫描仓库/整理桌，按本地化名称列出实际符合物品并限制为八种；
- `Skill`、`TraderLoyalty`、`TraderStanding`、`HideoutArea` 已使用统一进度模型；小格只显示原版图标，Tooltip 从当前档案实时显示值和达标状态；
- `ObjectiveCellInput` 的普通提示统一交给 `UI/UnifiedObjectiveTooltip.cs`，与战斗面板共享深色背景、金色描边/标题和鼠标附近定位；面板优先提取当前 Item/Progress/Action Sprite 放大到左侧。只改本 Mod 输入组件，不 Patch 原版全局 Tooltip；
- 0.13.1 起普通与战斗面板都挂载 `TooltipPointerFollower`，在 `LateUpdate` 中跟随鼠标并避让屏幕边缘。临时完整枪械预设的原生详情可能在窗口已出现后对无 Owner 的配件槽抛异常；`InspectItem` 仅识别该固定异常文本并按成功处理，不能宽泛吞掉其他检视异常；
- 0.13.2 的共享定位以“面板左下角在鼠标右上方 10px”为默认方向；不要恢复为“面板左上角在鼠标右下方”，后者会在任务列表底部触发大幅度垂直钳制。
- 0.13.3 进一步改为屏幕像素定位后再用 `ScreenPointToWorldPointInRectangle` 回写，解决部分 EFT Canvas 本地坐标方向/缩放导致的错误；地图显示名由 `DynamicMapsBridge.BuildMapDisplayNames` 统一本地化和去重，不要直接输出 `MapInternalNames`。
- 0.13.5 的 FIR 不再放大原版小图：`FirIconResolver` 用几何路径生成 256px 金色发光圆环勾 Sprite，任务行和统一 Tooltip 共用。卸载时必须调用 `FirIconResolver.Shutdown()` 释放运行时 Texture/Sprite。
- 0.13.6 修正上述程序图标的透明度计算：Unity `Mathf.SmoothStep(from, to, t)` 返回的是 from/to 间插值，不能直接当 0–1 阶跃；现由 `Smooth01` 先归一化。战斗详情的数量和时段使用单色 Unicode 符号，需在游戏内确认当前 TMP 字体包含字形。
- 0.13.7 根据实机观感撤销程序生成 FIR，恢复 `QuestItemViewPanel._foundInRaidSprite` / 物品视图中的游戏原生 Sprite。战斗数量与时段不再使用 Unicode 符号，改成独立徽章；数量徽章复用 `StaticIcons.GetQuestIcon(condition)`，时间徽章用日间金/夜间蓝的边框和色条。
- 0.13.8 战斗摘要徽章不再依赖 Unity `Outline` 绘制框线，改成框内四条独立 Image 边线，修复实机中底边被裁剪/不显示。
- 0.14.0 新增通用 `StatusObjectivePreview`，递归保留 `HealthEffect`、`HealthBuff`、`Time` 子条件，不会覆盖 Kill/Shot、地图或动作主类型。0.25.0 已将旧的“状态作用部位人体图”改为原生状态效果图标；人体图现只用于真实 Kill/Shot 命中部位。
- 0.14.1 将无离线坐标时的地图摘要标题由“已识别地图”改为“地图要求”。统一 Tooltip 的 HealthEffect 使用结构化状态行；`HealthEffectIconResolver` 直接读取原版 `StaticIcons.EffectIcons.EffectIcons` 类型字典，因此脱水图标与战局 HUD 的 `EffectIcon` 完全同源，取图失败时只降级为文字。
- 0.14.2 普通与战斗 Tooltip 的标题改用 `ScrollingTitle` + `RectMask2D`：仅溢出时在两端停顿并往返滚动。武器配件已有四格轮播时，正文不再重复列出完整“禁止/必须安装”名称；Shot 任务行人体由 27×28 调整为 24×32。地图入口标题统一为“点击在 动态地图 中查看”。
- 0.14.3 补齐状态图标链路：统一 Tooltip 的 HealthBuff/Time 也使用结构化行；冻伤读取 `IFrostbite`，Obdolbos 读取 `IStimulatorBuff`，时间条件在游戏没有独立时钟 Sprite 时复用当前原版任务类型图标。Kill/Shot 的纯 Buff 条件会新增原生状态图标页并与角色/区域图按现有间隔轮换。
- 0.14.4 战斗 Tooltip 的每条“所需增益”改为文字后紧跟原版 Buff Sprite；定位使用 TMP 实际字形坐标而非固定偏移。左侧 Buff 页按素材原始像素尺寸显示（只允许缩小、不放大），减少低分辨率原图被拉伸后的模糊。无离线坐标提示统一为“暂无坐标收录，请在战局中查看”。
- 0.15.0 补齐完成页剩余专用分类：7 条顶层 `Quest` 显示目标任务、发布商人头像、当前/允许状态及延迟；Arena 复合目标显示本地化模式、对局/队内名次和实时计数；`UnderArtilleryFire` 与 3 条 `GlobalVariableValue` 使用特殊环境/系统进度面板。`UseItem` 不抢占完成行类型，但 0.25.0 起会作为任务级失败规则显示。
- 0.13.4 的 FIR Tooltip 语义由 `UnifiedObjectiveTooltip.FirRequirementToken` 传入；面板移除标记后独立构建状态行，并通过 `FirIconResolver` 在详情行和左侧大图各复用一次原版 Sprite。不要把它退化为字母 `FIR`。
- 物品 Sprite 使用游戏原生异步加载；加载完成前禁用 Image，避免白色方块；
- 多候选物品会预加载 Sprite 并默认每 1.5 秒轮换，悬停暂停，右上角显示当前序号/总数；
- 创建预览物品统一调用 `ItemFactory.GetPresetItem(templateId)`，枪械优先得到游戏默认预设的克隆，不存在预设时由游戏自动回退为基础模板；
- 仓库计数使用 `QuestController.GetItemsForCondition`，自动继承 FIR、耐久度、资源量和类别过滤；
- Dynamic Maps 为反射式软依赖，未安装时不显示有效地图入口；
- raid 内优先使用 Dynamic Maps 的实时触发器坐标，局外回退到插件目录 `data/` 下的静态坐标；
- 地图跳转使用原版异步页签导航入口，不再模拟鼠标点击；
- 地图上提供“返回任务”按钮，并记录来源商人、来源任务和来源页签。
- `Kills`/`Shots` 已建立专用 `CombatObjectivePreview`；分类器递归查找 `ConditionHit`，优先级高于同一 `CounterCreator` 中的地点范围限制；
- 区域战斗条件已保留 `ConditionInZone.zoneIds[]`；Tooltip 左侧可在角色/身体图与 Dynamic Maps 区域图之间轮换。战局内读取 `TriggerWithId` Collider，精确/包络边界持久化到 `BepInEx/config/ObjectsPreview/area_geometry.learned.json`，局外优先复用；没有缓存时明确降级为橙色中心点。
- 区域战斗行带地图钉，可用区域几何中心打开完整地图并居中。`data/combat_area_zones.jsonc` 收录当前原版 38 个区域 ID；每次进入地图约 8 秒后自动扫描一次，无需接受任务。第三方任务未知 Zone 不在全图自动目录中，但任务可见时悬停仍会按需学习。
- Kill 图片由 `data/combat_portraits.jsonc` 映射外置 PNG，可为同一角色配置多个文件；缺图降级为文字；
- Shot 身体图仅复制战局 HUD 的七个 `BodyPartImage._bodyPartImage`，明确不复制 `CharacterHealthPanel._background`；用七部位的联合边界重新对齐，非目标固定绿色、目标固定红色，不读取 `HealthColor` 或其他玩家设置。原生 Sprite 与布局首次解析后缓存。不要改回角色菜单的 `InventoryScreenHealthPanel`。
- 无角色限制的 Kill 将 `Any` 显示为“任意”，左侧从角色清单随机轮换示意图；具体 savageRole 目标仍固定匹配角色；
- 战斗 Tooltip 的任务武器最多同时显示四个 84px 槽位，超过四个时分页轮换并显示范围/总数，已生成 Sprite 在当前 Tooltip 内缓存；
- 相同显示名的多条 savageRole 会去重，例如多个普通 Scav role 只显示一个 `Scav`。
- Kill 目标行入口使用跳蚤市场/手册根武器分类图标 `/files/handbook/icon_weapons.png`；先走 `RagfairIconsLoader`，再尝试本地 SPT 数据文件，最后才显示 `K`；

### 尚未完整实现

- SPT 4.1 原版完成页中具备稳定语义的目标类型均已进入专用分类；0.15.0 新增的任务链、Arena、炮击和系统变量面板仍待游戏内视觉及数值回归。`CompleteCondition` 只作为目标可见性依赖；`UseItem` 不创建普通完成行，但会进入失败条件提示。
- 0.7.0 的放置、安装、信号弹和撤离复合预览已完成代码与数据检查，但尚待游戏内视觉及交互回归；
- 多个候选物品目前显示第一个物品和 `+N`，没有展开完整图标列表；
- 多个地点候选通过重复点击轮换，没有候选列表；
- 旧版 SPT 适配暂不处理，用户明确表示后期再做。

## 实际代码结构

```text
ObjectsPreviewPlugin.cs
    插件入口、设置绑定、逐个应用 Harmony Patch

Settings.cs
    F12 配置及取值限制

Patches/QuestObjectiveViewPatch.cs
    捕获目标行 Show/Close

Patches/HiddenObjectiveVisibilityPatch.cs
    可选显示 visibilityConditions 隐藏的顶层目标

Conditions/ObjectiveClassifier.cs
    将 EFT Condition 分为 Item / Map / Action / Kill / Shot / WeaponAssembly / Progress / Info，并递归提取战斗核心条件、装备规则和复合动作

Models/ObjectivePreviewModel.cs
    与 UI 解耦的轻量预览数据，包含 CombatObjectivePreview 与 ActionObjectivePreview

UI/ObjectivePreviewController.cs
    目标行控件、物品图标、计数、FIR、完成勾、Tooltip、双击检视

UI/ObjectiveCellInput.cs
    单击/双击/悬停输入

UI/ItemIconCache.cs
    按模板 ID 共享的物品图标缓存，物品格与战斗 Tooltip 武器槽共用；卸载时用代次令牌取消旧回调

UI/CombatObjectiveTooltip.cs
    Kill/Shot 自定义悬停面板、武器/自身装备分页与原生身体部位图

UI/ProgressObjectiveResolver.cs
    技能、商人、藏身处进度值与原版图标解析

UI/FirIconResolver.cs
    从原版 UI 解析“战局中发现”Sprite

UI/ExitIconResolver.cs
    从原版结算 Survived 面板或地图撤离点控件解析撤离 Sprite，带缓存与查找节流

Integrations/DynamicMapsBridge.cs
    坐标解析、地图切换、临时标记、居中、跨页面导航、返回任务

Integrations/StaticObjectiveLocationProvider.cs
    加载并索引插件目录 data/ 下的离线坐标 JSONC

Data/objective_locations.jsonc
    595 条地点记录、453 个目标的外置离线快照（JSONC，允许注释），
    部署后位于插件目录的 data/ 子目录，不再嵌入 DLL

Integrations/CombatPortraitProvider.cs
    加载角色清单和外置 PNG，按角色/目标匹配并稳定选择图片变体

Data/combat_portraits.jsonc + Data/portraits/
    角色映射、多图片变体清单与可选外置角色图；NOTICE.md 记录来源和发布注意事项

tools/fetch_combat_portraits.py
    从清单引用页重新获取并压缩角色图的维护脚本，不参与运行时
```

注意：早期文档里的 `ObjectivePreviewPresenter`、`ObjectiveItemCell`、`DynamicMapsAdapter` 等是最初设计名称，不是当前实际类名。

## 关键运行流程

### 目标行与物品

1. `QuestObjectiveView.Show` Postfix 调用 `ObjectivePreviewController.AttachOrRefresh`；
2. `ObjectiveClassifier.Classify` 读取当前 `Quest` 和 `Condition`；
3. 控制器在原版 `_icon` 左侧创建固定命名的兄弟节点 `ObjectsPreview.PreviewHost`；
4. 物品类由模板 ID 创建只读临时 `Item`，异步获取原生 Sprite；
5. 双击创建 `DefaultItemContext`，调用 `ItemUiContext.Instance.Inspect(...)`；
6. `Close` 前恢复原布局、视觉和事件，防止对象池污染。

### Kill / Shot

1. `ObjectiveClassifier` 在 Item/Map 判断前递归寻找 `ConditionHit`；`ConditionShots` 分类为 Shot，其余为 Kill；
2. 提取 `target`、`savageRole`、`bodyPart`、距离、昼夜、武器/类别/口径、配件组、敌人装备组和单局重置条件；
3. Kill 的悬停面板按 role 优先、target 次之查询 `combat_portraits.jsonc`，并显示至多五个实际游戏物品 Sprite；
4. 同角色多图根据 `conditionId|weaponTemplateIds` 做稳定哈希选择，避免每次悬停随机跳图；
5. Shot 在 30px 小格和 680px 悬停面板内只复用战局 HUD 七个部位 Sprite；不复制底图，非目标固定绿色、目标固定红色，并无视玩家健康配色设置；HUD 资源未加载时显示等待符并重试，不再生成自制人体；
6. 离开目标、View 关闭、F12 刷新或插件卸载时销毁悬停面板，卸载时同时释放外置纹理。

### WeaponAssembly

1. `ObjectiveClassifier` 在普通物品判断前识别 `ConditionWeaponAssembly`；目标武器仍使用 `GetPresetItem` 显示完整默认预设。
2. `WeaponBuildRecommendationProvider` 读取 `data/weapon_build_recommendations.jsonc`；0.18.0 起，未命中时若条件含 `containsItems` 也会自动生成推荐，二者都没有才不创建齿轮按钮。
3. `WeaponBuildLauncher` 读取 `MenuTaskBar._isEditBuildActive` 对应的原版工作台解锁状态，不绕过藏身处限制。
4. 推荐构建以原版默认预设为基线，逐轮安装 JSONC 配件；必要时替换冲突的默认配件，无法解析的配件只记日志并保留可打开的部分构建。
5. 跳转直接创建 `EditBuildScreen.EditBuildScreenController` 并设置 `BuildItem`，不是模拟顶部页签点击。
6. 第三方任务使用任务 ID 索引；同任务多个改装目标应填写 `ConditionId`，需要显式指定枪体时填写 `WeaponTemplateId`。完整格式见 `WEAPON_ASSEMBLY.md`。
7. 悬停提示扫描仓库中条件目标枪体，对每把枪复用原版 `Inventory.Test`、`AllSlotsOfCategory` 和 `AllSlotsContainItem`；选择达标项最多的一把，将已达标行用 TMP rich-text 标绿。
8. 缩略图的“可提交”数量及大勾必须使用 `!weapon.MissingVitalParts.Any() && Inventory.IsWeaponFitsCondition(...)`；普通 `ConditionItem` 计数不适用于 WeaponAssembly。
9. 命中 JSONC 时，`WeaponBuildLauncher.CreateRecommendedBuild` 同时供缩略图和构建界面使用；缩略图必须渲染实际 `Item` 实例，不能放入仅按 TemplateId 缓存的 `ItemIconCache`。

### 地图坐标

1. `DynamicMapsBridge.TryResolvePositions` 先反射调用 `DynamicMaps.Utils.QuestUtils.GetPositionsForCondition`；
2. raid 外或实时触发器不可用时，按 condition ID、递归子条件 ID、zone ID 查询插件目录 `data/objective_locations.jsonc`；
3. 选择对应 Dynamic Maps 地图定义；
4. 静态坐标创建临时 Quest marker；
5. 调用 `SelectLevelByCoords` 和 `ShiftMapToCoordinate` 选择楼层并居中；
6. 重复点击同一目标会轮换候选坐标。

### 放置、信号弹与撤离复合目标

1. 分类器递归收集 `LeaveItemAtLocation`、`PlaceBeacon`、`LaunchFlare`、`ExitName` 与 `ExitStatus`，写入 `ActionObjectivePreview`；
2. 放置和安装条件虽然包含物品模板 ID，但在 SPT 4.1 继承自 `ConditionZone` 而不是 `ConditionItem`，因此仓库持有数按精确模板 ID 从玩家 Inventory 统计；
3. 物品格悬停增加操作类型和 `plantTime`，左上地图钉保持独立点击；仅持有物品不代表已经在战局内完成动作，所以不会显示大号完成勾；
4. `LaunchFlare` 条件只提供区域 ID，不提供确定的信号弹物品模板，不能猜测颜色或物品；当前用向上动作入口加地图定位表达；
5. 撤离组合收集 `ExitName` 和全部 `ExitStatus`，Tooltip 显示撤离点与允许结果；
6. 静态地点兼容键覆盖单目标、多个 zone、`zoneId/zoneID`、撤离点名称和信号弹区域。

坐标转换非常重要：原始世界坐标 `(X, Y, Z)` 必须变为 Dynamic Maps 使用的 `Vector3(X, Z, Y)`。二维居中使用转换后的 `(x, y)`，楼层使用第三分量。

### 任务到地图的导航

当前正确路径如下：

1. 在离开任务页前记录来源类型、`Quest` 和 `Trader`；
2. 如果当前界面是商人界面，先通过 `EftScreenManager.TryReturnToRootScreen` 把它关回主菜单；否则商人界面会留在屏幕栈中，地图页的原版“返回”按钮会回到商人界面而不是主菜单；
3. 如果 `InventoryScreen` 尚不存在，通过 `MenuTaskBar.OnTaskBarButtonPressed(EMenuType.Player, true)` 请求顶层角色界面；
4. 等待 `InventoryScreen.ShowWithTab(..., splitInFrames: true)` 完成分帧初始化；
5. 直接调用 `TabGroup.SelectionChangedHandler(mapTab, true)`；该入口会等待 `TryHide()` 关闭当前控制器，再显示地图；
6. 等待 Dynamic Maps 的 `IsShowingMapScreen` 和 `MapView` 可用后再创建标签和居中；
7. “返回任务”对角色任务选择 `EInventoryTab.Notes`；对商人任务先把当前界面关回主菜单，再通过 `EMenuType.Trade` 返回、恢复 Trader、选择 Tasks 页签并按 Quest ID 恢复任务，使商人界面的“返回”同样回到主菜单。

不要改回 `TabGroup.Show(mapTab, true)`。它不会关闭旧控制器，会导致装备页和地图页重叠。也不必调用 `Tab.HandlePointerClick`；它只是在鼠标事件之后转发到 `SelectionChangedHandler`。

顶层商人/角色切换没有稳定公开的 `OpenTrader/OpenInventory` API。当前直接触发 `MenuTaskBar` 内部导航事件，Toggle 仅作为跨版本兼容回退。这仍是反射兼容点，升级 SPT 时必须重新核对。

屏幕栈要点：`ScreenController.CloseScreen()`（原版“返回”按钮）会重新显示 `PreviousScreen` 链上的上一个界面。程序化导航时新界面的 `PreviousScreen` 会指向当前界面，因此跨顶层界面跳转前必须先把当前界面 `TryReturnToRootScreen()` 关回主菜单，否则“返回”会回到来源界面。

## F12 配置

| 分组 | 配置 | 默认值 | 作用 |
| --- | --- | ---: | --- |
| 通用 | 启用模组 | 开 | 总开关 |
| 通用 | 显示隐藏目标详情 | 关 | 显示受 visibilityConditions 控制的后续目标 |
| 地图联动 | 启用动态地图联动 | 开 | 仅安装 Dynamic Maps 后实际生效 |
| 界面 | 物品格大小 | 46 | 范围 32–72 |
| 界面 | 格内物品缩放 | 0.86 | 范围 0.4–1.25 |
| 界面 | 缩略图轮换间隔 | 1.5 秒 | 范围 0.75–10 秒，同时用于多物品、任意角色和任务武器；物品格悬停暂停 |
| 界面 | 双击间隔 | 0.35 秒 | 范围 0.15–0.75 |
| 调试 | 详细日志 | 关 | 输出分类、绑定和地图诊断 |

## 构建与部署

项目是 .NET Framework 4.7.1 旧式 csproj。默认游戏路径在 `ObjectsPreview.csproj` 中指向：

```text
V:\EFToffline\EFToffline - 4.1debug
```

如果环境不同，复制 `GamePaths.props.example` 为 `GamePaths.props` 并设置 `GamePath41`。不要提交本机专用路径文件。

构建：

```powershell
dotnet build ObjectsPreview.sln -c Debug -p:DeployToGame=false
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
```

产物（`bin` 下的输出目录结构与部署结构一致，包含 `data/` 子目录）：

```text
bin\Debug\ObjectsPreview\ObjectsPreview.dll
bin\Debug\ObjectsPreview\data\objective_locations.jsonc
bin\Debug\ObjectsPreview\data\combat_portraits.jsonc
bin\Debug\ObjectsPreview\data\weapon_build_recommendations.jsonc
bin\Debug\ObjectsPreview\data\portraits\*.png
bin\Release\ObjectsPreview\ObjectsPreview.dll
bin\Release\ObjectsPreview\data\objective_locations.jsonc
bin\Release\ObjectsPreview\data\combat_portraits.jsonc
bin\Release\ObjectsPreview\data\weapon_build_recommendations.jsonc
bin\Release\ObjectsPreview\data\portraits\*.png
```

当前测试实例使用的部署位置（0.4.5 起改为独立插件文件夹）：

```text
V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\ObjectsPreview.dll
V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\data\objective_locations.jsonc
V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\data\combat_portraits.jsonc
V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\data\weapon_build_recommendations.jsonc
V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\data\portraits\*.png
```

部署目标会自动删除旧版位于 `BepInEx\plugins\ObjectsPreview.dll` 的散装 DLL，避免重复加载。部署前确认游戏客户端已退出；否则 DLL 可能被锁定。部署后必须完整重启客户端。部署命令、0.18.0 校验值和实机待测项见本文末尾；玩家的 `objective_guides.jsonc` 不得被覆盖，`area_geometry.learned.json` 位于 BepInEx 配置目录且不在部署清理范围内。

## 测试清单

每次修改 UI 或导航后至少执行：

1. Debug 和 Release 构建均为 0 warning / 0 error；
2. 连续切换多个商人和任务，确认预览控件不重复；
3. 测试 `FindItem`、`HandoverItem` 的图标、FIR、计数、完成勾和双击检视；
4. 改变仓库物品后确认计数刷新；
5. F12 调整物品格和格内图标大小；
6. F12 开关隐藏目标，确认当前目标列表能重建；
7. 未安装/关闭 Dynamic Maps 联动时确认安全降级；
8. 从商人任务进入地图，确认只显示地图，不与装备页重叠；
9. 点击“返回任务”，确认恢复同一商人和同一任务；
10. 从角色任务进入地图并返回；
11. 手动切离地图，确认“返回任务”按钮不残留；
12. 测试单坐标、多坐标、不同楼层和没有离线坐标的目标；
13. Fika 房主与客户端各做一次任务 UI 回归。
14. Kill 目标分别测试 Scav、PMC、Boss、Boss 随从和多武器限制；确认悬停图片/标题/武器图标正确；
15. Shot 目标测试头、四肢和多部位条件；确认小格与大 Tooltip 只显示一套对齐的七部位人体，非目标固定绿色、目标固定红色，切换“健康配色方案”不影响预览；
16. 删除一个角色 PNG 后测试文字降级；连续快速切换任务确认无残留 Tooltip 或异步图片串行。
17. 找到接受两种以上物品的目标，确认轮换、悬停暂停、序号和双击当前物品；
18. 分别检查任务物品格与 Kill Tooltip 中的枪械，确认默认预设配件完整且不会修改真实库存。
19. 检查 `LeaveItemAtLocation` 与 `PlaceBeacon` 的物品、持有数、持续时间和地图钉；持有足够物品时不得出现完成覆盖勾。
20. 检查 `LaunchFlare` 的向上动作入口、Tooltip 与局外地图定位；条件不指定物品 ID 时不得猜测信号弹颜色。
21. 检查包含 `ExitName + ExitStatus` 的撤离目标是否显示撤离点与允许结果；关闭 Dynamic Maps 联动后仍应保留动作 Tooltip。
22. 区域 Kill/Shot 在局外首次查看应轮换到橙色近似区域；进入对应战局悬停后应学习红色 Collider 边界，结束战局后再次查看应使用缓存精确边界。
23. 多 `zoneIds` 目标应同时高亮，普通 `ConditionLocation` 整图限制不得显示虚假局部范围；关闭/卸载 Dynamic Maps 时仍只显示原有人物/身体图且不报错。

建议开启 F12“详细日志”。关键失败会以 `ObjectsPreview`、`Dynamic Maps focus failed`、`Unable to return` 等文字出现在 BepInEx 日志中。

## 下一步建议

0.4.4 导航回归已由用户在游戏内验证通过。当前已推进到 0.18.1，先执行 REGRESSION_0.18.1.md；以下为仍需覆盖的 0.18.0 实机回归：

1. 指定撤离任务：点击后必须聚焦正确 `Extract` 静态标记，而不只是打开地图；
2. 多提交物品：黄色页码位于大图右上、FIR 位于右下，底部四格缩略条不遮挡正文并按页轮换；
3. `试驾 - 4`：地图要求必须同时显示海岸线、立交桥、森林；
4. `人间地狱 - 1`：推荐图与构建界面应包含 510 mm 枪管和枪托垫，且人机达到 42；
5. `百里挑一`、`暗中掩护`：局外显示正确地图入口与无坐标说明；进入对应地图后应由 Dynamic Maps 实时 zone 坐标聚焦；
6. 复查普通取得/上交物品不会重新出现地图入口。通过后再做枪匠缺失/冲突配件诊断、zone 几何学习缓存与启动版本自检。

新增类型时不要直接在 `ObjectivePreviewController` 里堆积具体 Condition 判断。应先扩展 `ObjectivePreviewModel` 和分类器，再由 UI 根据稳定内部模型渲染。

## 已知风险和禁止事项

- 当前目录不是 Git 仓库，无法依赖 `git diff/status` 或轻松回滚；大改前应由用户决定是否初始化版本控制；
- 不修改其他 Mod 的 DLL 或目录；Dynamic Maps 只能软集成；
- 不把临时预览物品加入库存，不暴露移动、拆分、丢弃等交互；
- 不修改 `QuestDataClass`、任务计数器、档案、奖励或服务端响应；
- 不把 zone ID 当作世界坐标；没有可靠坐标时必须明确降级，不能猜位置；
- 反射调用必须判空、捕获异常，并确保失败后原版任务 UI 仍可使用；
- 禁止在 `Update` 等每帧路径中调用 `Resources.FindObjectsOfTypeAll` 或其他全场景扫描（0.5.5 之前"返回任务"按钮每帧全场景扫描，导致战局内地图界面卡顿）；每帧检查只能用缓存引用做比较；
- Unity UI 对象存在对象池和异步加载，必须用固定节点名、绑定版本令牌和 `Close` 清理；
- 新创建且没有 Sprite 的 `Image` 会显示白色默认纹理，必须先 `enabled = false`，拿到有效 Sprite 后再启用；
- SPT 更新后优先重新检查 `QuestObjectiveView.Show`、隐藏目标闭包、`InventoryScreen` 字段、`TabGroup` 导航、`MenuTaskBar` 事件和 Dynamic Maps 反射签名。

## 数据与许可

`Data/objective_locations.jsonc` 是 2026-08-02 的 `TarkovLab/TarkovData` 任务坐标精简快照（JSONC，带注释头），仅保留任务/目标/zone/map/楼层/坐标字段，运行时从插件目录的 `data/` 子目录加载。详情和归属说明见 `Data/NOTICE.md`。

`Data/portraits/` 的角色图来自 `combat_portraits.jsonc` 所列中文社区角色资料页，作为可选外置资源加载；公开发布前必须核对图片再分发许可。详情见 `Data/portraits/NOTICE.md`。没有这些图片时 Kill Tooltip 会安全降级为文字。

目前不需要服务端组件。任务规则、物品 ID 和 zone ID 已存在于客户端条件；局外缺失的是尚未加载地图场景内的世界坐标。攻略、第三方覆盖和坐标快照均可先使用客户端 JSONC。只有需要服务器集中动态分发或校验数据时，才考虑可选只读服务端扩展。

## 0.16.0 接手补充

- 炮击区不是 Collider：`ArtilleryAreaProvider` 从客户端原版全局配置读取 `ShellingZones`，仅取 `UsedInPlanedShelling`，计算的旋转矩形可直接在局外使用。
- `ObjectivePreviewController` 保持多个 `ObjectiveAreaPreview`；炮击 Tooltip 使用 `AreaObjectiveTooltip`轮换原生图标/地图页，地图按钮每次成功跳转后把候选索引移到下一张图。
- `ObjectiveGuideProvider.Apply` 在分类后统一调用，不要把单个任务的攻略硬编码进 Controller。部署 `objective_guides.jsonc` 时有 `!Exists` 保护，不得改回无条件覆盖。
- 完整实现、数据格式与手动测试见 `ARTILLERY_AND_OBJECTIVE_GUIDES.md`。

## 0.17.0 接手补充

### 炮击覆盖层会话

1. `DynamicMapsBridge.TryFocusAreas` 将全部炮击 `ObjectiveAreaPreview` 交给 `DynamicMapAreaOverlaySession`，不是只交当前一张地图。
2. 会话每帧只读取已缓存 `MapView` 的 `CurrentMapDef` 与 `MapMarkerContainer`，禁止引入 `Resources.FindObjectsOfTypeAll`；地图、容器或命中区域引用变化时才重绘。
3. Dynamic Maps 的 `MapView` 在下拉切图时不更换实例，但会卸载/重建图层和标记容器，因此必须同时比较地图定义与容器引用。
4. 区域目录中无当前地图时必须移除旧根对象，避免把海关炮击范围错误留在储备站等地图上。

### 物品 Tooltip 多候选轮播

1. `UnifiedObjectiveTooltip.Show` 的四参重载接受 `IList<ObjectiveTooltipVisualPage>`；每页包含 Sprite 与标题。
2. `ObjectiveTooltipVisualRotator` 使用 `Settings.ItemRotationInterval` 切换大图、标题和 `1/N` 页码。
3. `ObjectivePreviewController.ShowItemTooltip` 从当前行内候选开始排序，只加入 `ItemIconCache` 已完成的 Sprite；异步图标尚未完成时安全退回单图，下一次悬停自动获得完整页。
4. 轮播只改变展示，不创建库存物品、不修改条件计数，双击仍检查当前行内缩略图对应的 `_item`。

### 商人/藏身处直达与返回

1. `ObjectiveNavigationBridge` 负责跨顶层界面导航；调用前先由 `DynamicMapsBridge.CaptureReturnDestination` 保存当前任务来源。
2. 商人入口匹配 `TraderScreensGroup.TradersList` 的 Trader ID，选择目标 Trader 后直接切换 `_tradingTab`，不是模拟鼠标点击。
3. 藏身处入口请求 `EMenuType.Hideout`，从 `HideoutRepresentation.AreaDatas` 按 `EAreaType` 找设施，并调用原版 `HideoutScreenOverlay.AreaSelected(area, true)` 打开设施。
4. `EnsureExternalReturnButton` 克隆商人关闭按钮或藏身处返回主菜单按钮；`ExternalReturnButtonLifetime` 仅观察缓存的目标根对象，目标界面关闭时自动销毁。
5. 返回角色任务时可从商人/藏身处关回根界面后重开 `EMenuType.Player`；返回商人任务时关回根界面后恢复原 Trader、Tasks 页签和 Quest。
6. 这是 SPT 4.1.3 的反射兼容点。升级版本时重新核对 `TraderScreensGroup._tabsHeader/_tradingTab/_closeButton`、`HideoutScreenRear._hideoutScreenOverlay`、`HideoutScreenOverlay._returnToMenuButtonSpawner` 与 `AreaSelected`。
7. 中文手测任务：`经济流动` 测出售商人；`邮递员派特 - 1`/`同事 - 3` 测 Quest 发布商人；季节任务 `振作起来` 测圣诞树设施。`半满半空` 的“电脑配件”目标可验证 11 个候选物品在 Tooltip 左侧轮播。

## 0.17.1 地图入口判定修复

1. 禁止把 `DynamicMapsBridge.IsInRaid` 单独作为地图按钮显示条件；这会让任意 `FindItem`/`HandoverItem` 在战局中都出现误导入口。
2. `CanOfferLocations` 先查询 `StaticObjectiveLocationProvider`；未命中时仅在战局内调用 `HasRuntimePosition`。
3. `HasRuntimePosition` 复用 Dynamic Maps 私有 `QuestUtils.GetPositionsForCondition` 的只读枚举结果，只要发现第一个 `Vector3` 即返回，不执行地图导航、不创建标记。
4. Dynamic Maps 当前实现只会为 `ConditionZone`、`ConditionLaunchFlare`、`ConditionVisitPlace`、`ConditionInZone`、`ConditionFindItem` 的真实 QuestItem、`ConditionExitName` 与递归 Counter 条件产生坐标；普通 FindItem 模板不会误命中。

## 0.17.2 战斗、转移与炮击导航

1. `CombatObjectiveTooltip.BuildDetails` 现在直接渲染分类器已经收集的 `MapInternalNames`；地图名称统一经过 `DynamicMapsBridge.BuildMapDisplayNames` 本地化和去重。
2. 原版部分“单局内”击杀把 `oneSessionOnly` 放在外层 `ConditionCounterCreator`。`BuildCombatPreview` 必须同时保留 `hit.resetOnSessionEnd` 与根条件的 `resetOnSessionEnd`，不能只读内层 Kills。
3. 原版转移目标通常只有 `ConditionExitStatus=Transit + ConditionLocation`，没有 `ConditionExitName` 或目的地字段。`DynamicMapsBridge.TryResolveTransitMarker` 从目标本地化描述识别目的地，再匹配目标源地图 `MapDef.StaticMarkers` 中的 `Category=Transit` 标记；匹配失败时保持原有整图降级，不猜任意转移点。
4. `DynamicMapAreaOverlaySession` 支持地图变化后重绘、选择楼层并重新居中；地图页克隆原版按钮样式生成“下一炮击地图”，通过已有 `TrySelectMap` 循环全部区域。按钮生命周期只检查缓存引用，禁止加入每帧全场景扫描。
5. 0.17.2 必测：多地图 Kill 的“地图要求”、Goons 单局击杀的单局限制、森林→储备站的精确转移标记，以及 `赴汤蹈火` 地图页按钮/下拉框切换后的范围同步。

## 0.18.0 撤离点、复合物品与数据恢复

1. `DynamicMapsBridge.TryResolveExtractionMarker` 递归收集 `ConditionExitName.exitName`，按原版撤离 ID 匹配当前地图 `StaticMarkers` 中的 `Category=Extract`。映射是撤离 ID 级别，不得改成任务 ID 特判；运行时 ExfiltrationController 坐标仍优先。
2. `ObjectiveClassifier.AddMapInternalNamesFromDescription` 仅用于 Action 与 Combat：把条件文本中的中/英/俄地图别名合并进结构化地图列表。这样可修复模板字段不完整的多地图条件，又避免普通物品描述误产生地图入口。
3. 放置类物品仅在同时存在 Action zone ID、已识别地图和 Dynamic Maps 时强制显示地图钉。不能恢复成“只要在战局内就显示”，否则 0.17.1 的普通物品误提示会回归。
4. `StaticObjectiveLocationProvider` 和 Action zone ID 都会 Trim；原版 `暗中掩护` 有一个 zone ID 自带前导空格，不能按原字符串索引。
5. `UnifiedObjectiveTooltip.Show(..., pages, true)` 为多物品启用四格缩略条；普通四参重载不显示。大图页码固定右上，FIR 原版 Sprite 固定右下。缩略条每页四个，轮换间隔沿用 F12 设置。
6. `WeaponBuildRecommendationProvider` 对 `containsItems` 非空的 WeaponAssembly 自动产生配方；只给数值条件时仍需外置 JSONC。`人间地狱 - 1` 的配方是 MP-43-1C + 510 mm 枪管 `5580169d4bdc2d9d138b4585` + 枪托垫 `611a31ce5b7ffe001b4649d1`，其人机为 43，满足 >=42。
7. `百里挑一` / `暗中掩护` 已确认客户端条件含物品模板和 zone ID，目标描述也含地图名。没有必要为此创建服务端 Mod；精确局外坐标应通过现有外置快照或未来客户端 scene-zone 学习缓存解决。
