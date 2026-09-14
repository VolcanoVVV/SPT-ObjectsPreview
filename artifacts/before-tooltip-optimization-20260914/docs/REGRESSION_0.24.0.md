# 0.24.0 通用第三方区域数据源

日期：2026-09-13。代码完成，构建与部署记录见本文末尾。

部署：2026-09-13 18:18（UTC+8）已将 Release 客户端覆盖到 `BepInEx/plugins/ObjectsPreview/ObjectsPreview.dll`，并将最终 Release 服务端覆盖到现有 `SPT_Runtime/user/mods/Volcano-ObjectsPreview/ObjectsPreview.Server.dll`。部署后复核版本、SHA-256 与构建产物一致，安装范围内只有这两个 ObjectsPreview DLL，没有创建第二个服务端目录。

## 目标与边界

SPT 没有统一保存所有第三方任务区域坐标的中央数据库，因此无法真正“拦截一个所有框架都实现的接口”。0.24.0 改为多层能力发现，不按商人、任务 ID 或 EternalCycle 等框架名称写死：

1. **主动注册契约**：公开 `IZoneMetadataSource` 与 `ZoneMetadataSourceRegistry.Register(...)`，愿意协作的框架可直接提供规范区域。
2. **程序集约定发现**：扫描已加载的第三方程序集，只调用名称为 `GetZones`、`GetAllZones`、`GetQuestZones` 或 `GetZoneMetadata`，且返回元素同时具备区域 ID、地图、Position(X/Y/Z) 的公开方法。参数必须全部能由 SPT DI 容器解析，否则跳过；单一提供者失败不会影响其他来源。
3. **严格 JSON/JSONC 兜底**：只读扫描 `user/mods`，仅接受同一对象内同时存在区域 ID、地图和完整三轴 Position 的对象；支持 Rotation、Scale 与分组 box。无关、超大、加密或损坏文件会被忽略。
4. **旧框架兼容**：WTT 的 `GetZones` 是 internal，无法由公开约定发现，因此保留现有反射适配。除此之外没有为“始源篇章”或 EternalCycle 写任务级特例。

所有来源转换成同一 `ZoneMetadata`，按“规范地图 + zone ID”去重。服务端仍从最终 SPT 任务条件中提取 objective ID 与 zone ID 的关联，所以使用标准任务条件的第三方框架无需客户端专门适配。

## EternalCycle 实机数据核查

- `EternalCycleServer.QuestZoneUtils.GetZones(ICloner)` 符合公开约定，会被自动发现。
- 框架客户端日志显示 `/eternalcycle/loadquestzone` 已返回 25 个自定义区域。
- “始源篇章”的 `*zone.json` 也符合严格 JSON 兜底结构；即使未来公开方法签名改变，明文区域仍有第二条读取路径。
- 0.23.3 当前日志已确认 ObjectsPreview 元数据通道正常：`quests=945, zones=107`。升级后成功日志会额外列出每个来源及最终接纳数量。

示例：

```text
Loaded server metadata: quests=..., zones=..., component=0.24.0, sources=provider:WTT:107, provider:EternalCycleServer:QuestZoneUtils.GetZones:25
```

## 无法保证自动覆盖的情况

- 坐标仅存在于加密/二进制文件，且框架不公开集合或接口；
- 坐标在客户端运行时临时生成，服务端从未拥有；
- 方法具有业务副作用、非公开且数据文件也没有标准结构；
- 完全自定义条件没有写回最终 SPT 任务条件，导致 objective ID 无法与 zone ID 关联。

这些属于数据没有可观察出口，任何通用拦截都无法凭空恢复。仍可使用客户端战局内 Collider 学习或增加一个很薄的框架提供者，而无需按任务逐条适配。

## 自动验证

- Debug / Release 解决方案构建要求 0 warning、0 error。
- 客户端完整离线回归：每种配置 181 条断言。
- 服务端回归：每种配置 24 条断言。
- 新增覆盖：公开注册契约、框架无关 `GetZones` 发现、DI 参数解析、来源诊断、严格 JSON 区域识别、坐标/尺寸精度，以及原 WTT/目标 ID 关联不回退。

客户端 Debug SHA-256：`60094808285B901B2282B89D3B995C6E3B576A03F238240F75F5DEF4326E51B9`。

客户端 Release SHA-256：`45C2C092703DD2851BEEFDC24FF2A28E4E423ABC8B47A672CFBA38FBB483C6C8`。

服务端 Debug SHA-256：`D9568309380E1FE6EFD4BBC03ACB561BBCE5671147E9D04BA216DE17DD6E7C0E`。

服务端 Release SHA-256：`3C8703E0DB71D9C402E48A655D8343CC91115820137D302B618F98F3C6350460`。

## 实机验收

1. 完整重启 SPT Server 与游戏客户端。
2. 在 BepInEx 日志确认 `component=0.24.0`，并检查 `sources=` 中出现 EternalCycle 的公开区域提供者；若公开提供者不可用，应至少出现 `fallback:structured-json`。
3. 不进入战局打开“始源篇章”的地点、放置或区域战斗任务，确认地图、缩略图及范围可直接显示。
4. 如果任务有 zone 但没有使用标准 SPT 条件关联它，日志会证明坐标已获取，但该目标仍需单独解决“目标 ID → zone ID”语义映射。
