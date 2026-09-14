# 0.23.2 第三方任务局外坐标传输修复

日期：2026-09-13。代码与构建完成，尚未自动部署。

> 后续现场核查已在 SPT 服务端日志中找到 0.23.2 的连续端点请求；当时只检查游戏 `_backend.log` 而得出的“完全没有请求”结论不成立。实际响应读取问题及修复见 [REGRESSION_0.23.3.md](REGRESSION_0.23.3.md)。本页保留 0.23.2 的请求时机与目标关联实现记录。

## 根因与修复

- 客户端此前只在 BepInEx `Awake` 中请求一次 `/objects-preview/metadata`。0.23.2 将其改为后端就绪后退避重试；后续核查确认这些重试确实到达了服务端。
- 客户端现在等到 SPT 后端地址可用后才发起请求。失败时按 3、6、12、24、48、60 秒退避重试，成功后停止，不再要求重启顺序必须恰好匹配。
- 服务端在最终任务条件中提取 `zoneId`、`zoneIds`、`zones`、VisitPlace/InZone target 及嵌套 Counter 条件，将任务目标 ID 直接写入对应 WTT zone 的 `objectiveIds`。
- 客户端同时建立“zone ID → 坐标”和“任务目标 ID → 坐标”索引。第三方客户端条件即使没有暴露 `zoneId`，仍可用稳定目标 ID 在战局外取得主 box 与分组 box 坐标。
- 坐标源仍是第三方模组通过 WTT 注册的服务端数据，不扫描或绑定 Scorpion 私有文件结构；进入战局后的 Collider 学习继续作为更精确的降级来源。

## 自动验证

- Debug / Release 解决方案构建：均为 0 warning、0 error。
- 客户端完整离线回归：Debug / Release 各通过 181 条断言。
- 服务端独立回归：Debug / Release 各通过 16 条断言。
- 新增断言覆盖：请求延迟到 SPT 后端就绪、服务端目标 ID 与 WTT zone 绑定、客户端按目标 ID 取得主/分组局外坐标。

客户端 Debug SHA-256：`DA9725F999DEA0D690DE6E9E246C4888B8E6D56253ADAB90D4CBB4B711299798`。

客户端 Release SHA-256：`9F33033392CB8372E01D07DE6409BD44089D23D125909D6889971B8F7FA344F1`。

服务端 Debug SHA-256：`D66DA3B9815A0C72B9DF0FAE961A4F51F72642C75D3BE4EB6CB8583958FE51B1`。

服务端 Release SHA-256：`07D92C0947FE1C8148E4807E411133AF0C9086E168C35B9CB360F75E56384386`。

## 请手动确认

1. 同时替换 0.23.2 客户端和服务端 DLL，完整重启 SPT Server 与游戏客户端。
2. 后台请求日志应出现 `/objects-preview/metadata`；开启 ObjectsPreview 详细日志时应出现 `Loaded server metadata: quests=..., zones=..., component=0.23.2`。
3. 不进入战局，打开 The Route；三条救护车目标应直接显示 Ground Zero 地图缩略图和区域，不再提示“暂无坐标记录”。
4. 同样检查 Hotline Follow-up；若某个第三方目标没有使用 WTT 注册 zone，它仍会保留战局内学习降级，而不会伪造坐标。
