# 服务端伴随组件与第三方区域接入

`Volcano-ObjectsPreview.Server.dll` 是 SPT 4.1 / .NET 10 的可选只读组件。它不替代客户端，只提供 `/objects-preview/metadata`，让客户端取得所有服务端 Mod 处理后的最终任务地图、区域 ID 和可用几何。

## 安装与响应

安装路径：

```text
SPT_Runtime/user/mods/Volcano-ObjectsPreview/Volcano-ObjectsPreview.Server.dll
```

组件 GUID 为 `com.volcano.objectspreview`，名称为 `Volcano-ObjectsPreview`，兼容范围为 `~4.1.0`。WTT 不是强依赖。

当前 schema 1 响应包含：

- `quests`：任务 ID、发布商人和规范化地图；
- `locationZoneIds`：最终完成条件引用的区域 ID，可能尚无坐标；
- `zones`：区域 ID、地图、类型、位置、旋转、尺寸、附加 box 和关联目标 ID；
- `sources`：已接纳区域数据的来源与数量。

新增字段保持可选。客户端缺少端点或读取失败时，会继续使用当前任务对象、外置坐标和战局内触发器。

## 推荐：注册公共区域源

第三方任务框架可以引用服务端程序集并实现 `ObjectsPreview.Server.IZoneMetadataSource`：

```csharp
using ObjectsPreview.Server;

public sealed class MyQuestZoneSource : IZoneMetadataSource
{
    public string Name => "MyQuestMod";

    public IEnumerable<ZoneSourceRecord> GetZones(IServiceProvider services)
    {
        yield return new ZoneSourceRecord
        {
            Id = "my_visit_zone",
            Name = "My visit area",
            Map = "Woods",
            Type = "visit",
            Position = new ZoneSourceTransform { X = 100, Y = 5, Z = -20 },
            Rotation = new ZoneSourceTransform { Y = 30 },
            Scale = new ZoneSourceTransform { X = 8, Y = 3, Z = 12 }
        };
    }
}
```

在自身服务端 Mod 启动阶段注册一次：

```csharp
ZoneMetadataSourceRegistry.Register(new MyQuestZoneSource());
```

`Position` 使用 EFT 世界坐标 `(x, y, z)`；客户端会转换为 Dynamic Maps 的轴顺序。矩形范围使用 `Scale.X / Scale.Z` 与 `Rotation.Y`。复合区域可在 `Groups` 中增加 `ZoneSourceBox`。

区域 `Id` 必须与任务条件中的 `zoneId`、`zoneIds` 或 `VisitPlace/InZone target` 一致。服务端会从最终任务条件自动关联根目标和子条件 ID。

## 无编译引用的兼容方式

组件还会按能力发现公开、无歧义的 `GetZones`、`GetAllZones`、`GetQuestZones` 或 `GetZoneMetadata` 方法。返回元素必须同时提供区域 ID、地图及三轴位置；所需方法参数必须能由 SPT DI 解析。

最后一层只读扫描 `user/mods` 中小于 16 MiB 的 JSON/JSONC，并且只接受同一对象内具备完整区域形状的记录，例如：

```json
{
  "zoneId": "my_visit_zone",
  "zoneLocation": "Woods",
  "position": { "x": 100, "y": 5, "z": -20 },
  "rotation": { "x": 0, "y": 30, "z": 0 },
  "scale": { "x": 8, "y": 3, "z": 12 }
}
```

严格兜底不会尝试理解加密数据、超大文件或只有一个 `target` 字段的普通任务 JSON。WTT 的 internal 服务另有兼容读取器。

## 约束

- 不要在提供器中修改任务或玩家档案；`GetZones` 应是快速、只读和可重复调用的。
- 不要返回依据任务描述猜测的坐标。只有明确世界坐标时才提供 geometry。
- 同一地图和区域 ID 会去重；使用稳定 ID。
- 服务器无法提供的原版触发器仍可只出现在 `locationZoneIds`，由客户端进入地图后读取 `TriggerWithId` / Collider 并缓存。
