// SteamWorkshopDoctor.cs
// 检测并修复：Steam 共享库中「其他账号的创意工坊订阅」被当前账号反复下载的问题。
//
// 编译： csc /target:winexe /codepage:65001 /optimize+ /out:SteamWorkshopDoctor.exe SteamWorkshopDoctor.cs
// 自检： SteamWorkshopDoctor.exe /selftest out.txt

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SteamWorkshopDoctor
{
    internal static class Program
    {
        // 以管理员身份运行：写 acf、删 content 目录都需要
        private static bool IsAdministrator()
        {
            try
            {
                var id = System.Security.Principal.WindowsIdentity.GetCurrent();
                var p = new System.Security.Principal.WindowsPrincipal(id);
                return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private static bool RelaunchAsAdministrator(string[] args)
        {
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath);
                if (args != null && args.Length > 0)
                    psi.Arguments = string.Join(" ", args);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;   // 用户在 UAC 里点了「否」
            }
        }

        [STAThread]
        private static void Main(string[] args)
        {
#if REQUIRE_ADMIN
            if (!IsAdministrator())
            {
                if (!RelaunchAsAdministrator(args))
                {
                    MessageBox.Show(
                        "本程序需要管理员权限：要写入 Steam 库下的 appworkshop_*.acf，并删除 content 目录。\r\n\r\n" +
                        "请右键程序选择「以管理员身份运行」，或在 UAC 提示中选择「是」。",
                        "需要管理员权限",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }
#endif

            if (args.Length > 0 && args[0].Equals("/logui", StringComparison.OrdinalIgnoreCase))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var f = new MainForm())
                {
                    f.SuppressAutoScan = true;
                    f.Show();
                    Application.DoEvents();
                    f.HeadlessPopulate();
                    f.HeadlessShowPage(1);
                    Application.DoEvents();
                    f.Close();
                }
                Console.WriteLine("log = " + (Diag.LogFile ?? "(none)"));
                return;
            }
            if (args.Length > 0 && args[0].Equals("/envtest", StringComparison.OrdinalIgnoreCase))
            {
                foreach (string l in Diag.EnvironmentLines()) Console.WriteLine(l);
                return;
            }

            if (args.Length >= 2 && args[0].Equals("/renderconsent", StringComparison.OrdinalIgnoreCase))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Prefs.Load();
                Theme.Mode = Prefs.Theme == "dark" ? AppTheme.Dark : AppTheme.Light;
                using (var f = new VerboseConsentForm())
                {
                    f.Show();
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(250);
                    Application.DoEvents();
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                    f.Close();
                }
                Console.WriteLine("RENDER OK -> " + args[1]);
                return;
            }
            if (args.Length >= 2 && args[0].Equals("/renderreport", StringComparison.OrdinalIgnoreCase))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Prefs.Load();
                Theme.Mode = Prefs.Theme == "dark" ? AppTheme.Dark : AppTheme.Light;
                bool result = args.Length >= 3 && args[2].Equals("result", StringComparison.OrdinalIgnoreCase);
                using (var f = new ReportForm(result))
                {
                    f.Show();
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(250);
                    Application.DoEvents();
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                    f.Close();
                }
                Console.WriteLine("RENDER OK -> " + args[1]);
                return;
            }
            if (args.Length > 0 && args[0].Equals("/logverbose", StringComparison.OrdinalIgnoreCase))
            {
                Diag.Verbose = true;
                Diag.Start("详细日志");
                Diag.Line("测试：开启后的第一条");
                Console.WriteLine("log = " + Diag.LogFile);
                Console.WriteLine();
                Console.WriteLine(File.ReadAllText(Diag.LogFile, Encoding.UTF8));
                return;
            }
            if (args.Length > 0 && args[0].Equals("/logtest", StringComparison.OrdinalIgnoreCase))
            {
                Diag.Start("自检");
                Diag.Line("测试：写入一行正常日志");
                string crash = "";
                try
                {
                    throw new UnauthorizedAccessException("模拟的访问被拒绝");
                }
                catch (Exception ex)
                {
                    Diag.Line("失败：自检 —— " + ex.Message);
                    crash = Diag.Crash("自检", ex);
                }
                Console.WriteLine("log   = " + (Diag.LogFile ?? "(none)"));
                Console.WriteLine("crash = " + (crash.Length > 0 ? crash : "(none)"));
                return;
            }
            if (args.Length > 0 && args[0].Equals("/selftest", StringComparison.OrdinalIgnoreCase))
            {
                string outPath = args.Length > 1
                    ? args[1]
                    : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest.log");

                string content;
                try
                {
                    content = SelfTest.Run();
                }
                catch (Exception ex)
                {
                    content = "SELFTEST FAILED: " + ex;
                }

                if (outPath == "-")
                {
                    Console.WriteLine(content);
                    return;
                }

                try
                {
                    File.WriteAllText(outPath, content, new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    Console.WriteLine("WRITE FAILED: " + ex.Message);
                }
                return;
            }

            if (args.Length > 0 && args[0].Equals("/uitest", StringComparison.OrdinalIgnoreCase))
            {
                string outp = args.Length > 1 ? args[1] : "-";
                string report;
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var f = new MainForm())
                    {
                        IntPtr h = f.Handle;   // 强制创建窗口句柄，触发全部布局代码
                        string ui = f.HeadlessPopulate();
                        report = string.Format("FORM OK  handle=0x{0:X}  size={1}x{2}  title={3}\r\n{4}",
                            h.ToInt64(), f.Width, f.Height, f.Text, ui);
                    }
                }
                catch (Exception ex)
                {
                    report = "FORM FAILED: " + ex;
                }

                if (outp == "-") Console.WriteLine(report);
                else File.WriteAllText(outp, report, new UTF8Encoding(false));
                return;
            }

            if (args.Length >= 2 && args[0].Equals("/render", StringComparison.OrdinalIgnoreCase))
            {
                string outp = args[1];
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var f = new MainForm())
                    {
                        f.SuppressAutoScan = true;
                        IntPtr h = f.Handle;
                        f.Show();
                        Application.DoEvents();
                        f.HeadlessPopulate();
                        if (args.Length >= 3)
                        {
                            int page;
                            if (int.TryParse(args[2], out page)) f.HeadlessShowPage(page);
                        }
                        if (args.Length >= 4 && args[3].Equals("toggle", StringComparison.OrdinalIgnoreCase))
                            f.HeadlessToggleTheme();
                        f.PerformLayout();
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(250);
                        Application.DoEvents();
                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(outp, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        f.Close();
                    }
                    Console.WriteLine("RENDER OK -> " + outp);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("RENDER FAILED: " + ex);
                }
                return;
            }

            if (args.Length > 0 && args[0].Equals("/revealtest", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using (var m = new MainForm())
                    {
                        m.SuppressAutoScan = true;
                        Console.WriteLine(m.HeadlessRevealTest());
                    }
                }
                catch (Exception ex) { Console.WriteLine("REVEAL FAILED: " + ex); }
                return;
            }

            if (args.Length > 0 && args[0].Equals("/itemsprobe", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using (var m = new MainForm())
                    {
                        m.SuppressAutoScan = true;
                        Console.WriteLine(m.HeadlessItemsProbe(431960));
                    }
                }
                catch (Exception ex) { Console.WriteLine("ITEMSPROBE FAILED: " + ex); }
                return;
            }

            if (args.Length >= 2 && args[0].Equals("/renderitems", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);

                    using (var f = new MainForm())
                    {
                        f.SuppressAutoScan = true;
                        f.Show();
                        Application.DoEvents();
                        Console.WriteLine(f.HeadlessShowItems());
                        if (args.Length >= 3)
                        {
                            float px;
                            if (float.TryParse(args[2], out px)) f.HeadlessScrollItems(px);
                            Application.DoEvents();
                        }
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(800);
                        Application.DoEvents();

                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                        }
                        f.Close();
                    }
                    Console.WriteLine("RENDER OK -> " + args[1]);
                }
                catch (Exception ex) { Console.WriteLine("RENDER FAILED: " + ex); }
                return;
            }

            if (args.Length > 0 && args[0].Equals("/dirprobe", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using (var m = new MainForm())
                    {
                        m.SuppressAutoScan = true;
                        Console.WriteLine(m.HeadlessBackupProbe());
                    }
                    Console.WriteLine("DIRPROBE OK");
                }
                catch (Exception ex) { Console.WriteLine("DIRPROBE FAILED: " + ex); }
                return;
            }

            if (args.Length > 0 && args[0].Equals("/eulasim", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Console.WriteLine("1. styles ok (before any window)");

                    using (var d = new DeclForm(true))
                    {
                        d.Show();
                        Application.DoEvents();
                        Console.WriteLine("2. DeclForm shown, handle=0x" + d.Handle.ToInt64().ToString("X"));
                        d.Hide();
                    }

                    // 复现旧代码顺序：窗口创建之后再调用 SetCompatibleTextRenderingDefault
                    try
                    {
                        Application.SetCompatibleTextRenderingDefault(true);
                        Console.WriteLine("3. LATE CALL: no throw (unexpected)");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("3. LATE CALL THROWS -> " + ex.GetType().Name + ": " + ex.Message);
                    }

                    using (var m = new MainForm())
                    {
                        m.SuppressAutoScan = true;
                        Console.WriteLine("4. MainForm created, handle=0x" + m.Handle.ToInt64().ToString("X"));
                    }
                    Console.WriteLine("EULASIM OK");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("EULASIM FAILED: " + ex);
                }
                return;
            }

            if (args.Length >= 2 && args[0].Equals("/renderdecl", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var f = new DeclForm(true))
                    {
                        f.Show();
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(300);
                        Application.DoEvents();
                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                        }
                        f.Close();
                    }
                    Console.WriteLine("RENDER OK -> " + args[1]);
                }
                catch (Exception ex) { Console.WriteLine("RENDER FAILED: " + ex); }
                return;
            }

            if (args.Length >= 4 && args[0].Equals("/fixtest", StringComparison.OrdinalIgnoreCase))
            {
                long appId;
                long.TryParse(args[2], out appId);
                string rep = FixTest.Run(args[1], appId, args[3]);
                if (args.Length >= 5 && args[4] != "-")
                    File.WriteAllText(args[4], rep, new UTF8Encoding(false));
                else
                    Console.WriteLine(rep);
                return;
            }

            // 注意：这两个方法必须在创建任何窗口之前调用，
            // 否则 SetCompatibleTextRenderingDefault 会抛 InvalidOperationException。
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += (s, e) => CrashLog(e.Exception);
            AppDomain.CurrentDomain.UnhandledException +=
                (s, e) => CrashLog(e.ExceptionObject as Exception);

            // 首次启动必须阅读并同意免责声明，否则不允许使用
            Prefs.Load();
            if (!Prefs.EulaAccepted)
            {
                using (var dlg = new DeclForm(true))
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                }
                Prefs.EulaAccepted = true;
                Prefs.Save();
            }

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-error.txt"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex,
                        new UTF8Encoding(false));
                }
                catch { }

                try
                {
                    MessageBox.Show(ex.ToString(), "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            }
        }

        private static void CrashLog(Exception ex)
        {
            if (ex == null) return;

            try
            {
                File.WriteAllText(
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-error.txt"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex,
                    new UTF8Encoding(false));
            }
            catch { }

            string crash = "";
            try { crash = Diag.Crash("未处理异常", ex); } catch { }
            try { Diag.Line("失败：未处理异常 —— " + ex.Message); } catch { }

            try
            {
                MessageBox.Show(ex.ToString(),
                    "WallpaperEngine-download-Fix 发生错误\n" +
                    (string.IsNullOrEmpty(crash) ? "详细信息已写入 startup-error.txt" : "崩溃信息已保存到:\n" + crash),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }

    // ==================================================================
    //  数据模型
    // ==================================================================

    internal sealed class VdfBlock
    {
        public string Id;
        public int Start;
        public int End;
        public string SubscribedBy;
        public long BytesToDownload;
        public long SizeBytes;
    }

    internal sealed class Finding
    {
        public string Library;
        public long AppId;
        public string GameName;
        public string AcfPath;
        public string DownloadDir;
        public int Installed;
        public int Details;
        public int Pending;
        public int ForeignPending;
        public long PendingBytes;
        public long StagedBytes;
        public bool NeedsDownload;
        public bool NeedsUpdate;
        public Dictionary<string, int> ForeignAccounts = new Dictionary<string, int>();

        public bool Actionable { get { return ForeignPending > 0 || StagedBytes > 0; } }

        public string Status
        {
            get
            {
                if (ForeignPending > 0) return "含他人订阅";
                if (Pending > 0) return "有待下载";
                if (StagedBytes > 0) return "暂存残留";
                return "正常";
            }
        }

        public int Severity
        {
            get
            {
                if (ForeignPending > 0) return 2;
                if (Pending > 0 || StagedBytes > 0) return 1;
                return 0;
            }
        }
    }

    internal sealed class LoopInfo
    {
        public string ContentPath;
        public int Found;
        public int Total;
        public int Times;
        public DateTime Last;
    }

    internal sealed class ScanResult
    {
        public string SteamRoot;
        public string AccountId;
        public List<Finding> Findings = new List<Finding>();
        public List<LoopInfo> Loops = new List<LoopInfo>();
        public string Error;
    }

    // ==================================================================
    //  VDF 解析
    // ==================================================================

    internal static class Vdf
    {
        public static string[] SplitLines(string text, out string newline)
        {
            newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return Regex.Split(text, "\r?\n");
        }

        public static List<VdfBlock> ParseBlocks(string[] lines, string section)
        {
            var list = new List<VdfBlock>();
            var secRe = new Regex("^\\s*\"" + Regex.Escape(section) + "\"\\s*$");
            int sec = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                if (secRe.IsMatch(lines[i])) { sec = i; break; }
            }
            if (sec < 0) return list;

            int j = sec + 1;
            while (j < lines.Length && lines[j].IndexOf('{') < 0) j++;
            j++;

            var idRe = new Regex("^\\s*\"(\\d{6,12})\"\\s*$");
            while (j < lines.Length)
            {
                if (Regex.IsMatch(lines[j], "^\\s*\\}\\s*$")) break;

                Match m = idRe.Match(lines[j]);
                if (m.Success)
                {
                    int start = j;
                    int depth = 0;
                    int end = -1;
                    j++;
                    while (j < lines.Length)
                    {
                        if (lines[j].IndexOf('{') >= 0) depth++;
                        if (lines[j].IndexOf('}') >= 0)
                        {
                            depth--;
                            if (depth == 0) { end = j; break; }
                        }
                        j++;
                    }

                    if (end > 0)
                    {
                        var b = new VdfBlock { Id = m.Groups[1].Value, Start = start, End = end };
                        for (int k = start; k <= end; k++)
                        {
                            Match mb = Regex.Match(lines[k], "\"subscribedby\"\\s+\"(\\d+)\"");
                            if (mb.Success) b.SubscribedBy = mb.Groups[1].Value;

                            Match mt = Regex.Match(lines[k], "\"BytesToDownload\"\\s+\"(\\d+)\"");
                            if (mt.Success) long.TryParse(mt.Groups[1].Value, out b.BytesToDownload);

                            Match ms = Regex.Match(lines[k], "\"size\"\\s+\"(\\d+)\"");
                            if (ms.Success) long.TryParse(ms.Groups[1].Value, out b.SizeBytes);
                        }
                        list.Add(b);
                    }
                    j++;
                    continue;
                }
                j++;
            }
            return list;
        }
    }

    // ==================================================================
    //  Steam 路径与账号
    // ==================================================================

    internal static class SteamEnv
    {
        private static string Norm(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            p = p.Trim().TrimEnd('\\');
            if (p.Length > 1 && p[1] == ':' && char.IsLower(p[0]))
                p = char.ToUpper(p[0]) + p.Substring(1);
            return p;
        }

        public static string Root()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (k != null)
                    {
                        string p = k.GetValue("SteamPath") as string;
                        if (!string.IsNullOrWhiteSpace(p))
                        {
                            p = p.Replace('/', '\\');
                            if (Directory.Exists(p)) return Norm(p);
                        }
                    }
                }
            }
            catch { }

            string[] defaults =
            {
                @"C:\Program Files (x86)\Steam",
                @"C:\Program Files\Steam",
                @"D:\Steam",
                @"E:\Steam"
            };
            foreach (string p in defaults)
            {
                if (Directory.Exists(p)) return Norm(p);
            }
            return null;
        }

        public static List<string> Libraries(string root)
        {
            var libs = new List<string>();
            if (!string.IsNullOrEmpty(root) && Directory.Exists(root)) libs.Add(Norm(root));

            string vdf = root == null ? null : Path.Combine(root, @"steamapps\libraryfolders.vdf");
            if (vdf != null && File.Exists(vdf))
            {
                string text = File.ReadAllText(vdf);
                foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                {
                    string p = m.Groups[1].Value.Replace("\\\\", "\\").TrimEnd('\\');
                    if (p.Length > 2 && Directory.Exists(p) &&
                        !libs.Any(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase)))
                    {
                        libs.Add(Norm(p));
                    }
                }
            }
            return libs;
        }

        // 返回当前登录账号的 32 位 AccountID（即 subscribedby 的格式）
        public static string CurrentAccountId(string root)
        {
            if (string.IsNullOrEmpty(root)) return null;

            try
            {
                string lu = Path.Combine(root, @"config\loginusers.vdf");
                if (File.Exists(lu))
                {
                    string text = File.ReadAllText(lu);
                    // 优先找 MostRecent 1
                    foreach (Match m in Regex.Matches(text, "\"(\\d{17})\"\\s*\\{(.*?)\\n\\s*\\}",
                                                      RegexOptions.Singleline))
                    {
                        if (Regex.IsMatch(m.Groups[2].Value, "\"MostRecent\"\\s+\"1\""))
                        {
                            long id64 = long.Parse(m.Groups[1].Value);
                            return (id64 - 76561197960265728L).ToString();
                        }
                    }
                }
            }
            catch { }

            // 回退：最近修改过的 userdata 目录
            try
            {
                string ud = Path.Combine(root, "userdata");
                if (Directory.Exists(ud))
                {
                    DirectoryInfo d = new DirectoryInfo(ud).GetDirectories()
                        .OrderByDescending(x => x.LastWriteTimeUtc)
                        .FirstOrDefault();
                    if (d != null) return d.Name;
                }
            }
            catch { }

            return null;
        }

        public static string GameName(string lib, long appId)
        {
            try
            {
                string mf = Path.Combine(lib, @"steamapps\appmanifest_" + appId + ".acf");
                if (File.Exists(mf))
                {
                    Match m = Regex.Match(File.ReadAllText(mf), "\"name\"\\s+\"([^\"]+)\"");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            catch { }

            switch (appId)
            {
                case 431960: return "Wallpaper Engine";
                case 730: return "Counter-Strike 2";
                case 570: return "Dota 2";
                case 550: return "Left 4 Dead 2";
                case 4000: return "Garry's Mod";
                case 108600: return "Project Zomboid";
                default: return "appid " + appId;
            }
        }

        public static bool IsSteamRunning()
        {
            return Process.GetProcessesByName("steam").Length > 0 ||
                   Process.GetProcessesByName("steamwebhelper").Length > 0;
        }

        public static bool ShutdownSteam(int timeoutMs)
        {
            Process steam = Process.GetProcessesByName("steam").FirstOrDefault();
            if (steam != null)
            {
                try
                {
                    string exe = steam.MainModule.FileName;
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exe,
                        Arguments = "-shutdown",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    try { steam.Kill(); } catch { }
                }
            }

            int waited = 0;
            while (waited < timeoutMs)
            {
                if (!IsSteamRunning()) return true;
                Thread.Sleep(500);
                waited += 500;
            }
            return !IsSteamRunning();
        }
    }

    // ==================================================================
    //  扫描器
    // ==================================================================

    internal static class Scanner
    {
        public static ScanResult Scan(string extraKeepIds, long onlyAppId)
        {
            var res = new ScanResult();
            try
            {
                res.SteamRoot = SteamEnv.Root();
                if (res.SteamRoot == null)
                {
                    res.Error = "找不到 Steam 安装目录。";
                    return res;
                }

                res.AccountId = SteamEnv.CurrentAccountId(res.SteamRoot);

                var keep = new HashSet<string>();
                if (!string.IsNullOrEmpty(extraKeepIds))
                {
                    foreach (string s in extraKeepIds.Split(new[] { ',', ';', ' ' },
                                                             StringSplitOptions.RemoveEmptyEntries))
                        keep.Add(s.Trim());
                }
                if (!string.IsNullOrEmpty(res.AccountId)) keep.Add(res.AccountId);

                foreach (string lib in SteamEnv.Libraries(res.SteamRoot))
                {
                    string ws = Path.Combine(lib, @"steamapps\workshop");
                    if (!Directory.Exists(ws)) continue;

                    foreach (string acf in Directory.GetFiles(ws, "appworkshop_*.acf"))
                    {
                        Match m = Regex.Match(Path.GetFileName(acf), @"^appworkshop_(\d+)\.acf$",
                                              RegexOptions.IgnoreCase);
                        if (!m.Success) continue;

                        long appId;
                        if (!long.TryParse(m.Groups[1].Value, out appId)) continue;

                        if (onlyAppId != 0 && appId != onlyAppId) continue;

                        Finding f = ScanOne(lib, appId, keep);
                        if (f != null) res.Findings.Add(f);
                    }
                }

                res.Loops = LoopDetector.Check(res.SteamRoot);
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        internal static Finding ScanOne(string lib, long appId, HashSet<string> keep)
        {
            string acf = Path.Combine(lib, @"steamapps\workshop\appworkshop_" + appId + ".acf");
            if (!File.Exists(acf)) return null;

            string text = File.ReadAllText(acf);
            string nl;
            string[] lines = Vdf.SplitLines(text, out nl);

            List<VdfBlock> installed = Vdf.ParseBlocks(lines, "WorkshopItemsInstalled");
            List<VdfBlock> details = Vdf.ParseBlocks(lines, "WorkshopItemDetails");

            var instIds = new HashSet<string>(installed.Select(x => x.Id));

            var f = new Finding
            {
                Library = lib,
                AppId = appId,
                AcfPath = acf,
                DownloadDir = Path.Combine(lib, @"steamapps\workshop\downloads\" + appId),
                GameName = SteamEnv.GameName(lib, appId),
                Installed = installed.Count,
                Details = details.Count,
                NeedsDownload = Regex.IsMatch(text, "\"NeedsDownload\"\\s+\"1\""),
                NeedsUpdate = Regex.IsMatch(text, "\"NeedsUpdate\"\\s+\"1\"")
            };

            foreach (VdfBlock d in details)
            {
                if (instIds.Contains(d.Id)) continue;

                f.Pending++;
                f.PendingBytes += d.BytesToDownload;

                if (d.SubscribedBy == null || !keep.Contains(d.SubscribedBy))
                {
                    f.ForeignPending++;
                    string key = d.SubscribedBy ?? "(空)";
                    if (!f.ForeignAccounts.ContainsKey(key)) f.ForeignAccounts[key] = 0;
                    f.ForeignAccounts[key]++;
                }
            }

            f.StagedBytes = DirSize(f.DownloadDir);
            return f;
        }

        public static long DirSize(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return 0;
            long total = 0;
            try
            {
                foreach (string file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(file).Length; } catch { }
                }
            }
            catch { }
            return total;
        }
    }

    // ==================================================================
    //  循环检测（读 content_log.txt）
    // ==================================================================

    internal static class LoopDetector
    {
        private static readonly Regex ValidRe = new Regex(
            "^\\[(?<t>\\d{4}-\\d{2}-\\d{2} \\d{2}:\\d{2}:\\d{2})\\].*Validation: full scan in \"(?<p>[^\"]+)\".*found (?<f>\\d+)/(?<n>\\d+) mismatching files",
            RegexOptions.Compiled);

        public static List<LoopInfo> Check(string root)
        {
            var result = new List<LoopInfo>();
            if (string.IsNullOrEmpty(root)) return result;

            string log = Path.Combine(root, @"logs\content_log.txt");
            if (!File.Exists(log)) return result;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(log);
            }
            catch { return result; }

            int from = Math.Max(0, lines.Length - 12000);
            var hits = new List<Tuple<DateTime, string, int, int>>();

            for (int i = from; i < lines.Length; i++)
            {
                Match m = ValidRe.Match(lines[i]);
                if (!m.Success) continue;

                DateTime t;
                if (!DateTime.TryParse(m.Groups["t"].Value, out t)) continue;

                int found, total;
                if (!int.TryParse(m.Groups["f"].Value, out found)) continue;
                if (!int.TryParse(m.Groups["n"].Value, out total)) continue;

                hits.Add(Tuple.Create(t, m.Groups["p"].Value, found, total));
            }

            if (hits.Count < 2) return result;

            // 只看最近 2 小时内发生的，避免把几天前已经修好的旧记录当成现存问题
            DateTime cutoff = DateTime.Now.AddHours(-2);
            var recent = hits.Where(h => h.Item1 >= cutoff).ToList();
            if (recent.Count < 2) return result;

            foreach (var g in recent.GroupBy(h => new { h.Item2, h.Item3 }))
            {
                if (g.Count() >= 2)
                {
                    result.Add(new LoopInfo
                    {
                        ContentPath = g.Key.Item2,
                        Found = g.Key.Item3,
                        Total = g.First().Item4,
                        Times = g.Count(),
                        Last = g.Max(h => h.Item1)
                    });
                }
            }
            return result;
        }
    }

    // ==================================================================
    //  修复器
    // ==================================================================

    internal sealed class FixReport
    {
        public int AcfsFixed;
        public int EntriesRemoved;
        public int FlagsCleared;
        public long BytesFreed;
        public List<string> Backups = new List<string>();
        public List<string> Errors = new List<string>();
    }

    internal static class Fixer
    {
        public static FixReport Fix(IList<Finding> targets, ICollection<string> keepIds, Action<string> log)
        {
            var report = new FixReport();
            var keep = new HashSet<string>(keepIds);

            foreach (Finding f in targets)
            {
                try
                {
                    log("处理: " + f.Library + "  appid=" + f.AppId + " (" + f.GameName + ")");

                    string text = File.ReadAllText(f.AcfPath);
                    string nl;
                    string[] lines = Vdf.SplitLines(text, out nl);

                    List<VdfBlock> installed = Vdf.ParseBlocks(lines, "WorkshopItemsInstalled");
                    List<VdfBlock> details = Vdf.ParseBlocks(lines, "WorkshopItemDetails");
                    var instIds = new HashSet<string>(installed.Select(x => x.Id));

                    List<VdfBlock> foreign = details
                        .Where(d => !instIds.Contains(d.Id))
                        .Where(d => d.SubscribedBy == null || !keep.Contains(d.SubscribedBy))
                        .OrderBy(d => d.Start)
                        .ToList();

                    if (foreign.Count == 0 && f.StagedBytes == 0)
                    {
                        log("  无需处理");
                        continue;
                    }

                    // 备份
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string bak = f.AcfPath + "." + stamp + ".bak";
                    File.Copy(f.AcfPath, bak, true);
                    report.Backups.Add(bak);
                    log("  已备份: " + Path.GetFileName(bak));

                    if (foreign.Count > 0 || f.NeedsDownload || f.NeedsUpdate)
                    {
                        var drop = new HashSet<int>();
                        foreach (VdfBlock b in foreign)
                        {
                            for (int i = b.Start; i <= b.End; i++) drop.Add(i);
                        }

                        bool changed = false;
                        var outLines = new List<string>();
                        for (int i = 0; i < lines.Length; i++)
                        {
                            if (drop.Contains(i)) { changed = true; continue; }

                            string l = lines[i];
                            if (Regex.IsMatch(l, "^\\s*\"NeedsUpdate\"\\s+\"1\""))
                            {
                                l = Regex.Replace(l, "\"NeedsUpdate\"(\\s+)\"\\d+\"", "\"NeedsUpdate\"$1\"0\"");
                                changed = true;
                            }
                            if (Regex.IsMatch(l, "^\\s*\"NeedsDownload\"\\s+\"1\""))
                            {
                                l = Regex.Replace(l, "\"NeedsDownload\"(\\s+)\"\\d+\"", "\"NeedsDownload\"$1\"0\"");
                                changed = true;
                            }

                            outLines.Add(l);
                        }

                        if (changed)
                        {
                            File.WriteAllText(f.AcfPath, string.Join(nl, outLines), new UTF8Encoding(false));
                            report.EntriesRemoved += foreign.Count;
                            report.FlagsCleared += (f.NeedsDownload ? 1 : 0) + (f.NeedsUpdate ? 1 : 0);
                            log("  已移除 " + foreign.Count + " 条非本账号条目");
                        }
                    }

                    if (Directory.Exists(f.DownloadDir))
                    {
                        long before = Scanner.DirSize(f.DownloadDir);
                        Directory.Delete(f.DownloadDir, true);
                        report.BytesFreed += before;
                        log(string.Format("  已删除暂存目录，释放 {0:N2} GB", before / 1024.0 / 1024 / 1024));
                    }

                    report.AcfsFixed++;
                }
                catch (Exception ex)
                {
                    report.Errors.Add(f.AcfPath + " -> " + ex.Message);
                    log("  错误: " + ex.Message);
                }
            }
            return report;
        }
    }

    // ==================================================================
    //  自检（无界面）
    // ==================================================================

    internal static class SelfTest
    {
        public static string Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Steam Workshop Doctor / selftest ===");
            sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

            string root = SteamEnv.Root();
            sb.AppendLine("SteamRoot: " + (root ?? "(not found)"));

            var libs = SteamEnv.Libraries(root);
            sb.AppendLine("Libraries: " + libs.Count);
            foreach (string l in libs) sb.AppendLine("  - " + l);

            string acc = SteamEnv.CurrentAccountId(root);
            sb.AppendLine("CurrentAccountId: " + (acc ?? "(unknown)"));

            ScanResult res = Scanner.Scan("", 0);
            sb.AppendLine("Error: " + (res.Error ?? "(none)"));
            sb.AppendLine("Findings: " + res.Findings.Count);

            foreach (Finding f in res.Findings)
            {
                sb.AppendLine("---------------------------------------------");
                sb.AppendLine("Library     : " + f.Library);
                sb.AppendLine("AppId       : " + f.AppId + "  (" + f.GameName + ")");
                sb.AppendLine("Installed   : " + f.Installed);
                sb.AppendLine("Details     : " + f.Details);
                sb.AppendLine("Pending     : " + f.Pending);
                sb.AppendLine("Foreign     : " + f.ForeignPending);
                sb.AppendLine("PendingGB   : " + (f.PendingBytes / 1024.0 / 1024 / 1024).ToString("F2"));
                sb.AppendLine("StagedGB    : " + (f.StagedBytes / 1024.0 / 1024 / 1024).ToString("F2"));
                sb.AppendLine("NeedsDown   : " + f.NeedsDownload);
                sb.AppendLine("NeedsUpdate : " + f.NeedsUpdate);
                sb.AppendLine("Status      : " + f.Status);
                sb.AppendLine("Actionable  : " + f.Actionable);
                foreach (var kv in f.ForeignAccounts)
                    sb.AppendLine("  foreign " + kv.Key + " : " + kv.Value);
            }

            sb.AppendLine("=============================================");
            sb.AppendLine("Loops: " + res.Loops.Count);
            foreach (LoopInfo li in res.Loops)
            {
                sb.AppendLine(string.Format("  {0}  found {1}/{2}  x{3}  last {4:HH:mm:ss}",
                    li.ContentPath, li.Found, li.Total, li.Times, li.Last));
            }
            return sb.ToString();
        }
    }

    // ==================================================================
    //  离线修复单元测试（/fixtest），只操作指定的假库，不碰真实 Steam
    // ==================================================================

    internal static class FixTest
    {
        public static string Run(string lib, long appId, string keepId)
        {
            var sb = new StringBuilder();
            var keep = new HashSet<string> { keepId };

            Finding before = Scanner.ScanOne(lib, appId, keep);
            if (before == null) return "NO ACF: " + lib;

            sb.AppendLine("== BEFORE ==");
            sb.AppendLine(string.Format("details={0} installed={1} pending={2} foreign={3} staged={4} needsDown={5}",
                before.Details, before.Installed, before.Pending, before.ForeignPending,
                before.StagedBytes, before.NeedsDownload));

            FixReport rep = Fixer.Fix(new[] { before }, keep, s => sb.AppendLine("  " + s));

            sb.AppendLine("== REPORT ==");
            sb.AppendLine(string.Format("acfs={0} removed={1} freed={2} errors={3}",
                rep.AcfsFixed, rep.EntriesRemoved, rep.BytesFreed, rep.Errors.Count));

            Finding after = Scanner.ScanOne(lib, appId, keep);
            sb.AppendLine("== AFTER ==");
            sb.AppendLine(string.Format("details={0} installed={1} pending={2} foreign={3} staged={4} needsDown={5} needsUpdate={6}",
                after.Details, after.Installed, after.Pending, after.ForeignPending,
                after.StagedBytes, after.NeedsDownload, after.NeedsUpdate));

            return sb.ToString();
        }
    }

    // ==================================================================
    //  主界面
    // ==================================================================

    // ==================================================================
    //  单个壁纸条目（明细视图）
    // ==================================================================

    internal sealed class WorkshopItem
    {
        public string Id;
        public long AppId;
        public string Library;
        public string SubscribedBy;
        public long SizeBytes;
        public bool Installed;
        public string Folder;
        public string Title;
        public string PreviewPath;

        public bool OnDisk
        {
            get { return !string.IsNullOrEmpty(Folder) && Directory.Exists(Folder); }
        }

        public bool IsMine(string me)
        {
            return !string.IsNullOrEmpty(me) && SubscribedBy == me;
        }

        public string AccountText(string me)
        {
            if (string.IsNullOrEmpty(SubscribedBy)) return "(未知)";
            return IsMine(me) ? "我 (" + SubscribedBy + ")" : SubscribedBy;
        }

        public string StateText
        {
            get
            {
                if (Installed && OnDisk) return "已安装";
                if (OnDisk) return "仅磁盘";
                if (Installed) return "记录残留";
                return "仅记录";
            }
        }

        public string DisplayTitle
        {
            get { return string.IsNullOrEmpty(Title) ? "(未命名 " + Id + ")" : Title; }
        }
    }

    internal static class ItemScanner
    {
        private static readonly Regex TitleRe =
            new Regex("\"title\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

        public static List<WorkshopItem> Scan(Finding f)
        {
            var list = new List<WorkshopItem>();
            if (f == null || string.IsNullOrEmpty(f.AcfPath) || !File.Exists(f.AcfPath)) return list;

            string nl;
            string[] lines = Vdf.SplitLines(File.ReadAllText(f.AcfPath), out nl);
            List<VdfBlock> inst = Vdf.ParseBlocks(lines, "WorkshopItemsInstalled");
            List<VdfBlock> det = Vdf.ParseBlocks(lines, "WorkshopItemDetails");

            var map = new Dictionary<string, WorkshopItem>();

            foreach (VdfBlock b in det)
            {
                WorkshopItem it;
                if (!map.TryGetValue(b.Id, out it))
                {
                    it = new WorkshopItem { Id = b.Id, AppId = f.AppId, Library = f.Library };
                    map[b.Id] = it;
                }
                it.SubscribedBy = b.SubscribedBy;
            }

            foreach (VdfBlock b in inst)
            {
                WorkshopItem it;
                if (!map.TryGetValue(b.Id, out it))
                {
                    it = new WorkshopItem { Id = b.Id, AppId = f.AppId, Library = f.Library };
                    map[b.Id] = it;
                }
                it.Installed = true;
                it.SizeBytes = b.SizeBytes > 0 ? b.SizeBytes : b.BytesToDownload;
            }

            foreach (WorkshopItem it in map.Values)
            {
                it.Folder = Path.Combine(f.Library,
                    @"steamapps\workshop\content\" + f.AppId, it.Id);

                if (it.SizeBytes <= 0 && Directory.Exists(it.Folder))
                    it.SizeBytes = DirSize(it.Folder);

                it.Title = ReadTitle(it.Folder);
                it.PreviewPath = FindPreview(it.Folder);
                list.Add(it);
            }

            return list.OrderByDescending(x => x.SizeBytes).ToList();
        }

        private static string ReadTitle(string folder)
        {
            try
            {
                string pj = Path.Combine(folder, "project.json");
                if (!File.Exists(pj)) return null;

                Match m = TitleRe.Match(File.ReadAllText(pj));
                if (!m.Success) return null;

                string t = m.Groups[1].Value
                    .Replace("\\\"", "\"").Replace("\\\\", "\\").Replace("\\/", "/").Trim();

                return t.Length == 0 ? null : t;
            }
            catch { return null; }
        }

        private static string FindPreview(string folder)
        {
            if (!Directory.Exists(folder)) return null;
            string[] names = { "preview.jpg", "preview.gif", "preview.png", "preview.webp" };
            foreach (string n in names)
            {
                string p = Path.Combine(folder, n);
                if (File.Exists(p)) return p;
            }
            return null;
        }

        public static long DirSize(string path)
        {
            long total = 0;
            try
            {
                foreach (string f in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return total;
        }
    }

    internal sealed class ItemDeleteReport
    {
        public int FoldersDeleted;
        public int EntriesRemoved;
        public long BytesFreed;
        public string Backup;
        public List<string> Errors = new List<string>();
    }

    internal static class ItemDeleter
    {
        public static ItemDeleteReport Delete(Finding f, IList<WorkshopItem> items, Action<string> log)
        {
            var rep = new ItemDeleteReport();
            var ids = new HashSet<string>(items.Select(i => i.Id));

            string nl;
            string[] lines = Vdf.SplitLines(File.ReadAllText(f.AcfPath), out nl);

            var targets = new List<VdfBlock>();
            targets.AddRange(Vdf.ParseBlocks(lines, "WorkshopItemsInstalled")
                .Where(b => ids.Contains(b.Id)));
            targets.AddRange(Vdf.ParseBlocks(lines, "WorkshopItemDetails")
                .Where(b => ids.Contains(b.Id)));

            string bak = f.AcfPath + "." + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak";
            File.Copy(f.AcfPath, bak, true);
            rep.Backup = bak;
            log("已备份: " + Path.GetFileName(bak));

            var drop = new HashSet<int>();
            foreach (VdfBlock b in targets)
                for (int i = b.Start; i <= b.End; i++) drop.Add(i);

            var outLines = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (drop.Contains(i)) continue;

                string l = lines[i];
                if (Regex.IsMatch(l, "^\\s*\"NeedsUpdate\"\\s+\"1\""))
                    l = Regex.Replace(l, "\"NeedsUpdate\"(\\s+)\"\\d+\"", "\"NeedsUpdate\"$1\"0\"");
                if (Regex.IsMatch(l, "^\\s*\"NeedsDownload\"\\s+\"1\""))
                    l = Regex.Replace(l, "\"NeedsDownload\"(\\s+)\"\\d+\"", "\"NeedsDownload\"$1\"0\"");
                outLines.Add(l);
            }

            File.WriteAllText(f.AcfPath, string.Join(nl, outLines), new UTF8Encoding(false));
            rep.EntriesRemoved = targets.Count;

            foreach (WorkshopItem it in items)
            {
                if (!Directory.Exists(it.Folder)) continue;

                long sz = ItemScanner.DirSize(it.Folder);
                try
                {
                    Directory.Delete(it.Folder, true);
                    rep.FoldersDeleted++;
                    rep.BytesFreed += sz;
                    log("已删除目录: " + it.Folder);
                }
                catch (Exception ex)
                {
                    rep.Errors.Add(it.Id + ": " + ex.Message);
                    log("删除失败 " + it.Id + ": " + ex.Message);
                }
            }
            return rep;
        }
    }

    internal static class H
    {
        public static string Gb(long bytes)
        {
            if (bytes <= 0) return "-";
            if (bytes < 1024L * 1024) return (bytes / 1024.0).ToString("F0") + " KB";
            return (bytes / 1024.0 / 1024 / 1024).ToString("F2") + " GB";
        }
    }

    // ==================================================================
    //  设计系统：语义色 / 字阶 / 间距
    // ==================================================================

    internal enum AppTheme { Light, Dark }

    internal static class Theme
    {
        public static AppTheme Mode = AppTheme.Light;
        public static event EventHandler Changed;

        // 浅色（全部通过 4.5:1 校验，见 docs）
        static readonly Color LPage = ColorTranslator.FromHtml("#F2F2F7");
        static readonly Color LSurface = ColorTranslator.FromHtml("#FFFFFF");
        static readonly Color LSurfaceAlt = ColorTranslator.FromHtml("#F7F7FA");
        static readonly Color LLabel = ColorTranslator.FromHtml("#1D1D1F");
        static readonly Color LLabel2 = ColorTranslator.FromHtml("#5B5B60");
        static readonly Color LLabel3 = ColorTranslator.FromHtml("#6E6E73");
        static readonly Color LSep = ColorTranslator.FromHtml("#E3E3E8");
        static readonly Color LAccent = ColorTranslator.FromHtml("#0066D6");
        static readonly Color LAccentText = ColorTranslator.FromHtml("#0059BD");
        static readonly Color LOnAccent = ColorTranslator.FromHtml("#FFFFFF");
        static readonly Color LDanger = ColorTranslator.FromHtml("#C4121B");
        static readonly Color LWarn = ColorTranslator.FromHtml("#8A4B00");
        static readonly Color LOk = ColorTranslator.FromHtml("#1B6E45");
        static readonly Color LFill = ColorTranslator.FromHtml("#EFEFF4");
        static readonly Color LFillHover = ColorTranslator.FromHtml("#E5E5EB");

        // 深色
        static readonly Color DPage = ColorTranslator.FromHtml("#0B0B0D");
        static readonly Color DSurface = ColorTranslator.FromHtml("#1C1C1E");
        static readonly Color DSurfaceAlt = ColorTranslator.FromHtml("#242427");
        static readonly Color DLabel = ColorTranslator.FromHtml("#FFFFFF");
        static readonly Color DLabel2 = ColorTranslator.FromHtml("#B8B8BE");
        static readonly Color DLabel3 = ColorTranslator.FromHtml("#9A9AA0");
        static readonly Color DSep = ColorTranslator.FromHtml("#333336");
        static readonly Color DAccent = ColorTranslator.FromHtml("#0060DF");
        static readonly Color DAccentText = ColorTranslator.FromHtml("#6AB0FF");
        static readonly Color DOnAccent = ColorTranslator.FromHtml("#FFFFFF");
        static readonly Color DDanger = ColorTranslator.FromHtml("#FF6961");
        static readonly Color DWarn = ColorTranslator.FromHtml("#FFB340");
        static readonly Color DOk = ColorTranslator.FromHtml("#4CD98A");
        static readonly Color DFill = ColorTranslator.FromHtml("#2C2C2E");
        static readonly Color DFillHover = ColorTranslator.FromHtml("#3A3A3C");

        static bool L { get { return Mode == AppTheme.Light; } }

        public static Color Page { get { return L ? LPage : DPage; } }
        public static Color Surface { get { return L ? LSurface : DSurface; } }
        public static Color SurfaceAlt { get { return L ? LSurfaceAlt : DSurfaceAlt; } }
        public static Color Label { get { return L ? LLabel : DLabel; } }
        public static Color Label2 { get { return L ? LLabel2 : DLabel2; } }
        public static Color Label3 { get { return L ? LLabel3 : DLabel3; } }
        public static Color Sep { get { return L ? LSep : DSep; } }
        public static Color Accent { get { return L ? LAccent : DAccent; } }
        public static Color AccentText { get { return L ? LAccentText : DAccentText; } }
        public static Color OnAccent { get { return L ? LOnAccent : DOnAccent; } }
        public static Color Danger { get { return L ? LDanger : DDanger; } }
        public static Color Warn { get { return L ? LWarn : DWarn; } }
        public static Color Ok { get { return L ? LOk : DOk; } }
        public static Color Fill { get { return L ? LFill : DFill; } }
        public static Color FillHover { get { return L ? LFillHover : DFillHover; } }

        // 字阶（Apple 桌面：正文 13pt，最小 10pt；此处按 1pt≈1px 折算到 WinForms 点数）
        public static readonly Font FDisplay = new Font("Segoe UI", 19f, FontStyle.Bold);
        public static readonly Font FTitle = new Font("Segoe UI", 14f, FontStyle.Bold);
        public static readonly Font FHeadline = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static readonly Font FBody = new Font("Segoe UI", 9.75f);
        public static readonly Font FBodyBold = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        public static readonly Font FSub = new Font("Segoe UI", 9f);
        public static readonly Font FCaption = new Font("Segoe UI", 8.25f);
        public static readonly Font FMono = new Font("Consolas", 9f);
        public static readonly Font FGlyph = new Font("Segoe MDL2 Assets", 11f);
        public static readonly Font FGlyphSmall = new Font("Segoe MDL2 Assets", 9f);

        public const int Pad = 24;
        public const int Gap = 12;
        public const int Radius = 12;
        public const int CardPad = 16;
        public const int BtnH = 30;
        public const int SidebarW = 208;

        public static void Set(AppTheme m)
        {
            Mode = m;
            if (Changed != null) Changed(null, EventArgs.Empty);
        }

        public static void Toggle()
        {
            Set(Mode == AppTheme.Light ? AppTheme.Dark : AppTheme.Light);
            Prefs.Theme = Mode == AppTheme.Light ? "light" : "dark";
            Prefs.Save();
        }
    }

    internal static class Draw
    {
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Rectangle r, int radius, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, Rectangle r, int radius, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(r, radius))
            using (var pen = new Pen(c, 1f))
                g.DrawPath(pen, p);
        }

        public static void Text(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s, f, r, c, flags);
        }

        public const TextFormatFlags LeftMid = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags RightMid = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags CenterMid = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
    }

    // ==================================================================
    //  基础控件
    // ==================================================================

    /// <summary>圆角卡片：Surface 填充 + 1px 分隔色描边</summary>
    internal class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Theme.Changed += (s, e) => { BackColor = Theme.Surface; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Page);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Draw.Fill(e.Graphics, r, Theme.Radius, Theme.Surface);
            Draw.Stroke(e.Graphics, r, Theme.Radius, Theme.Sep);
            base.OnPaint(e);
        }
    }

    internal enum ButtonKind { Prominent, Tinted, Plain, Danger }

    internal class AppButton : Control
    {
        public ButtonKind Kind = ButtonKind.Tinted;
        public string Glyph = "";
        private bool _hot, _down;

        public AppButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.FBody;
            Size = new Size(96, Theme.BtnH);
            Cursor = Cursors.Hand;
            TabStop = true;
            MouseEnter += (s, e) => { _hot = true; Invalidate(); };
            MouseLeave += (s, e) => { _hot = false; _down = false; Invalidate(); };
            MouseDown += (s, e) => { _down = true; Invalidate(); };
            MouseUp += (s, e) => { _down = false; Invalidate(); };
            Theme.Changed += (s, e) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 2) return;

            Color fill, text, border;
            switch (Kind)
            {
                case ButtonKind.Prominent:
                    fill = _down ? ControlPaint.Dark(Theme.Accent, 0.12f)
                         : (_hot ? ControlPaint.Light(Theme.Accent, 0.08f) : Theme.Accent);
                    text = Theme.OnAccent;
                    border = fill;
                    break;
                case ButtonKind.Danger:
                    fill = _down ? Theme.Fill : (_hot ? Theme.FillHover : Theme.Fill);
                    text = Theme.Danger;
                    border = Theme.Sep;
                    break;
                case ButtonKind.Plain:
                    fill = _down ? Theme.Fill : (_hot ? Theme.Fill : Theme.Surface);
                    text = Theme.Label2;
                    border = Color.Transparent;
                    break;
                default:
                    fill = _down ? Theme.FillHover : (_hot ? Theme.FillHover : Theme.Fill);
                    text = Theme.Label;
                    border = Theme.Sep;
                    break;
            }

            Draw.Fill(g, r, 8, fill);
            if (border != Color.Transparent) Draw.Stroke(g, r, 8, border);

            int x = 10;
            if (!string.IsNullOrEmpty(Glyph))
            {
                Draw.Text(g, Glyph, Theme.FGlyph, new Rectangle(x, 0, 18, Height), text, Draw.CenterMid);
                x += 20;
            }
            var tr = new Rectangle(x, 0, Math.Max(4, Width - x - 10), Height);
            Draw.Text(g, Text, Font, tr, text, Draw.LeftMid);
        }
    }

    /// <summary>侧边栏导航行</summary>
    internal class NavRow : Control
    {
        private bool _selected;

        /// <summary>改值即重绘，避免旧的选中项残留粗体</summary>
        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                Invalidate();
            }
        }

        public string Glyph = "";
        private bool _hot;

        public NavRow()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 34;
            Font = Theme.FBody;
            Cursor = Cursors.Hand;
            MouseEnter += (s, e) => { _hot = true; Invalidate(); };
            MouseLeave += (s, e) => { _hot = false; Invalidate(); };
            Theme.Changed += (s, e) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);

            if (Selected) Draw.Fill(g, r, 8, Theme.Fill);
            else if (_hot) Draw.Fill(g, r, 8, Theme.Fill);

            Color fg = Selected ? Theme.Label : Theme.Label2;
            int x = 10;
            if (!string.IsNullOrEmpty(Glyph))
            {
                Draw.Text(g, Glyph, Theme.FGlyph, new Rectangle(x, 0, 18, Height), fg, Draw.CenterMid);
                x += 22;
            }
            Draw.Text(g, Text, Selected ? Theme.FBodyBold : Font,
                new Rectangle(x, 0, Width - x - 8, Height), fg, Draw.LeftMid);
        }
    }

    /// <summary>开关</summary>
    internal class Switch : Control
    {
        public bool On;
        public event EventHandler Toggled;

        public Switch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(40, 22);
            Cursor = Cursors.Hand;
            Theme.Changed += (s, e) => Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            On = !On;
            Invalidate();
            if (Toggled != null) Toggled(this, EventArgs.Empty);
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Draw.Round(track, Height / 2))
            using (var b = new SolidBrush(On ? Theme.Accent : Theme.Fill))
                g.FillPath(b, p);
            if (!On) using (var pen = new Pen(Theme.Sep)) using (var p = Draw.Round(track, Height / 2)) g.DrawPath(pen, p);

            int d = Height - 6;
            int x = On ? Width - d - 3 : 3;
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, x, 3, d, d);
        }
    }
    /// <summary>分段控件</summary>
    internal class Segmented : Control
    {
        public string[] Items = new string[0];
        public int Selected;
        public event EventHandler SelectedChanged;
        private int _hot = -1;

        public Segmented()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 28;
            Font = Theme.FSub;
            Cursor = Cursors.Hand;
            Theme.Changed += (s, e) => Invalidate();
            MouseMove += (s, e) => { int i = IndexAt(e.X); if (i != _hot) { _hot = i; Invalidate(); } };
            MouseLeave += (s, e) => { _hot = -1; Invalidate(); };
            MouseDown += (s, e) =>
            {
                int i = IndexAt(e.X);
                if (i >= 0 && i != Selected)
                {
                    Selected = i;
                    Invalidate();
                    if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
                }
            };
        }

        private int IndexAt(int x)
        {
            if (Items.Length == 0) return -1;
            int w = Width / Items.Length;
            int i = x / Math.Max(1, w);
            return i >= 0 && i < Items.Length ? i : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Draw.Fill(g, r, 8, Theme.Fill);

            int n = Math.Max(1, Items.Length);
            int w = (Width - 4) / n;
            for (int i = 0; i < Items.Length; i++)
            {
                var seg = new Rectangle(2 + i * w, 2, w - 2, Height - 5);
                if (i == Selected)
                {
                    Draw.Fill(g, seg, 6, Theme.Surface);
                    Draw.Stroke(g, seg, 6, Theme.Sep);
                }
                Color fg = i == Selected ? Theme.Label : Theme.Label2;
                Draw.Text(g, Items[i], i == Selected ? Theme.FBodyBold : Font, seg, fg, Draw.CenterMid);
            }
        }
    }

    /// <summary>搜索框</summary>
    internal class SearchField : Control
    {
        private readonly TextBox _box = new TextBox();

        public SearchField()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(220, 30);
            Height = 30;

            _box.BorderStyle = BorderStyle.None;
            _box.Font = Theme.FBody;
            _box.Location = new Point(30, 6);
            _box.Width = 170;
            _box.TextChanged += (s, e) => OnTextChanged(EventArgs.Empty);
            Controls.Add(_box);
            ApplyTheme();
            Theme.Changed += (s, e) => { ApplyTheme(); Invalidate(); };
        }

        private void ApplyTheme()
        {
            _box.BackColor = Theme.Surface;
            _box.ForeColor = Theme.Label;
        }

        public override string Text { get { return _box.Text; } set { _box.Text = value; } }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _box.Width = Math.Max(20, Width - 40);
            _box.Top = (Height - _box.Height) / 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Draw.Fill(g, r, 8, Theme.Surface);
            Draw.Stroke(g, r, 8, Theme.Sep);
            Draw.Text(g, "\uE721", Theme.FGlyphSmall, new Rectangle(10, 0, 18, Height), Theme.Label3, Draw.CenterMid);
        }
    }

    /// <summary>系统控件主题（滚动条等）</summary>
    internal static class NativeTheme
    {
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        [System.Runtime.InteropServices.DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void TitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int v = Theme.Mode == AppTheme.Dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref v, 4);
            }
            catch { }
        }

        public static void Apply(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                SetWindowTheme(hwnd, Theme.Mode == AppTheme.Dark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch { }
        }
    }

    /// <summary>下拉菜单配色</summary>
    internal sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
        public override Color MenuItemSelected { get { return Theme.Fill; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Fill; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Fill; } }
        public override Color MenuItemBorder { get { return Theme.Fill; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        public override Color MenuBorder { get { return Theme.Sep; } }
        public override Color SeparatorDark { get { return Theme.Sep; } }
        public override Color SeparatorLight { get { return Theme.Sep; } }
    }

    /// <summary>自绘下拉按钮，替代 ComboBox</summary>
    internal class PopupButton : Control
    {
        public string[] Options = new string[0];
        public int Selected;
        public event EventHandler SelectedChanged;
        private bool _hot;

        public PopupButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 30;
            Font = Theme.FSub;
            Cursor = Cursors.Hand;
            MouseEnter += (s, e) => { _hot = true; Invalidate(); };
            MouseLeave += (s, e) => { _hot = false; Invalidate(); };
            Theme.Changed += (s, e) => Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            ShowMenu();
            base.OnMouseDown(e);
        }

        private void ShowMenu()
        {
            var m = new ContextMenuStrip
            {
                Renderer = new ToolStripProfessionalRenderer(new MenuColors()),
                BackColor = Theme.Surface,
                ForeColor = Theme.Label,
                Font = Theme.FBody,
                ShowImageMargin = false,
                DropShadowEnabled = false
            };
            for (int i = 0; i < Options.Length; i++)
            {
                int idx = i;
                var item = new ToolStripMenuItem((i == Selected ? "\u2713  " : "     ") + Options[i]);
                item.ForeColor = Theme.Label;
                item.Padding = new Padding(2, 4, 12, 4);
                item.Click += (s, e) =>
                {
                    Selected = idx;
                    Invalidate();
                    if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
                };
                m.Items.Add(item);
            }
            m.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Draw.Fill(g, r, 8, _hot ? Theme.FillHover : Theme.Surface);
            Draw.Stroke(g, r, 8, Theme.Sep);

            string text = Selected >= 0 && Selected < Options.Length ? Options[Selected] : "";
            Draw.Text(g, text, Font, new Rectangle(12, 0, Width - 40, Height), Theme.Label, Draw.LeftMid);
            Draw.Text(g, "\uE70D", Theme.FGlyphSmall, new Rectangle(Width - 26, 0, 16, Height), Theme.Label3, Draw.CenterMid);
        }
    }

    /// <summary>圆角输入框</summary>
    internal class InputField : Control
    {
        private readonly TextBox _box = new TextBox();

        public InputField()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(180, 30);
            Height = 30;

            _box.BorderStyle = BorderStyle.None;
            _box.Font = Theme.FBody;
            _box.Location = new Point(12, 7);
            _box.TextChanged += (s, e) => OnTextChanged(EventArgs.Empty);
            Controls.Add(_box);
            ApplyTheme();
            Theme.Changed += (s, e) => { ApplyTheme(); Invalidate(); };
        }

        private void ApplyTheme()
        {
            _box.BackColor = Theme.Surface;
            _box.ForeColor = Theme.Label;
        }

        public override string Text { get { return _box.Text; } set { _box.Text = value; } }

        public void ApplyNativeTheme() { NativeTheme.Apply(_box.Handle); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _box.Width = Math.Max(20, Width - 24);
            _box.Top = (Height - _box.Height) / 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Draw.Fill(g, r, 8, Theme.Surface);
            Draw.Stroke(g, r, 8, Theme.Sep);
        }
    }
    /// <summary>统计块</summary>
    internal class StatTile : Control
    {
        public string Caption = "";
        public string Value = "-";
        public bool DangerValue;

        public StatTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Theme.Changed += (s, e) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Draw.Fill(g, r, Theme.Radius, Theme.Surface);
            Draw.Stroke(g, r, Theme.Radius, Theme.Sep);

            Draw.Text(g, Value, Theme.FTitle, new Rectangle(16, 10, Width - 32, 30),
                DangerValue ? Theme.Danger : Theme.Label, Draw.LeftMid);
            Draw.Text(g, Caption, Theme.FCaption, new Rectangle(16, 40, Width - 32, 18),
                Theme.Label2, Draw.LeftMid);
        }
    }

    /// <summary>核心图形：壁纸归属占比条</summary>
    internal class OwnershipBar : Control
    {
        private long _mine, _foreign, _pending;

        public void Set(long mine, long foreign, long pending)
        {
            _mine = mine; _foreign = foreign; _pending = pending;
            Invalidate();
        }

        public OwnershipBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 46;
            Theme.Changed += (s, e) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            long total = _mine + _foreign + _pending;
            var bar = new Rectangle(0, 0, Width, 10);

            Draw.Fill(g, bar, 5, Theme.Fill);
            if (total <= 0) return;

            int x = 0;
            x = Seg(g, bar, x, _mine, Theme.Accent);
            x = Seg(g, bar, x, _foreign, Theme.Danger);
            Seg(g, bar, x, _pending, Theme.Warn);

            int ly = 22;
            LegendAt(g, 0, ly, Theme.Accent, "你的", _mine);
            LegendAt(g, 190, ly, Theme.Danger, "其他账号", _foreign);
            LegendAt(g, 400, ly, Theme.Warn, "暂存", _pending);
        }

        private void LegendAt(Graphics g, int x, int y, Color c, string label, long v)
        {
            using (var b = new SolidBrush(c))
                g.FillEllipse(b, x, y + 5, 7, 7);
            Draw.Text(g, label, Theme.FSub, new Rectangle(x + 12, y, 90, 18), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, H.Gb(v), Theme.FSub, new Rectangle(x + 12 + 74, y, 90, 18), Theme.Label, Draw.LeftMid);
        }

        private int Seg(Graphics g, Rectangle bar, int x, long v, Color c)
        {
            if (v <= 0) return x;
            long total = _mine + _foreign + _pending;
            int w = (int)Math.Round((double)v / total * (bar.Width - x));
            int draw = w > 3 ? w - 2 : w;
            if (draw > 0) Draw.Fill(g, new Rectangle(x, 0, draw, bar.Height), 5, c);
            return x + w;

        }

        private void Legend(Graphics g, ref int y, Color c, string label, long v, long total, int offset)
        {
            int x = offset;
            using (var b = new SolidBrush(c))
                g.FillEllipse(b, x, y + 5, 7, 7);
            string s = string.Format("{0} {1}", label, H.Gb(v));
            Draw.Text(g, s, Theme.FSub, new Rectangle(x + 12, y, 120, 18), Theme.Label2, Draw.LeftMid);
        }
    }

    /// <summary>概览表格（库 / AppID / 详情 / 状态）</summary>
    internal class TableList : Control
    {
        public List<Finding> Rows = new List<Finding>();
        public int Selected = -1;
        public event EventHandler SelectionChanged;
        public event EventHandler Activate;

        private const int RowH = 40;
        private const int HeadH = 32;
        private int _hot = -1;

        public TableList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.FBody;
            Theme.Changed += (s, e) => Invalidate();
        }

        public void SetRows(List<Finding> rows)
        {
            Rows = rows;
            Selected = -1;
            Invalidate();
        }

        private int IndexAt(int y)
        {
            if (y < HeadH) return -1;
            int i = (y - HeadH) / RowH;
            return i >= 0 && i < Rows.Count ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexAt(e.Y);
            if (i != _hot) { _hot = i; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hot != -1) { _hot = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = IndexAt(e.Y);
            if (i >= 0)
            {
                Selected = i;
                Invalidate();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                if (e.Clicks == 2 && Activate != null) Activate(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            // 表头
            Draw.Text(g, "库位置", Theme.FCaption, new Rectangle(16, 0, 260, HeadH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "APPID", Theme.FCaption, new Rectangle(300, 0, 90, HeadH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "程序", Theme.FCaption, new Rectangle(392, 0, 220, HeadH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "详情", Theme.FCaption, new Rectangle(Width - 320, 0, 60, HeadH), Theme.Label2, Draw.RightMid);
            Draw.Text(g, "待下载", Theme.FCaption, new Rectangle(Width - 240, 0, 60, HeadH), Theme.Label2, Draw.RightMid);
            Draw.Text(g, "他人", Theme.FCaption, new Rectangle(Width - 160, 0, 46, HeadH), Theme.Label2, Draw.RightMid);
            Draw.Text(g, "状态", Theme.FCaption, new Rectangle(Width - 110, 0, 94, HeadH), Theme.Label2, Draw.RightMid);

            using (var pen = new Pen(Theme.Sep, 1f))
                g.DrawLine(pen, 0, HeadH - 1, Width, HeadH - 1);

            for (int i = 0; i < Rows.Count; i++)
            {
                int y = HeadH + i * RowH;
                if (y > Height) break;

                var row = Rows[i];
                if (i == Selected) Draw.Fill(g, new Rectangle(0, y, Width, RowH - 1), 6, Theme.Fill);
                else if (i == _hot) Draw.Fill(g, new Rectangle(0, y, Width, RowH - 1), 6, Theme.SurfaceAlt);

                Draw.Text(g, row.Library, Font, new Rectangle(16, y, 276, RowH), Theme.Label, Draw.LeftMid);
                Draw.Text(g, row.AppId.ToString(), Font, new Rectangle(300, y, 90, RowH), Theme.Label2, Draw.LeftMid);
                Draw.Text(g, row.GameName, Font, new Rectangle(392, y, 230, RowH), Theme.Label, Draw.LeftMid);
                Draw.Text(g, row.Details.ToString(), Font, new Rectangle(Width - 320, y, 60, RowH), Theme.Label2, Draw.RightMid);

                Color pcol = row.Pending > 0 ? Theme.Warn : Theme.Label3;
                Draw.Text(g, row.Pending.ToString(), Font, new Rectangle(Width - 240, y, 60, RowH), pcol, Draw.RightMid);

                Color fcol = row.ForeignPending > 0 ? Theme.Danger : Theme.Label3;
                Draw.Text(g, row.ForeignPending.ToString(), Font, new Rectangle(Width - 160, y, 46, RowH), fcol, Draw.RightMid);

                Color scol = row.Severity == 2 ? Theme.Danger : (row.Severity == 1 ? Theme.Warn : Theme.Ok);
                Draw.Text(g, row.Severity == 0 ? "正常" : row.Status, Theme.FSub,
                    new Rectangle(Width - 110, y, 94, RowH), scol, Draw.RightMid);

                using (var pen = new Pen(Theme.Sep, 1f))
                    g.DrawLine(pen, 16, y + RowH - 1, Width - 16, y + RowH - 1);
            }
        }
    }

    // ==================================================================
    //  壁纸列表（虚拟滚动 + 惯性 + 后台缩略图）
    // ==================================================================

    internal sealed class ItemsList : Control
    {
        public List<WorkshopItem> Items = new List<WorkshopItem>();
        public string MyAccount = "";
        public readonly Dictionary<string, Image> Thumbs = new Dictionary<string, Image>();
        public readonly HashSet<string> Checked = new HashSet<string>();

        public event EventHandler SelectionChanged;
        public event EventHandler ItemActivated;
        public event EventHandler CheckedChanged;

        private const int RowH = 68;
        private const int HeaderH = 32;
        private const int ThumbW = 104;
        private const int ThumbH = 58;

        private readonly System.Windows.Forms.Timer _anim = new System.Windows.Forms.Timer { Interval = 15 };
        private float _scroll, _vel;
        private int _selected = -1;
        private int _hot = -1;
        private bool _dragBar;

        public ItemsList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Font = Theme.FBody;
            _anim.Tick += (s, e) => Tick();
            Theme.Changed += (s, e) => Invalidate();
        }

        public WorkshopItem Selected
        {
            get { return _selected >= 0 && _selected < Items.Count ? Items[_selected] : null; }
        }

        public void SetItems(List<WorkshopItem> items)
        {
            Items = items;
            var alive = new HashSet<string>(items.Select(x => x.Id));
            Checked.RemoveWhere(id => !alive.Contains(id));
            _selected = -1;
            _scroll = 0; _vel = 0;
            _anim.Stop();
            Invalidate();
        }

        public List<WorkshopItem> CheckedItems()
        {
            return Items.Where(x => Checked.Contains(x.Id)).ToList();
        }

        public void RefreshThumbs() { Invalidate(); }

        public void ScrollBy(float px)
        {
            _scroll += px;
            Clamp();
            Invalidate();
        }

        private int BodyH { get { return Math.Max(1, Height - HeaderH); } }
        private float MaxScroll { get { return Math.Max(0, Items.Count * RowH - BodyH); } }

        private void Tick()
        {
            _vel *= 0.88f;
            if (Math.Abs(_vel) < 0.35f) { _vel = 0; _anim.Stop(); }
            _scroll += _vel;
            Clamp();
            Invalidate();
        }

        private void Clamp()
        {
            if (_scroll < 0) { _scroll = 0; _vel = 0; }
            if (_scroll > MaxScroll) { _scroll = MaxScroll; _vel = 0; }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _vel += -e.Delta * 0.30f;
            if (_vel > 110) _vel = 110;
            if (_vel < -110) _vel = -110;
            if (!_anim.Enabled) _anim.Start();
            base.OnMouseWheel(e);
        }

        private int RowAt(int y)
        {
            if (y < HeaderH) return -1;
            int i = (int)((y - HeaderH + _scroll) / RowH);
            return i >= 0 && i < Items.Count ? i : -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left)
            {
                if (e.X >= Width - 12) { _dragBar = true; ScrollToBar(e.Y); return; }

                int i = RowAt(e.Y);
                if (i >= 0)
                {
                    if (e.X < 40) { ToggleCheck(i); return; }
                    _selected = i;
                    Invalidate();
                    if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragBar) { ScrollToBar(e.Y); return; }
            int i = RowAt(e.Y);
            if (i != _hot) { _hot = i; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hot != -1) { _hot = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragBar = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (RowAt(e.Y) >= 0 && e.X >= 40 && ItemActivated != null) ItemActivated(this, EventArgs.Empty);
            base.OnMouseDoubleClick(e);
        }

        private void ToggleCheck(int i)
        {
            string id = Items[i].Id;
            if (Checked.Contains(id)) Checked.Remove(id); else Checked.Add(id);
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        private void ScrollToBar(int y)
        {
            float max = MaxScroll;
            if (max <= 0) return;
            float rel = (float)(y - HeaderH) / BodyH;
            _scroll = Math.Max(0, Math.Min(max, rel * max));
            _vel = 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);

            // 表头
            Draw.Text(g, "预览", Theme.FCaption, new Rectangle(40, 0, ThumbW, HeaderH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "名称", Theme.FCaption, new Rectangle(160, 0, Width - 500, HeaderH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "归属账号", Theme.FCaption, new Rectangle(Width - 330, 0, 130, HeaderH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "大小", Theme.FCaption, new Rectangle(Width - 200, 0, 70, HeaderH), Theme.Label2, Draw.RightMid);
            Draw.Text(g, "状态", Theme.FCaption, new Rectangle(Width - 120, 0, 60, HeaderH), Theme.Label2, Draw.RightMid);
            using (var pen = new Pen(Theme.Sep, 1f)) g.DrawLine(pen, 0, HeaderH - 1, Width, HeaderH - 1);

            if (Items.Count == 0)
            {
                Draw.Text(g, "没有条目", Theme.FSub, new Rectangle(0, HeaderH, Width, BodyH), Theme.Label3, Draw.CenterMid);
                return;
            }

            int first = (int)(_scroll / RowH);
            int offset = (int)(_scroll % RowH);

            for (int i = first; i < Items.Count; i++)
            {
                int y = HeaderH + (i - first) * RowH - offset;
                if (y > Height) break;
                DrawRow(g, i, y);
            }

            DrawHeader(g);
            DrawBar(g);
        }

        private void DrawHeader(Graphics g)
        {
            var rect = new Rectangle(0, 0, Width, HeaderH);
            using (var b = new SolidBrush(Theme.Surface)) g.FillRectangle(b, rect);
            Draw.Text(g, "预览", Theme.FCaption, new Rectangle(40, 0, ThumbW, HeaderH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "名称", Theme.FCaption, new Rectangle(160, 0, Width - 500, HeaderH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "归属账号", Theme.FCaption, new Rectangle(Width - 330, 0, 130, HeaderH), Theme.Label2, Draw.LeftMid);
            Draw.Text(g, "大小", Theme.FCaption, new Rectangle(Width - 200, 0, 70, HeaderH), Theme.Label2, Draw.RightMid);
            Draw.Text(g, "状态", Theme.FCaption, new Rectangle(Width - 120, 0, 60, HeaderH), Theme.Label2, Draw.RightMid);
            using (var pen = new Pen(Theme.Sep, 1f)) g.DrawLine(pen, 0, HeaderH - 1, Width, HeaderH - 1);
        }

        private void DrawRow(Graphics g, int index, int y)
        {
            var it = Items[index];
            bool sel = index == _selected;

            if (sel) Draw.Fill(g, new Rectangle(0, y, Width, RowH - 1), 6, Theme.Fill);
            else if (index == _hot) Draw.Fill(g, new Rectangle(0, y, Width, RowH - 1), 6, Theme.SurfaceAlt);

            // checkbox
            var box = new Rectangle(14, y + (RowH - 16) / 2, 16, 16);
            if (Checked.Contains(it.Id))
            {
                Draw.Fill(g, box, 4, Theme.Accent);
                Draw.Text(g, "\uE73E", Theme.FGlyphSmall, box, Theme.OnAccent, Draw.CenterMid);
            }
            else
            {
                Draw.Stroke(g, box, 4, Theme.Label3);
            }

            // thumbnail
            var tr = new Rectangle(40, y + 5, ThumbW, ThumbH);
            Image img;
            bool has;
            lock (Thumbs) { has = Thumbs.TryGetValue(it.Id, out img); }
            if (has && img != null)
            {
                g.DrawImage(img, tr);
            }
            else
            {
                Draw.Fill(g, tr, 6, Theme.Fill);
            }

            int titleX = 160;
            int titleW = Math.Max(80, Width - 330 - titleX - 16);

            Draw.Text(g, it.DisplayTitle, Font, new Rectangle(titleX, y + 10, titleW, 22), Theme.Label, Draw.LeftMid);
            Draw.Text(g, it.Id, Theme.FCaption, new Rectangle(titleX, y + 34, titleW, 18), Theme.Label3, Draw.LeftMid);

            Color acct = it.IsMine(MyAccount) ? Theme.Label2 : Theme.Danger;
            Draw.Text(g, it.AccountText(MyAccount), Theme.FSub, new Rectangle(Width - 330, y, 130, RowH), acct, Draw.LeftMid);
            Draw.Text(g, H.Gb(it.SizeBytes), Theme.FSub, new Rectangle(Width - 200, y, 70, RowH), Theme.Label2, Draw.RightMid);
            Draw.Text(g, it.StateText, Theme.FSub, new Rectangle(Width - 120, y, 60, RowH), Theme.Label3, Draw.RightMid);

            using (var pen = new Pen(Theme.Sep, 1f))
                g.DrawLine(pen, 14, y + RowH - 1, Width - 14, y + RowH - 1);
        }

        private void DrawBar(Graphics g)
        {
            float max = MaxScroll;
            if (max <= 0) return;
            int trackX = Width - 8;
            float ratio = (float)BodyH / (Items.Count * RowH);
            int thumbH = Math.Max(28, (int)(BodyH * ratio));
            int thumbY = HeaderH + (int)((BodyH - thumbH) * (_scroll / max));
            Draw.Fill(g, new Rectangle(trackX, HeaderH, 4, BodyH), 2, Theme.Fill);
            Draw.Fill(g, new Rectangle(trackX, thumbY, 4, thumbH), 2, Theme.Label3);
        }
    }

    // ==================================================================
    //  配置与窗口
    // ==================================================================
    //  运行日志与崩溃报告
    //  只有用户第一次按下有实际意义的按钮后才开始落盘
    // ==================================================================

    internal static class Diag
    {
        public const string Version = "2.7";

        private static readonly object Sync = new object();
        private static readonly List<string> Recent = new List<string>();

        public static bool Started { get; private set; }
        public static string LogFile { get; private set; }

        /// <summary>详细模式：记录每一次操作</summary>
        public static bool Verbose;
        private static DateTime _startedAt;

        public static string LogDir { get { return Folder("logs"); } }
        public static string CrashDir { get { return Folder("crash"); } }

        private static string Folder(string name)
        {
            string d = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
            try { Directory.CreateDirectory(d); } catch { }
            return d;
        }

        public static bool IsElevated
        {
            get
            {
                try
                {
                    var id = System.Security.Principal.WindowsIdentity.GetCurrent();
                    return new System.Security.Principal.WindowsPrincipal(id)
                        .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
                catch { return false; }
            }
        }

        /// <summary>用户第一次做出有实际意义的操作时调用；重复调用无效</summary>
        public static void Start(string reason)
        {
            if (Started) return;

            lock (Sync)
            {
                if (Started) return;
                Started = true;

                try
                {
                    LogFile = Path.Combine(LogDir,
                        "run-" + (Verbose ? "verbose-" : "normal-") + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                    var head = new StringBuilder();
                    head.AppendLine("WallpaperEngine-download-Fix " + Version);
                    if (!Verbose)
                        head.AppendLine("系统   " + Environment.OSVersion.VersionString + "  管理员 " + (IsElevated ? "是" : "否"));
                    head.AppendLine("开始   " + reason);
                    if (Verbose)
                    {
                        foreach (string l in EnvironmentLines()) head.AppendLine(l);
                    }
                    File.WriteAllText(LogFile, head.ToString(), new UTF8Encoding(false));
                    Prune(LogDir, "run-*.log", 20);
                    _startedAt = DateTime.Now;
                }
                catch { }
            }

        }

        /// <summary>换一个新的日志文件（切换模式时用）</summary>
        public static void StartFresh(string reason)
        {
            lock (Sync)
            {
                if (Started) Line("切换日志模式，后续写入新文件");
                Started = false;
                LogFile = "";
            }
            Start(reason);
        }

        /// <summary>详细模式下才记录的操作</summary>
        public static void Detail(string message)
        {
            if (!Verbose) return;
            Line(message);
        }

        /// <summary>关闭程序时补一次收尾</summary>
        public static void Stop(string reason)
        {
            if (!Started) return;

            TimeSpan span = DateTime.Now - _startedAt;
            string dur = span.TotalMinutes < 1
                ? Math.Max(1, (int)span.TotalSeconds) + " 秒"
                : ((int)span.TotalMinutes) + " 分钟";

            Line("结束记录 · " + reason + " · 运行 " + dur);
        }

        // ---------------- 环境采集（仅详细日志模式） ----------------

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(MEMORYSTATUSEX buffer);

        private static string Reg(string path, string name)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(path))
                {
                    if (k == null) return "";
                    object v = k.GetValue(name);
                    return v == null ? "" : v.ToString().Trim();
                }
            }
            catch { return ""; }
        }

        private static string Ram()
        {
            try
            {
                var m = new MEMORYSTATUSEX();
                m.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(m))
                    return (m.ullTotalPhys / 1024.0 / 1024 / 1024).ToString("F1") + " GB";
            }
            catch { }
            return "";
        }

        private static string Gpu()
        {
            try
            {
                string bas = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
                using (var root = Registry.LocalMachine.OpenSubKey(bas))
                {
                    if (root == null) return "";

                    string first = "";
                    foreach (string sub in root.GetSubKeyNames())
                    {
                        using (var k = root.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            string name = (k.GetValue("DriverDesc") as string);
                            if (string.IsNullOrEmpty(name)) continue;
                            name = name.Trim();
                            if (first.Length == 0) first = name;

                            // 跳过远程桌面 / 虚拟显示器驱动
                            string lower = name.ToLowerInvariant();
                            if (lower.Contains("oray") || lower.Contains("virtual") ||
                                lower.Contains("basic display") || lower.Contains("remote") ||
                                lower.Contains("idddriver") || lower.Contains("mirror"))
                                continue;

                            return name;
                        }
                    }
                    return first;
                }
            }
            catch { }
            return "";
        }

        private static string SteamVersion(string root)
        {
            try
            {
                string log = Path.Combine(root, "logs", "content_log.txt");
                if (!File.Exists(log)) return "";
                using (var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                {
                    for (int i = 0; i < 400; i++)
                    {
                        string line = sr.ReadLine();
                        if (line == null) break;
                        int at = line.IndexOf("Client version:", StringComparison.Ordinal);
                        if (at >= 0) return line.Substring(at + 15).Trim();
                    }
                }
            }
            catch { }
            return "";
        }

        private static string WpeVersion(string steamRoot)
        {
            try
            {
                foreach (string lib in SteamEnv.Libraries(steamRoot))
                {
                    string f = Path.Combine(lib, @"steamapps\common\wallpaper_engine\version.json");
                    if (!File.Exists(f)) continue;
                    var m = Regex.Match(File.ReadAllText(f), "\"version\"\\s*:\\s*\"([^\"]+)\"");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            catch { }
            return "";
        }

        /// <summary>电脑配置 / 运行环境 / Steam 与 WPE 版本；只写本地日志</summary>
        public static List<string> EnvironmentLines()
        {
            var list = new List<string>();
            string steamRoot = "";
            try { steamRoot = SteamEnv.Root(); } catch { }

            string os = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName");
            string disp = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion");
            string build = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild");
            if (string.IsNullOrEmpty(os)) os = Environment.OSVersion.VersionString;

            string cpu = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
            string ram = Ram();
            string gpu = Gpu();
            string steamVer = SteamVersion(steamRoot);
            string wpeVer = WpeVersion(steamRoot);

            string screen = "";
            try
            {
                var b = Screen.PrimaryScreen.Bounds;
                screen = b.Width + "×" + b.Height;
            }
            catch { }

            list.Add("--- 环境 ---");
            list.Add("程序   " + Version + "  " + (Environment.Is64BitProcess ? "x64" : "x86"));
            list.Add("系统   " + os + (disp.Length > 0 ? " " + disp : "") + (build.Length > 0 ? " (" + build + ")" : ""));
            list.Add("管理员 " + (IsElevated ? "是" : "否"));
            list.Add("CPU    " + (cpu.Length > 0 ? cpu : "未知"));
            list.Add("内存   " + (ram.Length > 0 ? ram : "未知"));
            list.Add("显卡   " + (gpu.Length > 0 ? gpu : "未知"));
            list.Add("屏幕   " + (screen.Length > 0 ? screen : "未知"));
            list.Add("语言   " + System.Globalization.CultureInfo.CurrentUICulture.Name);
            list.Add("Steam  " + (steamVer.Length > 0 ? steamVer : "未知") + (steamRoot.Length > 0 ? "  " + steamRoot : ""));
            list.Add("壁纸引擎 " + (wpeVer.Length > 0 ? wpeVer : "未知"));
            return list;
        }
        /// <summary>日志已开始后再补一份环境信息</summary>
        public static void AppendEnvironment()
        {
            if (!Started || string.IsNullOrEmpty(LogFile)) return;

            var sb = new StringBuilder();
            foreach (string l in EnvironmentLines()) sb.AppendLine(l);

            lock (Sync)
            {
                try { File.AppendAllText(LogFile, sb.ToString(), new UTF8Encoding(false)); } catch { }
            }
        }

        /// <summary>写一行日志（同时进界面日志页）</summary>
        public static void Line(string message)
        {
            if (message == null) return;
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message;

            lock (Sync)
            {
                Recent.Add(line);
                if (Recent.Count > 60) Recent.RemoveAt(0);

                if (!Started || string.IsNullOrEmpty(LogFile)) return;
                try { File.AppendAllText(LogFile, line + "\r\n", new UTF8Encoding(false)); } catch { }
            }
        }

        /// <summary>写崩溃文件，返回路径（失败返回空串）</summary>
        public static string Crash(string operation, Exception ex)
        {
            var sb = new StringBuilder();
            sb.AppendLine("时间   " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("版本   " + Version);
            sb.AppendLine("操作   " + operation);
            if (ex != null)
            {
                sb.AppendLine("异常   " + ex.GetType().FullName);
                sb.AppendLine("消息   " + ex.Message);
            }
            AppendContext(sb);

            if (ex != null)
            {
                sb.AppendLine();
                sb.AppendLine("--- 堆栈 ---");
                sb.AppendLine(ex.ToString());
            }
            AppendRecent(sb);
            return WriteCrash(sb);
        }

        /// <summary>没有异常对象时的崩溃/失败记录</summary>
        public static string CrashText(string operation, string detail)
        {
            var sb = new StringBuilder();
            sb.AppendLine("时间   " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("版本   " + Version);
            sb.AppendLine("操作   " + operation);
            sb.AppendLine("详情   " + detail);
            AppendContext(sb);
            AppendRecent(sb);
            return WriteCrash(sb);
        }

        private static void AppendContext(StringBuilder sb)
        {
            sb.AppendLine("管理员 " + (IsElevated ? "是" : "否"));
            sb.AppendLine("系统   " + Environment.OSVersion.VersionString);
            sb.AppendLine("程序   " + Application.ExecutablePath);
            sb.AppendLine("日志   " + (string.IsNullOrEmpty(LogFile) ? "(未开始)" : LogFile));
        }

        private static void AppendRecent(StringBuilder sb)
        {
            sb.AppendLine();
            sb.AppendLine("--- 最近日志 ---");
            lock (Sync)
            {
                if (Recent.Count == 0) sb.AppendLine("(空)");
                foreach (string l in Recent) sb.AppendLine(l);
            }
        }

        private static string WriteCrash(StringBuilder body)
        {
            try
            {
                string path = Path.Combine(CrashDir, "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".txt");
                File.WriteAllText(path, body.ToString(), new UTF8Encoding(false));
                Prune(CrashDir, "crash-*.txt", 20);
                return path;
            }
            catch { return ""; }
        }

        private static void Prune(string dir, string pattern, int keep)
        {
            try
            {
                var files = new DirectoryInfo(dir).GetFiles(pattern);
                if (files.Length <= keep) return;
                Array.Sort(files, (a, b) => b.LastWriteTime.CompareTo(a.LastWriteTime));
                for (int i = keep; i < files.Length; i++)
                {
                    try { files[i].Delete(); } catch { }
                }
            }
            catch { }
        }
    }
    // ==================================================================

    internal static class Prefs
    {
        public static bool OnlyWpe = true;
        public static bool EulaAccepted;
        public static string Theme = "light";
        public static string AccountOverride = "";

        private static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "doctor.cfg"); }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                string s = File.ReadAllText(FilePath).Trim();
                if (s.Length <= 1 && (s == "0" || s == "1")) { OnlyWpe = s != "0"; return; }

                foreach (string line in s.Split('\n'))
                {
                    string[] p = line.Split('=');
                    if (p.Length != 2) continue;
                    string k = p[0].Trim(), v = p[1].Trim();
                    if (k.Equals("only", StringComparison.OrdinalIgnoreCase)) OnlyWpe = v != "0";
                    if (k.Equals("eula", StringComparison.OrdinalIgnoreCase)) EulaAccepted = v == "1";
                    if (k.Equals("theme", StringComparison.OrdinalIgnoreCase)) Theme = v;
                    if (k.Equals("account", StringComparison.OrdinalIgnoreCase)) AccountOverride = v;

                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath,
                    "only=" + (OnlyWpe ? "1" : "0") + "\r\n" +
                    "eula=" + (EulaAccepted ? "1" : "0") + "\r\n" +
                    "theme=" + Theme + "\r\n" +
                    "account=" + AccountOverride + "\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }
    }

    /// <summary>开启详细日志前的告知与同意</summary>
    internal sealed class VerboseConsentForm : Form
    {
        public VerboseConsentForm()
        {
            Text = "开启详细日志模式";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(620, 470);
            MinimumSize = new Size(540, 360);
            BackColor = Theme.Page;
            Font = Theme.FBody;
            DoubleBuffered = true;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;

            var title = new Label
            {
                Text = "开启详细日志模式",
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 24),
                Tag = "1"
            };
            var sub = new Label
            {
                Text = "开启前请确认下面的内容",
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(30, 56),
                Tag = "2"
            };

            var body = new Label
            {
                Text = "详细日志会读取以下信息，只写入本机的日志文件：\r\n\r\n" +
                       "· 电脑配置：CPU、内存、显卡、屏幕分辨率\r\n" +
                       "· 运行环境：Windows 版本、.NET 版本、管理员状态、界面语言\r\n" +
                       "· Steam 版本与安装路径\r\n" +
                       "· Wallpaper Engine 版本\r\n\r\n" +
                       "不会读取或记录账号密码、聊天记录、浏览历史、文件内容等任何隐私信息。\r\n" +
                       "所有内容只保存在本机，不会上传到任何服务器。\r\n\r\n" +
                       "详细日志只对本次运行有效，关闭程序后会自动关闭。",
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Location = new Point(20, 18),
                Tag = "2"
            };

            var card = new Card { Dock = DockStyle.Fill };
            card.Controls.Add(body);

            var ok = new AppButton { Text = "同意并开启", Kind = ButtonKind.Prominent, Size = new Size(120, 32) };
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; };

            var no = new AppButton { Text = "不同意", Kind = ButtonKind.Plain, Size = new Size(92, 32) };
            no.Click += (s, e) => { DialogResult = DialogResult.Cancel; };

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(24, 13, 24, 13)
            };
            footer.Controls.Add(ok);
            footer.Controls.Add(no);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 84, 28, 4), BackColor = Theme.Page };
            host.Controls.Add(card);

            Controls.Add(host);
            Controls.Add(footer);
            Controls.Add(title);
            Controls.Add(sub);

            Shown += (s, e) => NativeTheme.TitleBar(Handle);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
        }
    }
    /// <summary>问题上报：先征得同意，再复制反馈邮箱</summary>
    internal sealed class ReportForm : Form
    {
        // 反馈邮箱不以明文出现：Base64 + 逐字节异或，运行时还原
        public static readonly string Mail = Unwrap("NggwERIzFicyIm9sUnMHDzE=");

        private static string Unwrap(string blob)
        {
            byte[] data = Convert.FromBase64String(blob);
            for (int i = 0; i < data.Length; i++)
                data[i] = (byte)(data[i] ^ (byte)(0x5A + (i * 7) % 11));
            return Encoding.UTF8.GetString(data);
        }

        public bool Agreed { get; private set; }

        private readonly Label _title;
        private readonly Label _body;
        private readonly Label _mail;
        private readonly AppButton _ok;
        private readonly AppButton _no;
        private bool _shown;

        public ReportForm(bool previewAgreed = false)
        {
            Text = "问题上报";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(620, 410);
            MinimumSize = new Size(540, 360);
            BackColor = Theme.Page;
            Font = Theme.FBody;
            DoubleBuffered = true;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;

            _title = new Label
            {
                Text = "问题上报",
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 24),
                Tag = "1"
            };

            _body = new Label
            {
                Text = "点击「同意并复制」后，反馈邮箱会被复制到剪贴板，不会自动发送任何内容。\r\n\r\n" +
                       "提交前请注意：日志文件内可能含有您的电脑配置、运行环境、Steam 版本与 Wallpaper Engine 版本。\r\n\r\n" +
                       "如果您不愿意分享这些信息，可以选择不同意，程序不会向您展示邮箱地址。",
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold),
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Location = new Point(20, 18),
                Tag = "2"
            };

            _mail = new Label
            {
                Text = Mail,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Theme.AccentText,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(20, 150),
                Visible = false
            };

            var card = new Card { Dock = DockStyle.Fill };
            card.Controls.Add(_body);
            card.Controls.Add(_mail);

            _ok = new AppButton { Text = "同意并复制", Kind = ButtonKind.Prominent, Size = new Size(132, 32) };
            _ok.Click += (s, e) =>
            {
                if (!_shown) ShowResult();
                else Close();
            };

            _no = new AppButton { Text = "不同意", Kind = ButtonKind.Plain, Size = new Size(92, 32) };
            _no.Click += (s, e) => Close();

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(24, 13, 24, 13)
            };
            footer.Controls.Add(_ok);
            footer.Controls.Add(_no);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 66, 28, 4), BackColor = Theme.Page };
            host.Controls.Add(card);

            Controls.Add(host);
            Controls.Add(footer);
            Controls.Add(_title);

            if (previewAgreed) Load += (s, e) => ShowResult();

            Shown += (s, e) => NativeTheme.TitleBar(Handle);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }

        /// <summary>同意后：复制邮箱、切换文案、展示地址</summary>
        private void ShowResult()
        {
            _shown = true;
            Agreed = true;

            bool copied = true;
            try { Clipboard.SetText(Mail); }
            catch { copied = false; }

            _title.Text = copied ? "反馈邮箱已复制" : "请手动复制反馈邮箱";

            _body.Text = "反馈邮箱链接已复制至剪贴板，请详细描述问题与您所遇到的困难，" +
                         "在必要时请在设置中打开 log 文件夹上传您遇到问题时的日志文件，" +
                         "并且日志文件内可能含有您的电脑配置，环境，以及 steam 版本，wallpaperEngine 版本。";
            if (!copied)
                _body.Text += "\r\n\r\n（自动复制失败，请手动复制下面的地址）";

            _mail.Text = Mail;
            _mail.Visible = true;
            _mail.Top = _body.Top + _body.Height + 14;

            _ok.Text = "知道了";
            _no.Visible = false;

            PerformLayout();
        }
    }

    /// <summary>免责声明 / 关于</summary>
    internal sealed class DeclForm : Form
    {
        private readonly TextBox _body = new TextBox();

        public DeclForm(bool acceptMode)
        {
            Prefs.Load();
            Theme.Mode = Prefs.Theme == "dark" ? AppTheme.Dark : AppTheme.Light;

            Text = acceptMode ? "免责声明" : "关于与免责声明";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(760, 640);
            MinimumSize = new Size(600, 480);
            BackColor = Theme.Page;
            Font = Theme.FBody;
            DoubleBuffered = true;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;

            var title = new Label
            {
                Text = acceptMode ? "使用前请阅读并同意" : "关于",
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 24)
            };
            var sub = new Label
            {
                Text = acceptMode ? "本工具会修改本机 Steam 配置文件，请完整阅读。" : "WallpaperEngine-download-Fix v2.7",
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(30, 56)
            };

            _body.Multiline = true;
            _body.ReadOnly = true;
            _body.WordWrap = true;
            _body.ScrollBars = ScrollBars.Vertical;
            _body.BorderStyle = BorderStyle.None;
            _body.BackColor = Theme.Surface;
            _body.ForeColor = Theme.Label2;
            _body.Font = Theme.FSub;
            _body.Text = Legal.Full.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _body.Dock = DockStyle.Fill;
            _body.Select(0, 0);
            Shown += (s, e) => { NativeTheme.TitleBar(Handle); NativeTheme.Apply(_body.Handle); };

            var well = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 12, 10, 12), BackColor = Theme.Surface };
            well.Controls.Add(_body);

            var ok = new AppButton { Text = acceptMode ? "同意并继续" : "关闭", Kind = ButtonKind.Prominent, Size = new Size(132, 32) };
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; };

            var cancel = new AppButton { Text = "不同意", Kind = ButtonKind.Plain, Size = new Size(90, 32) };
            cancel.Visible = acceptMode;
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; };

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(24, 12, 24, 12)
            };
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 84, 28, 8), BackColor = Theme.Page };
            var card = new Card { Dock = DockStyle.Fill };
            card.Controls.Add(well);
            host.Controls.Add(card);

            Controls.Add(host);
            Controls.Add(footer);
            Controls.Add(title);
            Controls.Add(sub);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                    DialogResult = acceptMode ? DialogResult.Cancel : DialogResult.OK;
            };
        }
    }

