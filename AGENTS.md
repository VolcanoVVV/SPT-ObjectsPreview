# 项目交付约定

用户要求：每次修改交付时，都要构建并部署客户端和服务端 Mod。不要再次询问是否部署，也不要以“仅构建、未部署”作为正常完成状态。

- 默认执行 `pwsh -NoProfile -File tools/build_and_deploy.ps1`：Release 构建、两端回归检查、备份、部署与哈希核验。
- 两个项目的 `DeployToGame` 默认均为 `true`。只做中间验证时可显式传 `-p:DeployToGame=false`；完成前仍需执行两端部署。
- 客户端安装到 `BepInEx/plugins/Volcano-ObjectsPreview/Volcano-ObjectsPreview.dll`。
- 服务端安装到 `SPT_Runtime/user/mods/Volcano-ObjectsPreview/Volcano-ObjectsPreview.Server.dll`，服务端显示名称为 `Volcano-ObjectsPreview`。
- 保留客户端和服务端各自现有的 GUID、协议路由及公开命名空间。清理已知旧版重复 DLL 时仅操作本项目文件。
- 保留玩家自定义的 `data/objective_guides.jsonc`；部署前备份已安装文件。
- 不自动结束正在运行的游戏或服务端；如文件占用阻止部署，说明实际阻塞。部署成功不代表正在运行的进程已经加载新版本。
- 对其他 Mod 的错误仅检查和说明来源，除非用户明确要求修复，不修改其文件。
