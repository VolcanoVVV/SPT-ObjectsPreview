# 0.19.0 返回任务警告修复与枪匠诊断

日期：2026-09-11。已构建、离线验证并部署 Debug；尚未在游戏内验收。0.18.1 原有实机清单仍保留，不能视为已全部通过。

## 黄字原因与修复范围

检查的 `BepInEx/LogOutput.log` 更新时间为 2026-09-11 15:33:18，加载版本为 0.18.1。

- **440 条炮击配置属性查找警告属于本插件**。`ArtilleryAreaProvider.ReadMember` 先调用 `AccessTools.Property`，失败后再读字段。实际客户端的 `Center`、`GridStep`、`Points`、`Rotate`、`UsedInPlanedShelling`、`ShellingZones` 等是字段；字段读取可以成功，但前一次失败已经输出黄字。返回任务重建预览会重复读取配置，因此出现成批警告。
- **116 条 ChildConditions 属性查找警告来自 SearchBarExtended**。已在其部署 DLL 的 `AppendConditionTree` 中确认：调用 `AccessTools.Property(condition.GetType(), "ChildConditions")`，但当前客户端 `Condition.ChildConditions` 实际为字段。这个路径不仅输出警告，还会跳过该字段中的子条件搜索。当前版本没有修改 SearchBarExtended，其警告仍可能出现，需要在对应项目修复。
- 其他插件启动阶段的 Harmony 兼容性警告不属于这次炮击读取修复。不能以日志中仍有黄色文字就判断本修复失败，应核对具体成员名与来源。

本插件改为标准反射查找字段/属性，支持继承成员，并按类型和成员名称缓存结果（包含可选成员不存在的结果）。不改变全局日志级别，不拦截 Harmony 警告；真实读取异常仍交给原有异常日志处理。

## 新增：推荐配装未安装项诊断

路线图阶段 5 的首个后续功能已实现：

- 枪匠目标 Tooltip 和齿轮 Tooltip 显示推荐预览已包含/要求配件数量。
- 未安装项按本地化名称列出，区分无法创建配件、无兼容槽位、必需配件占位冲突、安装被拒绝。
- “无兼容槽位”只说明当前构建没有合适槽位，可能是前置配件缺失或型号不兼容，不擅自断言具体缺少哪一个转接件。
- 默认预设已带的指定配件计入已包含数；重复/空配件 ID 不重复计数；每个待装配件在单次构建中只创建一次，减少无效尝试和重复日志。
- 替换原配件后若安装失败，会恢复原配件；恢复失败则终止该次推荐生成并按原有逻辑降级，不继续提供缺件构建。
- 推荐构建彻底失败时明确提示默认武器预览，避免用成功计数误导玩家。
- 诊断对象是临时推荐预览的组装情况，不是仓库采购清单；原版任务提交判定保持独立。

本轮没有扩展服务端、初始化 Git 或改动其他插件 DLL。

## 自动验证

- Debug / Release 均 0 warning、0 error，各通过 **102 条断言**。
- 独立 .NET Framework 测试程序使用真实 HarmonyX 日志事件：旧属性查找产生警告；新实现对已存在字段及不存在可选成员累计 1,000 次重复查找，产生 **0 条 Harmony 消息**。
- 同时验证真实炮击字段值、字典 Key 属性、继承私有属性、实际 getter 异常不被吞掉；验证四类诊断文案、计数、去重、UI 说明接入及彻底失败提示。
- 包含原 0.18.1 的 83 条回归检查。Unity 原生槽位操作、替换失败恢复、游戏 UI 布局和返回页签生命周期仍需实机测试。

在项目根目录执行：

```powershell
dotnet build ObjectsPreview.sln -c Debug -p:DeployToGame=false
pwsh -NoProfile -File tools/test_regressions.ps1 -Configuration Debug
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
pwsh -NoProfile -File tools/test_regressions.ps1 -Configuration Release
```

脚本使用 PowerShell 7 与 Windows .NET Framework 编译器。HarmonyX 的警告对照在独立 Framework 进程中进行，避免在 PowerShell Core 下初始化当前游戏版本的 AccessTools。

## 部署与备份

客户端退出后，仅部署 Debug DLL/PDB 到 `V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\`。

- DLL 版本：0.19.0.0。
- Debug/部署 SHA-256：`6646E4166670BE6A4B6AFA5C327FD16CA3D56E4010863F53AA9635F49A1062FF`。
- Release SHA-256：`68554D93E67E4384128946C73EC4C0333E1DB31390E15D78204828085092CA72`。
- 43 个插件 data 文件及存在的学习缓存逐个校验，内容未变。
- 旧 DLL/PDB：`artifacts/backups/pre-0.19.0-20260911-154618/`；同目录包含部署清单及修复前相关警告摘录。
- 修改前源码和文档备份：`artifacts/backups/source-pre-0.19.0-20260911-153526.zip`。

回退时先退出游戏，将程序备份中的 DLL/PDB 覆盖回插件目录。不要把备用 DLL 放到 plugins 的其他位置重复加载。

## 本轮实机测试

1. 完整重启游戏，确认加载版本 0.19.0。分别从商人任务、角色任务打开“赴汤蹈火”地图，再点“返回任务”，往返数次。应正常恢复来源页，且不新增 `ArtilleryShelling... name Center/GridStep/Points/Rotate/UsedInPlanedShelling/ShellingZones` 警告；炮击地图范围和循环按钮仍正常。
2. 打开已配置推荐配方的枪匠目标，分别悬停武器格与齿轮。已包含数量一致，完整构建不列出失败项；检查长配件名称和较多失败项时的排版。
3. 在备份配方文件后，使用一个测试条目加入不存在的配件 ID，重启游戏。应列出“无法创建配件”，仍可看到其他已生成的部分构建。测试后恢复配方。不要为此改动实际库存或任务状态。
4. 对确实无法共存或缺少前置附件的配方，检查诊断是否对应当前实际情况；没有这类样本可标为待覆盖，不能仅凭文案测试宣称安装逻辑已验证。
5. 已建/未建工作台、拥有/没有对应枪体各回归一次。可提交数量仍依据原版完整任务判定，不因推荐预览生成成功就增加。

反馈异常时提供任务名称、进入路径、截图，以及本轮日志对应时间段。若剩余黄字写的是 `ChildConditions`，应转到 SearchBarExtended 的上述查找实现继续处理。

下一阶段建议：在本轮实机反馈后继续启动时版本/反射签名自检与原版任务测试矩阵；多坐标选择列表另行作为一批 UI 变更推进。
