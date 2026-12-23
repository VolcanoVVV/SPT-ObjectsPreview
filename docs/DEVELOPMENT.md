# 开发说明

## 项目结构

| 路径 | 职责 |
| --- | --- |
| `Conditions/` | 条件树遍历、类型模板、主预览分类和空间目标解析 |
| `Models/` | UI 与解析器之间使用的预览模型 |
| `UI/` | 任务行按钮、统一 Tooltip、分页图标、区域图和原生界面入口 |
| `Integrations/` | Dynamic Maps、服务端元数据、离线坐标、角色图、自定义说明与枪匠推荐 |
| `Patches/` | `QuestObjectiveView` 生命周期和可选隐藏目标补丁 |
| `Data/` | 运行时 JSONC、角色图片与来源说明 |
| `ServerMod/ObjectsPreview.Server/` | SPT 4.1 与 5.0 BE 的 .NET 10 只读伴随组件 |
| `tools/` | 条件审计、回归检查、构建与部署 |

客户端程序集名为 `Volcano-ObjectsPreview`，根命名空间仍为 `ObjectsPreview`，BepInEx GUID 仍为 `com.volcano.objects-preview`。服务端 GUID 为 `com.volcano.objectspreview`，路由为 `/objects-preview/metadata`。正式版改名不改变这些兼容标识。

## 条件处理

`ObjectiveClassifier` 为每条目标生成一个主预览，同时由 `ConditionTemplateRegistry` 保留完成、可见性与失败作用域的组合信息。主类型按更具体的语义优先，例如 Kill/Shot 优先于同一 Counter 内的 Location；未知条件写入组合模型并在 Tooltip 显示类型名。

当前位置、状态、动作、装备和物品信息尽量来自实际 `Condition`，而不是任务 ID 白名单。地图来源优先级为：

1. 当前目标的结构化 Location；
2. 服务端区域几何、离线坐标或已学习区域对应的地图；
3. 目标本地化描述中的可靠地图名称；
4. 任务级地图。

任务级 `any` 不代表某个 VisitPlace 在所有地图都存在。描述推断必须在 UI 中标为提示，不能声称是严格条件。

## UI 与性能边界

- 所有 Mod 自建 Tooltip 使用统一面板和鼠标边缘避让；不全局替换原版 Tooltip。
- 任务行来自对象池，所有监听、异步回调和静态 Tooltip 所有者都必须在重绑/关闭时按代次失效。
- EFT 的物品图标生成共用预览相机。不同模板必须进入 `ItemIconCache` 串行队列；当前可见项优先，后台只预取下一页。
- 物品页按正文宽度复用 2 至 4 个缩略图。翻页时更新请求版本，同一页内只更换大图和标题并重启阅读计时。战斗要求仍按四格分页。
- `ObjectivePreviewController` 负责绑定与回收。物品、战斗、地点、进度分别在对应的渲染器里处理，只有当前渲染器接收每帧更新。物品和特殊目标也会借用地点按钮，回收时一起清理。
- `TooltipFrame` 创建共享面板和正文遮罩。正文根据实际字体和可用宽度测量，超高时仅移动遮罩内的内容，保持鼠标滚轮交给底层列表。
- `DynamicMapsApi` 在主线程按成员签名缓存反射结果，地图列表只在同一帧、同一下拉框实例中复用。1.4 的控制器居中接收世界坐标，楼层和标记使用地图坐标。旧版仍使用地图视图平移。
- 禁止在 `Update` 中执行 `Resources.FindObjectsOfTypeAll`、全仓库扫描或反射成员搜索。区域触发器按战局扫描并持久化，地图反射入口应缓存。
- 静态角色 PNG 比局外实例化人物模型稳定得多。人物模型会引入 bundle、材质、Animator、骨骼和相机渲染成本，不适合作为任务列表常驻预览。

## 服务端边界

