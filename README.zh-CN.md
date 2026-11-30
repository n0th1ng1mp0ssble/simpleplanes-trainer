# SimplePlanes 修改器

给 Steam 版 **SimplePlanes** 做的单机修改器，以 BepInEx 插件形式运行（Unity 2022.3 / Mono）。

游戏内按 **F1** 打开菜单（左上角 `修改器 / F1` 方块也能点），面板可拖标题栏移动。

---

## 功能

### 常用
无限弹药 · 飞机无敌（含爆炸防护）· 无限热诱弹 · 燃油 0 消耗 · 自由飞行 ·
玩家 AI 自动驾驶 · 速度/高度精确输入 · 舰船操控 · 航母缩放/升降/无敌

### 武器
伤害与爆炸倍率 · 射速 1x–20x · 导弹瞬锁 · 子弹追踪 ·
**集束炸弹**（50 枚真 Boom 50，追踪打击 AI 机与航母/舰船）· 外挂导弹

### 视野
自由视角 · 透视所有 AI 机 · 隐身

### 数值
步进大小 · 全局重力 · 玩家飞机质量

### 趣味
慢动作 · 烟花（单发/连放）· 彩带雨 · 彩虹尾迹 · 气球 · 重力切换 · 机身四散

### 整活
造城市 / 金字塔 / 砖墙 / 弹簧台 · 方块雨 · 清理建筑 ·
飞机缩放 0.3x–4x · 火箭弹射 · 疯狂旋转 · 空中悬停 · 世界翻转

### 设置
菜单键改绑 · 补丁状态（成功/失败数实时显示）

---

## 环境要求

* Windows
* Steam 版 SimplePlanes（Unity 2022.3，Mono）
* [BepInEx 5.4.23.x](https://github.com/BepInEx/BepInEx/releases)

只需 .NET Framework 4.x 自带的 `csc.exe`，不需要安装 Visual Studio。

## 编译

```powershell
python scripts\build.py
```

产物：`dist\SpTrainer.dll`

游戏不在默认 Steam 路径时，设置环境变量：

```powershell
$env:SIMPLEPLANES_DIR = "D:\steam\steamapps\common\SimplePlanes"
$env:BEPINEX_CORE     = "$env:SIMPLEPLANES_DIR\BepInEx\core"
python scripts\build.py
```

## 安装

1. 把 BepInEx 5 装进 SimplePlanes 目录（先运行一次 `BepInEx.exe`，再启动游戏一次）
2. 把 `dist\SpTrainer.dll` 复制到 `BepInEx\plugins\SpTrainer\`
3. 启动游戏，按 **F1**

## 快捷键

| 按键 | 功能 |
|---|---|
| `F1` | 开关菜单 |
| `Ctrl+Alt+C` | 造城市 |
| `Ctrl+Alt+P` | 造金字塔 |
| `Ctrl+Alt+W` | 造砖墙 |
| `Ctrl+Alt+B` | 放弹簧台 |
| `Ctrl+Alt+R` | 方块雨 |
| `Ctrl+Alt+X` | 清理建筑 |
| `Ctrl+Alt+L` | 火箭弹射 |
| `Ctrl+Alt+K` | 集束炸弹轰炸当前目标 |
| `Ctrl+Alt+F` | 放烟花 |

接管舰船后：`W`/`S` 每次改一档速度，`A`/`D` 每次转一档航向。

---

## 实现方式

两种手段组合：

* **Harmony 补丁** —— 拦截武器开火（补弹）、`PartScript.OnDamaged`（伤害倍率）、
  `BodyScript.DisconnectParts`（无敌时不脱件）、燃油消耗、导弹锁定时间、舰船伤害入口
* **逐帧反射** —— 读写自动属性后备字段（如 `<MaxHealth>k__BackingField`）、
  驱动刚体做自由飞行与追踪、调用游戏方法（如 `BombExplosionScript.Explode`）

所有游戏类型在运行时按名称解析（`Patcher.FindType`），游戏小更新改了类名只会让对应功能失效，
不会让游戏崩溃。补丁结果会写日志并显示在「设置」页。

日志：`%USERPROFILE%\AppData\LocalLow\Jundroo\SimplePlanes\Trainer.log`

## 源码结构

```
src/
  Plugin.cs             BepInEx 入口与 Harmony 安装
  Updater.cs            逐帧驱动
  MenuGui.cs            IMGUI 菜单、命中检测、数字输入
  Settings.cs           配置持久化
  GameRefs.cs           游戏对象反射封装
  RawKeys.cs            Win32 按键状态（游戏会吃掉 Unity 输入）
  KeyTyping.cs          输入框可靠键盘捕获
  HookCatalog.cs        Harmony 补丁定义
  PatchBodies.cs        补丁函数体
  WeaponAmmo.cs         全武器无限弹药
  InvincibleFeature.cs  飞机无敌
  DamageScaling.cs      伤害与爆炸倍率
  StrikeSystem.cs       外挂追踪导弹
  ClusterBomb.cs        追踪型 Boom 50 集束炸弹
  ShipControl.cs        舰船/驱逐舰操控
  CarrierControl.cs     航母缩放/升降/无敌
  FreeFlightFeature.cs  自由飞行
  Builder.cs            建造工具与整活玩具
  FunFeatures.cs        慢动作、烟花、粒子
  ...                   （共 30 个文件）
```

`tools/` 内是开发时用的逆向工具：`dump.ps1` 导出游戏类型成员，
`il.ps1` / `il2.py` 反汇编方法体。需要游戏本体 DLL，仅供研究使用。

---

## 说明

* 对应游戏版本 `1.12.209.0`（Unity 2022.3.62f3）
* 仅用于单机，修改的是本地内存
* 仓库**不包含**游戏本体和 BepInEx 二进制

## 许可

MIT，见 [LICENSE](LICENSE)
