# 0.23.3 服务端元数据响应读取修复

日期：2026-09-13。代码与构建完成，尚未自动部署。

## 现场检查结论

- 已安装的客户端与服务端 DLL 都是 0.23.2，SHA-256 与项目 Release 产物完全一致，且没有发现重复 DLL；安装目录和文件本身正确。
- SPT 日志确认服务端伴随组件 0.23.2 已加载，并在 07:45:54、07:45:57、07:46:03、07:46:16、07:46:41、07:47:29、07:48:17 收到 `/objects-preview/metadata` 请求。后六次间隔对应客户端的 3、6、12、24、48、48 秒退避重试。
- BepInEx 常规日志只记录客户端 0.23.2 已加载，没有“Loaded server metadata”成功记录；旧版异常只写 Debug，因此没有留下可见失败原因。

这证明问题不在安装或请求时机，而在客户端没有成功接收并应用响应。

## 根因与修复

- 0.23.2 直接使用底层 `HttpClient.SendAsync` 并读取 `HttpResponseMessage.Content`，绕过了 SPT `RequestHandler` 的标准响应处理。检查 SPT 4.1.3 客户端实现确认标准路径会先识别并解压 Zlib 响应；旧代码把压缩字节当 UTF-8 JSON 读取，随后解析失败并触发重试。
- 0.23.3 改用 `RequestHandler.GetJsonAsync` 获取已经过 SPT 标准处理的 JSON，再交给元数据解析器。
- 首次读取失败现在写 Warning，后续重试才降为 Debug；成功时写 Info。以后无需打开详细日志就能分辨“端点不可读”和“成功载入”。
- 服务端不再把客户端未使用的多态 `AvailableForFinish` 对象原样序列化。目标 ID 与 zone 的关联仍在服务端生成并保留，响应更小，也避免第三方条件类型影响整个 JSON 响应。
- 初次请求延迟五秒，随后仍按 3、6、12、24、48、60 秒退避；服务端组件不可用时客户端降级逻辑不受影响。

## 自动验证

- Debug / Release 解决方案构建：均为 0 warning、0 error。
- 客户端完整离线回归：Debug / Release 各通过 181 条断言。
- 服务端独立回归：Debug / Release 各通过 17 条断言。
- 服务端回归新增断言：传输对象不再包含未使用的多态完成条件；任务目标 ID、WTT zone、坐标及分组 box 仍完整导出。

客户端 Debug SHA-256：`B812D23B70073B1231EBD10E10BB950F9CEAD91628E041FF2620549D8B2734C6`。

客户端 Release SHA-256：`376898D9C656130AB610F198BE2303B580227251FF3513CB2C194A694D210817`。

服务端 Debug SHA-256：`D94AC8B9F7D662C5874EAC8460FD6CACFEB70D4ABDA790D864CB5DBDF26233BD`。

服务端 Release SHA-256：`3434A378CC5D098B0F67479DE126673C45C33B8E993500603426F9BB0F835249`。

## 实机验收

1. 同时替换 0.23.3 客户端和服务端 DLL，完整关闭并重启 SPT Server 与游戏客户端。
2. BepInEx 日志应出现 `Loaded server metadata: quests=..., zones=..., component=0.23.3`。若失败，第一次失败会直接显示 Warning 及异常原因。
3. 不进入战局打开 The Route，三个救护车目标应直接显示 Ground Zero 地图缩略图和区域。
4. 检查 Hotline Follow-up。仅当任务作者已通过 WTT 注册 zone 且最终任务条件能关联该 zone 时，服务端才能提供局外坐标；否则继续使用战局内 Collider 学习降级。
