# 构建原理与代码解析

> 面向想了解实现细节、二次开发或做代码审查的人。
> 源码：`WallpaperEngine-download-Fix.cs`（单文件，2809 行，约 114 KB）

---

## 一、构建原理

### 1.1 为什么是"单文件 + csc"

没有 `.csproj`、没有 NuGet、没有 MSBuild 工程。整个程序就是一个 `.cs` 文件，用系统自带的 C# 编译器直接编：

```powershell
csc /nologo /target:winexe /codepage:65001 /optimize+ `
    /out:WallpaperEngine-download-Fix.exe WallpaperEngine-download-Fix.cs
```

之所以能一行编完，是因为：

- `csc.exe` 会读同目录的 `csc.rsp`，默认已引用 `System.dll`、`System.Core.dll`、
  `System.Windows.Forms.dll`、`System.Drawing.dll`
- 程序只用到这几个程序集，没有别的依赖
- 没有资源文件、没有配置文件、没有嵌入清单

| 参数 | 作用 |
| --- | --- |
| `/target:winexe` | GUI 子系统，双击不弹黑框；诊断版改成 `/target:exe` 才有控制台输出 |
| `/codepage:65001` | **必需**。否则源码里的中文按 ANSI 解析，界面全是乱码 |
| `/optimize+` | 开优化 |

产物约 80 KB，其中相当一部分是界面代码和中文字符串常量（免责声明正文约 4 KB）。

### 1.2 运行时依赖

.NET Framework 4.x，Windows 7 SP1 及以上系统自带。需要管理员权限（要写 `appworkshop_*.acf` 并删除 `content` 下的目录），不需要安装。

### 1.3 持续集成

`.github/workflows/build.yml`：

```
push / PR        → 编译 winexe + 编译 console → 跑 /selftest → 上传 artifact
push tag v*      → 上面全部 + softprops/action-gh-release 创建 Release
```

CI 在干净的 `windows-latest` 上从源码重新编译，因此 Release 里的二进制可以被任何人复现验证——
这一点对"要修改系统配置的未签名工具"尤其重要。

---

## 二、代码结构

2809 行、24 个类型，大致按职责分四层：

| 层 | 类型 | 职责 |
| --- | --- | --- |
| 入口 | `Program` | 命令行模式分发、启动顺序、全局异常兜底 |
| 模型 | `VdfBlock` `Finding` `LoopInfo` `ScanResult` `WorkshopItem` | 纯数据容器 |
| 解析 | `Vdf` | VDF 块解析（括号深度） |
| 环境 | `SteamEnv` | 找 Steam 根目录、库列表、账号 ID、进程控制 |
| 检测 | `Scanner` `LoopDetector` | 扫描 + 归属判定 + 循环识别 |
| 明细 | `ItemScanner` `ItemDeleter` `ItemConverter` `ConfirmListForm` `PreviewForm` | 缩略图列表、排序筛选、预览、转换、删除确认 |
| 修复 | `Fixer` `FixReport` `ItemDeleteReport` | 备份、删条目、清标志、删暂存 |
| 自测 | `SelfTest` `FixTest` | 无头诊断、离线修复测试 |
| 绘图 | `Ui` | 圆角路径、混色、光晕、深色滚动条 |
| 控件 | `BufferedTable` `GlassPanel` `GlassButton` `GlassPill` `GlassInput` `GlassSwitch` | 全自绘的液态玻璃控件 |
| 配置 | `Prefs` | `doctor.cfg` 读写 |
| 文本 | `Legal` | 关于 + 免责声明全文 |
| 窗口 | `DeclForm` `MainForm` | 声明门禁；主界面内含「概览 / 壁纸明细」两页 |

---

## 三、核心算法

### 3.1 VDF 块解析（`Vdf.ParseBlocks`）

`appworkshop_*.acf` 是 Valve 的 KeyValues 格式，长这样：

```
"WorkshopItemDetails"
{
    "2861519900"
    {
        "manifest"       "123..."
        "subscribedby"   "871209567"
    }
}
```

不是 JSON（没有逗号冒号、允许重复 key），也不是逐行 key=value（有嵌套）。
**只有「括号深度 + 独占一行的纯数字 ID」能唯一定位一个条目**。

```
定位段名行 → 跳过段的 {
循环：
    遇到顶格 }        → 段结束，退出
    整行匹配 "数字"   → 记 start，向下数括号深度
                        深度归零处记 end
                        在 [start, end] 内抓 subscribedby / BytesToDownload
