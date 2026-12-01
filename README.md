# SimplePlanes Trainer

**English** | [简体中文](README.zh-CN.md)

A BepInEx plugin that adds a fully-featured in-game trainer menu to **SimplePlanes**
(Steam, Unity 2022.3, Mono). The menu ships in **Chinese and English**, switchable live.

Press **F1** (or click the `修改器 / F1` box in the top-left corner) to open the menu.
The panel can be dragged by its title bar.

---

## Features

### 常用 (General)
| Feature | Notes |
|---|---|
| 无限弹药 Infinite ammo | Guns, cannons, rocket pods, missiles, bombs, flare dispensers |
| 飞机无敌 God mode | Infinite part health **and** blocks the explosion/detach path |
| 无限热诱弹 Infinite flares | Dispensers never run dry |
| 燃油 0 消耗 Zero fuel use | |
| 自由飞行 Free flight | WASD / QE noclip-ish translation, Shift to boost |
| 玩家 AI 自动驾驶 Player autopilot | |
| 速度 / 高度 numeric input | Set an exact airspeed (knots) or altitude (ft) |
| 舰船控制 Ship control | Take over USS Beast and destroyers: W/S speed, A/D heading |
| 航母控制 Carrier control | Scale 0.5x–5x, raise/lower for landing, anti-sink invincibility |

### 武器 (Weapons)
| Feature | Notes |
|---|---|
| 伤害 / 爆炸范围倍率 | Applies to `PartScript.OnDamaged` and live `ExplosiveForceScript` blasts |
| 射速 Fire rate | 1x–20x, scales `FiringDelay` / `MinTimeBetweenRounds` / `WeaponSystem._fireTime` |
| 制导 | Instant missile lock, bullet homing |
| 集束炸弹 Cluster bomb | 50 genuine Boom-50 explosions per target, homing; AI aircraft **and** ships/carriers |
| 外挂导弹 Standalone missile | Spawns a guided missile next to your aircraft, independent of the game's lock system |

### 视野 (Vision)
Free camera, X-ray markers for all AI aircraft, invisibility (AI cannot lock you).

### 数值 (Numbers)
Step size for the speed/altitude buttons, global gravity (0g / 0.5g / 1g / 2g), player aircraft mass.

### 趣味 (Fun)
Slow motion (0.25x–2x), fireworks (single and show), confetti, rainbow trail, balloons,
gravity cycle (normal / flipped / zero), aircraft scatter.

### 整活 (Chaos)
Build a city / pyramid / brick wall / bouncer pad, block rain, clear builds,
aircraft scaling 0.3x–4x, rocket launch, spin, hover, world flip.

### 设置 (Settings)
Menu key rebinding, **live language switch (中文 / English)**, and live patch status
(applied / failed hooks).

The language button sits directly under the tab row, so it is reachable from any tab.

---

## Requirements

* Windows
* SimplePlanes from Steam (Unity 2022.3, Mono build)
* [BepInEx 5.4.23.x](https://github.com/BepInEx/BepInEx/releases) (winhttp doorstop)

The plugin targets .NET Framework 4.x and builds with the `csc.exe` shipped with Windows,
so no Visual Studio installation is required.

---

## Build

```powershell
# from the repo root
python scripts\build.py
```

`scripts\build.py` compiles every file in `src\` against the game's managed assemblies and
BepInEx core into `dist\SpTrainer.dll`.

Set `SIMPLEPLANES_DIR` if the game is not installed in the default Steam location:

```powershell
$env:SIMPLEPLANES_DIR = "D:\steam\steamapps\common\SimplePlanes"
python scripts\build.py
```

## Install

1. Install BepInEx 5 into your SimplePlanes folder (run `BepInEx.exe` once, then launch the game once).
2. Copy `dist\SpTrainer.dll` into `BepInEx\plugins\SpTrainer\`.
3. Launch the game and press **F1**.

`scripts\安装修改器.ps1` automates steps 1–2 on a copy of the game folder.

---

## Hotkeys

| Key | Action |
|---|---|
| `F1` | Open / close the menu |
| `Ctrl+Alt+C` | Build a city |
| `Ctrl+Alt+P` | Build a pyramid |
| `Ctrl+Alt+W` | Build a brick wall |
| `Ctrl+Alt+B` | Place a bouncer pad |
| `Ctrl+Alt+R` | Block rain |
| `Ctrl+Alt+X` | Clear built objects |
| `Ctrl+Alt+L` | Rocket launch |
| `Ctrl+Alt+K` | Drop the 50-bomb cluster on the selected target |
| `Ctrl+Alt+F` | Fireworks |

Ship control (when 接管舰船操控 is on): `W`/`S` change speed by a fixed step, `A`/`D` change heading.

---

## How it works

The plugin is a single BepInEx assembly that combines two techniques:

* **Harmony patches** for the cases where the game's own logic has to be intercepted —
  weapon fire (ammo refill), `PartScript.OnDamaged` (damage scaling), `BodyScript.DisconnectParts`
  (god mode), fuel use, missile lock time, ship damage handlers.
* **Per-frame reflection** for everything else — reading and writing auto-property backing fields
  (`<MaxHealth>k__BackingField`, `<CurrentAmmo>k__BackingField`), driving rigidbodies for free flight
  and homing, and calling game methods such as `BombExplosionScript.Explode`.

All game types are resolved by name at runtime (`Patcher.FindType`), so a minor game update that
moves a class will disable one feature instead of crashing the game. Patch results are logged and
shown on the 设置 page.

Log file: `%USERPROFILE%\AppData\LocalLow\Jundroo\SimplePlanes\Trainer.log`

---

## Source layout

```
src/
  Plugin.cs             BepInEx entry point, Harmony installer
  Updater.cs            per-frame driver
  MenuGui.cs            IMGUI menu, hit testing, numeric input
  Settings.cs           persisted settings
  GameRefs.cs           reflection helpers for game objects
  RawKeys.cs            Win32 key state polling (the game swallows Unity input)
  KeyTyping.cs          reliable keyboard capture for text fields
  HookCatalog.cs        Harmony patch definitions
  PatchBodies.cs        Harmony prefix/postfix bodies
  WeaponAmmo.cs         infinite ammo for every weapon class
  InvincibleFeature.cs  god mode
  DamageScaling.cs      damage / explosion scaling
  StrikeSystem.cs       standalone guided missile
  ClusterBomb.cs        homing Boom-50 cluster bomb
  ShipControl.cs        USS Beast / destroyer control
  CarrierControl.cs     carrier scale / height / invincibility
  FreeFlightFeature.cs  free flight
  Builder.cs            building tools + chaos toys
  FunFeatures.cs        slow motion, fireworks, particles
  ...                   (30 files total)
```

## Tools

`tools/` contains the reverse-engineering helpers used while developing:

* `dump.ps1` – dump a game type's fields, properties and methods
* `il.ps1` / `il2.py` – disassemble a method body

They require the game's `Assembly-CSharp.dll` and are only used for research.

---

## Notes

* Tested against SimplePlanes `1.12.209.0` (Unity 2022.3.62f3).
* The trainer is single-player only and modifies local game memory.
* Game and BepInEx binaries are **not** included in this repository.

## License

MIT — see [LICENSE](LICENSE).
