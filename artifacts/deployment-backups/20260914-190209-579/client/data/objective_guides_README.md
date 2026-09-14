# 自定义任务目标说明：快速教程

编辑游戏目录中的：

`BepInEx/plugins/ObjectsPreview/data/objective_guides.jsonc`

JSONC 支持 `//` 注释。保存后重新打开任务页面即可自动重载；不必重新编译 DLL。

## 最简单的写法

```jsonc
{
  "guides": [
    {
      "questId": "这里填任务ID",
      "title": "攻略提示",
      "description": "这里填补充说明。",
      "steps": [
        "先完成第一步",
        "再完成第二步"
      ]
    }
  ]
}
```

## 字段说明

| 字段 | 必填 | 用途 |
|---|---:|---|
| `questId` | 是 | 任务 ID；决定说明属于哪个任务。 |
| `conditionId` | 否 | 某一条目标的条件 ID；填写后只显示在该目标，留空则作用于该任务的全部目标。 |
| `title` | 否 | 自定义说明的小标题。 |
| `description` | 否 | 自定义描述正文。 |
| `steps` | 否 | 操作步骤数组；界面会自动编号。 |
| `replaceOriginal` | 否 | `false`（默认）是在原说明后追加；`true` 会替换原目标说明。 |

`title`、`description`、`steps` 至少填写一项。最后一个字段后不要写逗号。

`replaceOriginal` 只替换原任务文案；Mod 自动解析的地图、数量、武器和状态要求仍会保留。

## 一个任务有多条目标

推荐为每条说明填写 `conditionId`，避免同一攻略出现在所有目标上：

```jsonc
{
  "guides": [
    {
      "questId": "同一个任务ID",
      "conditionId": "第一条目标ID",
      "description": "只显示在第一条目标上的说明。"
    },
    {
      "questId": "同一个任务ID",
      "conditionId": "第二条目标ID",
      "description": "只显示在第二条目标上的说明。"
    }
  ]
}
```

## 如何取得 ID

1. 在 F12 配置中开启 ObjectsPreview 的详细日志。
2. 打开一次需要定制的任务。
3. 在 `BepInEx/LogOutput.log` 搜索 `Bound preview quest=`。
4. 日志同一行会显示 `quest=` 与 `condition=`，分别复制到对应字段。

## 注意事项

- 这是纯客户端显示接口，不会修改任务条件或完成进度。
- 第三方任务同样可用，只要任务与目标 ID 稳定。
- 同一个 `questId + conditionId` 如果重复填写，读取第一条匹配记录。
- JSONC 格式错误时插件会安全忽略整个文件，并把原因写入日志。
