# 可选服务端伴随组件

## 边界

`ObjectsPreview.Server` 是客户端 `ObjectsPreview` 的只读数据补充层，不替代 BepInEx 插件，也不修改任务、进度、奖励或档案。客户端仍负责 Unity UI、物品 Sprite、实时仓库/装备状态、Dynamic Maps 绘制和战局内 Collider 学习。

SPT 4.1 通过程序集中的唯一 `IModMetadata` 实现识别模组。0.23.1 起伴随组件提供公开的 `ObjectsPreviewModMetadata`，使用稳定 GUID `com.volcano.objectspreview` 并声明兼容 `~4.1.0`；WTT 不属于强制依赖。

服务端注册 `/objects-preview/metadata`，在客户端实际请求时读取所有服务端 Mod 修改后的最终 `TemplateTable.Quests`。返回 schema 1：

- 任务 ID、发布商人、规范地图；
- WTT Server Common Library Singleton 中已注册的自定义 zone ID、地图、类型、位置、旋转和尺寸。
- 每个 WTT zone 关联的最终任务目标 ID，使客户端条件缺失 `zoneId` 时仍可按目标 ID 查到局外坐标。

0.23.3 不再把完整 `AvailableForFinish` 多态对象放入响应：客户端没有使用该字段，第三方条件类型还可能令整份响应序列化失败。服务端仍从最终条件中提取目标 ID 与 zone 关联，因此局外定位能力不受影响。

WTT 适配通过服务类型和反射读取，服务端组件本身不建立 WTT 编译依赖；未安装 WTT 时仍可继续使用其他区域来源。0.23.x 不扫描 Scorpion 等 Mod 的私有 JSON 目录。

0.24.0 起区域输入改为多层通用发现：

1. 第三方框架可实现公共 `IZoneMetadataSource` 并调用 `ZoneMetadataSourceRegistry.Register(...)`；
2. 对未引用本组件的框架，自动发现公开 `GetZones`/`GetAllZones`/`GetQuestZones`/`GetZoneMetadata`，但只有返回元素同时具备区域 ID、地图和三轴 Position 时才会调用；方法参数必须可由 SPT DI 解析；
3. 最后只读扫描 `user/mods` 的 JSON/JSONC，仅接纳同一对象中具有完整区域结构的数据；
4. WTT 因 `GetZones` 为 internal，保留一个兼容读取器。

新兜底不会理解任意私有格式，只识别完整、无歧义的区域对象，并跳过超大、加密或无效文件。所有来源按规范地图与 zone ID 去重，响应中的 `sources` 会列出最终接纳数量。

#### 客户端合并顺序

1. 任务对象自身的结构化地图/条件；
2. 服务端最终任务地图与自定义 zone；
3. 客户端 `objective_locations.jsonc` 离线快照；
4. 本地化描述补图；
5. 战局内 Dynamic Maps / `TriggerWithId` 实时坐标和 Collider 精确边界。

服务端 zone 的世界坐标 `(x,y,z)` 在客户端转换为 Dynamic Maps 的 `(x,z,y)`。WTT 主 box 与 `GroupPosition` 中的每个附 box 都会用 `Scale X/Z` 与 `Rotation Y` 生成四角区域，因此 The Route、Hotline Follow-up 一类任务不必先进入战局学习才能显示范围。

## 客户端冗余审计

本轮没有删除以下客户端逻辑，因为它们仍是必要降级，不属于可安全移除的重复实现：

- `objective_locations.jsonc`：服务端数据库并不普遍保存所有原版任务触发器的局外世界坐标；
- 描述补图：部分原版/第三方客户端条件仍缺少完整结构化地图，且服务端组件是可选的；
- 战局内 Collider 学习：任意形状触发器比服务端 box 元数据更精确，也覆盖非 WTT zone；
- Quest/Condition 客户端解析：负责实时条件对象、当前进度和 UI 分类，服务端数据不能替代。

项目中此前没有 Scorpion 专用硬编码，因此无需删除兼容分支。新增实现只加入一个通用服务端覆盖层，不复制或搬迁现有客户端功能。

## 构建与部署

```powershell
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
```

显式部署服务端项目时，`DeployToGame=true` 会把 `ObjectsPreview.Server.dll` 放入 `SPT_Runtime/user/mods/ObjectsPreview.Server/`，并清理旧 `Volcano-ObjectsPreview` 目录中同名 DLL，避免程序集重复加载；不会删除该旧目录中的其他文件。客户端与服务端版本均为 0.26.2；客户端会等初始五秒后通过 SPT 标准请求处理器读取响应，失败时最多以 60 秒间隔继续重试，并始终保留客户端降级数据。
