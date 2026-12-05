# WallpaperEngine-download-Fix

一个单文件 Windows 小工具：**自动检测** Steam 共享库里「其他账号的创意工坊订阅」被当成你的任务反复下载的问题，并**一键清理**。

- 免安装，单个 exe，44 KB
- 不联网、无遥测、不写注册表
- 修改前自动备份 acf
- 只删「未安装 + 非本账号」的条目，已装壁纸一律不动

---

## 0. 免责声明

**首次启动必须同意免责声明才能使用。** 完整条款见 [DISCLAIMER.md](DISCLAIMER.md)，覆盖：非官方声明、功能边界、使用前提、风险提示、数据与备份、无担保、责任限制、账号与平台规则、第三方版权、隐私、兼容性、合规等。

核心提示：本工具只修改本机 Steam 的创意工坊清单文件与暂存目录，**不触碰服务器端订阅**；修改前会尝试备份，但**不保证备份成功**；由此产生的一切后果由使用者自行承担。

## 1. 它解决什么问题

同一个 Steam 库被多个账号登录过时，`steamapps\workshop\appworkshop_<appid>.acf` 会累积**所有账号**的订阅记录。Steam 启动后按这个文件排下载队列，**不区分归属**——于是别人订阅的壁纸，全算在你头上。

典型症状：

- 下载页挂着十几 GB 的「创意工坊内容」，下到一半就重来
- 每 5~10 分钟循环一次，硬盘一直响
- 创意工坊「已订阅」里根本找不到这些东西
- 硬盘常年只剩一两 GB

工具就是把这个过程自动化：找出 → 看清是谁的 → 一键摘掉。

## 2. 运行要求

| 项目 | 要求 |
|---|---|
| 系统 | Windows 7 SP1 及以上（WinForms / .NET Framework 4.x） |
| 权限 | 普通用户即可（只要对 Steam 库目录有写权限） |
| 前置 | 修复时会把 Steam 关掉，程序会自动询问 |

## 3. 使用步骤

> 窗口默认 **1280 × 820**，可自由缩放（最小 1000 × 640）。表格列宽自适应，窗口再窄也不会截断文字——放不下时会出现横向滚动条。

1. 双击 `WallpaperEngine-download-Fix.exe`
2. 等自动扫描完成（1~3 秒）
3. 看顶部横幅：
   - 🟢 **一切正常** —— 没事，关掉即可
   - 🟠 **有残留** —— 有待下载项或暂存目录
   - 🔴 **含他人订阅** —— 就是本文说的问题
4. 点 **一键修复** → 确认对话框 → 程序自动关 Steam → 备份 → 清理
5. 按提示重新打开 Steam，下载页里那条东西应该消失了

### 界面

![界面预览](preview.png)

深色「液态玻璃」风格：深海军蓝渐变底 + 三层柔光，卡片为半透明圆角玻璃（顶部高光、亮边、外阴影），右上角带「仅 Wallpaper Engine」滑动开关，
状态用彩色药丸标签，主操作是蓝色渐变态按钮并带悬停发光动画。

- **顶部卡片**：状态圆点 + 结论 + 说明 + 三个指标药丸（问题数 / 他人订阅 / 可释放空间）
- **列表卡片**：暗色表格，状态列是圆角药丸，勾选列是自绘圆角复选框
- **底部**：左侧日志卡片，右侧操作卡片（四个按钮纵向排列）

- **复选框**：只有「可修复」的行才能勾选
- **复制报告**：把结果复制成文本，方便发论坛求助
- **打开备份目录**：定位到 `steamapps\workshop`，备份文件就在那儿

## 4. 判定规则

对一个 `appworkshop_<appid>.acf`：

```
已安装 = WorkshopItemsInstalled 里的条目
待下载 = WorkshopItemDetails 里有、但 WorkshopItemsInstalled 里没有
他人的 = 待下载 且 subscribedby ≠ 你的 AccountID
```

**可修复 = 他人的 > 0 或 暂存目录存在**

这样设计的原因：`WorkshopItemDetails` 里也存着已安装条目的清单信息，如果连已安装的他人条目一起删，Steam 下次校验会认为「磁盘有内容、acf 无记录」，把别人的壁纸当孤儿删掉。

`你的 AccountID` 取自 `config\loginusers.vdf` 里 `MostRecent=1` 的账号，回退到 `userdata` 下最近修改的目录；也可以在上面输入框手动改。

