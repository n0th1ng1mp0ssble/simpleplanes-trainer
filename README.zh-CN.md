# SimplePlanes 修改器

[English](README.md) | **简体中文**

给 **SimplePlanes**（Steam 版，Unity 2022.3，Mono）做的 BepInEx 插件，
在游戏内提供一套完整的修改器菜单，同时支持**中文与英文实时切换**。

按 **F1**（或点左上角 `修改器 / F1` 方块）打开菜单，面板可拖标题栏移动。

---

## 功能

### 常用
| 功能 | 说明 |
|---|---|
| 无限弹药 | 机枪、机炮、火箭吊舱、导弹、炸弹、热诱弹发射器全覆盖 |
| 飞机无敌 | 零件血量拉满，**并且**拦截爆炸脱件路径 |
| 无限热诱弹 | 发射器永不耗尽 |
| 燃油 0 消耗 | |
| 自由飞行 | WASD / QE 平移，Shift 加速 |
| 玩家 AI 自动驾驶 | |
| 速度 / 高度输入 | 直接输入数值设定空速（节）或高度（ft） |
| 舰船控制 | 接管 USS Beast 与驱逐舰：W/S 改速，A/D 转向 |
| 航母控制 | 缩放 0.5x–5x、升降用于起降、防沉没无敌 |

### 武器
| 功能 | 说明 |
|---|---|
| 伤害 / 爆炸范围倍率 | 作用于 `PartScript.OnDamaged` 与场景中生效的 `ExplosiveForceScript` |
| 射速 | 1x–20x，缩放 `FiringDelay` / `MinTimeBetweenRounds` / `WeaponSystem._fireTime` |
| 制导 | 导弹瞬间锁定、子弹追踪 |
| 集束炸弹 | 每个目标 50 枚**真正的 Boom 50** 追踪轰炸；支持 AI 飞机**和**舰船/航母 |
| 外挂导弹 | 在飞机旁生成制导导弹，完全独立于游戏索敌系统 |

### 视野
自由视角、所有 AI 机透视标记、隐身（AI 无法锁定你）。

### 数值
速度/高度按钮的步进大小、全局重力（0g / 0.5g / 1g / 2g）、玩家飞机质量。

### 趣味
慢动作（0.25x–2x）、烟花（单发与连放）、彩带雨、彩虹尾迹、气球、
重力循环（正常 / 反转 / 零重力）、机身四散。

### 整活
造城市 / 金字塔 / 砖墙 / 弹簧台、方块雨、清理建筑、
飞机缩放 0.3x–4x、火箭弹射、疯狂旋转、空中悬停、世界翻转。

### 设置
菜单键改绑、**中英文实时切换**、补丁状态实时显示（成功 / 失败数）。

语言按钮常驻在标签栏下方，任何页面都能一键切换，选择会被保存。

---

## 环境要求

