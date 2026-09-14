# 0.26.0 条件模板与组合 Tooltip 回归

本轮保留 680px 深色金边、左侧媒体/右侧信息的既有视觉，只重排信息层级并加入组合条件模型。Debug/Release 自动测试通过后，以下项目需要完整重启客户端实机确认。

## 部署校验

- 客户端路径：`BepInEx/plugins/ObjectsPreview/ObjectsPreview.dll`
- 服务端路径：`SPT_Runtime/user/mods/ObjectsPreview.Server/ObjectsPreview.Server.dll`
- 客户端与服务端文件版本均应为 `0.26.0`。
- `SPT_Runtime/user/mods` 中只能存在一份 `ObjectsPreview.Server.dll`；旧 `Volcano-ObjectsPreview` 部署会在发布时迁移清理。
- 完整退出并重启 SPT Server 与游戏客户端，旧进程不会热加载 DLL。

## 必测

1. 打开商人任务详情，悬停一个带地图、装备或状态限制的 Kill/Shot 目标。
   - 标题和失败风险最先出现。
   - 下一段显示类似“条件组合：击杀 + 地图 + 装备限制”的摘要。
   - 原有角色图、人体图、武器/配件/装备轮播仍正常。
   - 任务描述位于最后的灰色“任务原文”区块。
2. 悬停 FindItem/HandoverItem、放置/信标、撤离、技能、商人信誉、藏身处、关联任务、出售目标各一条。
   - 原有图标、计数、双击交互与地图按钮不变。
   - 失败、解锁和单局限制不会被埋在原文之后，也不会重复显示。
3. 检查一条文本很长或限制较多的目标。
   - Tooltip 不越出屏幕上下边界。
   - 关键条件在前，即使末尾原文被省略也不影响第一眼读取要求。
4. 若档案中有 `PrestigeLevel` 完成目标，确认显示紫色“转”进度格、当前值、要求值和达标状态；普通 `Level` 完成目标使用“等”。
5. 检查 `BepInEx/LogOutput.log`。
   - 打开任务页后不应再新增 `AccessTools.Property ... ChildConditions` 警告。
   - 不应出现 ObjectsPreview 0.26.0 的未处理异常。

## 自动检查

```powershell
pwsh -NoProfile -File tools/audit_condition_templates.ps1
pwsh -NoProfile -File tools/test_regressions.ps1 -Configuration Debug
pwsh -NoProfile -File tools/test_regressions.ps1 -Configuration Release
pwsh -NoProfile -File tools/test_server_component.ps1 -Configuration Debug
pwsh -NoProfile -File tools/test_server_component.ps1 -Configuration Release
```

条件审计应报告原版 32 种、当前合并库 33 种，缺失模板为 0。若 Mod 列表改变，任务数与复合结构数允许变化，但任何 `MISSING` 都应先补模板再发布。