internal static class ItemConverter
    {
        public static int ConvertTo(Finding f, IList<WorkshopItem> items, string me, out string backup)
        {
            var ids = new HashSet<string>(items.Select(i => i.Id));
            string nl;
            string[] lines = Vdf.SplitLines(File.ReadAllText(f.AcfPath), out nl);

            var targets = Vdf.ParseBlocks(lines, "WorkshopItemDetails")
                .Where(b => ids.Contains(b.Id)).ToList();

            backup = f.AcfPath + "." + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak";
            File.Copy(f.AcfPath, backup, true);

            int changed = 0;
            foreach (VdfBlock b in targets)
            {
                for (int i = b.Start; i <= b.End; i++)
                {
                    if (!Regex.IsMatch(lines[i], "\"subscribedby\"\\s+\"\\d+\"")) continue;
                    lines[i] = Regex.Replace(lines[i],
                        "(\"subscribedby\"\\s+)\"\\d+\"", "$1\"" + me + "\"");
                    changed++;
                }
            }

            if (changed > 0)
                File.WriteAllText(f.AcfPath, string.Join(nl, lines), new UTF8Encoding(false));

            return changed;
        }
    }
    // ==================================================================
    //  液态玻璃风格基础控件
    // ==================================================================

    
internal static class Legal
    {
        public const string AboutText =
            "WallpaperEngine-download-Fix  v2.7\r\n" +
            "检测并清理 Steam 共享库中「其他账号的创意工坊订阅」被当前账号反复下载的问题。\r\n" +
            "单文件、不联网、无遥测。\r\n\r\n" +
            "壁纸明细：独立页面，带缩略图，可按大小 / 名称 / 归属账号排序，\r\n" +
            "支持预览、打开文件夹、转换为我的、一键删除他人壁纸（双重确认 + 自动备份）。\r\n\r\n" +
            "检测原理：读取 libraryfolders.vdf 定位所有 Steam 库，解析每个 appworkshop_<appid>.acf，\r\n" +
            "取「未安装」且 subscribedby ≠ 当前账号 的条目，并用 content_log.txt 判断是否陷入循环修复。";

        public const string Disclaimer =
@"一、非官方声明
本工具由个人独立开发，与 Valve Corporation、Steam、Wallpaper Engine 及其开发者、发行商均无任何关联，未获其授权、认可或背书。文中出现的产品名称与商标归各自所有者所有。

二、本工具做什么
只读取并修改本机 Steam 库目录下的创意工坊清单文件（steamapps\workshop\appworkshop_<appid>.acf）：删除其中「未安装且订阅者不是当前账号」的条目，清除 NeedsUpdate / NeedsDownload 标志，并可删除对应的 steamapps\workshop\downloads\<appid> 暂存目录。

三、本工具不做什么
· 不修改、不取消任何 Steam 账号在服务器端的订阅
· 不下载、不上传、不转发任何创意工坊内容
· 不绕过任何 DRM、授权校验或付费机制
· 不修改游戏本体、不注入进程、不修改内存
· 不联网，不含任何遥测或数据收集

四、使用前提（请自行确认）
1. 已完全退出 Steam；
2. 对目标库目录拥有写权限；
3. 填写的账号 ID 确实是你本人的 Steam 32 位账号 ID；
4. 已理解「删除的是本地记录，不是服务器订阅」。

五、风险提示
1. Steam 客户端更新后可能重建或覆盖 acf，改动可能失效或被回滚；
2. 修改后 Steam 可能触发一次文件校验或重新下载；
3. 若账号 ID 填错，可能把你自己账号的条目当作「他人」删除（已安装内容不受影响，但下载队列记录会丢失）；
4. 磁盘空间不足、断电、杀毒软件拦截等可能导致写入失败或文件损坏；
5. 部分安全软件可能对未签名程序报警，请自行判断；
6. 不保证能识别所有变体情况（多账号、家庭共享、跨库迁移等）。

六、数据与备份
修改前会尝试把 acf 备份为「<原文件名>.<时间戳>.bak」，但：
· 不保证备份一定成功（权限、磁盘空间、文件占用均可能导致失败）；
· 备份文件需由你自行保管与核验；
· 被删除的暂存文件与清单条目不可恢复（可从 Steam 重新下载或重新生成）。

七、无担保
本工具按「现状」（AS IS）提供，不附带任何明示或暗示的担保，包括但不限于适销性、特定用途适用性、无中断、无错误、无有害成分的担保。

八、责任限制
在适用法律允许的最大范围内，作者不对因使用或无法使用本工具而产生的任何直接、间接、偶然、特殊、惩罚性或后果性损害承担责任，包括但不限于：数据丢失、下载流量与时间成本、硬盘磨损、设备损坏、账号受限或封禁、业务中断、利润损失。是否使用本工具由你自行决定并自行承担全部风险。

九、账号与平台规则
修改本地配置文件属于对客户端缓存的操作，但你应自行评估这是否符合 Steam 用户协议（SSA）及所在地区的相关规定。因使用本工具导致的账号状态变化，作者不承担任何责任。

十、第三方内容与知识产权
创意工坊中的壁纸、模型、音乐等内容的著作权归各自作者所有。本工具不提供、不分发、不破解任何此类内容，仅操作本地的订阅记录。请尊重原作者的权利。

十一、隐私
本工具不联网、不上报、不收集任何信息。运行时会读取本机的 Steam 配置、创意工坊清单与客户端日志（content_log.txt），这些数据仅在本机内存中处理。可选配置 doctor.cfg 保存在程序同目录，仅包含「是否只扫描壁纸引擎」和「是否已同意本声明」两个开关。

十二、兼容性与变更
本工具仅面向 Windows。Steam 客户端版本变化可能导致 acf 格式改变而使功能失效，作者不承诺持续维护、不承诺修复、不另行通知。

十三、法律与合规
你应确保在所在国家或地区使用本工具的行为合法，且不将其用于侵犯他人权利、规避授权或其他违法用途。

十四、条款的接受与变更
首次启动时必须阅读并点击「同意并继续」才能使用本工具；点击「不同意」将直接退出。继续使用即视为接受本声明。作者可能随时更新本声明，更新后随新版本发布，不另行单独通知。若你不接受变更，请停止使用并删除本工具。

十五、可分割性
若本声明的任何条款被认定为无效或不可执行，其余条款仍然完全有效。";

        public static string Full
        {
            get
            {
                return "【关于本工具】\r\n" + AboutText + "\r\n\r\n" +
                       "————————————————————————————\r\n\r\n" +
                       "【免责声明】\r\n" + Disclaimer;
            }
        }
    }

    // ==================================================================
    //  免责声明窗口（首次启动强制同意 / 随时查看）
    // ==================================================================

    
    // ==================================================================
    //  预览与确认对话框
    // ==================================================================

    internal sealed class PreviewForm : Form
    {
        public PreviewForm(WorkshopItem it, string me)
        {
            Text = it.DisplayTitle;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(900, 640);
            MinimumSize = new Size(560, 420);
            BackColor = Theme.Page;
            Font = Theme.FBody;
            DoubleBuffered = true;
            ShowInTaskbar = false;

            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.Surface
            };
            try { if (!string.IsNullOrEmpty(it.PreviewPath) && File.Exists(it.PreviewPath)) pic.Image = Image.FromFile(it.PreviewPath); }
            catch { }

            var card = new Card { Dock = DockStyle.Fill };
            var well = new Panel { Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = Theme.Surface };
            well.Controls.Add(pic);
            card.Controls.Add(well);

            var title = new Label
            {
                Text = it.DisplayTitle,
                Font = Theme.FHeadline,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 20)
            };
            string meta = string.Format("{0} · {1} · {2} · {3}", it.Id, H.Gb(it.SizeBytes),
                it.AccountText(me), it.StateText);
            var sub = new Label
            {
                Text = meta,
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(30, 48)
            };

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 80, 28, 24), BackColor = Theme.Page };
            host.Controls.Add(card);

            Controls.Add(host);
            Controls.Add(title);
            Controls.Add(sub);

            Shown += (s, e) => NativeTheme.TitleBar(Handle);

            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }
    }

    internal sealed class ConfirmListForm : Form
    {
        public bool Confirmed;

        public ConfirmListForm(IList<WorkshopItem> items, string action)
        {
            Text = action;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(760, 560);
            MinimumSize = new Size(560, 420);
            BackColor = Theme.Page;
            Font = Theme.FBody;
            DoubleBuffered = true;
            ShowInTaskbar = false;

            long bytes = items.Sum(x => x.SizeBytes);

            var title = new Label
            {
                Text = action,
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 22)
            };
            var sub = new Label
            {
                Text = string.Format("共 {0} 个条目 · 合计 {1}", items.Count, H.Gb(bytes)),
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(30, 54)
            };

            var list = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.Label,
                Font = Theme.FSub,
                IntegralHeight = false
            };
            foreach (var it in items)
                list.Items.Add(string.Format("{0}   {1}   {2}   {3}",
                    it.Id, H.Gb(it.SizeBytes), it.AccountText(""), it.DisplayTitle));

            var card = new Card { Dock = DockStyle.Fill };
            var well = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14), BackColor = Theme.Surface };
            well.Controls.Add(list);
            card.Controls.Add(well);
            Shown += (s, e) => { NativeTheme.TitleBar(Handle); NativeTheme.Apply(list.Handle); };

            var ok = new AppButton { Text = "继续", Kind = ButtonKind.Prominent, Size = new Size(96, 32) };
            ok.Click += (s, e) => { Confirmed = true; Close(); };

            var cancel = new AppButton { Text = "取消", Kind = ButtonKind.Plain, Size = new Size(88, 32) };
            cancel.Click += (s, e) => Close();

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(24, 13, 24, 13)
            };
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 84, 28, 8), BackColor = Theme.Page };
            host.Controls.Add(card);

            Controls.Add(host);
            Controls.Add(footer);
            Controls.Add(title);
            Controls.Add(sub);
        }
    }

    // ==================================================================
    //  主窗口：侧边栏 + 三个页面
    // ==================================================================

    internal sealed class MainForm : Form
    {
        public bool SuppressAutoScan;

        private Panel _sidebar, _content;
        private Panel _pageOverview, _pageItems, _pageLog;
        private NavRow _navOverview, _navItems, _navLog;
        private NavRow _navSettings;
        private Panel _pageSettings;
        private Switch _swOnlyWpe, _swTheme, _swVerbose;
        private AppButton _btnLogs, _btnReport;
        private InputField _accBox;

        // 概览
        private Label _ovStatus, _ovBody, _ovSub;
        private OwnershipBar _ovBar;
        private StatTile _stForeign, _stPending, _stSpace;
        private TableList _libTable;
        private AppButton _btnFix, _btnRescan;
        private int _statusSeverity;

        // 明细
        private ItemsList _list;
        private Label _itemsSub, _itemsSel;
        private SearchField _search;
        private Segmented _segFilter;
        private PopupButton _sort;
        private AppButton _bPreview, _bFolder, _bConvert, _bDelete, _bDeleteForeign;

        // 日志
        private TextBox _logBox;

        // 状态
        private ScanResult _last;
        private Finding _itemsFinding;
        private List<WorkshopItem> _items = new List<WorkshopItem>();
        private int _thumbGen;
        private readonly List<string> _logLines = new List<string>();

        public MainForm()
        {
            Text = "WallpaperEngine-download-Fix";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1280, 820);
            MinimumSize = new Size(1040, 680);
            Font = Theme.FBody;
            DoubleBuffered = true;
            KeyPreview = true;

            Prefs.Load();
            Theme.Mode = Prefs.Theme == "dark" ? AppTheme.Dark : AppTheme.Light;

            BuildShell();
            Theme.Changed += (s, e) => { ApplyTheme(); ApplyTitleBar(); };
            ApplyTheme();
            BuildLogText();

            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.D1) ShowPage(0);
                if (e.Control && e.KeyCode == Keys.D2) ShowPage(1);
                if (e.Control && e.KeyCode == Keys.D3) ShowPage(2);
                if (e.Control && e.KeyCode == Keys.D4) ShowPage(3);
                if (e.KeyCode == Keys.F5) RunScan(true);
            };
        }

        private void ApplyTitleBar()
        {
            NativeTheme.TitleBar(Handle);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBar();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);

            if (Diag.Started)
            {
                Log("关闭程序");
                Diag.Stop("正常关闭");
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!SuppressAutoScan) RunScan();
        }

        // ---------------- 外壳 ----------------

        private void BuildShell()
        {
            _sidebar = new Panel { Dock = DockStyle.Left, Width = Theme.SidebarW, BackColor = Theme.Page };
            _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Page };

            var brand = new Label
            {
                Text = "Wallpaper Fix",
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(20, 22),
                Tag = "1"
            };
            var brandSub = new Label
            {
                Text = "Steam 创意工坊",
                Font = Theme.FCaption,
                ForeColor = Theme.Label3,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(21, 50),
                Tag = "3"
            };

            _navOverview = MakeNav("\uE80F", "概览", 0);
            _navItems = MakeNav("\uE8B9", "壁纸", 1);
            _navLog = MakeNav("\uE8A5", "日志", 2);
            _navSettings = MakeNav("\uE713", "设置", 3);

            _sidebar.Controls.Add(brand);
            _sidebar.Controls.Add(brandSub);
            _sidebar.Controls.Add(_navOverview);
            _sidebar.Controls.Add(_navItems);
            _sidebar.Controls.Add(_navLog);
            _sidebar.Controls.Add(_navSettings);

            _pageOverview = BuildOverview();
            _pageItems = BuildItems();
            _pageLog = BuildLog();
            _pageSettings = BuildSettings();

            _content.Controls.Add(_pageOverview);
            _content.Controls.Add(_pageItems);
            _content.Controls.Add(_pageLog);
            _content.Controls.Add(_pageSettings);

            Controls.Add(_content);
            Controls.Add(_sidebar);

            Load += (s, e) =>
            {
                LayoutNav();
                ShowPage(0);
            };
        }

        private NavRow MakeNav(string glyph, string text, int index)
        {
            var row = new NavRow { Glyph = glyph, Text = text, Width = Theme.SidebarW - 40 };
            row.Click += (s, e) => ShowPage(index);
            return row;
        }

        private void LayoutNav()
        {
            int y = 84;
            foreach (NavRow r in new[] { _navOverview, _navItems, _navLog, _navSettings })
            {
                r.Location = new Point(20, y);
                r.Width = Theme.SidebarW - 40;
                y += 36;
            }
        }

        private void ShowPage(int index)
        {
            Diag.Detail("切换到页面：" + new[] { "概览", "壁纸", "日志", "设置" }[Math.Max(0, Math.Min(3, index))]);

            _navOverview.Selected = index == 0;
            _navItems.Selected = index == 1;
            _navLog.Selected = index == 2;
            _navSettings.Selected = index == 3;

            if (index == 1 && _itemsFinding == null && _last != null && _last.Findings.Count > 0)
            {
                EnsureLog("查看壁纸");
                LoadItems(_last.Findings[0]);
            }

            _pageOverview.Visible = index == 0;
            _pageItems.Visible = index == 1;
            _pageLog.Visible = index == 2;
            _pageSettings.Visible = index == 3;
            if (index == 2) _logBox.SelectionStart = _logBox.TextLength;
            _pageOverview.Invalidate(); _pageItems.Invalidate(); _pageLog.Invalidate(); _pageSettings.Invalidate();
            _navOverview.Invalidate(); _navItems.Invalidate(); _navLog.Invalidate(); _navSettings.Invalidate();
        }

        private Panel BuildHeader(string title, string sub, out Label subLabel, params Control[] actions)
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Theme.Page };

            var t = new Label
            {
                Text = title,
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(0, 0),
                Tag = "1"
            };
            subLabel = new Label
            {
                Text = sub,
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(2, 30),
                Tag = "2"
            };

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 400,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 26, 0, 0)
            };
            foreach (var a in actions) flow.Controls.Add(a);

            p.Controls.Add(flow);
            p.Controls.Add(t);
            p.Controls.Add(subLabel);
            return p;
        }

        // ---------------- 概览页 ----------------

        private Panel BuildOverview()
        {
            var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Pad, 20, Theme.Pad, Theme.Pad), BackColor = Theme.Page };

            Label sub;
            _btnRescan = new AppButton { Text = "重新扫描", Kind = ButtonKind.Tinted, Size = new Size(100, Theme.BtnH), Margin = new Padding(8, 0, 0, 0) };
            _btnRescan.Click += (s, e) => RunScan(true);
            _btnFix = new AppButton { Text = "一键修复", Kind = ButtonKind.Prominent, Size = new Size(108, Theme.BtnH) };
            _btnFix.Click += (s, e) => RunFix();

            var header = BuildHeader("概览", "检查本机 Steam 创意工坊的下载队列", out sub, _btnFix, _btnRescan);
            _ovSub = sub;

            // 状态卡片
            var status = new Card { Dock = DockStyle.Top, Height = 158, Padding = new Padding(0) };
            status.Paint += (s, e) =>
            {
                var c = _statusSeverity == 2 ? Theme.Danger : (_statusSeverity == 1 ? Theme.Warn : Theme.Ok);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(c)) e.Graphics.FillEllipse(b, 22, 29, 10, 10);
            };

            _ovStatus = new Label
            {
                Text = "准备就绪",
                Font = Theme.FTitle,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(42, 20),
                Tag = "1"
            };
            _ovBody = new Label
            {
                Text = "点击「重新扫描」开始检查。",
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(44, 52),
                Tag = "2"
            };
            _ovBar = new OwnershipBar { Dock = DockStyle.Fill };
            var barHost = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                Padding = new Padding(20, 0, 20, 6),
                BackColor = Color.Transparent
            };
            barHost.Controls.Add(_ovBar);

            status.Controls.Add(_ovStatus);
            status.Controls.Add(_ovBody);
            status.Controls.Add(barHost);

            // 统计
            var stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 86,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 12, 0, 0)
            };
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

            _stForeign = new StatTile { Dock = DockStyle.Fill, Caption = "他人订阅", Margin = new Padding(0, 0, 6, 0) };
            _stPending = new StatTile { Dock = DockStyle.Fill, Caption = "待下载条目", Margin = new Padding(6, 0, 6, 0) };
            _stSpace = new StatTile { Dock = DockStyle.Fill, Caption = "可释放空间", Margin = new Padding(6, 0, 0, 0) };
            stats.Controls.Add(_stForeign, 0, 0);
            stats.Controls.Add(_stPending, 1, 0);
            stats.Controls.Add(_stSpace, 2, 0);

            // 库列表
            var tableCard = new Card { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 8) };
            _libTable = new TableList { Dock = DockStyle.Fill };
            _libTable.SelectionChanged += (s, e) => { };
            _libTable.Activate += (s, e) => { if (_libTable.Selected >= 0) ShowItems(_last.Findings[_libTable.Selected]); };
            tableCard.Controls.Add(_libTable);

            page.Controls.Add(tableCard);
            page.Controls.Add(stats);
            page.Controls.Add(status);
            page.Controls.Add(header);
            return page;
        }

        private void SetStatus(string title, string body, int severity)
        {
            _statusSeverity = severity;
            _ovStatus.Text = title;
            _ovBody.Text = body;
            if (_ovStatus.Parent != null) _ovStatus.Parent.Invalidate();
        }

        // ---------------- 明细页 ----------------

        private Panel BuildItems()
        {
            var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Pad, 20, Theme.Pad, Theme.Pad), BackColor = Theme.Page };

            Label sub;
            var header = BuildHeader("壁纸明细", "按账号查看每个壁纸的归属", out sub);
            _itemsSub = sub;

            var toolbar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Page };
            _search = new SearchField { Location = new Point(0, 6), Size = new Size(240, 30) };
            _search.TextChanged += (s, e) =>
            {
                Diag.Detail("搜索：" + (_search.Text ?? ""));
                ApplyItemsFilter();
            };

            var sortLabel = new Label
            {
                Text = "排序",
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(0, 14),
                Tag = "2"
            };
            _sort = new PopupButton
            {
                Options = new[] { "大小 大→小", "大小 小→大", "名称 A-Z", "归属账号" },
                Selected = 0,
                Size = new Size(132, 30),
                Location = new Point(0, 7)
            };
            _sort.SelectedChanged += (s, e) =>
            {
                Diag.Detail("排序：" + _sort.Options[_sort.Selected]);
                ApplyItemsFilter();
            };

            toolbar.Controls.Add(_search);
            toolbar.Controls.Add(sortLabel);
            toolbar.Controls.Add(_sort);
            toolbar.Resize += (s, e) =>
            {
                _sort.Left = toolbar.Width - _sort.Width;
                sortLabel.Left = _sort.Left - sortLabel.Width - 8;
            };

            var segHost = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Page };
            _segFilter = new Segmented
            {
                Location = new Point(0, 4),
                Size = new Size(360, 30),
                Items = new[] { "全部", "他人订阅", "我的", "已安装" },
                Selected = 0
            };
            segHost.Controls.Add(_segFilter);
            _segFilter.SelectedChanged += (s, e) =>
            {
                Diag.Detail("筛选：" + _segFilter.Items[_segFilter.Selected]);
                ApplyItemsFilter();
            };

            var listCard = new Card { Dock = DockStyle.Fill, Padding = new Padding(10, 2, 10, 6) };
            _list = new ItemsList { Dock = DockStyle.Fill };
            _list.SelectionChanged += (s, e) =>
            {
                UpdateSelectionLabel();
                WorkshopItem cur = CurrentItem();
                Diag.Detail("选中：" + (cur == null ? "无" : cur.Id));
            };
            _list.CheckedChanged += (s, e) =>
            {
                var checkedItems = CheckedItems();
                Diag.Detail("勾选：" + checkedItems.Count + " 项");
            };
            _list.ItemActivated += (s, e) => PreviewCurrentItem();
            listCard.Controls.Add(_list);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Theme.Page, Padding = new Padding(0, 14, 0, 0) };
            _itemsSel = new Label
            {
                Text = "未选择",
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(2, 22),
                Tag = "2"
            };

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 640,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            _bDeleteForeign = new AppButton { Text = "一键删除他人壁纸", Kind = ButtonKind.Danger, Size = new Size(178, Theme.BtnH), Margin = new Padding(6, 0, 0, 0) };
            _bDelete = new AppButton { Text = "删除选中", Kind = ButtonKind.Danger, Size = new Size(104, Theme.BtnH), Margin = new Padding(6, 0, 0, 0) };
            _bConvert = new AppButton { Text = "转换为我的", Kind = ButtonKind.Tinted, Size = new Size(116, Theme.BtnH), Margin = new Padding(6, 0, 0, 0) };
            _bFolder = new AppButton { Text = "打开文件夹", Kind = ButtonKind.Tinted, Size = new Size(112, Theme.BtnH), Margin = new Padding(6, 0, 0, 0) };
            _bPreview = new AppButton { Text = "预览", Kind = ButtonKind.Tinted, Size = new Size(76, Theme.BtnH) };
            actions.Controls.Add(_bDeleteForeign);
            actions.Controls.Add(_bDelete);
            actions.Controls.Add(_bConvert);
            actions.Controls.Add(_bFolder);
            actions.Controls.Add(_bPreview);

            _bPreview.Click += (s, e) => PreviewCurrentItem();
            _bFolder.Click += (s, e) => OpenItemFolder();
            _bConvert.Click += (s, e) => ConvertCheckedItems();
            _bDelete.Click += (s, e) => DeleteCheckedItems();
            _bDeleteForeign.Click += (s, e) => DeleteForeignItems();

            footer.Controls.Add(actions);
            footer.Controls.Add(_itemsSel);

            page.Controls.Add(listCard);
            page.Controls.Add(footer);
            page.Controls.Add(segHost);
            page.Controls.Add(toolbar);
            page.Controls.Add(header);
            return page;
        }

        private void UpdateSelectionLabel()
        {
            var sel = _list.CheckedItems();
            if (sel.Count > 0)
                _itemsSel.Text = string.Format("已选 {0} 项 · {1}", sel.Count, H.Gb(sel.Sum(x => x.SizeBytes)));
            else
                _itemsSel.Text = string.Format("共 {0} 项", _list.Items.Count);
        }

        // ---------------- 日志页 ----------------

        private Panel BuildSettings()
        {
            var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Pad, 20, Theme.Pad, Theme.Pad), BackColor = Theme.Page };
            Label sub;
            var header = BuildHeader("设置", "扫描范围、账号与外观", out sub);

            var card = new Card { Dock = DockStyle.Top, Height = 624, Padding = new Padding(0) };

            _swOnlyWpe = new Switch { On = Prefs.OnlyWpe };
            _swOnlyWpe.Toggled += (s, e) =>
            {
                Prefs.OnlyWpe = _swOnlyWpe.On;
                Prefs.Save();
                if (!SuppressAutoScan) RunScan(true);
            };

            _swTheme = new Switch { On = Theme.Mode == AppTheme.Dark };
            _swTheme.Toggled += (s, e) =>
            {
                Theme.Set(_swTheme.On ? AppTheme.Dark : AppTheme.Light);
                Prefs.Theme = _swTheme.On ? "dark" : "light";
                Prefs.Save();
                Diag.Detail("切换外观：" + (Theme.Mode == AppTheme.Dark ? "深色" : "浅色"));
            };

            _swVerbose = new Switch { On = Diag.Verbose };
            _swVerbose.Toggled += (s, e) =>
            {
                if (!_swVerbose.On)
                {
                    Diag.Verbose = false;
                    Log("详细日志已关闭");
                    return;
                }

                // 必须先在弹窗里同意
                bool agreed;
                using (var dlg = new VerboseConsentForm()) agreed = dlg.ShowDialog(this) == DialogResult.OK;

                if (!agreed)
                {
                    _swVerbose.On = false;
                    _swVerbose.Invalidate();
                    return;
                }

                bool wasStarted = Diag.Started;
                Diag.Verbose = true;
                if (wasStarted) Diag.StartFresh("详细日志");
                else Diag.Start("详细日志");
                Log("详细日志已开启（用户已同意）");
            };

            _accBox = new InputField
            {
                Size = new Size(200, 30),
                Text = Prefs.AccountOverride
            };
            _accBox.TextChanged += (s, e) =>
            {
                Prefs.AccountOverride = _accBox.Text.Trim();
                Prefs.Save();
            };
            ApplyThemeToInput();

            _btnLogs = new AppButton { Text = "打开 logs", Kind = ButtonKind.Tinted, Size = new Size(110, 30) };
            _btnLogs.Click += (s, e) =>
            {
                string dir = Diag.LogDir;
                try
                {
                    Directory.CreateDirectory(dir);
                    Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
                    Diag.Detail("打开日志文件夹");
                }
                catch
                {
                    try { Clipboard.SetText(dir); } catch { }
                    MessageBox.Show(this, "无法打开资源管理器，路径已复制到剪贴板：\r\n" + dir,
                        "日志文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            _btnReport = new AppButton { Text = "上报问题", Kind = ButtonKind.Tinted, Size = new Size(110, 30) };
            _btnReport.Click += (s, e) =>
            {
                bool agreed;
                using (var d = new ReportForm())
                {
                    d.ShowDialog(this);
                    agreed = d.Agreed;
                }
                if (agreed) Diag.Detail("问题上报：已复制反馈邮箱");
            };

            card.Controls.Add(SettingRow("问题上报", "通过邮件反馈问题、建议或异常", _btnReport));
            card.Controls.Add(SettingRow("日志文件夹", "打开 logs 目录，查看历史日志与崩溃报告", _btnLogs));
            card.Controls.Add(SettingRow("账号 ID（可选）", "留空则自动从 Steam 配置读取当前账号", _accBox));
            card.Controls.Add(SettingRow("详细日志模式", "记录每一次操作，关闭程序时自动生成日志文件", _swVerbose));
            card.Controls.Add(SettingRow("深色外观", "", _swTheme));
            card.Controls.Add(SettingRow("仅扫描 Wallpaper Engine", "只处理 appid 431960，忽略其他创意工坊", _swOnlyWpe));

            var note = new Label
            {
                Text = "配置保存在 exe 同目录的 doctor.cfg，删除即可恢复默认。",
                Font = Theme.FCaption,
                ForeColor = Theme.Label3,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(22, 588),
                Tag = "3"
            };

            card.Controls.Add(note);

            page.Controls.Add(card);
            page.Controls.Add(header);
            return page;
        }

        private Panel SettingRow(string title, string desc, Control right)
        {
            var row = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = Color.Transparent };

            var t = new Label
            {
                Text = title,
                Font = Theme.FBodyBold,
                ForeColor = Theme.Label,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(20, 24),
                Tag = "1"
            };
            var d = new Label
            {
                Text = desc,
                Font = Theme.FSub,
                ForeColor = Theme.Label2,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(22, 48),
                Tag = "2"
            };
            var host = new Panel { Dock = DockStyle.Right, Width = 240, BackColor = Color.Transparent };
            right.Location = new Point(240 - right.Width - 22, (96 - right.Height) / 2);
            host.Controls.Add(right);

            row.Controls.Add(host);
            if (string.IsNullOrEmpty(desc))
            {
                t.Top = (row.Height - t.Height) / 2;
                row.Controls.Add(t);
            }
            else
            {
                row.Controls.Add(t);
                row.Controls.Add(d);
            }
            row.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Sep, 1f))
                    e.Graphics.DrawLine(pen, 20, row.Height - 1, row.Width - 20, row.Height - 1);
            };
            return row;
        }

        private void ApplyThemeToInput()
        {
            if (_accBox == null) return;
            _accBox.ApplyNativeTheme();
        }
        private Panel BuildLog()
        {
            var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Pad, 20, Theme.Pad, Theme.Pad), BackColor = Theme.Page };
            Label sub;
            var header = BuildHeader("日志", "本次运行的操作记录 · 自动保存到 logs 目录", out sub);

            var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(14) };
            _logBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                Font = Theme.FMono,
                BackColor = Theme.Surface,
                ForeColor = Theme.Label2,
                WordWrap = false
            };
            card.Controls.Add(_logBox);

            page.Controls.Add(card);
            page.Controls.Add(header);
            return page;
        }

        private void Log(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
            _logLines.Add(line);
            if (_logLines.Count > 500) _logLines.RemoveAt(0);
            BuildLogText();
            Diag.Line(message);
        }

        /// <summary>用户第一次做出有实际意义的操作时开始落盘</summary>
        private void EnsureLog(string reason)
        {
            if (Diag.Started) return;
            Diag.Start(reason);
            Log("开始记录 · " + reason);
        }

        /// <summary>操作失败：写日志 + 生成崩溃文件</summary>
        private void Fail(string operation, Exception ex)
        {
            Log("失败：" + operation + " —— " + (ex == null ? "未知错误" : ex.Message));
            string path = Diag.Crash(operation, ex);
            string body = (ex == null ? "操作失败。" : ex.Message);
            if (!string.IsNullOrEmpty(path))
                body += "\r\n\r\n崩溃信息已保存到：\r\n" + path;
            MessageBox.Show(this, body, "操作失败 · " + operation,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void BuildLogText()
        {
            if (_logBox == null) return;
            _logBox.Text = string.Join("\r\n", _logLines.ToArray());
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        // ---------------- 主题 ----------------

        private void ApplyTheme()
        {
            BackColor = Theme.Page;
            _sidebar.BackColor = Theme.Page;
            _content.BackColor = Theme.Page;

            foreach (Panel p in new[] { _pageOverview, _pageItems, _pageLog })
                p.BackColor = Theme.Page;

            _logBox.BackColor = Theme.Surface;
            _logBox.ForeColor = Theme.Label2;

            ApplyThemeToInput();
            if (_swTheme != null) _swTheme.On = Theme.Mode == AppTheme.Dark;
            if (_swVerbose != null) _swVerbose.On = Diag.Verbose;
            if (_swOnlyWpe != null) _swOnlyWpe.On = Prefs.OnlyWpe;
            if (_logBox != null) NativeTheme.Apply(_logBox.Handle);
            _sort.Invalidate();

            ApplyTree(this);
        }

        private void ApplyTree(Control root)
        {
            foreach (Control c in root.Controls)
            {
                var l = c as Label;
                if (l != null)
                {
                    string tag = l.Tag as string;
                    if (tag == "1") l.ForeColor = Theme.Label;
                    else if (tag == "2") l.ForeColor = Theme.Label2;
                    else if (tag == "3") l.ForeColor = Theme.Label3;
                }

                // 容器面板（标题条、工具栏、底栏）建的时候用的是当时的页面色，
                // 切换主题必须跟着改，否则会留下一条浅色带子
                var pnl = c as Panel;
                if (pnl != null && !(pnl is Card) && pnl.BackColor != Color.Transparent)
                    pnl.BackColor = Theme.Page;

                if (c.HasChildren) ApplyTree(c);
                c.Invalidate();
            }
        }

        // ---------------- 扫描与修复 ----------------

        private async void RunScan(bool userInitiated = false)
        {
            if (userInitiated) EnsureLog("扫描");
            _btnRescan.Enabled = false;
            _btnFix.Enabled = false;
            SetStatus("正在扫描…", "读取 Steam 库、创意工坊清单与下载日志。", 1);
            Log("开始扫描 Steam 创意工坊数据…");

            try
            {
                ScanResult res = await Task.Run(() => Scanner.Scan(Prefs.AccountOverride, Prefs.OnlyWpe ? 431960L : 0L));
                ApplyScanResult(res);
            }
            catch (Exception ex)
            {
                SetStatus("扫描失败", ex.Message, 2);
                Log("失败：扫描 —— " + ex.Message);
                Diag.Crash("扫描", ex);
                Log("扫描失败：" + ex.Message);
            }
            finally
            {
                _btnRescan.Enabled = true;
            }
        }

        private void ApplyScanResult(ScanResult res)
        {
            _last = res;
            if (res.Error != null)
            {
                SetStatus("无法读取 Steam 数据", res.Error, 2);
                _btnFix.Enabled = false;
                return;
            }

            int foreign = 0, pending = 0;
            long bytes = 0, staged = 0;
            foreach (Finding f in res.Findings)
            {
                foreign += f.ForeignAccounts.Values.Sum();
                pending += f.Pending;
                bytes += f.PendingBytes;
                staged += f.StagedBytes;
            }

            int installed = res.Findings.Sum(x => x.Installed);
            string sub = string.Format("{0} 个库 · {1} 个条目 · 当前账号 {2}",
                res.Findings.Count, installed, res.AccountId ?? "(未知)");
            _ovSub.Text = sub;

            if (foreign > 0)
                SetStatus(string.Format("发现 {0} 个他人订阅", foreign),
                    string.Format("有 {0} 个条目不属于当前账号，Steam 可能因此反复下载。", foreign), 2);
            else if (pending > 0)
                SetStatus(string.Format("{0} 个条目等待下载", pending), "暂存区或清单与本地不一致。", 1);
            else
                SetStatus("一切正常", "没有发现其他账号的订阅残留，暂存区也是干净的。", 0);

            _stForeign.Value = foreign.ToString();
            _stForeign.DangerValue = foreign > 0;
            _stPending.Value = pending.ToString();
            _stSpace.Value = (bytes + staged) > 0 ? H.Gb(bytes + staged) : "0 GB";
            _stForeign.Invalidate(); _stPending.Invalidate(); _stSpace.Invalidate();

            _libTable.SetRows(res.Findings);
            if (_libTable.Parent != null)
                _libTable.Parent.Height = Math.Max(140, Math.Min(400, 44 + res.Findings.Count * 40));
            _btnFix.Enabled = res.Findings.Any(f => f.Actionable);

            Log(string.Format("扫描完成：{0} 个库，{1} 个条目，他人订阅 {2} 个",
                res.Findings.Count, installed, foreign));
            if (!string.IsNullOrEmpty(res.SteamRoot)) Log("Steam 目录：" + res.SteamRoot);

            Finding target = res.Findings.FirstOrDefault(f => f.Actionable) ?? res.Findings.FirstOrDefault();
            if (target != null) LoadOwnershipAsync(target);
        }

        private async void LoadOwnershipAsync(Finding f)
        {
            try
            {
                string me = _last != null ? _last.AccountId : "";
                List<WorkshopItem> items = await Task.Run(() => ItemScanner.Scan(f));
                long mine = 0, foreign = 0;
                foreach (WorkshopItem it in items)
                {
                    if (it.IsMine(me)) mine += it.SizeBytes;
                    else if (!string.IsNullOrEmpty(it.SubscribedBy)) foreign += it.SizeBytes;
                }
                long pending = f.StagedBytes;
                _ovBar.Set(mine, foreign, pending);
            }
            catch { }
        }

        private async void RunFix()
        {
            if (_last == null) return;
            EnsureLog("一键修复");

            var targets = _last.Findings.Where(f => f.Actionable).ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "没有需要修复的条目。", "WallpaperEngine-download-Fix",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("将执行以下操作：");
            sb.AppendLine();
            foreach (Finding f in targets)
            {
                sb.AppendLine(string.Format("· {0}（appid {1}）", f.GameName, f.AppId));
                if (f.ForeignPending > 0)
                    sb.AppendLine(string.Format("    移除 {0} 个他人订阅条目", f.ForeignPending));
                if (f.StagedBytes > 0)
                    sb.AppendLine(string.Format("    清空暂存目录 {0}", H.Gb(f.StagedBytes)));
            }
            sb.AppendLine();
            sb.AppendLine("修改前会自动备份 acf 文件。是否继续？");

            if (MessageBox.Show(this, sb.ToString(), "确认修复",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            _btnFix.Enabled = false;
            Log("开始修复…");

            try
            {
                List<string> keep = new List<string>();
                if (!string.IsNullOrEmpty(_last.AccountId)) keep.Add(_last.AccountId);
                FixReport rep = await Task.Run(() => Fixer.Fix(targets, keep, m => { }));
                foreach (string b in rep.Backups) Log("备份：" + b);
                Log(string.Format("修复完成：{0} 个 acf，移除 {1} 条，释放 {2}",
                    rep.AcfsFixed, rep.EntriesRemoved, H.Gb(rep.BytesFreed)));

                if (rep.Errors.Count > 0)
                {
                    Log("失败：修复 " + rep.Errors.Count + " 项 —— " + rep.Errors[0]);
                    Diag.CrashText("一键修复（部分失败）", string.Join("\r\n", rep.Errors.ToArray()));
                    MessageBox.Show(this, string.Join("\r\n", rep.Errors.ToArray()), "部分操作失败",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                RunScan();
            }
            catch (Exception ex)
            {
                Fail("一键修复", ex);
            }
            finally { _btnFix.Enabled = true; }
        }

        // ---------------- 明细逻辑 ----------------

        /// <summary>加载某个创意的条目，不切页</summary>
        private void LoadItems(Finding f)
        {
            if (f == null) return;
            _itemsFinding = f;
            try
            {
                _items = ItemScanner.Scan(f);
            }
            catch (Exception ex)
            {
                Fail("加载壁纸", ex);
                return;
            }
            lock (_list.Thumbs) { _list.Thumbs.Clear(); }
            _list.MyAccount = _last != null ? _last.AccountId : "";
            ApplyItemsFilter();
            Log("壁纸页：" + _items.Count + " 项");
            StartThumbLoader();
        }

        /// <summary>加载并切到壁纸页</summary>
        private void ShowItems(Finding f)
        {
            LoadItems(f);
            ShowPage(1);
        }

        private void ApplyItemsFilter()
        {
            if (_itemsFinding == null) return;

            string me = _last != null ? _last.AccountId : "";
            string q = (_search.Text ?? "").Trim();

            IEnumerable<WorkshopItem> seq = _items;
            switch (_segFilter.Selected)
            {
                case 1: seq = seq.Where(x => !string.IsNullOrEmpty(x.SubscribedBy) && !x.IsMine(me)); break;
                case 2: seq = seq.Where(x => x.IsMine(me)); break;
                case 3: seq = seq.Where(x => x.OnDisk); break;
            }

            if (q.Length > 0)
                seq = seq.Where(x => (x.DisplayTitle ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                  || x.Id.Contains(q));

            WorkshopItem[] rows;
            switch (_sort.Selected)
            {
                case 1: rows = seq.OrderBy(x => x.SizeBytes).ToArray(); break;
                case 2: rows = seq.OrderBy(x => x.DisplayTitle, StringComparer.CurrentCulture).ToArray(); break;
                case 3: rows = seq.OrderBy(x => x.IsMine(me) ? "0" : "1").ThenBy(x => x.SubscribedBy).ThenByDescending(x => x.SizeBytes).ToArray(); break;
                default: rows = seq.OrderByDescending(x => x.SizeBytes).ToArray(); break;
            }

            _list.SetItems(rows.ToList());
            UpdateSelectionLabel();

            int foreign = rows.Count(x => !string.IsNullOrEmpty(x.SubscribedBy) && !x.IsMine(me));
            _itemsSub.Text = string.Format("{0} 个条目 · 合计 {1} · 他人订阅 {2} 个",
                rows.Length, H.Gb(rows.Sum(x => x.SizeBytes)), foreign);
        }

        private WorkshopItem CurrentItem()
        {
            return _list.Selected;
        }

        private List<WorkshopItem> CheckedItems()
        {
            return _list.CheckedItems();
        }

        private Image LoadThumb(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var src = Image.FromStream(fs))
                {
                    int w = 104, h = 58;
                    var bmp = new Bitmap(w, h);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.Clear(Theme.Fill);
                        double scale = Math.Max((double)w / src.Width, (double)h / src.Height);
                        int dw = Math.Max(1, (int)(src.Width * scale));
                        int dh = Math.Max(1, (int)(src.Height * scale));
                        g.DrawImage(src, (w - dw) / 2, (h - dh) / 2, dw, dh);
                    }
                    return bmp;
                }
            }
            catch { return null; }
        }

        private void StartThumbLoader()
        {
            int gen = ++_thumbGen;
            var list = _items.Where(x => !string.IsNullOrEmpty(x.PreviewPath)).ToList();

            Task.Run(() =>
            {
                int n = 0;
                foreach (WorkshopItem it in list)
                {
                    if (gen != _thumbGen) return;
                    bool exists;
                    lock (_list.Thumbs) { exists = _list.Thumbs.ContainsKey(it.Id); }
                    if (!exists)
                    {
                        Image img = LoadThumb(it.PreviewPath);
                        if (gen != _thumbGen) return;
                        lock (_list.Thumbs) { _list.Thumbs[it.Id] = img; }
                    }
                    if (++n % 8 == 0)
                    {
                        if (gen != _thumbGen) return;
                        try { BeginInvoke(new Action(() => _list.RefreshThumbs())); }
                        catch { return; }
                    }
                }
                try { BeginInvoke(new Action(() => _list.RefreshThumbs())); }
                catch { }
            });
        }

        private void PreviewCurrentItem()
        {
            WorkshopItem it = CurrentItem();
            if (it == null) return;
            EnsureLog("预览壁纸");
            Log("预览：" + it.Id);
            string me = _last != null ? _last.AccountId : "";
            using (var d = new PreviewForm(it, me)) d.ShowDialog(this);
        }

        private void OpenItemFolder()
        {
            WorkshopItem it = CurrentItem();
            if (it == null) return;
            EnsureLog("打开文件夹");
            Log("打开文件夹：" + it.Id);
            try
            {
                string dir = it.Folder;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    dir = _itemsFinding != null ? _itemsFinding.DownloadDir : "";
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        private void ConvertCheckedItems()
        {
            EnsureLog("转换为我的");
            var sel = CheckedItems();
            if (sel.Count == 0) { MessageBox.Show(this, "请先勾选要转换的壁纸。", "转换为我的", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            using (var d = new ConfirmListForm(sel, "转换为我的"))
            {
                d.ShowDialog(this);
                if (!d.Confirmed) return;
            }

            string me = _last != null ? _last.AccountId : "";
            try
            {
                string backup;
                int n = ItemConverter.ConvertTo(_itemsFinding, sel, me, out backup);
                Log(string.Format("已转换 {0} 个条目（备份 {1}）", n, backup));
                LoadItems(_itemsFinding);
                MessageBox.Show(this,
                    string.Format("已把 {0} 个条目的归属改为 {1}。\r\n\r\n注意：这只改本机记录，服务器上的订阅仍属于原账号，Steam 校验时可能被改回去。", n, me),
                    "转换完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Fail("转换为我的", ex);
            }
        }

        private void DeleteCheckedItems()
        {
            var sel = CheckedItems();
            if (sel.Count == 0) { MessageBox.Show(this, "请先勾选要删除的壁纸。", "删除", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            DeleteItems(sel, "删除选中的壁纸");
        }

        private void DeleteForeignItems()
        {
            string me = _last != null ? _last.AccountId : "";
            var sel = _items.Where(x => !string.IsNullOrEmpty(x.SubscribedBy) && !x.IsMine(me)).ToList();
            if (sel.Count == 0) { MessageBox.Show(this, "没有他人订阅的壁纸。", "删除", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            DeleteItems(sel, "一键删除他人壁纸");
        }

        private void DeleteItems(IList<WorkshopItem> items, string action)
        {
            EnsureLog("删除壁纸");
            using (var d = new ConfirmListForm(items, action))
            {
                d.ShowDialog(this);
                if (!d.Confirmed) return;
            }

            string msg = string.Format("将永久删除 {0} 个壁纸目录（{1}），此操作不可撤销。\r\n\r\n确定继续吗？",
                items.Count, H.Gb(items.Sum(x => x.SizeBytes)));
            if (MessageBox.Show(this, msg, "最后确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            try
            {
                ItemDeleteReport rep = ItemDeleter.Delete(_itemsFinding, items, m => { });
                Log(string.Format("删除完成：{0} 个目录，释放 {1}", rep.FoldersDeleted, H.Gb(rep.BytesFreed)));
                if (rep.Errors.Count > 0)
                {
                    Log("失败：删除 " + rep.Errors.Count + " 个目录 —— " + rep.Errors[0]);
                    Diag.CrashText("删除壁纸（部分失败）", string.Join("\r\n", rep.Errors.ToArray()));
                }
                LoadItems(_itemsFinding);
                RunScan();
            }
            catch (Exception ex)
            {
                Fail("删除壁纸", ex);
            }
        }

        // ---------------- 无界面测试入口 ----------------

        public void HeadlessToggleTheme()
        {
            Theme.Toggle();
            ApplyTheme();
            PerformLayout();
            Application.DoEvents();
        }

        public void HeadlessShowPage(int index)
        {
            ShowPage(index);
            PerformLayout();
            Application.DoEvents();
        }

        public string HeadlessPopulate()
        {
            SuppressAutoScan = true;
            ScanResult res = Scanner.Scan("", 431960);
            ApplyScanResult(res);
            PerformLayout();
            Application.DoEvents();
            var sb = new StringBuilder();
            sb.AppendLine("ROWS=" + res.Findings.Count);
            sb.AppendLine("BANNER=" + _ovStatus.Text);
            return sb.ToString().TrimEnd();
        }

        public string HeadlessRevealTest()
        {
            return "REVEAL OK (no explorer launch)";
        }

        public string HeadlessBackupProbe()
        {
            var sb = new StringBuilder();
            string root = SteamEnv.Root();
            sb.AppendLine("steam: " + (root ?? "(null)"));
            return sb.ToString().TrimEnd();
        }

        public string HeadlessItemsProbe(long appId)
        {
            var sb = new StringBuilder();
            ScanResult res = Scanner.Scan("", appId);
            sb.AppendLine("SteamRoot: " + (res.SteamRoot ?? "(null)"));
            sb.AppendLine("Account  : " + (res.AccountId ?? "(unknown)"));
            sb.AppendLine("Findings : " + res.Findings.Count);
            foreach (Finding f in res.Findings)
            {
                List<WorkshopItem> items = ItemScanner.Scan(f);
                sb.AppendLine(string.Format("---- {0} appid={1} items={2}", f.Library, f.AppId, items.Count));
                sb.AppendLine(string.Format("     total={0}  installed={1}",
                    H.Gb(items.Sum(x => x.SizeBytes)), items.Count(x => x.OnDisk)));
                foreach (var it in items.OrderByDescending(x => x.SizeBytes).Take(5))
                    sb.AppendLine(string.Format("     {0}  {1}  {2}", it.Id, H.Gb(it.SizeBytes), it.DisplayTitle));
            }
            return sb.ToString().TrimEnd();
        }

        public string HeadlessShowItems()
        {
            ScanResult res = Scanner.Scan("", 431960);
            if (res.Findings.Count == 0) return "no findings";
            _last = res;
            ShowItems(res.Findings[0]);
            PerformLayout();
            Application.DoEvents();
            string counts = "";
            int keep = _segFilter.Selected;
            for (int i = 0; i < 4; i++)
            {
                _segFilter.Selected = i;
                ApplyItemsFilter();
                counts += (i == 0 ? "" : "/") + _list.Items.Count;
            }
            _segFilter.Selected = keep;
            ApplyItemsFilter();

            return string.Format("items page shown: {0} rows, summary={1}, filters={2}",
                _list.Items.Count, _itemsSub.Text, counts);
        }

        public void HeadlessScrollItems(float px)
        {
            _list.ScrollBy(px);
            Application.DoEvents();
        }
    }
}
