# 0.25.0 失败条件、区域语义与状态图标回归

## 数据结论

- Scorpion `The Bet` 的任务模板确有 `Fail -> CounterCreator -> ConditionUseItem`，目标为 42 个医疗/兴奋剂模板；另有 `Killed / Left / MissingInAction` 离场失败条件。它使用的是 EFT 原版条件，不是 ObjectsPreview 从文案推断的规则。
- `Going Rampage` 的任务模板确有 `Fail -> CounterCreator -> ConditionKills`，`savageRole` 为 `bossTagilla`、数量为 1；对应 `ConditionQuest` 仅允许关联任务保持 `Started`。
- `The Next Source` 的击杀条件只有 `target=Savage`、`savageRole=exUsec`，任务级地图为 Lighthouse；没有 `ConditionInZone` 或任何 zone ID。“around the water treatment plant”只存在于本地化目标文案，所以游戏结构化判定并不限制污水厂。

## 代码验收

- Debug / Release 客户端与服务端均为 0 警告、0 错误。
- `tools/test_regressions.ps1` 两个配置各通过 218 项断言。
- `tools/test_server_component.ps1` 两个配置各通过 28 项断言。
- 已部署客户端 SHA-256：`4B79BC0256DFA3B748104C86134CB084C65BE22C3164345942E1CC8A803B230A`。
- 已部署服务端 SHA-256：`956859B95695A7C1C62096DF9477A5569411965E696A95E42C1040957C451337`。

## 游戏内检查

1. `The Bet` 任一撤离目标：Tooltip 应显示“使用任一医疗/恢复类物品（42 种）即失败”和异常离场失败提示。
2. `Going Rampage` 的“不击杀 Tagilla”目标：Tooltip 应显示真实的 Tagilla 击杀失败条件；要求状态仅为进行中时，应解释完成或失败都会不符合。
3. `The Next Source`：仍只显示灯塔整图，不生成污水厂区域图；右侧应出现黄色提示，说明文案有具体区域但结构化条件没有区域 ID。
4. `Roid Rage`：`Buffs_Obdolbos2` 应显示为本地化的 Obdolbos 2 效果名称，并继续使用原版刺激剂 Buff 图标。
5. `Medical Marvel`：左侧状态轮播页应显示原版 Pain 图标，不再显示“状态作用部位”人体页；真正的左腿/右腿命中部位人体页仍保留。右侧“自身状态：疼痛”后应显示原版 Pain 小图标。

部署后必须完全退出并重启 SPT 客户端与服务端；BepInEx 不支持热替换已加载 DLL。