```

三个正则都做了整行锚定（`^\s*...\s*$`），否则 `"manifest" "5297618521248717234"`
这种 19 位数字会被误判成条目 ID。

### 3.2 归属判定（`Scanner.ScanOne`）

```
已安装 = WorkshopItemsInstalled 里的 ID 集合
待下载 = WorkshopItemDetails 中不在「已安装」里的条目
他人的 = 待下载 中 subscribedby ∉ 当前账号集合
```

**为什么必须先减去「已安装」**：`WorkshopItemDetails` 也保存已安装条目的清单信息。
如果连已安装的他人条目一起删，Steam 下次校验会认为「磁盘有内容、acf 无记录」，
把别人的壁纸当孤儿文件删掉——反而造成误删。

当前账号 ID 来自 `config\loginusers.vdf` 里 `MostRecent=1` 的账号（SteamID64 减去
`76561197960265728` 得到 32 位 AccountID），失败则回退到 `userdata` 下最近修改的目录。

### 3.3 壁纸明细与单条删除（`ItemScanner` / `ItemDeleter`）

主界面只显示"某个库的 appid"这一层。要看**每个壁纸是谁的**，用明细窗口。

`ItemScanner.Scan(Finding)` 把 acf 的两段合并成条目列表：

```
Details 里的 id  → 新条目，带 subscribedby
Installed 里的 id → 同 id 则标记 Installed=true，并取 size 字段
每个条目 → Folder = library\steamapps\workshop\content\<appid>\<id>
         → Title  = 读该目录下 project.json 的 "title" 字段
         → Preview= preview.jpg / .gif / .png / .webp
```

标题和预览图都来自磁盘上的壁纸目录，所以**只有下载完成的条目才有**；
仅存在于 acf 记录里的条目会显示"(未命名 <id>)"且无法预览。

`ItemDeleter.Delete` 与批量修复的区别在于它按**条目**而不是按归属：

```
1. 备份 acf
2. 在 Installed 和 Details 两段里都删掉这些 id 的整块
3. NeedsUpdate / NeedsDownload 清零
4. 删除 content\<appid>\<id> 目录
```

注意第 4 步是**真正删文件**，和"一键修复"只删暂存目录不同。
如果这些条目在服务器端仍然被订阅（尤其是自己账号的），Steam 下次启动会重新下载——
界面的确认框里明确写了这一点。

### 3.4 循环检测（`LoopDetector`）

`logs\content_log.txt` 里如果有这样的规律，就是死循环：

```
[23:03:14] Validation: full scan ... found 54/1468 mismatching files (1.07 GB/22.83 GB) in 208 seconds
[23:10:09] Validation: full scan ... found 54/1468 mismatching files ... in 222 seconds
```

判定条件：**同一路径 + 同一损坏文件数**，在最近 2 小时内出现 ≥ 2 次。
只回看 2 小时，避免把几天前已经修好的旧记录误报成现存问题。

### 3.5 写回（`Fixer.Fix`）

```
1. 备份 <acf>.<yyyyMMdd_HHmmss>.bak
2. 把要删的条目折算成行号区间
3. 逐行输出，跳过区间内的行
4. NeedsUpdate / NeedsDownload → "0"（保留原有空白字符）
5. 用 UTF8Encoding(false) 写回——必须无 BOM
```

第 5 步是实测踩出来的坑：PowerShell 的 `Set-Content -Encoding UTF8` 会写 BOM，
Steam 读 acf 时把 `EF BB BF` 当内容，直接解析失败。

---

## 四、界面层

不使用任何第三方 UI 库，所有控件继承自 `Control`/`Panel` 并重写 `OnPaint`：

| 控件 | 实现要点 |
| --- | --- |
| `GlassPanel` | 三层外阴影 + 渐变填充 + 顶部高光 + 斜向流光带 + 底部内阴影 + 左上亮右下暗的方向性棱边 |
| `GlassButton` | 16ms 定时器做悬停插值，外发光随鼠标渐入 |
| `GlassSwitch` | 欠阻尼弹簧动画（`v += (target-x)*0.34; v *= 0.74`），滑块按速度横向拉伸 |
| `GlassPill` | 胶囊标签，半透明底色 + 同色描边 + 左侧圆点 |
| `GlassInput` | 圆角容器里嵌一个无边框 `TextBox` |

窗口层还做了三件事：`DwmSetWindowAttribute` 开深色标题栏和 Win11 圆角、
`WS_EX_COMPOSITED` 抑制子控件闪烁、`SetWindowTheme("DarkMode_Explorer")` 把滚动条切成深色。

布局用 `TableLayoutPanel` 而不是 `Dock`——后者在「先加 Top 再加 Fill」时
Fill 会盖住 Top，这个坑在 v1.1 踩过。

---

## 五、启动流程与线程模型

```
Main
 ├─ /selftest /uitest /render /dirprobe /fixtest …  → 无头模式，直接返回
 └─ 正常启动
     ├─ EnableVisualStyles + SetCompatibleTextRenderingDefault(false)   ← 必须在任何窗口之前
     ├─ 注册 ThreadException / UnhandledException 兜底
     ├─ Prefs.Load
     │    └─ 未同意免责声明 → DeclForm(true) → 不同意则 return（进程结束）
     └─ Application.Run(new MainForm())
