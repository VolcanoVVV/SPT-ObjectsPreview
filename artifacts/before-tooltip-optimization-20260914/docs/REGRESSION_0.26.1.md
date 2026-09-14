# 0.26.1 混合撤离结果回归

## 根因样本

- 任务：`d6ccdcd79b99c2d58e45a774`
- 目标：`fe47ad611aa4a2534ac3f277`
- 条件：`Location=[Sandbox, Sandbox_high]`、`ExitStatus=[Survived, Transit]`
- 原文：从中心区安全逃离

0.26.0 只检查是否包含 `Transit`，因而错误跳过所有普通 `Extract` 标记；目标又没有定向转移目的地，左侧最终没有任何轮播页。

## 实机步骤

1. 完整重启 SPT Server 与游戏客户端，确认服务端与 BepInEx 均加载 ObjectsPreview 0.26.1。
2. 打开“序幕 - 塔科夫之旅”的“从中心区安全逃离”。
3. 悬停撤离图标：左侧应轮播 Dynamic Maps 中心区地图收录的普通撤离点，右侧显示收录数量，不再显示“暂无坐标收录”。
4. 回归一条只允许 `Transit` 且明确目的地的任务：应只显示对应定向转移点，不能混入普通撤离点。
5. 回归一条指定 `ExitName` 的任务：仍应只显示指定撤离点。

自动回归覆盖：混合 `Survived + Transit` 保留普通撤离点；`Transit-only` 排除普通撤离点；无 `ExitStatus` 的 `ExitName` 仍收集普通撤离标记。
