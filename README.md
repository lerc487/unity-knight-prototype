# 第三人称骑士动作原型

使用 Unity 6000.0.73f1、URP 和 Input System。打开 `Assets/Game/Scenes/PlayerPrototype.unity` 进入 Play Mode，可在训练场测试剑盾切换、冲刺斩、招架、盾反和首领失衡。

## 代码阅读顺序

1. [项目设计](DESIGN.md) 记录操作、技能表、战斗循环和组件职责。
2. [玩家控制](Assets/Game/Player/PlayerController.cs) 读取输入，[武器配置](Assets/Game/Player/PlayerLoadout.cs) 根据当前模式选择 [技能资产](Assets/Game/Skills)。
3. [战斗时序](Assets/Game/Player/PlayerCombat.cs) 处理动作阶段、命中和反制，[资源组件](Assets/Game/Player/PlayerResources.cs) 处理数值。
4. [训练首领](Assets/Game/Combat/TrainingBoss.cs) 负责预警和失衡。[玩家动画](Assets/Game/Player/PlayerVisualAnimation.cs) 与 [打击特效](Assets/Game/Player/PlayerStrikeEffects.cs) 读取战斗状态和事件。

## 特效资源

仓库收录项目代码、场景、Unity 配置及随附许可的 KayKit 和 Quaternius CC0 素材。GitHub 版本的刀光、火花和盾牌冲击波需要从作者渠道获取原包，再在玩家 Prefab 的 `PlayerStrikeEffects` 上绑定素材。配置位置和来源见 [动作与特效打磨](DESIGN.md#动作与特效打磨)。
