# 0.20.0 撤离点地图缩略图

日期：2026-09-12。代码与离线验证已完成，实际 UI、地图层和轮播效果待游戏内确认。

## 功能

- 仅限制撤离地图的目标：Tooltip 左侧展示该地图在 Dynamic Maps 中收录的撤离点，每个点一页。
- 指定撤离点的目标：仅展示匹配该条件的撤离点，保留原有 exit ID 别名匹配；同一目标有多个点时轮播。
- 缩略图复用 Collider 区域预览的 SVG 图层、坐标旋转、楼层选择和裁剪变换。撤离点以绿色圆点和白色描边表示，周围约 160 米范围用于帮助辨认地形；圆点不是撤离触发范围。
- 左侧显示地图、撤离点名称和 `当前/总数`；地点名称沿用地图数据。多页按现有 F12 轮播间隔播放，默认 1.5 秒；右侧保留任务说明与允许撤离结果。
- 为地图图片预留至少 300 像素高的 Tooltip，避免短说明把地图挤成细条；名称区增加深色底以改善对比。
- 只使用任务允许的地图，不混用另一地图来源的坐标；重复坐标去重。明确的转移路线或仅允许 Transit 的条件继续使用原来的转移展示。
- Dynamic Maps 未安装、图层未就绪、没有匹配撤离点时，保留原图标和文字提示。指定点未匹配时不会擅自改成显示该地图全部撤离点。

地图数据包含不同阵营和附加条件的出口，本功能是位置参考，不宣称当前战局已开放全部出口。Tooltip 明确提示出生点、阵营与撤离条件限制。悬停不会切换地图页、改变撤离状态或添加战局 HUD 标记；点击导航行为沿用原版插件实现。

## 验证

- Debug / Release 构建均为 0 warning、0 error。
- 两种配置各通过 115 条断言（包含此前 102 条回归）。
- 新增检查：地图过滤、指定撤离点匹配、无匹配后备、多地图、替代地图来源隔离、重复/无效坐标过滤、轮播候选排序、标点几何、楼层高度保留、旋转中心对齐、本机海关数据与 `customs_sniper_exit` 别名匹配。
- 测试不模拟 Unity 原生绘制；图片清晰度、实际楼层、25 点等较长轮播列表的体验，以及显示/关闭后的生命周期需要实机验收。

```powershell
dotnet build ObjectsPreview.sln -c Debug -p:DeployToGame=false
pwsh -NoProfile -File tools/test_regressions.ps1 -Configuration Debug
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
pwsh -NoProfile -File tools/test_regressions.ps1 -Configuration Release
```

Debug SHA-256：`19565C4A8DB7AF63F2E98F5BCAF1D85EA16CC52F99FD67097793A76815E64C43`。

Release SHA-256：`46E8982F98A5133DE0FC4E2B0CC523A06339F75AFFD0FCEEA14A1068E3C72D19`。

修改前源码备份：`artifacts/backups/source-pre-0.20.0-20260912-201531.zip`。

已于 2026-09-12 20:23:25 将 Debug 0.20.0.0 的 DLL/PDB 部署到测试实例 `V:\EFToffline\EFToffline - 4.1debug\BepInEx\plugins\ObjectsPreview\`，部署 DLL 与上面的 Debug SHA-256 一致。旧 DLL/PDB 和 `deployment.json` 位于 `artifacts/backups/pre-0.20.0-20260912-202325/`。43 个数据及缓存文件部署前后哈希相同。

如需回退，退出客户端后将该备份中的 DLL/PDB 覆盖回原插件目录；不要放到 plugins 下其他位置重复加载。

## 请手动确认

1. 完整重启客户端并确认版本 0.20.0。悬停参考图中的“以幸存状态撤离海关”：左侧应为裁剪地图和绿色点，右侧保留原任务说明，不再在有地图图片时显示“暂无坐标收录”。
2. 保持悬停数秒：地点图、名称与页码同步轮换；标题仍为任务地图要求，不被地点名称替换。离开目标后面板关闭，重新悬停从第一页开始。
3. 找一个指定出口的目标（例如 Dorms V-Ex 或信号弹出口）：只显示对应地点。图中绿色点应对齐完整 Dynamic Maps 地图上的该出口，并选中正确楼层。
4. 在商人任务、角色任务页面重复打开、关闭并快速切换目标；缩略图不串到其他任务。普通物品轮播、枪匠 Tooltip、Collider 与炮击预览保持正常。
5. Dynamic Maps 不可用时应安全保留原提示；未知出口不得显示无关出口。转移类目标仍检查正确出发地图与方向。

反馈请包含任务/目标名称、截图、是否局内、商人或角色任务入口，以及出现异常时的日志片段。
