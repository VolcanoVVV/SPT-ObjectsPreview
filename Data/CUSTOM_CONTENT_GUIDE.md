# Volcano-ObjectsPreview 自定义内容教程

本教程适用于 1.0.0。安装后的数据目录为：

```text
BepInEx/plugins/Volcano-ObjectsPreview/data/
```

所有清单都使用 JSONC，可写 `//` 或 `/* ... */` 注释。修改前先备份文件；少一个引号或多一个末尾逗号都可能使整份文件加载失败。开启 F12 的“详细日志”后，可在 `BepInEx/LogOutput.log` 查看加载原因。

`objective_guides.jsonc` 是玩家专用文件，标准部署会保留。其他文件属于随 Mod 更新的基础目录，升级可能覆盖；长期维护的扩展应同步保存到项目源 `Data/`，或在升级前备份并合并。

## 1. 添加任务说明

编辑 `data/objective_guides.jsonc`。这是唯一支持运行时重读的自定义文件：保存后重新打开任务页面即可，不需要重启客户端。

最小示例：

```jsonc
{
  "guides": [
    {
      "questId": "任务ID",
      "conditionId": "目标条件ID",
      "title": "攻略提示",
      "description": "从东侧入口进入建筑。",
      "steps": [
        "取得钥匙",
        "找到二楼房间",
        "以存活状态撤离"
      ],
      "replaceOriginal": false
    }
  ]
}
```

| 字段 | 必填 | 说明 |
| --- | ---: | --- |
| `questId` | 是 | 任务 ID |
| `conditionId` | 否 | 目标条件 ID；推荐填写，避免说明出现在同任务所有目标上 |
| `title` | 否 | 自定义小标题 |
| `description` | 否 | 补充正文 |
| `steps` | 否 | 字符串数组，界面自动编号 |
| `replaceOriginal` | 否 | 默认 `false`，追加原文；`true` 仅替换目标原文 |

`title`、`description`、`steps` 至少提供一项。精确匹配 `questId + conditionId` 的记录优先；没有 `conditionId` 的记录是任务级后备。同一个键不要重复，读取时使用第一条匹配记录。

获取 ID：

1. 在 F12 开启“详细日志”。
2. 打开需要定制的任务。
3. 在 `BepInEx/LogOutput.log` 搜索 `Bound preview quest=`。
4. 复制同一行的 `quest=` 和 `condition=`。

自定义说明只改变显示文本，不改变条件、奖励或完成判定。`replaceOriginal` 也不会隐藏 Mod 解析出的地图、数量、装备和状态要求。

## 2. 添加或替换角色图片

将透明 PNG 放入 `data/portraits/`，然后编辑 `data/combat_portraits.jsonc`。修改后完整重启客户端。

```jsonc
{
  "characters": [
    {
      "key": "my_boss",
      "name": "自定义首领",
      "roles": ["bossMyRole"],
      "targets": [],
      "images": ["my_boss.png"]
    }
  ]
}
```

- `roles` 匹配任务条件中的 `savageRole`，通常是最准确的入口。
- `targets` 匹配 Kill/Shot 的目标字符串，例如 `Bear`、`Usec`、`AnyPmc`。
- `images` 可列多张；同一目标会按条件稳定选择，不会每次悬停随机跳图。
- `key` 用于内部 Sprite 名称，建议全小写且唯一；`name` 是 Tooltip 显示名。

可按武器提供变体：

```jsonc
{
  "key": "my_boss",
  "name": "自定义首领",
  "roles": ["bossMyRole"],
  "targets": [],
  "images": ["my_boss.png"],
  "variants": [
    {
      "image": "my_boss_rifle.png",
      "weaponTemplateIds": ["武器模板ID"]
    },
    {
      "image": "my_boss_sniper.png",
      "weaponCategoryIds": ["武器分类ID"]
    }
  ]
}
```

精确武器/分类变体优先，其次使用无武器规则的变体，再回退 `images`。推荐制作透明背景、人物居中且留少量边距的竖图；内置 BEAR/USEC 为 384×768。缺图或图片损坏时会退回文字，不会阻止任务界面。

静态图片比在局外调用人物模型更适合任务列表。人物模型需要加载 bundle、材质、骨骼、Animator 和额外相机，还要处理装备与灯光；多个 Tooltip 或任务行会产生明显的内存、加载和渲染负担。PNG 只在实际需要时解码并缓存，更稳定也更容易控制外观。

## 3. 添加枪匠推荐

编辑 `data/weapon_build_recommendations.jsonc`，修改后重启客户端。推荐使用数组格式，尤其是第三方任务或一个任务有多个 WeaponAssembly 目标时：

