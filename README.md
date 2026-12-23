# Volcano-ObjectsPreview

面向 SPT 任务界面的目标预览 Mod。当前版本为 **1.0.0**。主分支和解决方案默认构建 **SPT 5.0 BE IL2CPP（EFT 48982）**。客户端与服务端需对应同一游戏版本。

原版 SPT 4.1 Mono 代码保存在 [4.1-legacy](https://github.com/VolcanoVVV/SPT-ObjectsPreview/tree/4.1-legacy)。

它在原任务目标旁显示物品、角色、武器、状态、商人或地点入口，并通过统一 Tooltip 展示结构化要求。Mod 只读取任务、仓库、装备和地图数据，不修改任务规则、奖励或完成进度。

## 安装

发布包应保持以下两个目录结构：

```text
BepInEx/plugins/Volcano-ObjectsPreview/
  Volcano-ObjectsPreview.dll
  data/

SPT_Runtime/user/mods/Volcano-ObjectsPreview/
  Volcano-ObjectsPreview.Server.dll
```

1. 关闭 SPT 服务端和游戏客户端。
2. 将发布包中的 `BepInEx` 与 `SPT_Runtime` 合并到游戏根目录。
3. 删除旧版 `BepInEx/plugins/ObjectsPreview` 文件夹或散装的 `BepInEx/plugins/ObjectsPreview.dll`，避免重复加载。
4. 启动服务端，再启动客户端。

客户端是主要组件。服务端伴随组件提供最终任务地图和第三方区域元数据；缺少服务端组件时客户端仍可运行，但部分第三方任务的局外地图信息会减少。

地图跳转、楼层选择和区域覆盖需要安装 Dynamic Maps。未安装时其他 Tooltip、物品和条件预览仍可使用。

## 主要功能

- 物品、战斗和区域提示框随画布宽度调整。长正文会自动滚动，在开头和末尾各停留 2 秒，标题和图标保持可见。
- 多候选物品按可用宽度每页显示 2 至 4 格缩略图，同页切换复用已加载的图标，并预取下一页。
- Kill / Shot 显示目标角色、武器、装备、配件、身体部位、时段、状态和区域限制。
- 地点、安放、信号弹、撤离、转移及任务物品可联动 Dynamic Maps，支持离线坐标、实时触发器和已学习区域边界。
- WeaponAssembly 显示推荐武器、逐项达标情况，并在工作台可用时打开原版武器构建界面。
- 技能、商人好感/忠诚度、藏身处、任务依赖、Arena、出售目标和特殊状态使用各自的结构化预览。
- 5.0 BE 基础任务中识别到的 35 种任务条件均有预览模板。遇到未知第三方条件会显示类型名。
- BEAR、USEC 和其他角色使用外置全身图。静态图片在局外只产生普通纹理内存占用，不会加载完整人物模型。
- 自定义任务说明支持保存后自动重载；角色图、坐标、区域目录与枪匠推荐均使用外置 JSONC。

## F12 设置

| 分组 | 选项 | 默认值 | 作用 |
| --- | --- | ---: | --- |
| 通用 | 启用模组 | 开 | 总开关 |
| 通用 | 显示隐藏目标详情 | 关 | 显示受可见性条件控制的后续目标，可能剧透 |
| 地图联动 | 启用动态地图联动 | 开 | 允许地图跳转、居中和覆盖层 |
| 界面 | 物品格大小 | 46 | 任务行物品格尺寸 |
| 界面 | 格内物品缩放 | 0.86 | 物品 Sprite 相对格子的比例 |
| 界面 | 进度头像与图标大小 | 46 | 商人、技能和设施图标尺寸 |
| 界面 | 缩略图轮换间隔 | 1.5 秒 | 多物品、角色和武器页面轮换速度 |
| 界面 | 双击间隔 | 0.35 秒 | 双击打开原生物品详情的识别窗口 |
| 界面 | 提示框 显示组合方式 | 关 | 显示条件组合摘要 |
| 界面 | 提示框 显示解锁条件 | 关 | 显示前置解锁条件摘要 |
| 调试 | 详细日志 | 关 | 输出分类、绑定和地图定位诊断 |

## 使用提示

- 将鼠标停在新增缩略图或按钮上查看详情；多页内容会自动轮换，物品页悬停时暂停。
- 双击物品缩略图可打开游戏原生检视。
- 地图钉会打开 Dynamic Maps、选择地图与楼层并居中；多候选目标可重复点击切换。
- 某些原版或第三方 `VisitPlace` 任务只提供区域 ID，不提供局外坐标。Tooltip 会先说明已识别区域；进入对应地图约 8 秒后，客户端会尝试读取 Collider 并缓存到 `BepInEx/config/ObjectsPreview/area_geometry.learned.json`。
- `objective_guides.jsonc` 是玩家文件，项目的标准部署脚本不会覆盖它。

## 自定义内容

随客户端安装的 [自定义内容教程](Data/CUSTOM_CONTENT_GUIDE.md) 介绍任务说明、角色图、枪匠推荐、静态坐标和区域目录的格式。第三方服务端 Mod 如需直接提供区域几何，参见 [服务端集成说明](docs/SERVER_COMPANION.md)。

## 兼容性与边界

- 5.0 BE 客户端依赖 BepInXDX 6 和 SPTushonka。JSONC 和服务端响应由 .NET 10 内置的 System.Text.Json 读取。BE 更新后请重新生成 interop 并验证任务补丁。
- Dynamic Maps 是软依赖；地图定义缺失时不会阻止任务页打开。
- 外置坐标是快照，不会天然覆盖以后新增或高度定制的任务。
- 区域 ID 已识别不等于坐标已知。项目不会依据文字编造精确位置，也不会在局外加载完整地图或人物模型。
- 首次发布前建议完成 [正式版验收清单](docs/RELEASE_CHECKLIST.md) 中的实机冒烟测试。

## 开发

开发结构、构建、协议与维护边界见 [开发说明](docs/DEVELOPMENT.md)，版本摘要见 [变更记录](docs/CHANGELOG.md)。统一构建与部署：

```powershell
pwsh -NoProfile -File tools/build_and_deploy.ps1
```

默认目标为 5.0 BE。4.1 请传入 `-GamePath "V:\EFToffline\EFToffline - 4.1debug"`。脚本会先执行 Release 构建与两端回归检查，再备份现有安装、迁移玩家自定义攻略、部署并核验哈希。

## 素材与数据

地点数据来源见 [Data/NOTICE.md](Data/NOTICE.md)，角色图片来源与再分发提示见 [Data/portraits/NOTICE.md](Data/portraits/NOTICE.md)。Escape from Tarkov 的名称、角色与游戏素材归 Battlestate Games 及其授权方所有。