伴随组件读取所有 Mod 修改完成后的最终 `TemplateTable.Quests`，只输出任务地图、区域目录与可用几何。它不修改任务、奖励、档案或 `/client/quest/list`。第三方任务自身的错误不能在本项目中静默修补。

schema 1 的新增字段必须保持可选；客户端要接受旧服务端缺少字段，旧客户端也应能忽略新字段。SPT 的目标字段使用 `ListOrT<string>`，读取时必须分别处理单值和列表。

## 构建与部署

需要本机安装可用的 .NET SDK，并配置游戏路径。可以复制 `GamePaths.props.example` 为不提交的 `GamePaths.props`，或在命令行传入 `GamePath` / `SPTRoot`。

默认脚本选择 5.0 BE。传入 -GamePath 可指定游戏根目录，脚本按 SPTarkov.Server.Core.dll 版本和客户端文件选择构建。5.0 使用主解决方案，4.1 分别构建 Mono 客户端和共享服务端。服务端通过 SPTRoot 定位对应的安装目录和版本。请保留同一游戏根目录下的 BepInEx 与 SPT_Runtime。

只做中间构建时可分别运行以下命令。

```powershell
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
# 可选的 4.1 兼容性检查
dotnet build ObjectsPreview.csproj -c Release -p:DeployToGame=false
dotnet build ServerMod/ObjectsPreview.Server -c Release "-p:SPTRoot=V:\EFToffline\EFToffline - 4.1debug" -p:DeployToGame=false
```

正式交付：

```powershell
pwsh -NoProfile -File tools/build_and_deploy.ps1
```

脚本顺序为构建、客户端回归、服务端回归、备份、迁移自定义攻略、两端部署、旧目录清理和哈希核验。不要在游戏或服务端运行时强制结束进程；DLL 被占用时应报告并让用户自行关闭。

5.0 BE 构建产物

```text
IL2CPP/bin/Release/net10.0/Volcano-ObjectsPreview.dll
IL2CPP/bin/Release/net10.0/data/
ServerMod/ObjectsPreview.Server/bin/BE/Release/net10.0/Volcano-ObjectsPreview.Server.dll
```

4.1 构建产物

```text
bin/Release/Volcano-ObjectsPreview/Volcano-ObjectsPreview.dll
bin/Release/Volcano-ObjectsPreview/data/
ServerMod/ObjectsPreview.Server/bin/Release/net10.0/Volcano-ObjectsPreview.Server.dll
```

## 自动验证

- tools/test_il2cpp.ps1 在独立 PowerShell 进程中检查 48982 互操作签名、组件构造函数和元数据读取。可用 -MetadataPath 指向 SPT 客户端解码后的接口 JSON。
- IL2CPP Debug 版在客户端带 -objects-preview-smoke 参数启动时，会使用临时组件和模拟条件检查事件和预览。Release 不包含测试入口。
- `tools/test_regressions.ps1` 加载真实游戏程序集与客户端产物，验证条件解析、分页状态、地图/坐标、配置默认值、元数据兼容及重要 UI 纯逻辑。
- `tools/test_server_component.ps1` 加载真实 SPT 服务端程序集，验证 Mod 元数据、路由、最终任务区域关联和第三方区域源。
- `tools/audit_condition_templates.ps1` 对原版与最终合并任务库统计条件类型，确保每种已观察类型都有模板。

部署脚本不启动 Unity 场景。发布判断还需要 [实机验收](RELEASE_CHECKLIST.md)。

## 修改原则

- 优先按条件类型、字段形状或公共接口修复，不在生产代码加入单个任务 ID 特判。
- 新增第三方数据形状时必须有严格字段要求，避免把普通 JSON 对象误当区域。
- 保留软依赖：Dynamic Maps、WTT 和第三方区域框架缺失时均应安全降级。
- 部署不得覆盖玩家的 `objective_guides.jsonc`。
- 更新版本时同步插件常量、客户端程序集版本、服务端项目版本、元数据版本、回归期望值和文档。
- 每次修改交付都执行两端构建与部署，安装位置以根目录 `AGENTS.md` 为准。