## 5. 一键修复做了什么

1. 如果 Steam 在运行 → 询问 → 执行 `steam.exe -shutdown`，最多等 25 秒
2. 每个 acf 备份为 `appworkshop_xxx.acf.<时间戳>.bak`
3. 删除「未安装 + 非本账号」条目的**整块记录**（不是改 ID，是整条删掉）
4. `NeedsUpdate` / `NeedsDownload` 归零
5. 删除 `downloads\<appid>` 暂存目录
6. 写回时使用 UTF-8 **无 BOM**（否则 Steam 解析失败）

**不动的东西**：`content\<appid>` 下所有已安装文件、已安装条目的记录、服务器端任何订阅。

## 6. 命令行诊断模式

不想开界面，或者想给我反馈问题时：

```powershell
# 生成体检报告
WallpaperEngine-download-Fix.exe /selftest report.txt

# 输出到标准输出（需用 doctor-console.exe）
doctor-console.exe /selftest -

# 界面构造自测
doctor-console.exe /uitest -
```

`doctor-console.exe` 是同一份代码编译的控制台版本，仅用于诊断，平时用 GUI 版即可。

## 7. 自行编译

源码是单文件 C#，用系统自带的 csc 即可，不需要装 VS：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe `
  /nologo /target:winexe /codepage:65001 /optimize+ `
  /out:WallpaperEngine-download-Fix.exe WallpaperEngine-download-Fix.cs
```

**`/codepage:65001` 别漏**，否则源码里的中文会按 ANSI 解析，界面全是乱码。

## 8. 已知限制

- **只处理创意工坊内容**（`appworkshop_*.acf`），游戏本体不适用
- 修复后**如果那个账号再次在这台机器登录**，它的订阅会重新写进 acf，需要再跑一次
- 检测循环（`content_log.txt` 里反复校验失败）只回看最近 2 小时，避免把几天前已修好的旧记录误报为现存问题
- 花括号必须独占一行（Steam 生成的 acf 一直如此）
- exe 未做数字签名，首次运行可能被 SmartScreen 拦一下 → 「更多信息」→「仍要运行」，或自行编译

## 9. 文件清单

| 文件 | 说明 |
|---|---|
| `WallpaperEngine-download-Fix.exe` | 主程序（GUI） |
| `doctor-console.exe` | 同一份代码的控制台版本，仅诊断用 |
| `WallpaperEngine-download-Fix.cs` | 完整源码，单文件 |

---

## 附：原理速查