```

**这个顺序不能改**：`SetCompatibleTextRenderingDefault` 一旦在创建窗口之后调用，
会抛 `InvalidOperationException`，而异常发生在 `try` 之外会导致进程静默退出
（v1.7 的真实故障）。

线程模型很简单：

- 扫描、修复都在 `Task.Run` 里跑，不阻塞 UI
- 回主线程用 `Invoke` / `BeginInvoke`
- 开关切换用 260ms 防抖定时器，避免连续重扫

---

## 六、踩过的坑（都可以在代码注释里找到对应痕迹）

| 现象 | 根因 | 解法 |
| --- | --- | --- |
| 改完 acf 后 Steam 读不了 | PowerShell 写入带了 UTF-8 BOM | 改用 `WriteAllText` + `UTF8Encoding(false)` |
| 顶部横幅被表格盖住 | `Dock=Top` 先加、`Dock=Fill` 后加 | 改 `TableLayoutPanel` 三段式 |
| 点「同意」后程序直接消失 | `SetCompatibleTextRenderingDefault` 晚于窗口创建 | 提到最前面 + 全局异常钩子 |
| 「打开备份目录」报 0xc0000142 | 直接 spawn `explorer.exe` 在部分环境起不来 | 改为复制路径到剪贴板 |
| 状态圆点不显示 | `GlassPanel.OnPaint` 没调 `base.OnPaint(e)`，Paint 事件不触发 | 补调基类 |
| 切换开关时闪烁 | 扫描前先清空了列表 + 子控件重绘 | `WS_EX_COMPOSITED` + 防抖 + 结果回来再清 |

---

## 七、如何验证

```powershell
# 编译控制台版
csc /nologo /target:exe /codepage:65001 /out:doctor-console.exe WallpaperEngine-download-Fix.cs

# 打印完整体检报告（不弹窗）
doctor-console.exe /selftest -

# 界面构造 + 全链路填充自测
doctor-console.exe /uitest -

# 打印「复制备份路径」会复制的目录
doctor-console.exe /dirprobe

# 打印每个壁纸的归属、大小、标题（前 6 条）
doctor-console.exe /itemsprobe

# 用合成 acf 做离线修复单元测试
doctor-console.exe /fixtest <假库路径> <appid> <你的账号ID>
```

`/fixtest` 会在临时目录里造一个只有 2 个已安装、3 个待下载条目的假库，
跑完打印修复前后的详情/待下载/他人订阅数量，用于验证「只删该删的」。