* Windows
* Steam 版 SimplePlanes（Unity 2022.3，Mono 构建）
* [BepInEx 5.4.23.x](https://github.com/BepInEx/BepInEx/releases)（winhttp doorstop）

插件目标框架为 .NET Framework 4.x，用 Windows 自带的 `csc.exe` 即可编译，**不需要安装 Visual Studio**。

---

## 编译

```powershell
# 在仓库根目录执行
python scripts\build.py
```

`scripts\build.py` 会把 `src\` 下所有文件针对游戏的托管程序集与 BepInEx core 编译成 `dist\SpTrainer.dll`。

游戏不在默认 Steam 路径时，设置环境变量：

```powershell
$env:SIMPLEPLANES_DIR = "D:\steam\steamapps\common\SimplePlanes"
python scripts\build.py
```

## 安装

1. 把 BepInEx 5 安装到 SimplePlanes 目录（先运行一次 `BepInEx.exe`，再启动游戏一次）。
2. 把 `dist\SpTrainer.dll` 复制到 `BepInEx\plugins\SpTrainer\`。
3. 启动游戏，按 **F1**。

`scripts\安装修改器.ps1` 可以在游戏文件夹副本上自动完成第 1–2 步。

---

## 快捷键

| 按键 | 动作 |
|---|---|
| `F1` | 打开 / 关闭菜单 |
| `Ctrl+Alt+C` | 造城市 |
| `Ctrl+Alt+P` | 造金字塔 |
| `Ctrl+Alt+W` | 造砖墙 |
| `Ctrl+Alt+B` | 放弹簧台 |
| `Ctrl+Alt+R` | 方块雨 |
| `Ctrl+Alt+X` | 清理建筑 |
| `Ctrl+Alt+L` | 火箭弹射 |
| `Ctrl+Alt+K` | 对当前选中目标投放 50 枚集束炸弹 |
| `Ctrl+Alt+F` | 放烟花 |

舰船控制（开启「接管舰船操控」后）：`W`/`S` 按固定步进改速，`A`/`D` 按固定步进转向。

---

## 实现原理

插件是一个 BepInEx 程序集，组合使用两种技术：

* **Harmony 补丁** —— 用于必须拦截游戏自身逻辑的地方：武器开火（补弹）、
  `PartScript.OnDamaged`（伤害倍率）、`BodyScript.DisconnectParts`（无敌）、
  燃油消耗、导弹锁定时间、舰船伤害入口。
* **逐帧反射** —— 其余全部功能：读写自动属性后备字段
  （`<MaxHealth>k__BackingField`、`<CurrentAmmo>k__BackingField`）、
  驱动刚体实现自由飞行与追踪、调用游戏方法如 `BombExplosionScript.Explode`。

所有游戏类型在运行时按名称解析（`Patcher.FindType`），因此游戏小更新挪动了某个类时，
只会让对应功能失效，而不会让游戏崩溃。补丁结果会写入日志并显示在「设置」页。

日志文件：`%USERPROFILE%\AppData\LocalLow\Jundroo\SimplePlanes\Trainer.log`

---

## 源码结构

```
src/
  Plugin.cs             BepInEx 入口、Harmony 安装
  Updater.cs            逐帧驱动
  MenuGui.cs            IMGUI 菜单、命中检测、数字输入
  Settings.cs           配置持久化
  GameRefs.cs           游戏对象反射封装
  RawKeys.cs            Win32 按键状态轮询（游戏会吞掉 Unity 输入）
  KeyTyping.cs          输入框的可靠键盘捕获
  HookCatalog.cs        Harmony 补丁定义
  PatchBodies.cs        Harmony 前缀/后缀函数体
  WeaponAmmo.cs         全武器类型无限弹药
  InvincibleFeature.cs  飞机无敌
  DamageScaling.cs      伤害 / 爆炸倍率
  StrikeSystem.cs       外挂制导导弹
  ClusterBomb.cs        追踪型 Boom 50 集束炸弹
  ShipControl.cs        USS Beast / 驱逐舰操控
  CarrierControl.cs     航母缩放 / 升降 / 无敌
  FreeFlightFeature.cs  自由飞行
  Builder.cs            建造工具 + 整活玩具
  FunFeatures.cs        慢动作、烟花、粒子
  ...                   （共 30 个文件）
```

## 工具

`tools/` 目录是开发期间使用的逆向辅助脚本：

* `dump.ps1` —— 导出某个游戏类型的字段、属性与方法
* `il.ps1` / `il2.py` —— 反汇编方法体

它们需要游戏本体的 `Assembly-CSharp.dll`，仅用于研究。

---

## 说明

* 对应游戏版本 SimplePlanes `1.12.209.0`（Unity 2022.3.62f3）。
* 修改器只用于单机，修改的是本地游戏内存。
* 仓库**不包含**游戏本体与 BepInEx 二进制文件。

## 许可

MIT，详见 [LICENSE](LICENSE)。