`appworkshop_<appid>.acf` 位于**库文件夹**而不是 `userdata\` 下，所以它按库共享。每个订阅条目里有 `subscribedby` 字段标明归属；Steam 启动时按 acf 里的 `NeedsDownload` 排队列，不看归属。找到「归属不是自己、且未安装」的条目删掉，队列就干净了。

---

## 更新记录

### v2.1
- **「打开备份目录」改为「复制备份路径」**：不再尝试启动资源管理器，直接把备份目录路径写入剪贴板，
  点击后按钮短暂显示「已复制 ✓」。彻底绕开 `explorer.exe` 在部分环境下 `0xc0000142` 启动失败的问题。
- 路径解析逻辑不变：优先取最新备份所在目录，没有备份则取 `steamapps\workshop`。

### v2.0
- **彻底重写「打开备份目录」**：不再 spawn `explorer.exe`（在你的环境下会以 `0xc0000142` / STATUS_DLL_INIT_FAILED 崩溃）。
  改用 Shell API `SHOpenFolderAndSelectItems`，由已在运行的资源管理器定位并选中备份文件。
- 三级降级：Shell API → 打开所在文件夹 → 复制路径到剪贴板并弹窗告知。
- 检测到以管理员身份运行时，失败提示中会明确建议改用普通权限启动。
- 新增 `/revealtest` 诊断命令。

### v1.9
- **修复「打开备份目录」按钮无反应**：原实现只打开 `steamapps\workshop` 目录、失败时被 `catch {}` 静默吞掉。
  现在改为：优先 `/select` 定位到**最新的备份文件**（本次修复生成的优先，其次全库扫描 `appworkshop_*.acf.*.bak`），
  没有备份则退回打开 workshop 目录；两者都失败会弹窗给出具体原因，并在日志里记录。
- 新增 `/dirprobe` 诊断模式，可打印按钮实际会打开的路径，便于排查。

### v1.8
- **修复「同意后程序直接消失」**：`Application.SetCompatibleTextRenderingDefault` 必须在创建任何窗口之前调用，
  v1.7 把同意弹窗放在了它前面，弹出后再调用会抛 `InvalidOperationException`，异常在 try 之外导致进程静默退出。
  现已把两个 `Application.*` 初始化提前到最前面。
- 新增全局异常兜底：`Application.ThreadException` / `AppDomain.UnhandledException` 会写入 `startup-error.txt` 并弹窗，不再无声退出。

### v1.7
- **新增免责声明**：覆盖非官方声明、功能边界、使用前提、风险提示、数据与备份、无担保、责任限制、账号与平台规则、第三方版权、隐私、兼容性、合规、条款接受等 15 个方面。
- **首次启动强制同意**：不点击「同意并继续」无法进入主界面；选择「不同意」直接退出。同意状态记录在 `doctor.cfg`。
- 「关于 / 原理」按钮改为 **「关于 / 免责声明」**，随时可重新查看完整条款。
- 随包提供独立文件 [DISCLAIMER.md](DISCLAIMER.md)。

### v1.6
- **改名**：应用与窗口标题统一为 `WallpaperEngine-download-Fix`。
- **修复开关闪烁**：窗口加 `WS_EX_COMPOSITED` 整窗合成；开关切换改为 260ms 防抖，不再每帧重扫；扫描时不再先清空列表再等待。
- **修复开关被裁**：开关所在行 32px → 40px，重新分配上下留白。
- **修复「关于 / 原理」按钮被裁**：按钮行高 52/42/42/42（合计 178）超过了容器高度 168，改为 50/38/38/38 并按容器高度动态计算。
- **玻璃质感重做**：卡片不透明度下调（让背景光透进来）、棱边改为左上亮右下暗的方向性渐变、新增斜向流光带与底部内阴影、顶部亮棱两端淡出。
- **开关果冻手感**：改为欠阻尼弹簧动画（`v += (target-x)*0.34; v *= 0.74`），带过冲回弹；滑块按速度做横向拉伸/纵向挤压。

### v1.5
- 新增 **「仅 Wallpaper Engine」扫描开关**（iOS 风格滑动开关，默认开启，选择会记忆到 `doctor.cfg`）。
  关闭后扫描全部创意工坊；开启时只处理 appid 431960。
- 日志里会打印当前扫描范围。

### v1.4
- **修复间距**：卡片绘制时的 `ShadowDepth` 会把内容区往内缩，导致视觉留白只剩 4px。已按「阴影内缩 + 期望留白」重新计算所有内边距。
- **修复日志底板**：日志改为独立的深色圆角「凹槽」容器，文字四周统一留白，不再贴着边框或被裁切。
- **滚动条深色化**：对 Edit / DataGridView 及其子窗口调用 `SetWindowTheme(..., "DarkMode_Explorer")`，去掉刺眼的白色滚动条。
- **修复状态圆点不显示**：`GlassPanel.OnPaint` 漏调 `base.OnPaint(e)`，导致外部挂的 `Paint` 事件从不触发。

### v1.3
- **全新界面**：改为深海军蓝「液态玻璃」风格，自绘玻璃卡片 / 圆角按钮 / 药丸标签 / 暗色表格。
- 窗口 1280×820 → 1300×840，可缩放。
- 新增 `/render <png>` 离屏渲染，可在不登桌面的情况下截取界面图。
- 深色标题栏 + 圆角窗口（Windows 11）。

### v1.1
- **修复界面布局重叠**：顶部横幅与表格表头互相遮挡。
  原因是 `Dock=Top` 先加入、`Dock=Fill` 后加入，Fill 抢占了整个客户区。
  改用 `TableLayoutPanel` 固定「横幅 / 列表 / 日志」三段式，彻底消除 Dock 顺序问题。
- 窗口 1080×700 → **1280×820**，可缩放，最小 1000×640。
- 所有列设置 `MinimumWidth`，窗口变窄时出现横向滚动条，不再截断列名与内容。
- 修复标志位归零的边界：没有待删条目但 `NeedsDownload=1` 时，现在也会清零。

### v1.0
- 首个版本：检测 + 一键修复 + 报告复制。

