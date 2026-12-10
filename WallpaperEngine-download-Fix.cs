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
        [STAThread]
        private static void Main(string[] args)
        {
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

            try
            {
                MessageBox.Show(ex.ToString(),
                    "WallpaperEngine-download-Fix 发生错误\n详细信息已写入 startup-error.txt",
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

        public List<string> SubscribedByIds()
        {
            var ids = new List<string>();
            if (string.IsNullOrEmpty(SubscribedBy)) return ids;
            foreach (string s in SubscribedBy.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = s.Trim();
                if (t.Length > 0) ids.Add(t);
            }
            return ids;
        }

        public bool IsOwnedByAny(HashSet<string> keep)
        {
            if (keep == null || keep.Count == 0) return false;
            foreach (string id in SubscribedByIds())
            {
                if (keep.Contains(id)) return true;
            }
            return false;
        }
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
        public bool AccountManual;
        public HashSet<string> KeepIds = new HashSet<string>();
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

            var idRe = new Regex("^\\s*\"(\\d+)\"\\s*$");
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
                            Match mb = Regex.Match(lines[k], "\"subscribedby\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
                            if (mb.Success) b.SubscribedBy = mb.Groups[1].Value.Trim();

                            Match mt = Regex.Match(lines[k], "\"BytesToDownload\"\\s+\"(\\d+)\"", RegexOptions.IgnoreCase);
                            if (mt.Success) long.TryParse(mt.Groups[1].Value, out b.BytesToDownload);

                            Match ms = Regex.Match(lines[k], "\"size\"\\s+\"(\\d+)\"", RegexOptions.IgnoreCase);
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

        public static List<string> ParseAccountIds(string raw)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return result;

            var seen = new HashSet<string>();
            foreach (string part in raw.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' },
                                              StringSplitOptions.RemoveEmptyEntries))
            {
                string s = part.Trim();
                long num;
                if (!long.TryParse(s, out num) || num <= 0) continue;

                // 兼容 17 位 SteamID64 输入，自动转换为 32 位 AccountID
                if (num > 76561197960265728L)
                    num -= 76561197960265728L;

                string norm = num.ToString();
                if (seen.Add(norm)) result.Add(norm);
            }
            return result;
        }

        // 返回当前登录账号的 32 位 AccountID（即 subscribedby 的格式）
        public static string CurrentAccountId(string root)
        {
            // 1) Steam 运行中时优先读注册表 ActiveUser（最准确）
            try
            {
                if (IsSteamRunning())
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"))
                    {
                        if (k != null)
                        {
                            object val = k.GetValue("ActiveUser");
                            if (val != null)
                            {
                                long active = Convert.ToInt64(val) & 0xFFFFFFFFL;
                                if (active > 0) return active.ToString();
                            }
                        }
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(root)) return null;

            // 2) 读 config\loginusers.vdf：MostRecent=1 > 最新 Timestamp > AutoLogin=1
            try
            {
                string lu = Path.Combine(root, @"config\loginusers.vdf");
                if (File.Exists(lu))
                {
                    string text = File.ReadAllText(lu, Encoding.UTF8);
                    string mostRecentId = null;
                    string autoLoginId = null;
                    string latestTsId = null;
                    long latestTs = long.MinValue;

                    foreach (Match m in Regex.Matches(text, "\"(\\d{17})\"\\s*\\{(.*?)\\n\\s*\\}",
                                                      RegexOptions.Singleline))
                    {
                        long id64;
                        if (!long.TryParse(m.Groups[1].Value, out id64) || id64 <= 76561197960265728L)
                            continue;

                        string accId = (id64 - 76561197960265728L).ToString();
                        string body = m.Groups[2].Value;

                        if (mostRecentId == null &&
                            Regex.IsMatch(body, "\"MostRecent\"\\s+\"1\"", RegexOptions.IgnoreCase))
                        {
                            mostRecentId = accId;
                        }
                        if (autoLoginId == null &&
                            Regex.IsMatch(body, "\"AutoLogin\"\\s+\"1\"", RegexOptions.IgnoreCase))
                        {
                            autoLoginId = accId;
                        }

                        Match tm = Regex.Match(body, "\"Timestamp\"\\s+\"(\\d+)\"", RegexOptions.IgnoreCase);
                        if (tm.Success)
                        {
                            long ts;
                            if (long.TryParse(tm.Groups[1].Value, out ts) && ts > latestTs)
                            {
                                latestTs = ts;
                                latestTsId = accId;
                            }
                        }
                    }

                    if (mostRecentId != null) return mostRecentId;
                    if (latestTsId != null) return latestTsId;
                    if (autoLoginId != null) return autoLoginId;
                }
            }
            catch { }

            // 3) 回退：最近修改过的纯数字 userdata 目录（排除 0）
            try
            {
                string ud = Path.Combine(root, "userdata");
                if (Directory.Exists(ud))
                {
                    DirectoryInfo d = new DirectoryInfo(ud).GetDirectories()
                        .Where(x => Regex.IsMatch(x.Name, "^[1-9]\\d*$"))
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
        public static ScanResult Scan(string manualAccountIds, long onlyAppId)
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

                string detected = SteamEnv.CurrentAccountId(res.SteamRoot);
                var keep = new HashSet<string>();

                if (!string.IsNullOrWhiteSpace(manualAccountIds))
                {
                    List<string> manual = SteamEnv.ParseAccountIds(manualAccountIds);
                    if (manual.Count == 0)
                    {
                        res.Error = "账号 ID 格式无效，请填写纯数字的 32 位 Steam 账号 ID（或 17 位 SteamID64）。";
                        return res;
                    }
                    foreach (string id in manual) keep.Add(id);
                    res.AccountId = string.Join(",", manual.ToArray());
                    res.AccountManual = !string.Equals(res.AccountId, detected, StringComparison.Ordinal);
                }
                else
                {
                    res.AccountId = detected;
                    res.AccountManual = false;
                    if (!string.IsNullOrEmpty(detected)) keep.Add(detected);
                }
                res.KeepIds = keep;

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

                if (!d.IsOwnedByAny(keep))
                {
                    f.ForeignPending++;
                    string key = string.IsNullOrEmpty(d.SubscribedBy) ? "(空)" : d.SubscribedBy;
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
                        .Where(d => !d.IsOwnedByAny(keep))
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
            var keep = new HashSet<string>(SteamEnv.ParseAccountIds(keepId));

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
            if (string.IsNullOrEmpty(me) || string.IsNullOrEmpty(SubscribedBy)) return false;
            var keep = new HashSet<string>(SteamEnv.ParseAccountIds(me));
            if (keep.Count == 0) return false;
            foreach (string s in SubscribedBy.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (keep.Contains(s.Trim())) return true;
            }
            return false;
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
    //  自绘虚拟列表：像素级滚动 + 惯性，只绘制可见行
    // ==================================================================

    internal sealed class ItemsList : Control
    {
        public List<WorkshopItem> Items = new List<WorkshopItem>();
        public string MyAccount = "";
        public readonly Dictionary<string, Image> Thumbs = new Dictionary<string, Image>();
        public readonly HashSet<string> Checked = new HashSet<string>();

        public event EventHandler SelectionChanged;
        public event EventHandler ItemActivated;

        private const int RowH = 76;
        private const int HeaderH = 34;
        private const int ThumbW = 120;
        private const int ThumbH = 68;

        private readonly System.Windows.Forms.Timer _anim =
            new System.Windows.Forms.Timer { Interval = 15 };
        private float _scroll;
        private float _vel;
        private int _selected = -1;
        private bool _dragBar;

        public ItemsList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Color.FromArgb(14, 22, 38);
            TabStop = true;
            _anim.Tick += (s, e) => Tick();
        }

        public WorkshopItem Selected
        {
            get { return _selected >= 0 && _selected < Items.Count ? Items[_selected] : null; }
        }

        public void SetItems(List<WorkshopItem> items)
        {
            Items = items;

            // 保留仍然存在的勾选，避免排序/筛选后勾选被清空
            var alive = new HashSet<string>(items.Select(x => x.Id));
            Checked.RemoveWhere(id => !alive.Contains(id));

            _selected = -1;
            _scroll = 0;
            _vel = 0;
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

        private float MaxScroll
        {
            get { return Math.Max(0, Items.Count * RowH - BodyH); }
        }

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
            float max = MaxScroll;
            if (_scroll > max) { _scroll = max; _vel = 0; }
        }

        private void Glide(float dy)
        {
            _vel += dy;
            if (_vel > 110) _vel = 110;
            if (_vel < -110) _vel = -110;
            if (!_anim.Enabled) _anim.Start();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Glide(-e.Delta * 0.30f);
            base.OnMouseWheel(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { _selected = Math.Min(Items.Count - 1, _selected + 1); EnsureVisible(_selected); }
            else if (e.KeyCode == Keys.Up) { _selected = Math.Max(0, _selected - 1); EnsureVisible(_selected); }
            else if (e.KeyCode == Keys.PageDown) { _scroll += BodyH; Clamp(); }
            else if (e.KeyCode == Keys.PageUp) { _scroll -= BodyH; Clamp(); }
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            base.OnKeyDown(e);
        }

        private void EnsureVisible(int i)
        {
            if (i < 0) return;
            float top = i * RowH;
            if (top < _scroll) _scroll = top;
            else if (top + RowH > _scroll + BodyH) _scroll = top + RowH - BodyH;
            Clamp();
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
                if (e.X >= Width - 12)
                {
                    _dragBar = true;
                    ScrollToBar(e.Y);
                    return;
                }

                int i = RowAt(e.Y);
                if (i >= 0)
                {
                    if (e.X < 44) ToggleCheck(i);
                    else
                    {
                        _selected = i;
                        Invalidate();
                        if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragBar) ScrollToBar(e.Y);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragBar = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            int i = RowAt(e.Y);
            if (i >= 0 && e.X >= 44 && ItemActivated != null) ItemActivated(this, EventArgs.Empty);
            base.OnMouseDoubleClick(e);
        }

        private void ToggleCheck(int i)
        {
            string id = Items[i].Id;
            if (Checked.Contains(id)) Checked.Remove(id);
            else Checked.Add(id);
            Invalidate();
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
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(14, 22, 38));

            if (Items.Count == 0)
            {
                DrawHeader(g);
                TextRenderer.DrawText(g, "没有条目", Font,
                    new Rectangle(0, HeaderH, Width, BodyH), Color.FromArgb(110, 130, 160),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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

            // 表头最后画：不透明底色直接盖住上半部分被滚动裁开的行
            DrawHeader(g);
            DrawBar(g);
        }

        private void DrawHeader(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(18, 28, 47)))
                g.FillRectangle(b, 0, 0, Width, HeaderH);
            using (var pen = new Pen(Color.FromArgb(36, 52, 80), 1f))
                g.DrawLine(pen, 0, HeaderH - 1, Width, HeaderH - 1);

            var f = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            var c = Color.FromArgb(138, 158, 188);

            int right = Width - 18;
            int stateW = 74, sizeW = 80, acctW = 132;
            int stateX = right - stateW;
            int sizeX = stateX - sizeW - 8;
            int acctX = sizeX - acctW - 8;

            TextRenderer.DrawText(g, "预览", f, new Rectangle(46, 0, ThumbW, HeaderH), c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "名称", f, new Rectangle(182, 0, Math.Max(60, acctX - 194), HeaderH), c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "归属账号", f, new Rectangle(acctX, 0, acctW, HeaderH), c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "大小", f, new Rectangle(sizeX, 0, sizeW, HeaderH), c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "状态", f, new Rectangle(stateX, 0, stateW, HeaderH), c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        private void DrawRow(Graphics g, int index, int y)
        {
            WorkshopItem it = Items[index];
            bool sel = index == _selected;
            bool even = index % 2 == 0;

            using (var b = new SolidBrush(sel ? Color.FromArgb(30, 52, 88)
                                              : (even ? Color.FromArgb(14, 22, 38) : Color.FromArgb(17, 26, 43))))
                g.FillRectangle(b, 0, y, Width, RowH);

            using (var pen = new Pen(Color.FromArgb(28, 42, 66), 1f))
                g.DrawLine(pen, 0, y + RowH - 1, Width, y + RowH - 1);

            int boxY = y + (RowH - 16) / 2;
            var box = new Rectangle(16, boxY, 16, 16);
            if (Checked.Contains(it.Id))
            {
                using (var b = new SolidBrush(Color.FromArgb(45, 90, 172))) g.FillRectangle(b, box);
                using (var pen = new Pen(Color.FromArgb(120, 170, 240), 1f)) g.DrawRectangle(pen, box);
                using (var pen = new Pen(Color.White, 1.8f))
                    g.DrawLines(pen, new[]
                    {
                        new PointF(box.X + 3.5f, box.Y + 8.2f),
                        new PointF(box.X + 6.6f, box.Y + 11.2f),
                        new PointF(box.X + 12.2f, box.Y + 4.8f)
                    });
            }
            else
            {
                using (var pen = new Pen(Color.FromArgb(110, 150, 180, 220), 1f)) g.DrawRectangle(pen, box);
            }

            var tr = new Rectangle(46, y + 4, ThumbW, ThumbH);
            Image img;
            bool has;
            lock (Thumbs) { has = Thumbs.TryGetValue(it.Id, out img); }
            if (has && img != null)
            {
                g.DrawImage(img, tr);
            }
            else
            {
                using (var b = new SolidBrush(Color.FromArgb(10, 16, 28)))
                    g.FillRectangle(b, tr);
                using (var pen = new Pen(Color.FromArgb(30, 44, 68), 1f))
                    g.DrawRectangle(pen, tr);
            }

            int right = Width - 18;
            int stateW = 74, sizeW = 80, acctW = 132;
            int stateX = right - stateW;
            int sizeX = stateX - sizeW - 8;
            int acctX = sizeX - acctW - 8;
            int titleX = 182;
            int titleW = Math.Max(60, acctX - titleX - 12);

            var small = new Font("Microsoft YaHei UI", 8.5F);

            TextRenderer.DrawText(g, it.DisplayTitle, Font,
                new Rectangle(titleX, y + 16, titleW, 20), Color.FromArgb(226, 236, 250),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, it.AccountText(MyAccount), small,
                new Rectangle(acctX, y + 16, acctW, 20),
                it.IsMine(MyAccount) ? Color.FromArgb(150, 168, 196) : Color.FromArgb(255, 110, 128),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, H.Gb(it.SizeBytes), small,
                new Rectangle(sizeX, y + 16, sizeW, 20), Color.FromArgb(196, 210, 232),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, it.StateText, small,
                new Rectangle(stateX, y + 16, stateW, 20), Color.FromArgb(150, 168, 196),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawBar(Graphics g)
        {
            float max = MaxScroll;
            if (max <= 0) return;

            int trackX = Width - 9;
            float ratio = (float)BodyH / (Items.Count * RowH);
            int thumbH = Math.Max(30, (int)(BodyH * ratio));
            int thumbY = HeaderH + (int)((BodyH - thumbH) * (_scroll / max));

            using (var b = new SolidBrush(Color.FromArgb(22, 32, 50)))
                g.FillRectangle(b, trackX, HeaderH, 6, BodyH);
            using (var b = new SolidBrush(Color.FromArgb(70, 90, 120)))
                g.FillRectangle(b, trackX, thumbY, 6, thumbH);
        }
    }
    // ==================================================================
    //  预览窗口
    // ==================================================================

    internal sealed class PreviewForm : Form
    {
        public PreviewForm(WorkshopItem item, string me)
        {
            Text = "预览 - " + item.DisplayTitle;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(920, 700);
            MinimumSize = new Size(520, 420);
            BackColor = Ui.BgTop;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            var title = new Label
            {
                Text = item.DisplayTitle,
                Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold),
                ForeColor = Ui.TextMain,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 22)
            };

            var info = new Label
            {
                Text = string.Format("ID {0}    归属 {1}    {2}    {3}",
                    item.Id, item.AccountText(me), H.Gb(item.SizeBytes),
                    item.PreviewPath == null ? "无预览图" : Path.GetFileName(item.PreviewPath)),
                Font = new Font("Microsoft YaHei UI", 8.5F),
                ForeColor = Ui.TextDim,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(30, 56)
            };

            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(8, 12, 20)
            };

            try
            {
                if (!string.IsNullOrEmpty(item.PreviewPath) && File.Exists(item.PreviewPath))
                    pic.Image = Image.FromFile(item.PreviewPath);
            }
            catch { }

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 82, 28, 20), BackColor = Color.Transparent };
            host.Controls.Add(pic);

            Controls.Add(host);
            Controls.Add(title);
            Controls.Add(info);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var lg = new LinearGradientBrush(r, Ui.BgTop, Ui.BgBottom, 105f))
                e.Graphics.FillRectangle(lg, r);
        }
    }

    // ==================================================================
    //  批量操作确认清单（删除 / 转换前展示将影响哪些壁纸）
    // ==================================================================

    internal sealed class ConfirmListForm : Form
    {
        public ConfirmListForm(string title, string intro, IEnumerable<WorkshopItem> items,
                               string me, string confirmText)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(860, 640);
            MinimumSize = new Size(660, 460);
            BackColor = Color.FromArgb(10, 17, 31);
            Font = new Font("Microsoft YaHei UI", 9F);
            DoubleBuffered = true;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };

            var list = items.ToList();
            long total = list.Sum(x => x.SizeBytes);

            var head = new Label
            {
                Text = title,
                Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold),
                ForeColor = Color.FromArgb(232, 240, 252),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(26, 18)
            };

            var desc = new Label
            {
                Text = intro,
                ForeColor = Color.FromArgb(150, 168, 196),
                BackColor = Color.Transparent,
                AutoSize = true,
                MaximumSize = new Size(780, 0),
                Location = new Point(28, 50)
            };

            var body = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(14, 22, 38),
                ForeColor = Color.FromArgb(206, 220, 240),
                Font = new Font("Consolas", 9F),
                Location = new Point(28, 96),
                Size = new Size(796, 430),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            var sb = new StringBuilder();
            foreach (WorkshopItem it in list)
            {
                sb.AppendLine(string.Format("{0,-12}  {1,-14} {2,9}   {3}",
                    it.Id, it.AccountText(me), H.Gb(it.SizeBytes), it.DisplayTitle));
            }
            body.Text = sb.ToString();
            body.Select(0, 0);

            var totalLabel = new Label
            {
                Text = string.Format("共 {0} 个，合计 {1}", list.Count, H.Gb(total)),
                ForeColor = Color.FromArgb(255, 186, 84),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(28, 544),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };

            var ok = new GlassButton
            {
                Text = confirmText,
                Primary = true,
                Size = new Size(160, 40),
                Location = new Point(664, 536),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; };

            var cancel = new GlassButton
            {
                Text = "取消",
                Size = new Size(110, 40),
                Location = new Point(544, 536),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; };

            Controls.Add(head);
            Controls.Add(desc);
            Controls.Add(body);
            Controls.Add(totalLabel);
            Controls.Add(ok);
            Controls.Add(cancel);
        }
    }

    // ==================================================================
    //  把他人条目转换为当前账号（仅本地记录层面）
    // ==================================================================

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

            List<string> parsedMe = SteamEnv.ParseAccountIds(me);
            string targetId = parsedMe.Count > 0 ? string.Join(",", parsedMe.ToArray()) : me;

            int changed = 0;
            foreach (VdfBlock b in targets)
            {
                for (int i = b.Start; i <= b.End; i++)
                {
                    if (!Regex.IsMatch(lines[i], "\"subscribedby\"\\s+\"[^\"]*\"", RegexOptions.IgnoreCase)) continue;
                    lines[i] = Regex.Replace(lines[i],
                        "(\"subscribedby\"\\s+)\"[^\"]*\"", "$1\"" + targetId + "\"", RegexOptions.IgnoreCase);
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

    internal static class Ui
    {
        public static readonly Color BgTop      = Color.FromArgb(10, 17, 31);
        public static readonly Color BgBottom   = Color.FromArgb(10, 17, 31);
        public static readonly Color CardFill   = Color.FromArgb(18, 28, 47);
        public static readonly Color CardFill2  = Color.FromArgb(18, 28, 47);
        public static readonly Color Stroke     = Color.FromArgb(44, 150, 185, 235);
        public static readonly Color StrokeTop  = Color.FromArgb(78, 190, 215, 255);
        public static readonly Color TextMain   = Color.FromArgb(234, 241, 252);
        public static readonly Color TextDim    = Color.FromArgb(143, 161, 190);
        public static readonly Color TextFaint  = Color.FromArgb(103, 120, 148);
        public static readonly Color Accent     = Color.FromArgb(88, 148, 255);
        public static readonly Color AccentDeep = Color.FromArgb(52, 104, 226);
        public static readonly Color Danger     = Color.FromArgb(255, 97, 118);
        public static readonly Color Warn       = Color.FromArgb(255, 186, 84);
        public static readonly Color Ok         = Color.FromArgb(70, 214, 165);
        public static readonly Color GridBack   = Color.FromArgb(20, 27, 44);
        public static readonly Color GridAlt    = Color.FromArgb(24, 32, 51);
        public static readonly Color GridLine   = Color.FromArgb(33, 42, 62);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }

            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Glow(Graphics g, int cx, int cy, int radius, Color c)
        {
            for (int i = radius; i > 0; i -= 14)
            {
                double k = 1.0 - (double)i / radius;
                int a = (int)(c.A * k * 0.16) + 1;
                if (a > 255) a = 255;
                using (var b = new SolidBrush(Color.FromArgb(a, c)))
                    g.FillEllipse(b, cx - i, cy - i, i * 2, i * 2);
            }
        }
        public static Color Blend(Color a, Color b, float t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr hWnd, EnumProc proc, IntPtr lParam);

        private static readonly EnumProc _themeProc = (h, l) =>
        {
            try { SetWindowTheme(h, "DarkMode_Explorer", null); } catch { }
            return true;
        };

        /// <summary>把窗口自身及其所有子窗口的滚动条切成深色主题</summary>
        public static void DarkScroll(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                SetWindowTheme(hwnd, "DarkMode_Explorer", null);
                EnumChildWindows(hwnd, _themeProc, IntPtr.Zero);
            }
            catch { }
        }
    }

    internal class BufferedTable : TableLayoutPanel
    {
        public BufferedTable()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Color.Transparent;
        }
    }

    /// <summary>扁平卡片：纯色填充 + 细边框</summary>
    internal class GlassPanel : Panel
    {
        public int Radius = 8;
        public int ShadowDepth = 10;
        public bool ShowSheen = false;
        public Color FillTop = Color.FromArgb(18, 28, 47);
        public Color FillBottom = Color.FromArgb(18, 28, 47);
        public Color BorderColor = Color.FromArgb(42, 61, 96);

        public GlassPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int m = ShadowDepth;
            var inner = new Rectangle(m, m, Width - m * 2 - 1, Height - m * 2 - 1);
            if (inner.Width <= 4 || inner.Height <= 4) return;

            using (var path = Ui.Round(inner, Radius))
            {
                using (var b = new SolidBrush(FillTop))
                    g.FillPath(b, path);
                using (var pen = new Pen(BorderColor, 1f))
                    g.DrawPath(pen, path);
            }

            base.OnPaint(e);
        }
    }
    /// <summary>扁平按钮：统一矩形</summary>
    internal class GlassButton : Control
    {
        public bool Primary;
        public Color AccentTint = Color.FromArgb(62, 112, 200);

        private bool _hot;
        private bool _down;

        public GlassButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            TabStop = true;

            MouseEnter += (s, e) => { _hot = true; Invalidate(); };
            MouseLeave += (s, e) => { _hot = false; _down = false; Invalidate(); };
            MouseDown += (s, e) => { _down = true; Invalidate(); };
            MouseUp += (s, e) => { _down = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 2 || r.Height <= 2) return;

            Color fill, border, text;

            if (Primary)
            {
                fill = _down ? Color.FromArgb(38, 78, 150)
                     : (_hot ? Color.FromArgb(58, 108, 196) : Color.FromArgb(45, 90, 172));
                border = Color.FromArgb(78, 128, 214);
                text = Color.White;
            }
            else
            {
                fill = _down ? Color.FromArgb(27, 41, 66)
                     : (_hot ? Color.FromArgb(34, 50, 80) : Color.FromArgb(21, 33, 54));
                border = Color.FromArgb(_hot ? 84 : 52, 62, 90, 140);
                text = Color.FromArgb(226, 236, 250);
            }

            using (var b = new SolidBrush(fill))
                g.FillRectangle(b, r);
            using (var pen = new Pen(border, 1f))
                g.DrawRectangle(pen, r);

            TextRenderer.DrawText(g, Text, Font, r, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (Focused && ShowFocusCues)
            {
                var fr = new Rectangle(r.X + 3, r.Y + 3, Math.Max(2, r.Width - 6), Math.Max(2, r.Height - 6));
                using (var pen = new Pen(Color.FromArgb(120, 90, 150, 235), 1f))
                    g.DrawRectangle(pen, fr);
            }
        }
    }
    /// <summary>圆角小标签，用于顶部指标</summary>
    internal class GlassPill : Control
    {
        public Color Tint = Ui.TextDim;

        public GlassPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 8.5F);
            Height = 26;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = r.Height / 2;

            using (var p = Ui.Round(r, rad))
            {
                using (var b = new SolidBrush(Color.FromArgb(26, Tint)))
                    g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(64, Tint), 1f))
                    g.DrawPath(pen, p);
            }

            // 左侧小圆点
            using (var b = new SolidBrush(Tint))
                g.FillEllipse(b, 10, r.Height / 2 - 3, 6, 6);

            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(22, 0, r.Width - 28, r.Height), Tint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>深色圆角输入框</summary>
    internal class GlassInput : Control
    {
        public event EventHandler Submitted;
        private readonly TextBox _box = new TextBox();

        public GlassInput()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(150, 30);

            _box.BorderStyle = BorderStyle.None;
            _box.BackColor = Color.FromArgb(13, 19, 32);
            _box.ForeColor = Color.FromArgb(228, 238, 252);
            _box.Font = new Font("Consolas", 10F);
            _box.Location = new Point(10, 7);
            _box.Width = 120;
            _box.TextChanged += (s, e) => OnTextChanged(EventArgs.Empty);
            _box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    EventHandler h = Submitted;
                    if (h != null) h(this, EventArgs.Empty);
                }
            };
            Controls.Add(_box);
        }

        public override string Text
        {
            get { return _box.Text; }
            set { _box.Text = value; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _box.Width = Math.Max(20, Width - 20);
            _box.Top = Math.Max(2, (Height - _box.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Ui.Round(r, 9))
            {
                using (var b = new SolidBrush(Color.FromArgb(150, 8, 13, 24)))
                    g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(52, 160, 190, 235), 1f))
                    g.DrawPath(pen, p);
            }
        }
    }

    /// <summary>iOS 风格开关，带滑动动画</summary>
    internal class GlassSwitch : Control
    {
        public event EventHandler CheckedChanged;

        private readonly System.Windows.Forms.Timer _anim =
            new System.Windows.Forms.Timer { Interval = 16 };
        private bool _checked = true;
        private float _x = 1f;      // 0 = 关，1 = 开
        private float _v;           // 速度，用于弹簧回弹
        private bool _hot;

        public GlassSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(46, 26);
            TabStop = true;

            _anim.Tick += (s, e) =>
            {
                float target = _checked ? 1f : 0f;
                // 欠阻尼弹簧：会冲过头再弹回来，形成果冻感
                _v += (target - _x) * 0.34f;
                _v *= 0.74f;
                _x += _v;

                if (Math.Abs(target - _x) < 0.0015f && Math.Abs(_v) < 0.0025f)
                {
                    _x = target;
                    _v = 0f;
                    _anim.Stop();
                }
                Invalidate();
            };
            MouseEnter += (s, e) => { _hot = true; Invalidate(); };
            MouseLeave += (s, e) => { _hot = false; Invalidate(); };
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                _anim.Start();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var track = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = track.Height / 2;

            // 轨道：关闭态半透明，开启态渐变到品牌蓝
            using (var p = Ui.Round(track, rad))
            {
                Color off = Color.FromArgb(_hot ? 46 : 30, 255, 255, 255);
                Color on = Ui.Blend(Ui.Accent, Color.White, 0.10f);
                using (var b = new SolidBrush(Ui.Blend(off, on, _x)))
                    g.FillPath(b, p);

                if (_x > 0.02f)
                {
                    using (var b2 = new SolidBrush(Color.FromArgb((int)(76 * _x), Ui.AccentDeep)))
                        g.FillPath(b2, p);
                }

                using (var pen = new Pen(Color.FromArgb((int)(44 + 76 * _x), 205, 226, 255), 1f))
                    g.DrawPath(pen, p);
            }

            // 滑块：速度越快越扁，形成挤压感
            int baseR = track.Height / 2 - 3;
            float travel = track.Width - track.Height;
            float cx = track.Height / 2f + travel * _x;
            float cy = track.Height / 2f;

            float stretch = Math.Min(0.42f, Math.Abs(_v) * 1.9f);
            float rx = baseR * (1f + stretch * 0.55f);
            float ry = baseR * (1f - stretch * 0.30f);

            using (var sh = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                g.FillEllipse(sh, cx - rx, cy - ry + 1.6f, rx * 2, ry * 2);

            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, cx - rx, cy - ry, rx * 2, ry * 2);

            using (var hl = new SolidBrush(Color.FromArgb(125, 255, 255, 255)))
                g.FillEllipse(hl, cx - rx * 0.42f, cy - ry * 0.72f, rx * 0.84f, ry * 0.55f);
        }
    }

    // ==================================================================
    //  配置与法律文本
    // ==================================================================

    internal static class Prefs
    {
        public static bool OnlyWpe = true;
        public static bool EulaAccepted;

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
                if (s.Length <= 1 && (s == "0" || s == "1"))
                {
                    OnlyWpe = s != "0";   // 兼容旧版单值格式
                    return;
                }

                foreach (string line in s.Split('\n'))
                {
                    string[] p = line.Split('=');
                    if (p.Length != 2) continue;
                    string k = p[0].Trim();
                    string v = p[1].Trim();
                    if (k.Equals("only", StringComparison.OrdinalIgnoreCase)) OnlyWpe = v != "0";
                    if (k.Equals("eula", StringComparison.OrdinalIgnoreCase)) EulaAccepted = v == "1";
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
                    "eula=" + (EulaAccepted ? "1" : "0") + "\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }
    }

    internal static class Legal
    {
        public const string AboutText =
            "WallpaperEngine-download-Fix  v2.5\r\n" +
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

    internal sealed class DeclForm : Form
    {
        private readonly bool _acceptMode;
        private readonly TextBox _body = new TextBox();
        private readonly GlassButton _ok = new GlassButton { Primary = true };
        private readonly GlassButton _cancel = new GlassButton();
        private readonly Label _title = new Label();
        private readonly Label _hint = new Label();
        private readonly GlassPanel _card = new GlassPanel { Radius = 18, ShadowDepth = 16 };

        public DeclForm(bool acceptMode)
        {
            _acceptMode = acceptMode;

            Text = acceptMode ? "免责声明 - WallpaperEngine-download-Fix" : "关于与免责声明";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(880, 700);
            MinimumSize = new Size(720, 560);
            BackColor = Ui.BgTop;
            Font = new Font("Microsoft YaHei UI", 9F);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;

            _title.Text = acceptMode ? "使用前请阅读并同意以下条款" : "关于 · 免责声明";
            _title.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
            _title.ForeColor = Ui.TextMain;
            _title.BackColor = Color.Transparent;
            _title.AutoSize = true;
            _title.Location = new Point(30, 24);

            _hint.Text = acceptMode
                ? "本工具会修改本机 Steam 配置文件，请完整阅读后再决定是否使用。"
                : "按 Esc 或点击关闭返回。";
            _hint.Font = new Font("Microsoft YaHei UI", 8.5F);
            _hint.ForeColor = Ui.TextDim;
            _hint.BackColor = Color.Transparent;
            _hint.AutoSize = true;
            _hint.Location = new Point(32, 56);

            _body.Multiline = true;
            _body.ReadOnly = true;
            _body.WordWrap = true;
            _body.ScrollBars = ScrollBars.Vertical;
            _body.BorderStyle = BorderStyle.None;
            _body.BackColor = Color.FromArgb(10, 14, 24);
            _body.ForeColor = Color.FromArgb(196, 210, 230);
            _body.Font = new Font("Microsoft YaHei UI", 9F);
            _body.Text = Legal.Full.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _body.Dock = DockStyle.Fill;
            _body.Select(0, 0);

            var well = new GlassPanel { Radius = 12, ShadowDepth = 0, ShowSheen = false };
            well.FillTop = Color.FromArgb(234, 8, 12, 21);
            well.FillBottom = Color.FromArgb(234, 8, 12, 21);
            well.BorderColor = Color.FromArgb(34, 130, 165, 215);
            well.Padding = new Padding(16, 14, 10, 14);
            well.Dock = DockStyle.Fill;
            well.Controls.Add(_body);

            var bodyHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(30, 78, 30, 8),
                BackColor = Color.Transparent
            };
            bodyHost.Controls.Add(well);

            _ok.Text = acceptMode ? "同意并继续" : "关闭";
            _ok.Size = new Size(160, 40);
            _ok.Margin = new Padding(0, 0, 10, 0);
            _ok.Click += (s, e) => { DialogResult = DialogResult.OK; };

            _cancel.Text = "不同意，退出";
            _cancel.Size = new Size(150, 40);
            _cancel.Visible = acceptMode;
            _cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; };

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(30, 12, 30, 12)
            };
            footer.Controls.Add(_ok);
            footer.Controls.Add(_cancel);

            _card.Dock = DockStyle.Fill;
            _card.Margin = new Padding(14);
            _card.Controls.Add(bodyHost);
            _card.Controls.Add(footer);
            _card.Controls.Add(_title);
            _card.Controls.Add(_hint);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6) };
            host.Controls.Add(_card);
            Controls.Add(host);

            KeyPreview = true;
            Shown += (s, e) => Ui.DarkScroll(_body.Handle);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                    DialogResult = _acceptMode ? DialogResult.Cancel : DialogResult.OK;
            };
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;

            using (var lg = new LinearGradientBrush(r, Ui.BgTop, Ui.BgBottom, 105f))
                e.Graphics.FillRectangle(lg, r);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        }
    }

    // ==================================================================
    //  主界面（液态玻璃风格）
    // ==================================================================

    internal sealed class MainForm : Form
    {
        private readonly TableLayoutPanel _root = new BufferedTable();

        private readonly GlassPanel _heroCard = new GlassPanel { Radius = 22 };
        private readonly GlassPanel _listCard = new GlassPanel { Radius = 18, ShadowDepth = 10 };
        private readonly GlassPanel _logCard = new GlassPanel { Radius = 18, ShadowDepth = 10 };
        private readonly GlassPanel _actionCard = new GlassPanel { Radius = 18, ShadowDepth = 10 };
        private readonly GlassPanel _logWell = new GlassPanel { Radius = 12, ShadowDepth = 0, ShowSheen = false };

        private readonly Label _status = new Label();
        private readonly Label _sub = new Label();
        private readonly Label _heroCaption = new Label();
        private readonly Label _logCaption = new Label();
        private readonly Label _actionCaption = new Label();

        private readonly GlassPill _pillIssues = new GlassPill();
        private readonly GlassPill _pillForeign = new GlassPill();
        private readonly GlassPill _pillSpace = new GlassPill();

        private readonly DataGridView _grid = new DataGridView();
        private readonly TextBox _log = new TextBox();
        private readonly GlassInput _account = new GlassInput();

        private readonly GlassButton _btnScan = new GlassButton();
        private readonly GlassButton _btnFix = new GlassButton { Primary = true };
        private readonly GlassButton _btnCopy = new GlassButton();
        private readonly GlassButton _btnDir = new GlassButton();
        private readonly GlassButton _btnItems = new GlassButton();
        private readonly GlassButton _btnAbout = new GlassButton();
        private readonly GlassSwitch _onlyWpe = new GlassSwitch();
        private readonly System.Windows.Forms.Timer _reScan =
            new System.Windows.Forms.Timer { Interval = 260 };
        private readonly System.Windows.Forms.Timer _toast =
            new System.Windows.Forms.Timer { Interval = 1600 };

        // ---- 页面容器 ----
        private readonly Panel _pageHost = new Panel();
        private readonly BufferedTable _overviewPage = new BufferedTable();
        private readonly BufferedTable _itemsPage = new BufferedTable();

        // ---- 壁纸明细页 ----
        private readonly ItemsList _itemsList = new ItemsList();
        private readonly ComboBox _itemFilter = new ComboBox();
        private readonly ComboBox _itemSort = new ComboBox();
        private readonly Label _itemsTitle = new Label();
        private readonly Label _itemsSummary = new Label();
        private readonly GlassButton _btnBack = new GlassButton();
        private readonly GlassButton _btnItemPreview = new GlassButton();
        private readonly GlassButton _btnItemFolder = new GlassButton();
        private readonly GlassButton _btnItemConvert = new GlassButton();
        private readonly GlassButton _btnItemDelete = new GlassButton();
        private readonly GlassButton _btnItemDeleteForeign = new GlassButton { Primary = true };

        private List<WorkshopItem> _items = new List<WorkshopItem>();
        private Finding _itemsFinding;
        private bool _itemsChanged;

        private readonly List<string> _lastBackups = new List<string>();
        private Color _dotColor = Ui.TextFaint;
        public bool SuppressAutoScan;
        private ScanResult _last;

        public MainForm()
        {
            Text = "WallpaperEngine-download-Fix";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1300, 840);
            MinimumSize = new Size(1040, 680);
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Ui.BgTop;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);

            Prefs.Load();
            _onlyWpe.Checked = Prefs.OnlyWpe;
            _reScan.Tick += (s, e) => { _reScan.Stop(); RunScan(); };
            _toast.Tick += (s, e) => { _toast.Stop(); _btnDir.Text = "复制备份路径"; };
            BuildHero();
            BuildList();
            BuildFooter();
            BuildItemsPage();

            // 概览页：顶部状态 + 列表 + 日志/操作
            _overviewPage.Dock = DockStyle.Fill;
            _overviewPage.ColumnCount = 1;
            _overviewPage.RowCount = 3;
            _overviewPage.Padding = new Padding(18, 16, 18, 14);
            _overviewPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _overviewPage.RowStyles.Add(new RowStyle(SizeType.Absolute, 176F));
            _overviewPage.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _overviewPage.RowStyles.Add(new RowStyle(SizeType.Absolute, 254F));
            _overviewPage.Controls.Add(_heroCard, 0, 0);
            _overviewPage.Controls.Add(_listCard, 0, 1);
            _overviewPage.Controls.Add(_footer, 0, 2);

            _itemsPage.Dock = DockStyle.Fill;
            _itemsPage.Visible = false;

            _pageHost.Dock = DockStyle.Fill;
            _pageHost.Controls.Add(_itemsPage);
            _pageHost.Controls.Add(_overviewPage);

            _root.Dock = DockStyle.Fill;
            _root.ColumnCount = 1;
            _root.RowCount = 1;
            _root.Padding = new Padding(0);
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _root.Controls.Add(_pageHost, 0, 0);
            Controls.Add(_root);

            Shown += (s, e) => { if (!SuppressAutoScan) RunScan(); };
        }

        private readonly BufferedTable _footer = new BufferedTable();

        // ---------------- 背景 ----------------

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;   // WS_EX_COMPOSITED：整窗合成，消除子控件闪烁
                return cp;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;

            using (var lg = new LinearGradientBrush(r, Ui.BgTop, Ui.BgBottom, 105f))
                e.Graphics.FillRectangle(lg, r);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        }

        // ---------------- 顶部 ----------------

        private void BuildHero()
        {
            _heroCard.Dock = DockStyle.Fill;
            _heroCard.Margin = new Padding(0, 0, 0, 14);
            _heroCard.ShadowDepth = 12;

            _heroCaption.Text = "WALLPAPER ENGINE · DOWNLOAD FIX";
            _heroCaption.Font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
            _heroCaption.ForeColor = Color.FromArgb(92, 120, 160);
            _heroCaption.BackColor = Color.Transparent;
            _heroCaption.AutoSize = true;
            _heroCaption.Location = new Point(44, 22);

            _status.Text = "准备就绪";
            _status.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            _status.ForeColor = Ui.TextMain;
            _status.BackColor = Color.Transparent;
            _status.AutoSize = true;
            _status.Location = new Point(42, 42);

            _sub.Text = "正在读取 Steam 配置…";
            _sub.Font = new Font("Microsoft YaHei UI", 9F);
            _sub.ForeColor = Ui.TextDim;
            _sub.BackColor = Color.Transparent;
            _sub.AutoSize = true;
            _sub.MaximumSize = new Size(720, 0);
            _sub.Location = new Point(44, 84);

            _pillIssues.Font = new Font("Microsoft YaHei UI", 8.5F);
            _pillIssues.Size = new Size(96, 26);
            _pillForeign.Size = new Size(108, 26);
            _pillSpace.Size = new Size(126, 26);

            var pills = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(40, 114)
            };
            _pillIssues.Margin = new Padding(0, 0, 8, 0);
            _pillForeign.Margin = new Padding(0, 0, 8, 0);
            pills.Controls.Add(_pillIssues);
            pills.Controls.Add(_pillForeign);
            pills.Controls.Add(_pillSpace);

            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 408,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 28, 24, 0)
            };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));

            var scopeRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            var lblScope = new Label
            {
                Text = "仅 Wallpaper Engine",
                AutoSize = true,
                ForeColor = Ui.TextDim,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 11, 10, 0)
            };
            _onlyWpe.Size = new Size(46, 26);
            _onlyWpe.Margin = new Padding(0, 8, 6, 0);
            _onlyWpe.CheckedChanged += (s, e) => { Prefs.OnlyWpe = _onlyWpe.Checked; Prefs.Save(); _reScan.Stop(); _reScan.Start(); };
            scopeRow.Controls.Add(lblScope);
            scopeRow.Controls.Add(_onlyWpe);

            var accRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var lblAcc = new Label
            {
                Text = "账号 ID",
                AutoSize = true,
                ForeColor = Ui.TextFaint,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 8, 8, 0)
            };

            _account.Size = new Size(150, 30);
            _account.Margin = new Padding(0, 4, 8, 0);
            _account.Submitted += (s, e) => { if (_btnScan.Enabled) RunScan(); };

            _btnScan.Text = "重新扫描";
            _btnScan.Size = new Size(100, 32);
            _btnScan.Margin = new Padding(0, 3, 0, 0);
            _btnScan.Click += (s, e) => RunScan();

            accRow.Controls.Add(_btnScan);
            accRow.Controls.Add(_account);
            accRow.Controls.Add(lblAcc);

            _btnItems.Text = "查看壁纸明细 →";
            _btnItems.Primary = true;
            _btnItems.Size = new Size(240, 34);
            _btnItems.Anchor = AnchorStyles.Top;
            _btnItems.Click += (s, e) => OpenItems();

            right.Controls.Add(scopeRow, 0, 0);
            right.Controls.Add(accRow, 0, 1);

            _heroCard.Controls.Add(right);
            _heroCard.Controls.Add(_heroCaption);
            _heroCard.Controls.Add(_status);
            _heroCard.Controls.Add(_sub);
            _heroCard.Controls.Add(pills);

            // 顶部居中的「查看壁纸明细」按钮
            _heroCard.Controls.Add(_btnItems);
            _heroCard.Resize += (s, e) =>
            {
                int left = (_heroCard.Width - _btnItems.Width) / 2;
                _btnItems.Left = Math.Max(430, left);
                _btnItems.Top = 22;
            };
            _btnItems.Left = Math.Max(430, (_heroCard.Width - _btnItems.Width) / 2);
            _btnItems.Top = 22;

            // 状态圆点由卡片自绘，位置随卡片
            _heroCard.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int cx = 24, cy = 56;
                using (var b = new SolidBrush(_dotColor))
                    g.FillEllipse(b, cx - 5, cy - 5, 10, 10);
                using (var pen = new Pen(Color.FromArgb(110, 255, 255, 255), 1f))
                    g.DrawEllipse(pen, cx - 5.5f, cy - 5.5f, 11, 11);
            };
        }

        // ---------------- 列表 ----------------

        private void BuildList()
        {
            _listCard.Dock = DockStyle.Fill;
            _listCard.Margin = new Padding(0, 0, 0, 14);

            _grid.Dock = DockStyle.Fill;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.AllowUserToResizeColumns = true;
            _grid.RowHeadersVisible = false;
            _grid.BorderStyle = BorderStyle.None;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.BackgroundColor = Ui.GridBack;
            _grid.GridColor = Ui.GridLine;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.EnableHeadersVisualStyles = false;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersHeight = 38;
            _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            _grid.RowTemplate.Height = 36;
            _grid.ScrollBars = ScrollBars.Both;

            _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(21, 28, 46);
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(138, 158, 188);
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(21, 28, 46);
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0);

            _grid.DefaultCellStyle.BackColor = Ui.GridBack;
            _grid.DefaultCellStyle.ForeColor = Color.FromArgb(224, 234, 248);
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(31, 47, 78);
            _grid.DefaultCellStyle.SelectionForeColor = Color.White;
            _grid.DefaultCellStyle.Padding = new Padding(8, 0, 4, 0);
            _grid.DefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9F);
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Ui.GridAlt;

            _grid.Columns.Add(new DataGridViewCheckBoxColumn
            {
                Name = "chk",
                HeaderText = "",
                Width = 44,
                MinimumWidth = 44,
                FillWeight = 4,
                ReadOnly = true,
                Resizable = DataGridViewTriState.False
            });
            _grid.Columns.Add(Col("lib", "库位置", 32, 190));
            _grid.Columns.Add(Col("app", "APPID", 8, 72));
            _grid.Columns.Add(Col("name", "程序", 20, 150));
            _grid.Columns.Add(Col("det", "详情项", 7, 70));
            _grid.Columns.Add(Col("pending", "待下载", 7, 70));
            _grid.Columns.Add(Col("foreign", "他人订阅", 8, 76));
            _grid.Columns.Add(Col("gb", "待下大小", 8, 82));
            _grid.Columns.Add(Col("staged", "暂存", 7, 74));
            _grid.Columns.Add(Col("status", "状态", 11, 104));

            _grid.CellPainting += Grid_CellPainting;
            _grid.CellClick += Grid_CellClick;
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenItems(); };

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 26), BackColor = Color.Transparent };
            host.Controls.Add(_grid);
            _listCard.Controls.Add(host);
        }

        private static DataGridViewTextBoxColumn Col(string name, string header, int weight, int minWidth)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                MinimumWidth = minWidth,
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        private void Grid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_grid.Columns[e.ColumnIndex].Name != "chk") return;

            var f = _grid.Rows[e.RowIndex].Tag as Finding;
            if (f == null || !f.Actionable) return;

            var cell = _grid.Rows[e.RowIndex].Cells["chk"];
            cell.Value = !(cell.Value is bool && (bool)cell.Value);
            _grid.InvalidateCell(cell);
        }

        private void Grid_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            string name = _grid.Columns[e.ColumnIndex].Name;
            var f = _grid.Rows[e.RowIndex].Tag as Finding;
            if (f == null) return;

            if (name == "chk")
            {
                e.PaintBackground(e.CellBounds, true);
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                bool on = e.Value is bool && (bool)e.Value;
                int s = 17;
                var box = new Rectangle(
                    e.CellBounds.X + (e.CellBounds.Width - s) / 2,
                    e.CellBounds.Y + (e.CellBounds.Height - s) / 2, s, s);

                if (!f.Actionable)
                {
                    using (var pen = new Pen(Color.FromArgb(45, 255, 255, 255), 1f))
                    using (var p = Ui.Round(box, 5))
                        g.DrawPath(pen, p);
                }
                else if (on)
                {
                    using (var p = Ui.Round(box, 5))
                    using (var b = new LinearGradientBrush(box, Ui.Accent, Ui.AccentDeep, 90f))
                        g.FillPath(b, p);
                    using (var pen = new Pen(Color.White, 1.8f))
                    {
                        g.DrawLines(pen, new[]
                        {
                            new PointF(box.X + 4.2f, box.Y + 8.6f),
                            new PointF(box.X + 7.2f, box.Y + 11.6f),
                            new PointF(box.X + 12.6f, box.Y + 5.2f)
                        });
                    }
                }
                else
                {
                    using (var p = Ui.Round(box, 5))
                    {
                        using (var b = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                            g.FillPath(b, p);
                        using (var pen = new Pen(Color.FromArgb(95, 175, 200, 240), 1f))
                            g.DrawPath(pen, p);
                    }
                }
                e.Handled = true;
                return;
            }

            if (name == "status")
            {
                e.PaintBackground(e.CellBounds, true);
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color tint;
                switch (f.Severity)
                {
                    case 2: tint = Ui.Danger; break;
                    case 1: tint = Ui.Warn; break;
                    default: tint = Ui.Ok; break;
                }

                var text = Convert.ToString(e.Value) ?? "";
                var size = TextRenderer.MeasureText(text, _grid.DefaultCellStyle.Font);
                int w = Math.Min(size.Width + 22, e.CellBounds.Width - 10);
                var pill = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + (e.CellBounds.Height - 22) / 2, w, 22);

                using (var p = Ui.Round(pill, 11))
                {
                    using (var b = new SolidBrush(Color.FromArgb(38, tint)))
                        g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(96, tint), 1f))
                        g.DrawPath(pen, p);
                }

                using (var b = new SolidBrush(tint))
                    g.FillEllipse(b, pill.X + 8, pill.Y + pill.Height / 2 - 2.5f, 5, 5);

                TextRenderer.DrawText(g, text, _grid.DefaultCellStyle.Font,
                    new Rectangle(pill.X + 17, pill.Y, pill.Width - 20, pill.Height), tint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                e.Handled = true;
                return;
            }
        }

        // ---------------- 底部 ----------------

        private void BuildFooter()
        {
            _footer.ColumnCount = 2;
            _footer.RowCount = 1;
            _footer.Dock = DockStyle.Fill;
            _footer.BackColor = Color.Transparent;
            _footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226F));
            _footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // 日志卡
            _logCard.Dock = DockStyle.Fill;
            _logCard.Margin = new Padding(0, 0, 14, 0);

            _logCaption.Text = "运行日志";
            _logCaption.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
            _logCaption.ForeColor = Ui.TextFaint;
            _logCaption.BackColor = Color.Transparent;
            _logCaption.AutoSize = true;
            _logCaption.Location = new Point(24, 16);

            _log.Multiline = true;
            _log.ReadOnly = true;
            _log.ScrollBars = ScrollBars.Vertical;
            _log.BorderStyle = BorderStyle.None;
            _log.BackColor = Color.FromArgb(10, 14, 24);
            _log.ForeColor = Color.FromArgb(176, 194, 218);
            _log.Font = new Font("Consolas", 9F);
            _log.Dock = DockStyle.Fill;

            _logWell.BorderColor = Color.FromArgb(30, 130, 165, 215);
            _logWell.FillTop = Color.FromArgb(232, 8, 12, 21);
            _logWell.FillBottom = Color.FromArgb(232, 8, 12, 21);
            _logWell.Padding = new Padding(14, 12, 10, 12);
            _logWell.Dock = DockStyle.Fill;
            _logWell.Controls.Add(_log);

            var logHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(30, 42, 30, 26),
                BackColor = Color.Transparent
            };
            logHost.Controls.Add(_logWell);

            _logCard.Controls.Add(logHost);
            _logCard.Controls.Add(_logCaption);

            // 操作卡
            _actionCard.Dock = DockStyle.Fill;
            _actionCard.Margin = new Padding(0);

            _actionCaption.Text = "操作";
            _actionCaption.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
            _actionCaption.ForeColor = Ui.TextFaint;
            _actionCaption.BackColor = Color.Transparent;
            _actionCaption.AutoSize = true;
            _actionCaption.Location = new Point(30, 26);

            _btnFix.Text = "一键修复";
            _btnFix.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            _btnFix.Click += (s, e) => RunFix();

            _btnCopy.Text = "复制报告";
            _btnCopy.Click += (s, e) => CopyReport();

            _btnDir.Text = "复制备份路径";
            _btnDir.Click += (s, e) => CopyBackupPath();

            _btnAbout.Text = "关于 / 免责声明";
            _btnAbout.Click += (s, e) => ShowAbout();

            var stack = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 5,
                Location = new Point(26, 48),
                BackColor = Color.Transparent
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _btnFix.Dock = DockStyle.Fill;
            _btnCopy.Dock = DockStyle.Fill;
            _btnDir.Dock = DockStyle.Fill;
            _btnAbout.Dock = DockStyle.Fill;
            _btnFix.Margin = new Padding(0, 0, 0, 8);
            _btnCopy.Margin = new Padding(0, 0, 0, 8);
            _btnDir.Margin = new Padding(0, 0, 0, 8);
            _btnAbout.Margin = new Padding(0, 0, 0, 0);

            stack.Controls.Add(_btnFix, 0, 0);
            stack.Controls.Add(_btnCopy, 0, 1);
            stack.Controls.Add(_btnDir, 0, 2);
            stack.Controls.Add(_btnAbout, 0, 3);

            _actionCard.Controls.Add(_actionCaption);
            _actionCard.Controls.Add(stack);
            _actionCard.Resize += (s, e) =>
            {
                stack.Width = Math.Max(80, _actionCard.Width - 52);
                stack.Height = Math.Max(140, _actionCard.Height - 72);
            };

            _footer.Controls.Add(_logCard, 0, 0);
            _footer.Controls.Add(_actionCard, 1, 0);
        }

        // ---------------- 窗口装饰 ----------------

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int on = 1;
                DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int)); // 深色标题栏
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); // 圆角窗口

                BeginInvoke(new Action(() =>
                {
                    Ui.DarkScroll(_grid.IsHandleCreated ? _grid.Handle : IntPtr.Zero);
                    Ui.DarkScroll(_log.IsHandleCreated ? _log.Handle : IntPtr.Zero);
                }));
            }
            catch { }
        }

        // ---------------- 扫描 ----------------

        private async void RunScan()
        {
            SetBusy(true);
            _status.Text = "正在扫描…";
            _status.ForeColor = Ui.TextMain;
            _dotColor = Ui.TextFaint;
            _heroCard.Invalidate();
            Log("开始扫描 Steam 创意工坊数据…");

            string extra = _account.Text.Trim();
            ScanResult res = await Task.Run(() => Scanner.Scan(extra, _onlyWpe.Checked ? 431960L : 0L));
            ApplyScanResult(res);
        }

        private void ApplyScanResult(ScanResult res)
        {
            _last = res;
            _grid.Rows.Clear();

            if (!string.IsNullOrEmpty(res.AccountId) && _account.Text.Trim().Length == 0)
                _account.Text = res.AccountId;

            if (res.Error != null)
            {
                _status.Text = "扫描失败";
                _status.ForeColor = Ui.Danger;
                _dotColor = Ui.Danger;
                _sub.Text = res.Error;
                _heroCard.Invalidate();
                Log("错误: " + res.Error);
                SetBusy(false);
                return;
            }

            Log(string.Format("Steam 目录: {0}", res.SteamRoot));
            Log(string.Format("库文件夹: {0} 个", SteamEnv.Libraries(res.SteamRoot).Count));
            Log(_onlyWpe.Checked
                ? "扫描范围: 仅 Wallpaper Engine (431960)"
                : "扫描范围: 全部创意工坊");
            Log(string.Format("当前账号: {0}{1}",
                res.AccountId ?? "(未识别)",
                string.IsNullOrEmpty(res.AccountId) ? "" : (res.AccountManual ? " (手动指定)" : " (自动识别)")));

            foreach (Finding f in res.Findings.OrderByDescending(x => x.Severity).ThenBy(x => x.AppId))
            {
                int idx = _grid.Rows.Add(
                    f.Actionable,
                    f.Library,
                    f.AppId,
                    f.GameName,
                    f.Details,
                    f.Pending,
                    f.ForeignPending,
                    Gb(f.PendingBytes),
                    Gb(f.StagedBytes),
                    f.Status);

                DataGridViewRow row = _grid.Rows[idx];
                row.Tag = f;

                if (!f.Actionable)
                {
                    row.Cells["chk"].Style.BackColor = Color.FromArgb(19, 25, 40);
                }

                Log(string.Format("  {0} appid={1}  详情{2} 待下{3} 他人{4} 暂存{5}  [{6}]",
                    f.GameName, f.AppId, f.Details, f.Pending, f.ForeignPending, Gb(f.StagedBytes), f.Status));

                if (f.ForeignPending > 0)
                {
                    foreach (var kv in f.ForeignAccounts)
                    {
                        Log(string.Format("      非本账号 {0} : {1} 项", kv.Key, kv.Value));
                    }
                }
            }

            foreach (LoopInfo li in res.Loops)
            {
                Log("");
                Log("⚠ 检测到循环修复: " + li.ContentPath);
                Log(string.Format("   最近 2 小时内出现 {0} 次，每次都是 {1}/{2} 个文件损坏",
                    li.Times, li.Found, li.Total));
            }

            UpdateBanner(res);
            SetBusy(false);
        }

        private void UpdateBanner(ScanResult res)
        {
            int red = res.Findings.Count(x => x.Severity == 2);
            int yellow = res.Findings.Count(x => x.Severity == 1);
            long staged = res.Findings.Sum(x => x.StagedBytes);
            int foreign = res.Findings.Sum(x => x.ForeignPending);
            int problems = red + yellow;

            if (res.Findings.Count == 0)
            {
                _status.Text = "没有创意工坊数据";
                _status.ForeColor = Ui.TextMain;
                _dotColor = Ui.TextFaint;
                _sub.Text = "这个 Steam 里没有任何 appworkshop_*.acf，可能没装带创意工坊的游戏。";
            }
            else if (red > 0)
            {
                _status.Text = "发现其他账号的订阅残留";
                _status.ForeColor = Color.FromArgb(255, 214, 222);
                _dotColor = Ui.Danger;
                _sub.Text = staged > 0
                    ? "这些内容不是你的订阅，却被 Steam 当成你的任务在下。修复后即可停止重复下载。"
                    : "这些内容不是你的订阅。清理后 Steam 不会再把它们排进你的下载队列。";
            }
            else if (yellow > 0)
            {
                _status.Text = "有残留，但没发现他人订阅";
                _status.ForeColor = Color.FromArgb(255, 234, 200);
                _dotColor = Ui.Warn;
                _sub.Text = staged > 0
                    ? "存在暂存目录，可以顺手清掉。"
                    : "存在当前账号的待下载项；若这些实际是别人的订阅，请改右上角「账号 ID」后重新扫描。";
            }
            else
            {
                _status.Text = "一切正常";
                _status.ForeColor = Color.FromArgb(206, 250, 234);
                _dotColor = Ui.Ok;
                _sub.Text = "没有发现其他账号的订阅残留，暂存区也是干净的。";
            }

            if (res.Loops.Count > 0)
                _sub.Text += "  另检测到下载循环，建议修复。";

            _pillIssues.Text = problems + " 处问题";
            _pillIssues.Tint = problems > 0 ? (red > 0 ? Ui.Danger : Ui.Warn) : Ui.Ok;

            _pillForeign.Text = "他人订阅 " + foreign;
            _pillForeign.Tint = foreign > 0 ? Ui.Danger : Ui.TextDim;

            _pillSpace.Text = staged > 0
                ? "可释放 " + (staged / 1024.0 / 1024 / 1024).ToString("F2") + " GB"
                : "暂存 0 GB";
            _pillSpace.Tint = staged > 0 ? Ui.Accent : Ui.TextDim;

            _pillIssues.Visible = _pillForeign.Visible = _pillSpace.Visible = res.Findings.Count > 0;
            _heroCard.Invalidate();
        }

        // ---------------- 修复 ----------------

        private async void RunFix()
        {
            if (_last == null) return;

            string accText = _account.Text.Trim();
            var keep = new HashSet<string>();
            if (accText.Length > 0)
            {
                List<string> parsed = SteamEnv.ParseAccountIds(accText);
                if (parsed.Count == 0)
                {
                    MessageBox.Show(this,
                        "右上角「账号 ID」格式无效。\n\n请填写纯数字的 32 位 Steam 账号 ID（或 17 位 SteamID64），多个账号可用逗号分隔。",
                        "账号 ID 无效", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                foreach (string id in parsed) keep.Add(id);
            }
            else if (_last.KeepIds != null)
            {
                foreach (string id in _last.KeepIds) keep.Add(id);
            }

            if (keep.Count == 0)
            {
                MessageBox.Show(this,
                    "无法确定当前登录的 Steam 账号 ID，修复有误删风险。\n\n" +
                    "请在右上角「账号 ID」里手动填写：\n" +
                    "Steam 目录下 userdata 文件夹里那个纯数字目录名。",
                    "缺少账号 ID", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_last.KeepIds != null && !keep.SetEquals(_last.KeepIds))
            {
                MessageBox.Show(this,
                    "你修改了右上角的「账号 ID」，当前列表还是旧账号的扫描结果。\n\n请先点击「重新扫描」确认结果后再执行修复。",
                    "请先重新扫描", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var targets = new List<Finding>();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var f = row.Tag as Finding;
                if (f == null || !f.Actionable) continue;

                object v = row.Cells["chk"].Value;
                if (v is bool && (bool)v) targets.Add(f);
            }

            if (targets.Count == 0)
            {
                MessageBox.Show(this, "没有勾选需要修复的项。\n\n只有「含他人订阅」或「暂存残留」的行才可修复。",
                    "无可修复项", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int entries = targets.Sum(x => x.ForeignPending);
            long stagedBytes = targets.Sum(x => x.StagedBytes);

            string msg = string.Format(
                "将要执行：\n\n" +
                "  • 处理 {0} 个创意工坊库\n" +
                "  • 移除 {1} 条不属于你的订阅记录\n" +
                "  • 删除暂存目录，释放约 {2} GB\n\n" +
                "安全说明：\n" +
                "  • 修改前会自动备份 acf 文件\n" +
                "  • 只删「未安装 + 非本账号」的条目\n" +
                "  • 已安装的壁纸一律不动\n" +
                "  • 需要先关闭 Steam\n\n" +
                "继续吗？",
                targets.Count, entries, (stagedBytes / 1024.0 / 1024 / 1024).ToString("F1"));

            if (MessageBox.Show(this, msg, "确认修复", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            SetBusy(true);
            Log("");
            Log("=== 开始修复 ===");

            if (SteamEnv.IsSteamRunning())
            {
                Log("Steam 正在运行，尝试自动关闭…");
                bool ok = await Task.Run(() => SteamEnv.ShutdownSteam(25000));
                if (!ok)
                {
                    Log("无法关闭 Steam，请手动退出后重试。");
                    MessageBox.Show(this, "无法关闭 Steam。\n请右键托盘图标 → 退出，然后重试。",
                        "需要关闭 Steam", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SetBusy(false);
                    return;
                }
                await Task.Delay(1500);
                Log("Steam 已关闭。");
            }

            FixReport rep = await Task.Run(() => Fixer.Fix(targets, keep, m => InvokeLog(m)));

            _lastBackups.Clear();
            _lastBackups.AddRange(rep.Backups);

            Log("");
            Log("=== 修复完成 ===");
            Log(string.Format("处理库文件: {0} 个", rep.AcfsFixed));
            Log(string.Format("移除条目  : {0} 条", rep.EntriesRemoved));
            Log(string.Format("释放空间  : {0:N2} GB", rep.BytesFreed / 1024.0 / 1024 / 1024));

            foreach (string e in rep.Errors) Log("错误: " + e);

            SetBusy(false);

            if (rep.Errors.Count == 0)
            {
                MessageBox.Show(this,
                    string.Format("修复完成。\n\n移除条目：{0} 条\n释放空间：{1:N2} GB\n\n备份已保存在原 acf 同目录下。\n\n建议现在启动 Steam，确认下载页不再出现这些内容。",
                        rep.EntriesRemoved, rep.BytesFreed / 1024.0 / 1024 / 1024),
                    "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (MessageBox.Show(this, "现在启动 Steam 吗？", "启动 Steam",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "steam://open/main",
                            UseShellExecute = true
                        });
                        Log("已请求启动 Steam。");
                    }
                    catch (Exception ex) { Log("启动失败: " + ex.Message); }
                }
            }

            RunScan();
        }

        // ---------------- 辅助 ----------------

        // 无头自测：跑一次完整扫描 + 填充表格（窗口不显示），用于验证 UI 代码路径
        public string HeadlessPopulate()
        {
            _grid.Rows.Clear();
            _log.Clear();
            ScanResult res = Scanner.Scan(_account.Text.Trim(), _onlyWpe.Checked ? 431960L : 0L);
            ApplyScanResult(res);

            PerformLayout();
            _root.PerformLayout();
            _footer.PerformLayout();
            _heroCard.PerformLayout();
            _listCard.PerformLayout();

            int colSum = 0;
            foreach (DataGridViewColumn c in _grid.Columns) colSum += c.Width;

            string geo = string.Format(
                "client  = {0}x{1}\r\n" +
                "hero    = L{2} T{3} W{4} H{5}\r\n" +
                "list    = L{6} T{7} W{8} H{9}\r\n" +
                "grid    = L{10} T{11} W{12} H{13}\r\n" +
                "footer  = L{14} T{15} W{16} H{17}\r\n" +
                "logCard = W{18} H{19}   actionCard = W{20} H{21}\r\n" +
                "columns = {22} 列, 宽度合计 {23} / 可用 {24}",
                ClientSize.Width, ClientSize.Height,
                _heroCard.Left, _heroCard.Top, _heroCard.Width, _heroCard.Height,
                _listCard.Left, _listCard.Top, _listCard.Width, _listCard.Height,
                _grid.Left, _grid.Top, _grid.Width, _grid.Height,
                _footer.Left, _footer.Top, _footer.Width, _footer.Height,
                _logCard.Width, _logCard.Height, _actionCard.Width, _actionCard.Height,
                _grid.Columns.Count, colSum, _grid.ClientSize.Width);

            var rows = new List<string>();
            foreach (DataGridViewRow r in _grid.Rows)
            {
                rows.Add(string.Join(" | ",
                    r.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value)).ToArray()));
            }

            return string.Format(
                "ROWS={0}\r\nBANNER={1}\r\nSUB={2}\r\nPILLS=[{3}] [{4}] [{5}]\r\nLOG_LINES={6}\r\n--- geo ---\r\n{7}\r\n--- grid ---\r\n{8}",
                _grid.Rows.Count, _status.Text, _sub.Text,
                _pillIssues.Text, _pillForeign.Text, _pillSpace.Text,
                _log.Lines.Length, geo, string.Join("\r\n", rows.ToArray()));
        }


        public string HeadlessBackupProbe()
        {
            string dir, file;
            ResolveBackupTarget(out dir, out file);
            return "dir    = " + (dir == null ? "(null)" : dir) + "\r\n" +
                   "file   = " + (file == null ? "(null)" : file) + "\r\n" +
                   "exists = " + (dir != null && System.IO.Directory.Exists(dir));
        }

        public string HeadlessRevealTest()
        {
            string dir, file;
            ResolveBackupTarget(out dir, out file);
            if (dir == null) return "no target";
            return "would copy dir = " + dir + "\r\nlatest backup = " + (file == null ? "(none)" : file);
        }

        private void InvokeLog(string s)
        {
            if (InvokeRequired) BeginInvoke(new Action<string>(InvokeLog), s);
            else Log(s);
        }

        private void Log(string line)
        {
            _log.AppendText(line + Environment.NewLine);
        }

        private static string Gb(long bytes)
        {
            if (bytes <= 0) return "-";
            return (bytes / 1024.0 / 1024 / 1024).ToString("F2") + " GB";
        }

        private void SetBusy(bool busy)
        {
            _btnFix.Enabled = !busy;
            _btnScan.Enabled = !busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private void CopyReport()
        {
            if (_last == null) return;

            var sb = new StringBuilder();
            sb.AppendLine("WallpaperEngine-download-Fix 体检报告");
            sb.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Steam: " + (_last.SteamRoot ?? "?"));
            sb.AppendLine("账号: " + (_last.AccountId ?? "?"));
            sb.AppendLine();

            foreach (Finding f in _last.Findings.OrderByDescending(x => x.Severity))
            {
                sb.AppendLine(string.Format("[{0}] {1} (appid {2})", f.Status, f.GameName, f.AppId));
                sb.AppendLine("  库: " + f.Library);
                sb.AppendLine(string.Format("  详情项 {0} / 待下载 {1} / 他人订阅 {2} / 待下 {3} / 暂存 {4}",
                    f.Details, f.Pending, f.ForeignPending, Gb(f.PendingBytes), Gb(f.StagedBytes)));
                foreach (var kv in f.ForeignAccounts)
                    sb.AppendLine("  外账号 " + kv.Key + " -> " + kv.Value + " 项");
                sb.AppendLine();
            }

            foreach (LoopInfo li in _last.Loops)
            {
                sb.AppendLine(string.Format("循环修复: {0} ({1}/{2} 文件损坏 x{3})",
                    li.ContentPath, li.Found, li.Total, li.Times));
            }

            if (sb.Length > 0)
            {
                Clipboard.SetText(sb.ToString());
                Log("报告已复制到剪贴板。");
            }
        }

        private void ResolveBackupTarget(out string dir, out string file)
        {
            dir = null;
            file = null;

            // 1) 本次会话修复时生成的备份
            if (_lastBackups.Count > 0)
            {
                file = _lastBackups[_lastBackups.Count - 1];
                if (File.Exists(file)) dir = Path.GetDirectoryName(file);
                else file = null;
            }

            // 2) 在所有已知库里找最新的 .bak
            if (dir == null)
            {
                var libs = new List<string>();
                if (_last != null)
                {
                    foreach (Finding f in _last.Findings)
                        if (!libs.Contains(f.Library)) libs.Add(f.Library);
                }
                foreach (string l in SteamEnv.Libraries(SteamEnv.Root()))
                    if (!libs.Contains(l)) libs.Add(l);

                DateTime newest = DateTime.MinValue;
                foreach (string lib in libs)
                {
                    string ws = Path.Combine(lib, @"steamapps\workshop");
                    if (!Directory.Exists(ws)) continue;

                    string[] baks;
                    try { baks = Directory.GetFiles(ws, "appworkshop_*.acf.*.bak"); }
                    catch { continue; }

                    foreach (string b in baks)
                    {
                        DateTime t;
                        try { t = File.GetLastWriteTime(b); } catch { continue; }
                        if (t > newest) { newest = t; file = b; dir = ws; }
                    }
                }
            }

            // 3) 没有备份就退回到 workshop 目录
            if (dir == null && _last != null)
            {
                foreach (Finding f in _last.Findings)
                {
                    string ws = Path.Combine(f.Library, @"steamapps\workshop");
                    if (Directory.Exists(ws)) { dir = ws; break; }
                }
            }
        }

        // ---------------- 壁纸明细页 ----------------

        private void BuildItemsPage()
        {
            _itemsPage.ColumnCount = 1;
            _itemsPage.RowCount = 3;
            _itemsPage.Padding = new Padding(18, 16, 18, 14);
            _itemsPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _itemsPage.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));
            _itemsPage.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _itemsPage.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));

            // 顶部：返回 + 标题 + 筛选/排序
            var head = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

            _btnBack.Text = "← 返回概览";
            _btnBack.Size = new Size(120, 34);
            _btnBack.Location = new Point(0, 22);
            _btnBack.Click += (s, e) => BackToOverview();
            head.Controls.Add(_btnBack);

            _itemsTitle.Text = "壁纸明细";
            _itemsTitle.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
            _itemsTitle.ForeColor = Ui.TextMain;
            _itemsTitle.BackColor = Color.Transparent;
            _itemsTitle.AutoSize = true;
            _itemsTitle.Location = new Point(140, 14);

            _itemsSummary.Text = "";
            _itemsSummary.Font = new Font("Microsoft YaHei UI", 8.5F);
            _itemsSummary.ForeColor = Ui.TextDim;
            _itemsSummary.BackColor = Color.Transparent;
            _itemsSummary.AutoSize = true;
            _itemsSummary.Location = new Point(142, 52);

            head.Controls.Add(_itemsTitle);
            head.Controls.Add(_itemsSummary);

            var filters = new TableLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 420,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 16, 0, 0)
            };
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
            filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));

            var l1 = new Label { Text = "筛选", ForeColor = Ui.TextFaint, BackColor = Color.Transparent, AutoSize = true, Margin = new Padding(0, 0, 0, 0) };
            var l2 = new Label { Text = "排序", ForeColor = Ui.TextFaint, BackColor = Color.Transparent, AutoSize = true, Margin = new Padding(8, 0, 0, 0) };

            _itemFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            _itemFilter.FlatStyle = FlatStyle.Flat;
            _itemFilter.Items.AddRange(new object[] { "全部条目", "仅他人订阅", "仅我的订阅", "仅已安装" });
            _itemFilter.SelectedIndex = 0;
            _itemFilter.Dock = DockStyle.Fill;
            _itemFilter.Margin = new Padding(0, 4, 8, 0);
            _itemFilter.SelectedIndexChanged += (s, e) => ApplyItemsFilter();

            _itemSort.DropDownStyle = ComboBoxStyle.DropDownList;
            _itemSort.FlatStyle = FlatStyle.Flat;
            _itemSort.Items.AddRange(new object[] { "大小 大→小", "大小 小→大", "名称 A-Z", "归属账号" });
            _itemSort.SelectedIndex = 0;
            _itemSort.Dock = DockStyle.Fill;
            _itemSort.Margin = new Padding(8, 4, 0, 0);
            _itemSort.SelectedIndexChanged += (s, e) => ApplyItemsFilter();

            filters.Controls.Add(l1, 0, 0);
            filters.Controls.Add(l2, 1, 0);
            filters.Controls.Add(_itemFilter, 0, 1);
            filters.Controls.Add(_itemSort, 1, 1);
            head.Controls.Add(filters);

            _itemsPage.Controls.Add(head, 0, 0);

            // 表格
            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            BuildItemsList();
            gridHost.Controls.Add(_itemsList);

            var card = new GlassPanel { Radius = 8, ShadowDepth = 10 };
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 0, 10);
            card.Padding = new Padding(16, 14, 16, 16);
            card.Controls.Add(gridHost);
            _itemsPage.Controls.Add(card, 0, 1);

            // 底部操作
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 0, 0)
            };

            _btnItemDeleteForeign.Text = "一键删除他人壁纸";
            _btnItemDeleteForeign.Size = new Size(160, 38);
            _btnItemDeleteForeign.Margin = new Padding(8, 0, 0, 0);
            _btnItemDeleteForeign.Click += (s, e) => DeleteForeignItems();

            _btnItemDelete.Text = "删除选中";
            _btnItemDelete.Size = new Size(110, 38);
            _btnItemDelete.Margin = new Padding(8, 0, 0, 0);
            _btnItemDelete.Click += (s, e) => DeleteCheckedItems();

            _btnItemConvert.Text = "转换为我的";
            _btnItemConvert.Size = new Size(120, 38);
            _btnItemConvert.Margin = new Padding(8, 0, 0, 0);
            _btnItemConvert.Click += (s, e) => ConvertCheckedItems();

            _btnItemFolder.Text = "打开文件夹";
            _btnItemFolder.Size = new Size(110, 38);
            _btnItemFolder.Margin = new Padding(8, 0, 0, 0);
            _btnItemFolder.Click += (s, e) => OpenItemFolder();

            _btnItemPreview.Text = "预览";
            _btnItemPreview.Size = new Size(80, 38);
            _btnItemPreview.Margin = new Padding(8, 0, 0, 0);
            _btnItemPreview.Click += (s, e) => PreviewCurrentItem();

            actions.Controls.Add(_btnItemDeleteForeign);
            actions.Controls.Add(_btnItemDelete);
            actions.Controls.Add(_btnItemConvert);
            actions.Controls.Add(_btnItemFolder);
            actions.Controls.Add(_btnItemPreview);
            _itemsPage.Controls.Add(actions, 0, 2);
        }

        private void BuildItemsList()
        {
            _itemsList.Dock = DockStyle.Fill;
            _itemsList.MyAccount = AccountId();
            _itemsList.ItemActivated += (s, e) => PreviewCurrentItem();
        }

        private static Image LoadThumb(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var src = Image.FromStream(fs))
                {
                    int w = 120, h = 68;
                    var bmp = new Bitmap(w, h);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.Clear(Color.FromArgb(10, 16, 28));

                        double scale = Math.Min((double)w / src.Width, (double)h / src.Height);
                        int dw = Math.Max(1, (int)(src.Width * scale));
                        int dh = Math.Max(1, (int)(src.Height * scale));
                        g.DrawImage(src, (w - dw) / 2, (h - dh) / 2, dw, dh);
                    }
                    return bmp;
                }
            }
            catch { return null; }
        }

        private int _thumbGen;

        /// <summary>后台顺序解码所有缩略图，避免滚动时在 UI 线程解图</summary>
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
                    lock (_itemsList.Thumbs) { exists = _itemsList.Thumbs.ContainsKey(it.Id); }

                    if (!exists)
                    {
                        Image img = LoadThumb(it.PreviewPath);
                        if (gen != _thumbGen) return;
                        lock (_itemsList.Thumbs) { _itemsList.Thumbs[it.Id] = img; }
                    }

                    if (++n % 8 == 0)
                    {
                        if (gen != _thumbGen) return;
                        try { BeginInvoke(new Action(() => _itemsList.RefreshThumbs())); }
                        catch { return; }
                    }
                }

                try { BeginInvoke(new Action(() => _itemsList.RefreshThumbs())); }
                catch { }
            });
        }
        private string AccountId()
        {
            string raw = _account.Text.Trim();
            if (raw.Length > 0)
            {
                List<string> parsed = SteamEnv.ParseAccountIds(raw);
                if (parsed.Count > 0) return string.Join(",", parsed.ToArray());
            }
            if (_last != null && !string.IsNullOrEmpty(_last.AccountId)) return _last.AccountId;
            return "";
        }

        private void ShowItems(Finding f)
        {
            if (f == null) return;

            _itemsFinding = f;
            _itemsChanged = false;
            lock (_itemsList.Thumbs) { _itemsList.Thumbs.Clear(); }
            _itemsList.MyAccount = AccountId();
            _items = ItemScanner.Scan(f);

            _itemsTitle.Text = "壁纸明细 · " + f.GameName + "（appid " + f.AppId + "）";
            ApplyItemsFilter();

            _overviewPage.Visible = false;
            _itemsPage.Visible = true;
            _itemsPage.BringToFront();

            StartThumbLoader();
        }

        private void BackToOverview()
        {
            _itemsPage.Visible = false;
            _overviewPage.Visible = true;

            if (_itemsChanged) RunScan();
        }

        private void ApplyItemsFilter()
        {
            if (_itemsFinding == null) return;

            IEnumerable<WorkshopItem> q = _items;
            string me = AccountId();

            switch (_itemFilter.SelectedIndex)
            {
                case 1: q = q.Where(x => !string.IsNullOrEmpty(x.SubscribedBy) && !x.IsMine(me)); break;
                case 2: q = q.Where(x => x.IsMine(me)); break;
                case 3: q = q.Where(x => x.OnDisk); break;
            }

            switch (_itemSort.SelectedIndex)
            {
                case 1: q = q.OrderBy(x => x.SizeBytes); break;
                case 2: q = q.OrderBy(x => x.DisplayTitle, StringComparer.CurrentCulture); break;
                case 3: q = q.OrderBy(x => x.IsMine(me) ? "0" : "1").ThenBy(x => x.SubscribedBy).ThenByDescending(x => x.SizeBytes); break;
                default: q = q.OrderByDescending(x => x.SizeBytes); break;
            }

            var rows = q.ToList();

            _itemsList.MyAccount = me;
            _itemsList.SetItems(rows);

            int foreign = rows.Count(x => !string.IsNullOrEmpty(x.SubscribedBy) && !x.IsMine(me));
            _itemsSummary.Text = string.Format(
                "{0} 个条目 · 合计 {1} · 他人订阅 {2} 个 · 已安装 {3} 个",
                rows.Count, H.Gb(rows.Sum(x => x.SizeBytes)), foreign, rows.Count(x => x.OnDisk));
        }

        private WorkshopItem CurrentItem()
        {
            return _itemsList.Selected;
        }

        private List<WorkshopItem> CheckedItems()
        {
            return _itemsList.CheckedItems();
        }

        private void PreviewCurrentItem()
        {
            WorkshopItem it = CurrentItem();
            if (it == null) { MessageBox.Show(this, "请先选中一行。", "预览"); return; }

            if (string.IsNullOrEmpty(it.PreviewPath))
            {
                MessageBox.Show(this, "这个条目没有预览图。\n\n通常是因为它还没下载完成，磁盘上没有它的目录。",
                    "无预览", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var pv = new PreviewForm(it, AccountId()))
                pv.ShowDialog(this);
        }

        private void OpenItemFolder()
        {
            WorkshopItem it = CurrentItem();
            if (it == null) { MessageBox.Show(this, "请先选中一行。", "打开文件夹"); return; }

            if (!it.OnDisk)
            {
                MessageBox.Show(this, "磁盘上没有这个条目的目录。\n\n路径:\n" + it.Folder,
                    "目录不存在", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try { Process.Start(new ProcessStartInfo { FileName = it.Folder, UseShellExecute = true }); }
            catch (Exception ex)
            {
                try { Clipboard.SetText(it.Folder); } catch { }
                MessageBox.Show(this, "无法打开资源管理器：" + ex.Message + "\n\n路径已复制到剪贴板：\n" + it.Folder,
                    "打开失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ConvertCheckedItems()
        {
            List<WorkshopItem> sel = CheckedItems();
            if (sel.Count == 0) { MessageBox.Show(this, "请先勾选要转换的条目。", "没有选中"); return; }

            string me = AccountId();
            if (string.IsNullOrEmpty(me)) { MessageBox.Show(this, "无法确定你的账号 ID。", "缺少账号"); return; }

            string intro = "下面这些条目会被改成归属于你（" + me + "）。\n" +
                           "注意：这只修改本机 acf 里的记录，服务器端的订阅仍然属于原账号，\n" +
                           "Steam 校验时可能被改回去。";

            using (var dlg = new ConfirmListForm("转换为我的账号", intro, sel, me, "确认转换"))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }

            try
            {
                string backup;
                int n = ItemConverter.ConvertTo(_itemsFinding, sel, me, out backup);
                _itemsChanged = true;
                ShowItems(_itemsFinding);
                MessageBox.Show(this,
                    string.Format("已转换 {0} 条记录。\n\n备份：{1}", n, backup),
                    "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "转换失败：" + ex.Message, "出错了", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteCheckedItems()
        {
            List<WorkshopItem> sel = CheckedItems();
            if (sel.Count == 0) { MessageBox.Show(this, "请先勾选要删除的条目。", "没有选中"); return; }
            DeleteItems(sel, "删除选中的壁纸");
        }

        private void DeleteForeignItems()
        {
            string me = AccountId();
            List<WorkshopItem> sel = _items
                .Where(x => !string.IsNullOrEmpty(x.SubscribedBy) && !x.IsMine(me))
                .ToList();

            if (sel.Count == 0)
            {
                MessageBox.Show(this, "没有找到他人账号的壁纸。", "无需清理", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DeleteItems(sel, "一键删除他人壁纸");
        }

        private void DeleteItems(List<WorkshopItem> sel, string title)
        {
            string intro = "即将从 acf 中移除记录，并删除这些壁纸的磁盘目录。\n" +
                           "请确认列表里没有你自己的壁纸。";

            using (var dlg = new ConfirmListForm(title, intro, sel, AccountId(), "下一步"))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }

            // 二次确认：明确告知会删除文件且不可撤销
            if (MessageBox.Show(this,
                    string.Format("确认要删除这 {0} 个壁纸吗？\n\n会同时删除磁盘上的目录文件，操作不可撤销。\n如担心误删，请先点「取消」回到列表再核对一遍。", sel.Count),
                    "再次确认", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            if (SteamEnv.IsSteamRunning())
            {
                if (MessageBox.Show(this, "Steam 正在运行，删除可能失败。\n要先关闭 Steam 吗？",
                        "Steam 正在运行", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    if (!SteamEnv.ShutdownSteam(20000))
                    {
                        MessageBox.Show(this, "无法关闭 Steam，请手动退出后重试。", "需要关闭 Steam",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    System.Threading.Thread.Sleep(1200);
                }
            }

            try
            {
                ItemDeleteReport rep = ItemDeleter.Delete(_itemsFinding, sel, m => { });
                _itemsChanged = true;
                ShowItems(_itemsFinding);

                MessageBox.Show(this,
                    string.Format("完成。\n\n移除记录：{0} 条\n删除目录：{1} 个\n释放空间：{2}{3}",
                        rep.EntriesRemoved, rep.FoldersDeleted, H.Gb(rep.BytesFreed),
                        rep.Errors.Count > 0 ? "\n\n有 " + rep.Errors.Count + " 个目录删除失败（可能被占用）" : ""),
                    "删除完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "删除失败：" + ex.Message, "出错了", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenItems()
        {
            Finding f = null;
            if (_grid.CurrentRow != null) f = _grid.CurrentRow.Tag as Finding;
            if (f == null && _last != null && _last.Findings.Count > 0) f = _last.Findings[0];

            if (f == null)
            {
                MessageBox.Show(this, "还没有扫描到任何创意工坊库。", "无数据", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ShowItems(f);
        }

        public string HeadlessShowItems()
        {
            ScanResult res = Scanner.Scan("", 431960);
            if (res.Findings.Count == 0) return "no findings";

            SuppressAutoScan = true;
            _last = res;
            if (!string.IsNullOrEmpty(res.AccountId) && _account.Text.Trim().Length == 0)
                _account.Text = res.AccountId;

            ShowItems(res.Findings[0]);
            Application.DoEvents();
            return string.Format("items page shown: {0} rows, summary={1}",
                _itemsList.Items.Count, _itemsSummary.Text);
        }

        public void HeadlessScrollItems(float px)
        {
            _itemsList.ScrollBy(px);
            Application.DoEvents();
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
                sb.AppendLine(string.Format("     total={0}  installed={1}  onDisk={2}",
                    H.Gb(items.Sum(x => x.SizeBytes)),
                    items.Count(x => x.Installed),
                    items.Count(x => x.OnDisk)));

                foreach (WorkshopItem it in items.Take(4))
                {
                    sb.AppendLine(string.Format("     {0}  by={1,-12} {2,10}  {3,-6} {4}",
                        it.Id, it.SubscribedBy ?? "-", H.Gb(it.SizeBytes), it.StateText, it.DisplayTitle));
                }
            }
            return sb.ToString();
        }
        private void CopyBackupPath()
        {
            string dir, file;
            ResolveBackupTarget(out dir, out file);

            if (dir == null)
            {
                Log("没有找到备份目录（可能还没执行过修复）。");
                MessageBox.Show(this,
                    "还没找到备份目录。\n\n备份只在执行过「一键修复」之后才会生成，文件名形如：\n" +
                    "appworkshop_431960.acf.20261205_193000.bak",
                    "没有备份", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool copied;
            try
            {
                Clipboard.SetText(dir);
                copied = true;
            }
            catch (Exception ex)
            {
                copied = false;
                Log("复制到剪贴板失败: " + ex.Message);
            }

            if (copied)
            {
                Log("已复制备份目录: " + dir);
                ShowToast("已复制 ✓");
            }
            else
            {
                Log("无法写入剪贴板，目录: " + dir);
                MessageBox.Show(this,
                    "复制到剪贴板失败。\n\n目录：\n" + dir,
                    "复制失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowToast(string text)
        {
            _btnDir.Text = text;
            _toast.Stop();
            _toast.Start();
        }

        private void ShowAbout()
        {
            using (var d = new DeclForm(false))
                d.ShowDialog(this);
        }
    }
}
