# 0.22.1 物品图标与地图语义修复

日期：2026-09-13。代码与编译验证完成，Unity 实际绘制待游戏内确认；本版本尚未部署。

## 修复

- 原生 `ItemIconCreator` 的不同物品渲染共用一套预览相机和 RenderTexture。多候选目标此前只会合并同模板请求，不会限制不同模板并发，因此可能得到引用非空、实际像素为空的 Sprite。现在缓存请求仍可同时排队，但进入 `GetItemSpriteAsync` 前统一取得全局渲染门闩，实际相机渲染逐个执行；卸载代次检查与失败重试保持不变。
- 任务与条件内的结构化 `Location` 仍是地图判断的首选来源。本地化文案仅作为结构化数据不完整时的补充，并新增语境过滤：`工厂除外`、`除工厂外`、`except Factory` 不再添加 Factory；`海关的工厂厂房` / `Factory building on Customs` 只添加 Customs。
- 真正的多地图正向描述仍保留，例如“海关、工厂或森林”会解析为三张地图。
- 海关信号棒撤离的稳定出口 ID 现在同时识别 Dynamic Maps 的英文和中文标记，消除本机中文地图导致的旧回归夹具误报。

## 第三方任务数据结论

- Scorpion 的 The Route (`668858720221bbe5f306b2f7`) 在任务模板中指向 Ground Zero，三个 `PlaceBeacon` 目标引用 `scorpion_gz_ambulance_*_marker`。
- Hotline Follow-up (`668858720221bbe5f306b3b0`) 在任务模板中指向 Customs，五个 `VisitPlace` 目标引用 `scorpion_2fl/3fl_dorms_*`。
- 这些 zone ID 不在客户端随插件发布的 `objective_locations.jsonc`，但 Scorpion 的服务端 `data/zones/Scorpion_zones.json` 含地图、坐标、旋转和缩放，并在服务器加载时通过 `CustomQuestZoneService` 注册。
- 因此客户端不是无法判断任务地图名称，而是无法在局外从固定快照取得第三方精确区域。可选服务端伴随组件应在所有服务端 Mod 加载完成后读取最终任务/地点数据库，向客户端提供版本化精简元数据；不要依赖扫描各 Mod 私有文件布局。客户端继续负责 Unity UI、图标、实时进度和 Dynamic Maps 绘制，并在伴随组件缺失时使用现有逻辑降级。

## 自动验证

- Debug / Release 构建：0 warning、0 error。
- 新增地图文案断言覆盖：海关工厂厂房、前置/后置中文排除、英文排除、英文 Factory building、真正的多地图要求。
- 海关信号棒出口夹具改为按稳定出口 ID 验证本机实际本地化标记，不再固定要求英文名称。
- 完整离线回归：Debug / Release 各通过 164 条断言。Unity 原生物品图标的实际像素仍需游戏内确认。

Debug SHA-256：`6D41208F5A28A5EF46A86982BAE6E156FCB76FED8BE09DED66E02DAEF52CDD45`。

Release SHA-256：`9AEA131734F2D2545EEB478E7FDC2971A902596A3FD4AF5578873908F6E230BD`。

## 请手动确认

1. 打开接受物品很多的目标（例如饮料/食物），连续观察数轮，确认每个候选格最终都有图且翻页后不会出现空白像素。
2. 快速切换任务、重复悬停并按 F12 刷新，确认图标不会串到其他模板，旧异步请求也不会回写已销毁 UI。
3. 检查“在海关的工厂厂房内击杀”目标，确认文字仅显示海关，左侧仍使用海关地图。
4. 检查“工厂除外”目标，确认 Factory 不作为正向地图要求；再检查真正要求 Factory 的目标仍正常显示。
5. 检查 The Route 与 Hotline Follow-up：当前客户端应至少从结构化模板显示 Ground Zero / Customs；第三方精确区域缩略图在服务端伴随组件实施前仍可能缺失。

建议反馈任务名、目标原文、候选物品页码、是否出现空格、地图要求文本、区域缩略图以及异常日志。
