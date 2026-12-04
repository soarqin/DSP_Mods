# UserCloak

#### Cloak(Fake) user account info
#### 隐匿(伪装)用户账号信息

## Changelog

### [Unreleased]

#### Fixed

- Fix startup getting stuck at login when fully hiding the account (`Mode = 2`).

### 1.0.0

- Initial release

## Usage
* Works only for Steam version.
* Config entries in `[General]`:
    - `Mode` [Default Value: 0]:
      - `0`: Disable cloaking.
      - `1`: Fake user account info.
      - `2`: Completely hide user account info. This also disables Milkyway completely. 
    - `FakeUserId` [Default Value: random on first launch in mode 1]: Fake Steam user ID. Works when `Mode` is set to 1. This number is part Z of SteamID as described [here](https://developer.valvesoftware.com/wiki/SteamID).
    - `FakeUsername` [Default Value: anonymous]: Fake Steam user name. Works when `Mode` is set to 1.

## CREDITS
* [Dyson Sphere Program](https://store.steampowered.com/app/1366540): The great game

## 更新日志

### [Unreleased]

#### 修复

- 修复完全隐藏账号（`Mode = 2`）时，游戏启动卡在登录界面的问题。

### 1.0.0

- 初始版本

## 使用说明
* 仅支持Steam版
* `[General]` 中的设置选项
    - `Mode` [默认值: 0]:
      - `0`: 关闭隐匿
      - `1`: 伪装用户账号信息
      - `2`: 完全隐藏用户账号信息，同时完全禁用银河系
    - `FakeUserId` [默认值: 首次以模式 1 启动时随机生成]: 伪装的 Steam 用户 ID，仅在 `Mode` 设置为 1 时生效。这个数字是 SteamID 中的 Z 部分，详见 [SteamID 说明](https://developer.valvesoftware.com/wiki/SteamID)。
    - `FakeUsername` [默认值: anonymous]: 伪装的Steam用户名，仅在`Mode`设置为1时生效

## 鸣谢
* [戴森球计划](https://store.steampowered.com/app/1366540): 伟大的游戏
