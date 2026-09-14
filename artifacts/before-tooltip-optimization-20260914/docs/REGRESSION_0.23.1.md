# 0.23.1 服务端模组元数据加载修复

日期：2026-09-13。代码与构建完成，尚未自动部署。

## 问题与修复

- 0.23.0 服务端 DLL 只有可注入路由和元数据服务，没有实现 SPT 4.1 强制要求的 `IModMetadata`，因此加载器在注册路由前以 `did you implement IModMetadata?` 拒绝加载。
- 新增唯一、公开且可默认构造的 `ObjectsPreviewModMetadata`；GUID 为 `com.volcano.objectspreview`，版本为 `0.23.1`，目标 SPT 范围为 `~4.1.0`。
- WTT 继续保持可选运行时集成，没有被声明为强制依赖；未安装 WTT 时任务端点仍可工作，只是不返回 WTT zone。
- 服务端项目显式引用 SPT Runtime 自带的 `SemanticVersioning.dll`，避免把运行库私自复制进模组目录。

## 自动验证

- Debug / Release 解决方案构建：均为 0 warning、0 error。
- 客户端完整离线回归：Debug / Release 各通过 178 条断言。
- 服务端独立回归：Debug / Release 各通过 15 条断言；其中新增检查 DLL 恰好包含一个公开 `IModMetadata` 实现、稳定 GUID、组件版本、SPT 兼容范围及无 WTT 硬依赖。

客户端 Debug SHA-256：`912DB344D7AA44777960835CC85E1A5FFE8287810DFBB060CE7A6D5F796AAAFD`。

客户端 Release SHA-256：`B81A1465A8900DB8540585034F29EFAB593D9B3024B31CBD3C5DE5D6C27B20EA`。

服务端 Debug SHA-256：`FC399A34959F53A6BA34F67C00BEF574859293B4324A7FD6EE7FAC4EA59C6D65`。

服务端 Release SHA-256：`8E9037B6A3DA12A8C6B2FE5A3E9C16869F43AC19448B6336954ED27444881848`。

## 请手动确认

1. 用 0.23.1 `ObjectsPreview.Server.dll` 完整替换旧 DLL，确保目录中没有第二份 ObjectsPreview 服务端程序集。
2. 重启 SPT Server，日志应显示 `ObjectsPreview Server Companion 版本0.23.1` 已加载，不再出现 `did you implement IModMetadata?`。
3. 客户端进入任务页后，确认日志出现 `Loaded server metadata`，再检查 The Route / Hotline Follow-up 的地图和区域。

