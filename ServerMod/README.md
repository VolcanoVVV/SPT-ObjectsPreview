# Volcano-ObjectsPreview.Server

Volcano-ObjectsPreview 1.0.0 的 SPT 4.1 / .NET 10 只读伴随组件。

安装文件：

```text
SPT_Runtime/user/mods/Volcano-ObjectsPreview/Volcano-ObjectsPreview.Server.dll
```

它注册 `/objects-preview/metadata`，读取全部服务端 Mod 修改后的最终任务表，并提供任务地图、完成条件引用的区域目录及可用的第三方区域几何。它不修改任务、奖励、进度、档案或 `/client/quest/list`。

客户端缺少此组件时仍可运行；第三方任务的局外地图和区域信息可能减少。WTT 是可选数据源，不是依赖。

第三方区域源的公共接口、坐标格式与 JSON 兜底见 [服务端集成说明](../docs/SERVER_COMPANION.md)。

构建和部署统一从项目根目录执行：

```powershell
pwsh -NoProfile -File tools/build_and_deploy.ps1
```

服务端 GUID `com.volcano.objectspreview`、公开命名空间 `ObjectsPreview.Server` 和 schema 1 路由保持稳定。
