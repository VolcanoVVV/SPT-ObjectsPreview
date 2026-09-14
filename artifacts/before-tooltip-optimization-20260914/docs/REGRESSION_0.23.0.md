# 0.23.0 服务端伴随组件与人体备用图

日期：2026-09-13。客户端与服务端代码完成，尚未部署；Unity 实际轮换和真实服务器启动仍需联合实机确认。

## 修复与功能

- 身体部位条件已经识别，但此前只有进入战局并加载 `CharacterHealthPanel` 后才能复制七个原生 Sprite；菜单直接打开任务时 `Build` 返回空，行缩略图与 Tooltip 会删除人体页。现在原生素材不可用时创建七个独立的程序化部位，确保头部等目标始终标红并参与轮换；原生素材存在时仍优先复制原版。
- 新增 SPT 4.1 / .NET 10 服务端项目 `ObjectsPreview.Server` 和只读 `/objects-preview/metadata` 路由。
- 客户端启动后异步获取 schema 1 元数据，将最终任务地图加入分类结果，并把 WTT zone 的世界坐标合入静态位置索引；位置、旋转和尺寸进一步生成精确四角区域。
- 服务端端点缺失、版本不符或请求失败时，客户端继续使用现有任务对象、离线坐标、描述补图与战局内实时解析。

## 自动验证

- 人体备用图断言：固定七个部位，且存在独立 Head 区域。
- 客户端服务端传输断言：schema、任务地图、zone ID、世界坐标、revision、精确四角区域。
- 服务端独立断言：最终任务导出、Ground Zero 旧 ID 规范化、WTT Singleton zone 导出、数值精度、公开 SPT StaticRouter。
- Debug / Release 解决方案构建：均为 0 warning、0 error。
- 客户端完整离线回归：Debug / Release 各通过 178 条断言。
- 服务端独立回归：Debug / Release 各通过 9 条断言。

客户端 Debug SHA-256：`453076E90146F42F57EB573403B2B9EB1F7CB71EC193FE1621A8CB3F3A1208BE`。

客户端 Release SHA-256：`B801B038FAC59A19202A76AC13C3DA223115BBD17269AF343BCDAC806F5252C3`。

服务端 Debug SHA-256：`19A14F7957DA139B8802FE7CAC2FDE132DCF4EF509B999930417A30C5DA40D4E`。

服务端 Release SHA-256：`BFD8F94045364F6217D0D0A9A363091486DCD20241FF2B589A8069DBCE9E72FF`。

## 请手动确认

1. 不进入任何战局，直接打开截图中的爆头 Kill：行缩略图应在武器分类图与人体图间轮换，人体图只有头部红色。
2. 悬停同一目标：Tooltip 左侧应在角色图与“要求命中部位”页间轮换，不再只有角色图。
3. 进入过战局后重新打开任务，确认原生 HUD 人体 Sprite 可替代备用图，颜色与部位不变。
4. 同时安装 0.23.0 客户端与服务端，重启服务器和客户端；检查 The Route 显示 Ground Zero 三个 ambulance zone，Hotline Follow-up 显示 Customs 宿舍 zone。
5. 暂时移走服务端 DLL 再启动，确认客户端仍能打开任务且原版离线坐标、地图文案和实时定位保持可用。

建议反馈客户端日志中的 `Loaded server metadata` 数量、服务端是否加载路由、任务名、地图/区域页数、轮换间隔与截图。
