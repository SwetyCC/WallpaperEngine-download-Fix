# WallpaperEngine-download-Fix

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Release](https://img.shields.io/github/v/release/SwetyCC/WallpaperEngine-download-Fix)](https://github.com/SwetyCC/WallpaperEngine-download-Fix/releases)

> 检测并清理 Steam 共享库中「其他账号的创意工坊订阅」被当前账号反复下载的问题。
> 单文件 Windows 工具，不联网、无遥测。

**English README → [README.en.md](README.en.md)**

![界面预览](preview.png)

---

## 它解决什么问题

Steam 下载页长期挂着一大坨创意工坊内容（十几 GB），下到一半就停、过几分钟又自己开始，而你在创意工坊「已订阅」里根本找不到它们。硬盘被吃满，还以为是中毒了。

**根因**：`appworkshop_<appid>.acf` 位于**库文件夹**里而不是 `userdata` 下，所以它是按库共享的。多个 Steam 账号用过同一个库时，这个文件会累积所有账号的订阅条目（每条带一个 `subscribedby` 字段标明归属）。Steam 启动后不加区分地把它们全部排进当前账号的下载队列。

于是，别人订阅的东西变成了你的下载任务；而如果磁盘本来就快满，会形成死循环：

```
磁盘满 → 下载写不进去 → 被掐断 → 校验把半截文件判为损坏 → 重新下载 → 又写不进去
```

## 下载

到 **[Releases](https://github.com/SwetyCC/WallpaperEngine-download-Fix/releases)** 页面下载：

| 文件 | 内容 |
| --- | --- |
| `WallpaperEngine-download-Fix.exe` | 主程序，单文件，双击即用（由 CI 从源码构建） |
| `SHA256.txt` | 上面那个 exe 的校验值 |

需要 Windows 7 SP1 及以上（.NET Framework 4.x 自带）。免安装、无管理员权限要求。

**源码**：用 Release 页面底部的 `Source code (zip)`，或者直接 `git clone` 本仓库。

**版本历史**：见 [CHANGELOG.md](CHANGELOG.md)。

## 使用

1. 双击 exe，首次启动会要求阅读并同意免责声明
2. 自动扫描所有 Steam 库，黄色/红色行表示有问题
3. 勾选要处理的项，点「一键修复」
4. 程序自动关闭 Steam → 备份 acf → 清理 → 询问是否重新打开

想看**每个壁纸具体是谁的**：点顶部中间的蓝色 **「查看壁纸明细 →」**（或双击列表任意一行），
会切换到独立的明细页面（不是弹窗），左上角「← 返回概览」回到主页面。

![壁纸明细](items.png)

- 每行带**缩略图**、名称、归属账号（不是你账号的会标红）、大小、安装状态
- **排序**：大小 大→小 / 小→大、名称 A-Z、归属账号
- **筛选**：全部 / 仅他人订阅 / 仅我的订阅 / 仅已安装
- **预览**：显示壁纸的 `preview.jpg`，双击行也可以
- **打开文件夹**：定位到 `content\<appid>\<id>`
- **转换为我的**：把他人条目的 `subscribedby` 改成你的账号（仅本地记录，见下方说明）
- **删除选中** / **一键删除他人壁纸**：先弹出清单告诉你**具体删哪些**，再二次确认才执行

> 「转换为我的」只改本机 acf 里的记录，服务器端的订阅仍属于原账号；Steam 校验时可能被改回去。

界面右上角的 **「仅 Wallpaper Engine」** 开关默认开启（只扫描 `appid 431960`），关掉则扫描全部创意工坊。

## 它做什么

- 扫描所有 Steam 库中的 `steamapps\workshop\appworkshop_*.acf`
- 按 `subscribedby` 判断归属，找出「未安装 + 非本账号」的条目
- 一键修复：
  - 移除这些条目的整块记录
  - 清零 `NeedsUpdate` / `NeedsDownload`
  - 删除 `steamapps\workshop\downloads\<appid>` 暂存目录
- 修改前把 acf 备份为 `<原文件名>.<时间戳>.bak`
- **壁纸明细页**：缩略图列表（自绘虚拟滚动，带惯性）、排序、筛选，支持预览 / 打开文件夹 / 转换为我的 / 删除（双重确认）
- 读取 `logs\content_log.txt` 判断是否陷入「校验 → 重下 → 失败」循环
- 「复制备份路径」把备份目录写进剪贴板（不依赖资源管理器）

## 它不做什么

- 不修改、不取消**服务器端**任何订阅
- 不下载、不上传、不转发任何创意工坊内容
- 不触碰 `content\<appid>` 下已安装的内容
- 不绕过 DRM、不修改游戏本体、不注入进程
- 不联网、不含遥测

## 检测原理

```
1. 注册表 / 默认路径 → Steam 根目录
2. steamapps\libraryfolders.vdf → 所有库文件夹
3. 每个库的 appworkshop_*.acf：
   - WorkshopItemsInstalled  已安装条目
   - WorkshopItemDetails     订阅清单（含 subscribedby）
   - 待下载 = Details − Installed
   - 他人的 = 待下载 且 subscribedby ≠ 当前账号
4. content_log.txt 里重复出现的「同样数量的损坏文件」＝ 循环
```

当前账号 ID 取自 `config\loginusers.vdf` 的 `MostRecent`，回退到 `userdata` 下最近修改的目录，也可以在界面里手动填写。

## 命令行诊断

仓库不附带控制台版本，需要时用下面「自行编译」的命令把 `/target:winexe` 改成 `/target:exe`，得到 `doctor-console.exe`：

```powershell
# 打印完整体检报告
doctor-console.exe /selftest -

# 界面构造自检
doctor-console.exe /uitest -

# 打印「复制备份路径」会复制的目录
doctor-console.exe /dirprobe
```

## 自行编译

源码是单文件 C#，用系统自带的 csc 即可，不需要装 Visual Studio：

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /codepage:65001 /optimize+ `
      /out:WallpaperEngine-download-Fix.exe WallpaperEngine-download-Fix.cs
```

`/codepage:65001` 不能漏，否则源码里的中文会按 ANSI 解析，界面全是乱码。

也可以运行仓库里的 `build.ps1`，或在 `Releases` 附件里使用已编译版本。

## 文件说明

| 文件 | 说明 |
| --- | --- |
| `WallpaperEngine-download-Fix.cs` | 完整源码，单文件 |
| `.github/workflows/build.yml` | CI：每次 push 编译并自检，打 tag 时自动发布 Release |
| `DISCLAIMER.md` | 免责声明全文 |
| `CHANGELOG.md` | 版本更新日志 |
| `README.en.md` | English README |

## 已知限制

- 只处理创意工坊内容（`appworkshop_*.acf`），游戏本体不适用
- 修复后如果那个账号再次在这台机器登录，其订阅会重新写进 acf，需要再跑一次
- 循环检测只回看最近 2 小时，避免把几天前已修好的旧记录误报为现存问题
- 花括号必须独占一行（Steam 生成的 acf 一直如此）
- 未做数字签名，SmartScreen 可能提示「未知发布者」

## 免责声明

使用前请完整阅读 [DISCLAIMER.md](DISCLAIMER.md)。要点：

- 与 Valve / Steam / Wallpaper Engine 官方**无任何关联**
- 只修改本机配置文件，**不触碰服务器端订阅**
- 修改前会尝试备份，但不保证备份成功
- 按「现状」提供，不附带任何担保，使用后果由使用者自行承担

程序首次启动会强制要求阅读并同意，不同意则直接退出。

## 许可

[MIT](LICENSE)

## 致谢

开发过程中使用了 AI 编程助手（DeepSeek Harness）辅助完成编码、调试与文档撰写。
