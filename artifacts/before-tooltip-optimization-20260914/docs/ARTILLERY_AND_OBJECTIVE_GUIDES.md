# 炮击区预览与自定义目标说明

更新时间：2026-09-10。实现版本：0.18.0。

## 炮击区

- `ConditionUnderArtilleryFire` 本身不携带地点；客户端改从 `GlobalConfiguration.ArtilleryShelling.ArtilleryMapsConfigs` 读取游戏当前实际配置。
- 只展示 `UsedInPlanedShelling=true` 的计划炮击区，不把信号枪呼叫炮击使用的通用区域混入任务范围。
- 每个区域使用原版 `Center`、`Rotate`、`GridStep` 与 `Points` 计算旋转矩形边界；不依赖 Collider 学习缓存，局外即可得到范围。
- Tooltip 左侧按 F12“缩略图轮换间隔”在原版炮击图标与各地图裁剪图之间轮换。
- 行内地图按钮复用安全地图导航：打开 Dynamic Maps、切图、绘制橙红色临时炮击边界并居中。
- 0.17.0 将单次覆盖层改为地图会话：地图界面保持打开时监视 `CurrentMapDef` 和 `MapMarkerContainer`；玩家在 Dynamic Maps 下拉框手动换图后，旧范围会销毁，并只在新地图存在对应计划炮击区时重建。切到无炮击数据地图时不保留上一张图的范围。
- 0.17.2 在地图页加入“下一炮击地图”按钮；每次点击直接切换到下一张有计划炮击区的地图、重绘范围并居中。用户也可继续使用 Dynamic Maps 原生地图下拉框自由切换，覆盖层会同步。
- 首版显示配置中的全部“潜在计划炮击区”，不是某一局已经随机选中的实际落弹区。实际局内激活区属于后续可选增强。

## 自定义目标说明 JSONC

运行时文件：`BepInEx/plugins/ObjectsPreview/data/objective_guides.jsonc`。

- `questId` 必填，`conditionId` 可选；精确目标条目优先于任务级通用条目。
- `title`、`description`、`steps` 都是可选展示字段；`replaceOriginal=false` 时追加到原目标文字，设为 `true` 时替换原目标文字。
- 文件修改时间变化后会自动重读；保存后重新打开任务页面即可，不需要重新编译或重启客户端。
- 部署过程只在目标文件不存在时创建初始模板，不覆盖用户已经编辑的 JSONC。
- 说明在目标分类完成后统一注入，因此物品、战斗、地点、状态、枪匠及第三方未知条件均可复用，不需要为某个任务编写 DLL 特判。

面向玩家的最简教程随插件部署到 `data/objective_guides_README.md`。

## 本轮手动测试

1. 打开“赴汤蹈火”（Into the Inferno）的炮击目标。
2. 悬停缩略图：左侧应在炮击图标和海关、海岸线、森林、储备站的炮击范围图之间轮换。
3. 点击地图按钮：应进入 Dynamic Maps，对应地图出现橙红色边界并自动居中；连续点击“下一炮击地图”应依次浏览海关、海岸线、森林、储备站。使用原生地图下拉框切换时也应同步范围，切到其他地图应无范围残留。
4. 在 `objective_guides.jsonc` 添加当前任务 ID 的一条说明，保存并重新打开任务页；自定义标题、说明和步骤应出现，原说明是否保留应符合 `replaceOriginal`。

若炮击目标只有图标而没有地图页/地图按钮，检查日志中的 `Unable to read original artillery map configuration`；若 Tooltip 有地图页但点击失败，检查是否安装并启用了 Dynamic Maps。