```jsonc
{
  "builds": [
    {
      "questId": "任务ID",
      "conditionId": "目标条件ID",
      "name": "推荐配装名称",
      "weaponTemplateId": "武器模板ID",
      "requiredParts": [
        "配件模板ID一",
        "配件模板ID二"
      ]
    }
  ]
}
```

| 字段 | 必填 | 说明 |
| --- | ---: | --- |
| `questId` | 是 | WeaponAssembly 所属任务 |
| `conditionId` | 否 | 多目标任务推荐填写；精确目标优先 |
| `name` | 否 | 推荐名称 |
| `weaponTemplateId` | 否 | 省略时使用任务条件的第一个目标武器 |
| `requiredParts` | 是 | 要安装的配件模板 ID，至少一项 |

也支持以任务 ID 为键的紧凑格式：

```jsonc
{
  "任务ID": {
    "QuestName": "推荐名称",
    "ConditionId": "可选目标ID",
    "WeaponTemplateId": "可选武器ID",
    "RequiredParts": ["配件ID"]
  }
}
```

插件从武器默认预设开始安装这些配件；冲突、没有兼容槽位或缺少必要部件会显示在 Tooltip。真正的“可提交”仍使用游戏原版完整条件判定，推荐数据不会绕过工作台、耐久、人体工学、尺寸等要求。若任务条件本身包含 `containsItems`，即使没有外置记录也会自动生成推荐。

## 4. 添加局外目标坐标

编辑 `data/objective_locations.jsonc`，修改后重启客户端。坐标必须来自任务框架或地图工具的真实 EFT 世界坐标，不能填写 Dynamic Maps 屏幕像素。

```jsonc
{
  "source": "MyQuestPack 1.0",
  "generated": "2026-09-14",
  "locations": [
    {
      "id": "目标条件ID",
      "m": "woods",
      "zone": "区域ID",
      "x": 100.0,
      "y": 5.0,
      "z": -20.0
    }
  ]
}
```

- `id` 和 `zone` 至少应有一个；同时填写可提高不同条件结构下的命中率。
- `m` 必须是支持的地图别名：`customs`、`factory`、`factory4_day`、`factory4_night`、`ground-zero`、`interchange`、`lighthouse`、`reserve`、`shoreline`、`streets-of-tarkov`、`the-lab` 或 `woods`。
- `x/y/z` 是 EFT 世界坐标。插件内部会转成 Dynamic Maps 所需的 `(x, z, y)`。
- 同一目标可写多条记录，点击地图入口时会按候选位置切换。

如果只有区域 ID、没有可靠坐标，可以把它加入下一节的区域目录，让客户端进图学习；不要为了消除提示而编造一个中心点。

## 5. 添加需要进图学习的区域 ID

编辑 `data/combat_area_zones.jsonc`，修改后重启客户端：

```jsonc
{
  "source": "MyQuestPack 1.0",
  "generated": "2026-09-14",
  "zoneIds": [
    "my_kill_zone",
    "my_visit_zone"
  ]
}
```

进入地图、主玩家生成约 8 秒后，客户端在当前场景的 `TriggerWithId` 中查找这些 ID，读取 Collider 边界并保存到：

```text
BepInEx/config/ObjectsPreview/area_geometry.learned.json
```

没有匹配 Trigger、对象尚未加载或没有可用 Collider 时不会生成缓存。服务端 1.0.0 也会自动下发最终任务引用的 VisitPlace/InZone 区域目录，因此正常任务通常不必手工加入这里；这个文件主要用于没有服务端伴随组件或需要额外预采集的情况。

## 6. 为第三方 Mod 提供区域几何

任务 Mod 作者若已经掌握区域位置、旋转和尺寸，推荐从服务端直接注册 `IZoneMetadataSource`，这样用户无需先进入地图学习，也无需合并客户端基础文件。完整 C# 示例和严格 JSON 兼容格式见项目的 `docs/SERVER_COMPANION.md`。

## 排错

- 自定义说明没有出现：检查 `questId` / `conditionId`、`guides` 数组和日志中的 JSON 解析警告。
- 角色仍显示文字：检查 `role/target` 大小写、PNG 文件名和 `data/portraits/` 路径，然后重启。
- 推荐没有齿轮：确认目标类型确实是 WeaponAssembly，`requiredParts` 非空，ID 属于当前游戏数据库。
- 坐标打开了错误地图：检查 `m` 是否为支持别名，坐标是否为 EFT 世界坐标。
- 区域一直没有学习：确认 zone ID 与场景 `TriggerWithId.Id` 完全一致，并在主玩家生成后等待至少 8 秒。
- 修改后无变化：除 `objective_guides.jsonc` 外，其他目录在首次使用后缓存，需要完整重启客户端。
