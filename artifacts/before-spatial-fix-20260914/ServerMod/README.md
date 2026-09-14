# ObjectsPreview.Server

SPT 4.1 / .NET 10 可选服务端伴随组件。它不替代客户端 BepInEx 插件，只提供只读的 `/objects-preview/metadata` 端点。

0.23.1 提供 SPT 4.1 模组加载器要求的唯一公开 `IModMetadata` 实现，GUID 为 `com.volcano.objectspreview`，兼容范围为 `~4.1.0`。WTT 只是可选数据源，不是强制依赖。

0.23.2 会把最终任务条件中的目标 ID 与 WTT 注册 zone 关联后一起返回。客户端因此能够在战局外按目标 ID 或 zone ID 获取坐标。

0.23.3 精简端点响应，不再序列化客户端未使用的完整多态完成条件；目标 ID 与 zone 关联仍保留。客户端同步改用 SPT 标准 JSON 请求处理器读取端点。

0.24.0 增加公共 `IZoneMetadataSource` 注册契约、框架无关的公开 `GetZones` 形状发现，以及严格 JSON/JSONC 区域兜底。它按能力读取未知任务框架，并不按商人或任务 ID 写适配；WTT internal 接口继续作为旧框架兼容来源。

0.24.1 与客户端同步版本号；服务端元数据协议和 0.24.0 的多源发现行为保持兼容。

0.24.2 不再将 `factory4_night` 和夜间工厂地点 GUID 规范化为白天工厂；协议结构不变。

0.25.0 与客户端同步版本号；失败条件、状态图标和文案/区域差异提示均由客户端读取最终 `QuestTemplate` 处理，服务端元数据协议不变。

0.26.0 与客户端同步版本号；条件模板与组合 Tooltip 均由客户端处理，服务端元数据协议继续保持兼容。

0.26.1 与客户端同步版本号；混合撤离结果修复位于客户端，服务端协议不变。

0.26.2 与客户端同步版本号；战斗 Tooltip 图标队列、占位与预取优化位于客户端，服务端协议不变。

端点从所有服务端 Mod 修改后的最终任务表生成任务 ID、商人和规范地图；检测到 WTT Server Common Library 时，同时从其已注册服务读取第三方自定义任务区域的位置、旋转和尺寸，并从最终完成条件提取目标 ID 与 zone 的关联。它不扫描 Scorpion 或其他 Mod 的私有 JSON 目录。

客户端未检测到端点时继续使用自身任务对象、原版运行时触发器与 `data/objective_locations.jsonc`，不会因此失去现有功能。

0.26.5 服务端名称为 `Volcano-ObjectsPreview`，输出 `Volcano-ObjectsPreview.Server.dll`；GUID、命名空间及接口不变。

两端构建、检查与部署：

```powershell
pwsh -NoProfile -File tools/build_and_deploy.ps1
```

`DeployToGame` 默认 `true`；脚本先关闭部署做构建和检查，再备份安装目录并部署。安装路径为 `SPT_Runtime/user/mods/Volcano-ObjectsPreview/Volcano-ObjectsPreview.Server.dll`；已知旧目录和新目录中的旧名称 DLL 会精确清理，其他 Mod 文件不受影响。
