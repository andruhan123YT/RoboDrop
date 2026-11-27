using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RoboDrop
{
    static class Ui
    {
        public static readonly Color Surface = Color.White;
        public static readonly Color Footer = Color.FromArgb(0xF1, 0xF5, 0xF9);
        public static readonly Color Border = Color.FromArgb(0xE2, 0xE8, 0xF0);
        public static readonly Color Fg = Color.FromArgb(0x0F, 0x17, 0x2A);
        public static readonly Color Muted = Color.FromArgb(0x5B, 0x66, 0x77);
        public static readonly Color Primary = Color.FromArgb(0x1D, 0x4E, 0xD8);
        public static readonly Color Danger = Color.FromArgb(0xB9, 0x1C, 0x1C);

        public const int Pad = 18;
        public const int Gap = 8;

        public static Font Base() => new Font("Segoe UI", 9f);
        public static Font Head() => new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static Font Big() => new Font("Segoe UI", 15f, FontStyle.Bold);
        public static Font Small() => new Font("Segoe UI", 8.25f);

        public static Label Text(Control host, int x, int y, int w, int h, string s, Font f, Color c)
        {
            var l = new Label
            {
                Bounds = new Rectangle(x, y, w, h),
                Text = s,
                Font = f,
                ForeColor = c,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            host.Controls.Add(l);
            return l;
        }

        public static Button Btn(Control host, int x, int y, int w, int h, string s)
        {
            var b = new Button
            {
                Bounds = new Rectangle(x, y, w, h),
                Text = s,
                FlatStyle = FlatStyle.System,
                UseVisualStyleBackColor = true
            };
            host.Controls.Add(b);
            return b;
        }

        public static Panel Strip(Control host, int y, int w, int h)
        {
            var p = new Panel
            {
                Bounds = new Rectangle(0, y, w, h),
                BackColor = Footer
            };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, 0, 0, p.Width, 0);
            };
            host.Controls.Add(p);
            return p;
        }

        static Icon _appIcon;
        static bool _iconTried;

        public static Icon AppIcon()
        {
            if (_iconTried) return _appIcon;
            _iconTried = true;
            try
            {
                _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { _appIcon = null; }
            return _appIcon;
        }

        public static void Brand(Form f)
        {
            try
            {
                Icon ic = AppIcon();
                if (ic != null) f.Icon = ic;
            }
            catch { }
        }
    }

    static class AppSettings
    {
        public const int MinThreads = 1;
        public const int MaxThreads = 128;
        public const int DefaultThreads = 64;

        public static int Threads = DefaultThreads;

        public static string Folder()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RoboDrop");
        }

        public static string FilePath() { return Path.Combine(Folder(), "settings.json"); }

        public static void Load()
        {
            try
            {
                string p = FilePath();
                if (!File.Exists(p)) return;
                Threads = Clamp(ReadInt(File.ReadAllText(p), "threads", DefaultThreads));
            }
            catch { Threads = DefaultThreads; }
        }

        public static bool Save()
        {
            try
            {
                Directory.CreateDirectory(Folder());
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"threads\": " + Clamp(Threads).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("}");
                File.WriteAllText(FilePath(), sb.ToString(), new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }

        public static int Clamp(int v)
        {
            if (v < MinThreads) return MinThreads;
            if (v > MaxThreads) return MaxThreads;
            return v;
        }

        static int ReadInt(string json, string key, int fallback)
        {
            if (string.IsNullOrEmpty(json)) return fallback;
            int i = json.IndexOf("\"" + key + "\"", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return fallback;
            i = json.IndexOf(':', i);
            if (i < 0) return fallback;
            i++;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '"')) i++;
            int start = i;
            if (i < json.Length && (json[i] == '-' || json[i] == '+')) i++;
            while (i < json.Length && char.IsDigit(json[i])) i++;
            int val;
            if (i > start && int.TryParse(json.Substring(start, i - start), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out val)) return val;
            return fallback;
        }

        public static string Advice(int n)
        {
            if (n <= 4) return "Best for hard drives (HDD), USB sticks and network shares.";
            if (n <= 16) return "Balanced. Safe default for unknown or mixed drives.";
            if (n <= 64) return "Best for SSD drives. Fast on folders with many small files.";
            return "Maximum throughput for NVMe SSDs. May saturate slower drives.";
        }
    }

    static class Taskbar
    {
        public const int NoProgress = 0, Indeterminate = 1, Normal = 2, Error = 4, Paused = 8;

        [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList3
        {
            void HrInit();
            void AddTab(IntPtr hwnd);
            void DeleteTab(IntPtr hwnd);
            void ActivateTab(IntPtr hwnd);
            void SetActiveAlt(IntPtr hwnd);
            void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool full);
            void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
            void SetProgressState(IntPtr hwnd, int flags);
        }

        [ComImport, Guid("56fdf344-fd6d-11d0-958a-006097c9a090"),
         ClassInterface(ClassInterfaceType.None)]
        class TaskbarInstance { }

        static ITaskbarList3 _api;
        static bool _tried;

        static void Init()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                if (Environment.OSVersion.Version >= new Version(6, 1))
                {
                    ITaskbarList3 t = (ITaskbarList3)new TaskbarInstance();
                    t.HrInit();
                    _api = t;
                }
            }
            catch { _api = null; }
        }

        public static void State(IntPtr hwnd, int flags)
        {
            Init();
            if (_api == null || hwnd == IntPtr.Zero) return;
            try { _api.SetProgressState(hwnd, flags); }
            catch { }
        }

        public static void Value(IntPtr hwnd, double frac)
        {
            Init();
            if (_api == null || hwnd == IntPtr.Zero) return;
            if (frac < 0) frac = 0;
            if (frac > 1) frac = 1;
            try { _api.SetProgressValue(hwnd, (ulong)(frac * 1000.0), 1000UL); }
            catch { }
        }
    }

    static class SelfHeal
    {
        const string Clsid = "{7B2E9C41-5D3A-4F18-9A6C-2E4B8D7F1C05}";

        public static void Run()
        {
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                string dll = Path.Combine(dir, "RoboDropShell.dll");
                if (!File.Exists(dll)) return;

                Fix(Registry.CurrentUser, dll);
                Fix(Registry.LocalMachine, dll);
            }
            catch { }
        }

        static void Fix(RegistryKey hive, string dll)
        {
            string sub = @"Software\Classes\CLSID\" + Clsid + @"\InprocServer32";
            try
            {
                using (RegistryKey k = hive.OpenSubKey(sub, true))
                {
                    if (k == null) return;
                    string cur = k.GetValue(null) as string;
                    if (cur == null) return;
                    if (string.Equals(cur, dll, StringComparison.OrdinalIgnoreCase)) return;
                    if (File.Exists(cur)) return;

                    k.SetValue(null, dll, RegistryValueKind.String);
                }
            }
            catch { }
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            SelfHeal.Run();
            AppSettings.Load();

            string dst = null;
            bool move = false;
            List<string> src = new List<string>();
            int mode = 0; // 0=none 1=dst 2=src

            // The shell extension sends "D:\" for a drive-root drop target. The CRT
            // argv rules read \" as an escaped quote and glue the rest of the line
            // into one argument, so parse the raw command line instead.
            List<string> argv = SplitCommandLine(Environment.CommandLine);
            foreach (string a in argv)
            {
                if (a == "--dst") { mode = 1; continue; }
                if (a == "--src") { mode = 2; continue; }
                if (a == "--move") { move = true; continue; }
                if (a == "--copy") { move = false; continue; }
                if (mode == 1) { dst = a; mode = 0; }
                else if (mode == 2) { src.Add(a); }
            }

            if (argv.Count == 0)
            {
                Application.Run(new SettingsForm());
                return 0;
            }
            if (string.IsNullOrEmpty(dst) || src.Count == 0)
            {
                MessageBox.Show("Could not read source and destination from the command line:\n\n" +
                    Environment.CommandLine, "RoboDrop", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 2;
            }

            bool sameDrive = false;
            if (move && src.Count > 0 && !string.IsNullOrEmpty(dst))
            {
                try
                {
                    string dstRoot = Path.GetPathRoot(Path.GetFullPath(dst));
                    sameDrive = true;
                    foreach (string s in src)
                    {
                        string srcRoot = Path.GetPathRoot(Path.GetFullPath(s));
                        if (!string.Equals(srcRoot, dstRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            sameDrive = false;
                            break;
                        }
                    }
                }
                catch { sameDrive = false; }
            }

            bool hasConflicts = false;
            if (sameDrive)
            {
                foreach (string s in src)
                {
                    try
                    {
                        string name = Path.GetFileName(s.TrimEnd('\\'));
                        string target = Path.Combine(dst, name);
                        if (Directory.Exists(target) || File.Exists(target))
                        {
                            hasConflicts = true;
                            break;
                        }
                    }
                    catch { }
                }
            }

            bool useFastPath = sameDrive && !hasConflicts;
            if (sameDrive && hasConflicts)
            {
                DialogResult r = MessageBox.Show(
                    "Some items already exist in the destination.\n\n" +
                    "Yes: Overwrite existing files (fast)\n" +
                    "No: Skip existing files (uses robocopy)\n" +
                    "Cancel: Stop the operation",
                    "File Conflict — RoboDrop",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (r == DialogResult.Cancel) return 1;
                if (r == DialogResult.No) useFastPath = false;
                else useFastPath = true;
            }

            foreach (string s in src)
            {
                try
                {
                    string full = Path.GetFullPath(s).TrimEnd('\\');
                    string fdst = Path.GetFullPath(dst).TrimEnd('\\');
                    if (string.Equals(full, fdst, StringComparison.OrdinalIgnoreCase) ||
                        fdst.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show("Cannot move a folder into itself:\n" + s,
                            "RoboDrop", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return 2;
                    }
                }
                catch { }
            }

            MainForm f = new MainForm(src, dst, move, useFastPath);
            Application.Run(f);
            return f.ExitStatus;
        }

        // Windows paths cannot contain '"', so a quoted token simply runs to the
        // next quote and backslashes are always literal. The first token (exe) is dropped.
        static List<string> SplitCommandLine(string cmd)
        {
            List<string> tokens = new List<string>();
            int i = 0, n = cmd.Length;
            while (i < n)
            {
                while (i < n && char.IsWhiteSpace(cmd[i])) i++;
                if (i >= n) break;
                int end;
                if (cmd[i] == '"')
                {
                    end = cmd.IndexOf('"', i + 1);
                    if (end < 0) end = n;
                    tokens.Add(cmd.Substring(i + 1, end - i - 1));
                    i = end + 1;
                }
                else
                {
                    end = i;
                    while (end < n && !char.IsWhiteSpace(cmd[end])) end++;
                    tokens.Add(cmd.Substring(i, end - i));
                    i = end;
                }
            }
            if (tokens.Count > 0) tokens.RemoveAt(0);
            return tokens;
        }
    }

    public enum Conflict { Cancel, Overwrite, Skip }

    struct MoveItem
    {
        public string Src;
        public string Dst;
        public long Size;
        public bool IsDirectory;
    }

    public class MainForm : Form
    {
        readonly List<string> _src;
        readonly string _dst;
        readonly bool _move;
        readonly bool _fastMove;

        ProgressBar _bar;
        Label _lblTitle, _lblDest, _lblPercent, _lblCurrent, _lblFiles, _lblSpeed;
        Button _btnCancel, _btnSettings;
        Thread _worker;
        volatile bool _cancel;
        volatile Process _proc;
        long _jobBaseBytes;
        long _shownBytes;

        [StructLayout(LayoutKind.Sequential)]
        struct IoCounters
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);

        long _totalFiles, _totalBytes;
        long _doneFiles, _doneBytes;
        volatile string _current = "";
        Conflict _conflict = Conflict.Overwrite;
        Stopwatch _sw = new Stopwatch();
        System.Windows.Forms.Timer _ui;

        readonly List<string> _errors = new List<string>();
        long _errorCount;
        int _worstCode;
        bool _pendingReason;
        readonly object _errLock = new object();

        int _lastShownPercent = -1;

        public int ExitStatus = 0;

        public MainForm(List<string> src, string dst, bool move, bool fastMove)
        {
            _src = src; _dst = dst; _move = move; _fastMove = fastMove;
            Build();
        }

        void Build()
        {
            Text = (_move ? "Moving" : "Copying") + " - RoboDrop";
            ClientSize = new Size(560, 220);
            Ui.Brand(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            Font = Ui.Base();
            BackColor = Ui.Surface;
            ForeColor = Ui.Fg;

            int w = ClientSize.Width;
            int inner = w - Ui.Pad * 2;

            _lblTitle = Ui.Text(this, Ui.Pad, 16, inner - 120, 22,
                _move ? "Preparing to move..." : "Preparing to copy...", Ui.Head(), Ui.Fg);

            _lblPercent = Ui.Text(this, w - Ui.Pad - 110, 10, 110, 30, "", Ui.Big(), Ui.Primary);
            _lblPercent.TextAlign = ContentAlignment.MiddleRight;

            _lblDest = Ui.Text(this, Ui.Pad, 40, inner, 18,
                "To  " + _dst, Ui.Small(), Ui.Muted);

            _bar = new ProgressBar();
            _bar.SetBounds(Ui.Pad, 66, inner, 18);
            _bar.Style = ProgressBarStyle.Marquee;
            _bar.MarqueeAnimationSpeed = 30;
            Controls.Add(_bar);

            _lblCurrent = Ui.Text(this, Ui.Pad, 92, inner, 18,
                "Scanning files...", Ui.Small(), Ui.Muted);

            _lblFiles = Ui.Text(this, Ui.Pad, 116, inner, 18, "", Ui.Base(), Ui.Fg);
            _lblSpeed = Ui.Text(this, Ui.Pad, 136, inner, 18, "", Ui.Small(), Ui.Muted);

            Panel strip = Ui.Strip(this, 164, w, ClientSize.Height - 164);

            _btnSettings = Ui.Btn(strip, Ui.Pad, 13, 100, 30, "&Settings...");
            _btnSettings.Click += delegate { OpenSettings(); };

            _btnCancel = Ui.Btn(strip, w - Ui.Pad - 110, 13, 110, 30, "Cancel");
            _btnCancel.Click += delegate { DoCancel(); };
            CancelButton = _btnCancel;

            _ui = new System.Windows.Forms.Timer();
            _ui.Interval = 250;
            _ui.Tick += delegate { RefreshUi(); };

            Shown += delegate
            {
                Taskbar.State(Handle, Taskbar.Indeterminate);
                Start();
            };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                Taskbar.State(Handle, Taskbar.NoProgress);
                if (_worker != null && _worker.IsAlive) { DoCancel(); }
            };
        }

        void OpenSettings()
        {
            using (SettingsForm f = new SettingsForm(true))
                f.ShowDialog(this);
        }

        void DoCancel()
        {
            if (_cancel) return;
            _cancel = true;
            _btnCancel.Enabled = false;
            _btnCancel.Text = "Cancelling...";
            _lblCurrent.Text = "Stopping robocopy...";
            Taskbar.State(Handle, Taskbar.Paused);
            try { if (_proc != null && !_proc.HasExited) _proc.Kill(); }
            catch { }
        }

        void Start()
        {
            _worker = new Thread(Run);
            _worker.IsBackground = true;
            _worker.Start();
            _ui.Start();
        }

        class Job
        {
            public string SrcDir;
            public string DstDir;
            public string FileName; // null => whole folder
        }

        List<Job> BuildJobs()
        {
            List<Job> jobs = new List<Job>();
            Dictionary<string, List<string>> looseFiles =
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (string s in _src)
            {
                if (Directory.Exists(s))
                {
                    Job j = new Job();
                    j.SrcDir = s.TrimEnd('\\');
                    j.DstDir = Path.Combine(_dst, Path.GetFileName(s.TrimEnd('\\')));
                    jobs.Add(j);
                }
                else if (File.Exists(s))
                {
                    string dir = Path.GetDirectoryName(s);
                    if (!looseFiles.ContainsKey(dir)) looseFiles[dir] = new List<string>();
                    looseFiles[dir].Add(Path.GetFileName(s));
                }
            }

            foreach (KeyValuePair<string, List<string>> kv in looseFiles)
            {
                Job j = new Job();
                j.SrcDir = kv.Key;
                j.DstDir = _dst;
                j.FileName = string.Join("\" \"", kv.Value.ToArray());
                jobs.Add(j);
            }

            return jobs;
        }

        bool Scan(List<Job> jobs, out bool hasConflict)
        {
            hasConflict = false;
            long files = 0, bytes = 0;

            foreach (Job j in jobs)
            {
                if (_cancel) return false;
                try
                {
                    if (j.FileName == null)
                    {
                        DirectoryInfo di = new DirectoryInfo(j.SrcDir);
                        bool dstExists = Directory.Exists(j.DstDir);
                        foreach (FileInfo fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                        {
                            if (_cancel) return false;
                            files++; bytes += fi.Length;
                            if (!hasConflict && dstExists)
                            {
                                string rel = fi.FullName.Substring(j.SrcDir.Length).TrimStart('\\');
                                if (File.Exists(Path.Combine(j.DstDir, rel))) hasConflict = true;
                            }
                        }
                    }
                    else
                    {
                        foreach (string fn in j.FileName.Split(new string[] { "\" \"" },
                                                               StringSplitOptions.None))
                        {
                            FileInfo fi = new FileInfo(Path.Combine(j.SrcDir, fn));
                            if (fi.Exists) { files++; bytes += fi.Length; }
                            if (File.Exists(Path.Combine(j.DstDir, fn))) hasConflict = true;
                        }
                    }
                }
                catch { }
            }

            _totalFiles = files; _totalBytes = bytes;
            return true;
        }

        void Run()
        {
            try
            {
                List<Job> jobs = BuildJobs();
                if (jobs.Count == 0) { Done("Nothing to transfer.", 2); return; }

                bool conflict;
                if (!Scan(jobs, out conflict)) { Done(null, 1); return; }
                if (_cancel) { Done(null, 1); return; }

                if (conflict)
                {
                    Conflict c = Conflict.Overwrite;
                    Invoke((MethodInvoker)delegate { c = ConflictDialog.Ask(this); });
                    if (c == Conflict.Cancel) { Done(null, 1); return; }
                    _conflict = c;
                }

                if (!_fastMove && !ConfirmFreeSpace()) { Done(null, 1); return; }

                Invoke((MethodInvoker)delegate
                {
                    _bar.Style = ProgressBarStyle.Continuous;
                    _bar.Maximum = 1000;
                    _lblTitle.Text = string.Format("{0} {1:N0} file{2}",
                        _move ? "Moving" : "Copying", _totalFiles, _totalFiles == 1 ? "" : "s");
                    _lblCurrent.Text = "Starting...";
                    Taskbar.State(Handle, Taskbar.Normal);
                });

                _sw.Start();

                if (_fastMove)
                {
                    RunFastMove();
                }
                else
                {
                    foreach (Job j in jobs)
                    {
                        if (_cancel) break;
                        RunRobocopy(j);
                    }
                }

                _sw.Stop();

                if (_cancel) { Done(null, 1); return; }
                Done(null, _errorCount > 0 || _worstCode >= 8 ? 8 : 0);
            }
            catch (Exception ex)
            {
                string m = ex.Message;
                Invoke((MethodInvoker)delegate
                {
                    MessageBox.Show(m, "RoboDrop - error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                });
                Done(null, 2);
            }
        }

        void RunRobocopy(Job j)
        {
            StringBuilder a = new StringBuilder();
            a.Append(RoboArg(j.SrcDir)).Append(' ');
            a.Append(RoboArg(j.DstDir.TrimEnd('\\'))).Append(' ');
            if (j.FileName != null) a.Append('"').Append(j.FileName).Append('"').Append(' ');
            else a.Append("/E ");

            a.Append("/MT:").Append(AppSettings.Clamp(AppSettings.Threads)
                        .ToString(CultureInfo.InvariantCulture)).Append(' ');
            a.Append("/R:1 /W:1 /NJH /NJS /NDL /NP /BYTES ");
            if (_move) a.Append(j.FileName != null ? "/MOV " : "/MOVE ");
            if (_conflict == Conflict.Skip) a.Append("/XC /XN /XO ");

            ProcessStartInfo psi = new ProcessStartInfo("robocopy.exe", a.ToString());
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try { psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
            catch { }
            Interlocked.Exchange(ref _jobBaseBytes, Interlocked.Read(ref _doneBytes));
            _proc = new Process();
            _proc.StartInfo = psi;
            _proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { ParseLine(e.Data); };
            _proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { ParseLine(e.Data); };
            _proc.Start();
            _proc.BeginOutputReadLine();
            _proc.BeginErrorReadLine();
            _proc.WaitForExit();

            int code = 0;
            try { code = _proc.ExitCode; }
            catch { }

            if (code > _worstCode) _worstCode = code;
            if (code >= 8 && !_cancel)
            {
                lock (_errLock)
                {
                    if (_errors.Count == 0)
                        _errors.Add(code >= 16
                            ? "Fatal robocopy error (code 16) on: " + j.SrcDir
                            : "Robocopy reported copy failures (code 8) on: " + j.SrcDir);
                    if (_errorCount == 0) _errorCount = 1;
                }
            }

            _proc = null;
        }

        // "D:" alone is drive-relative and "D:\" breaks quoting; robocopy wants "D:\\".
        static string RoboArg(string path)
        {
            if (path.EndsWith(":")) path += "\\";
            if (path.EndsWith("\\")) path += "\\";
            return "\"" + path + "\"";
        }

        bool ConfirmFreeSpace()
        {
            string root;
            long free;
            try
            {
                root = Path.GetPathRoot(Path.GetFullPath(_dst));
                free = new DriveInfo(root).AvailableFreeSpace;
            }
            catch { return true; } // UNC or unknown volume: let robocopy report it
            if (_totalBytes <= free) return true;

            bool go = false;
            Invoke((MethodInvoker)delegate
            {
                go = MessageBox.Show(this, string.Format(
                        "Not enough free space on {0}\n\nNeeded: {1}\nFree: {2}\n\n" +
                        "The transfer will fail when the disk fills up. Continue anyway?",
                        root, Human(_totalBytes), Human(free)),
                    "RoboDrop", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            });
            return go;
        }

        List<MoveItem> EnumerateDirectory(string srcDir, string dstDir)
        {
            List<MoveItem> items = new List<MoveItem>();
            try
            {
                DirectoryInfo di = new DirectoryInfo(srcDir);
                foreach (FileInfo fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    string rel = fi.FullName.Substring(srcDir.Length).TrimStart('\\');
                    items.Add(new MoveItem
                    {
                        Src = fi.FullName,
                        Dst = Path.Combine(dstDir, rel),
                        Size = fi.Length,
                        IsDirectory = false
                    });
                }
            }
            catch (Exception ex)
            {
                lock (_errLock)
                {
                    _errors.Add("Failed to enumerate: " + srcDir + " (" + ex.Message + ")");
                    _errorCount++;
                }
            }
            return items;
        }

        void RunFastMove()
        {
            List<MoveItem> items = new List<MoveItem>();
            foreach (string s in _src)
            {
                if (_cancel) break;

                if (Directory.Exists(s))
                {
                    string name = Path.GetFileName(s.TrimEnd('\\'));
                    string target = Path.Combine(_dst, name);
                    items.AddRange(EnumerateDirectory(s, target));
                }
                else if (File.Exists(s))
                {
                    FileInfo fi = new FileInfo(s);
                    string name = Path.GetFileName(s);
                    items.Add(new MoveItem
                    {
                        Src = s,
                        Dst = Path.Combine(_dst, name),
                        Size = fi.Length,
                        IsDirectory = false
                    });
                }
            }

            _totalFiles = items.Count;
            _totalBytes = 0;
            foreach (MoveItem item in items) _totalBytes += item.Size;

            foreach (MoveItem item in items)
            {
                if (_cancel) break;

                try
                {
                    string dstDir = Path.GetDirectoryName(item.Dst);
                    if (!Directory.Exists(dstDir))
                        Directory.CreateDirectory(dstDir);

                    _current = Path.GetFileName(item.Src);

                    if (item.IsDirectory)
                    {
                        if (!Directory.Exists(item.Dst))
                            Directory.Move(item.Src, item.Dst);
                    }
                    else
                    {
                        if (File.Exists(item.Dst))
                            File.Delete(item.Dst);
                        File.Move(item.Src, item.Dst);
                    }

                    Interlocked.Increment(ref _doneFiles);
                    Interlocked.Add(ref _doneBytes, item.Size);
                }
                catch (IOException ex)
                {
                    lock (_errLock)
                    {
                        _errors.Add("Failed to move: " + item.Src + " (" + ex.Message + ")");
                        _errorCount++;
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    lock (_errLock)
                    {
                        _errors.Add("Access denied: " + item.Src);
                        _errorCount++;
                    }
                }
            }

            if (!_cancel)
            {
                foreach (string s in _src)
                {
                    try
                    {
                        if (Directory.Exists(s))
                            Directory.Delete(s, false);
                    }
                    catch { }
                }
            }
        }

        void ParseLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            string t = line.Trim();
            if (t.Length == 0) return;

            if (t.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0 &&
                line.IndexOf('\t') < 0)
            {
                AddError(Tidy(t));
                _pendingReason = true;
                return;
            }

            if (t.EndsWith("%")) return;

            int tab = line.LastIndexOf('\t');
            if (tab <= 0)
            {
                if (_pendingReason)
                {
                    _pendingReason = false;
                    AppendReason(t);
                }
                return;
            }
            _pendingReason = false;

            string head = line.Substring(0, tab).Trim();
            long sz = 0;
            int sp = head.LastIndexOf(' ');
            string num = sp >= 0 ? head.Substring(sp + 1) : head;
            long.TryParse(num, out sz);

            string path = line.Substring(tab + 1).Trim();
            if (path.Length > 0)
            {
                try { _current = Path.GetFileName(path); }
                catch { _current = path; }
            }

            Interlocked.Increment(ref _doneFiles);
            if (sz > 0) Interlocked.Add(ref _doneBytes, sz);
        }

        static string Tidy(string s)
        {
            int i = s.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase);
            if (i > 0) s = s.Substring(i);
            return s;
        }

        void AddError(string msg)
        {
            Interlocked.Increment(ref _errorCount);
            lock (_errLock)
            {
                if (_errors.Count < 300) _errors.Add(msg);
                else if (_errors.Count == 300) _errors.Add("... more errors not listed.");
            }
        }

        void AppendReason(string reason)
        {
            lock (_errLock)
            {
                int i = _errors.Count - 1;
                if (i >= 0 && !_errors[i].StartsWith("...")) _errors[i] = _errors[i] + "  ->  " + reason;
            }
        }

        static string Human(long b)
        {
            if (b >= 1073741824L) return (b / 1073741824.0).ToString("N2") + " GB";
            if (b >= 1048576L) return (b / 1048576.0).ToString("N1") + " MB";
            if (b >= 1024L) return (b / 1024.0).ToString("N0") + " KB";
            return b + " B";
        }

        static string Clock(TimeSpan ts)
        {
            if (ts.TotalHours >= 1)
                return string.Format("{0}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            return string.Format("{0}:{1:00}", ts.Minutes, ts.Seconds);
        }

        // robocopy prints a file only after it finishes, so a single large file
        // shows zero progress for minutes. Its read counter moves in real time.
        long LiveBytes()
        {
            Process p = _proc;
            if (p == null) return 0;
            try
            {
                IoCounters io;
                if (!GetProcessIoCounters(p.Handle, out io)) return 0;
                return Interlocked.Read(ref _jobBaseBytes) + (long)io.ReadTransferCount;
            }
            catch { return 0; }
        }

        void RefreshUi()
        {
            if (_totalFiles <= 0) return;

            long df = Interlocked.Read(ref _doneFiles);
            long db = Math.Max(Interlocked.Read(ref _doneBytes), LiveBytes());
            if (db > _totalBytes) db = _totalBytes;
            if (db < _shownBytes) db = _shownBytes;
            _shownBytes = db;
            if (df > _totalFiles) df = _totalFiles;

            double frac = _totalBytes > 0
                ? (double)db / _totalBytes
                : (double)df / _totalFiles;
            if (frac > 1) frac = 1;
            if (frac < 0) frac = 0;

            if (_bar.Style == ProgressBarStyle.Continuous)
            {
                _bar.Value = (int)(frac * 1000);
                Taskbar.Value(Handle, frac);
            }

            int pct = (int)(frac * 100);
            if (pct != _lastShownPercent)
            {
                _lastShownPercent = pct;
                _lblPercent.Text = pct + "%";
                Text = pct + "% - " + (_move ? "Moving" : "Copying") + " - RoboDrop";
            }

            string cur = _current;
            if (!_cancel && !string.IsNullOrEmpty(cur)) _lblCurrent.Text = cur;

            _lblFiles.Text = string.Format("{0:N0} of {1:N0} files    {2} of {3}",
                df, _totalFiles, Human(db), Human(_totalBytes));

            double sec = _sw.Elapsed.TotalSeconds;
            if (sec > 0.5 && db > 0)
            {
                double bps = db / sec;
                string s = Human((long)bps) + "/s";
                if (frac > 0.01 && frac < 1)
                {
                    double left = (_totalBytes - db) / Math.Max(bps, 1);
                    s += "    " + Clock(TimeSpan.FromSeconds(left)) + " remaining";
                }
                s += "    " + AppSettings.Clamp(AppSettings.Threads) + " threads";
                _lblSpeed.Text = s;
            }
        }

        void Done(string msg, int code)
        {
            ExitStatus = code;
            try
            {
                Invoke((MethodInvoker)delegate
                {
                    _ui.Stop();
                    Taskbar.State(Handle, _errorCount > 0 ? Taskbar.Error : Taskbar.NoProgress);

                    if (msg != null)
                        MessageBox.Show(msg, "RoboDrop", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    if (_errorCount > 0 && !_cancel)
                    {
                        string[] list;
                        lock (_errLock) list = _errors.ToArray();
                        ErrorReport.Show(this, _move, _errorCount,
                            Interlocked.Read(ref _doneFiles), _totalFiles, list);
                    }
                    Close();
                });
            }
            catch { }
        }
    }

    public class ErrorReport : Form
    {
        public static void Show(IWin32Window owner, bool move, long failed,
                                long done, long total, string[] details)
        {
            using (ErrorReport f = new ErrorReport(move, failed, done, total, details))
                f.ShowDialog(owner);
        }

        TextBox _box;
        Button _btnDetails;
        bool _open;
        readonly int _collapsed = 172;
        readonly int _expanded = 400;

        ErrorReport(bool move, long failed, long done, long total, string[] details)
        {
            Text = "Finished with errors - RoboDrop";
            ClientSize = new Size(560, _collapsed);
            Ui.Brand(this);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(480, 210);
            Font = Ui.Base();
            BackColor = Ui.Surface;

            int inner = ClientSize.Width - Ui.Pad * 2;

            Ui.Text(this, Ui.Pad, 16, inner, 24,
                string.Format("{0:N0} item{1} could not be {2}",
                    failed, failed == 1 ? "" : "s", move ? "moved" : "copied"),
                Ui.Head(), Ui.Danger);

            Ui.Text(this, Ui.Pad, 44, inner, 20,
                string.Format("{0:N0} of {1:N0} files were transferred successfully.", done, total),
                Ui.Base(), Ui.Fg);

            Ui.Text(this, Ui.Pad, 66, inner, 34,
                "Common causes: the file is open in another program, access is denied, " +
                "the path is too long, or the destination is full.",
                Ui.Small(), Ui.Muted);

            _box = new TextBox();
            _box.SetBounds(Ui.Pad, 112, inner, 220);
            _box.Multiline = true;
            _box.ReadOnly = true;
            _box.ScrollBars = ScrollBars.Both;
            _box.WordWrap = false;
            _box.BackColor = Ui.Footer;
            _box.Font = new Font("Consolas", 8.5f);
            _box.Text = details.Length > 0
                ? string.Join("\r\n", details)
                : "robocopy reported a failure but produced no per-file detail.";
            _box.Visible = false;
            _box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            Controls.Add(_box);

            Panel strip = Ui.Strip(this, _collapsed - 56, ClientSize.Width, 56);
            strip.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;

            _btnDetails = Ui.Btn(strip, Ui.Pad, 13, 120, 30, "Show &details");
            _btnDetails.Click += delegate { Toggle(); };

            Button copy = Ui.Btn(strip, Ui.Pad + 128, 13, 110, 30, "&Copy details");
            copy.Click += delegate
            {
                try { Clipboard.SetText(_box.Text); }
                catch { }
            };

            Button close = Ui.Btn(strip, ClientSize.Width - Ui.Pad - 110, 13, 110, 30, "Close");
            close.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            close.Click += delegate { Close(); };
            AcceptButton = close;
            CancelButton = close;

            Resize += delegate { Relayout(strip); };
            Relayout(strip);
        }

        void Relayout(Panel strip)
        {
            strip.SetBounds(0, ClientSize.Height - 56, ClientSize.Width, 56);
            if (_box.Visible)
                _box.SetBounds(Ui.Pad, 112, ClientSize.Width - Ui.Pad * 2,
                               ClientSize.Height - 56 - 112 - 12);
        }

        void Toggle()
        {
            _open = !_open;
            _box.Visible = _open;
            _btnDetails.Text = _open ? "Hide &details" : "Show &details";
            ClientSize = new Size(ClientSize.Width, _open ? _expanded : _collapsed);
        }
    }

    public class SettingsForm : Form
    {
        TrackBar _slider;
        NumericUpDown _spin;
        Label _advice;
        bool _sync;

        public SettingsForm() : this(false) { }

        public SettingsForm(bool duringTransfer)
        {
            Text = "Settings - RoboDrop";
            ClientSize = new Size(520, duringTransfer ? 330 : 312);
            Ui.Brand(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = duringTransfer
                ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            Font = Ui.Base();
            BackColor = Ui.Surface;
            ForeColor = Ui.Fg;

            int w = ClientSize.Width;
            int inner = w - Ui.Pad * 2;

            Ui.Text(this, Ui.Pad, 16, inner, 22, "Copy threads", Ui.Head(), Ui.Fg);
            Ui.Text(this, Ui.Pad, 38, inner, 18,
                "Number of files robocopy transfers at the same time (/MT).",
                Ui.Small(), Ui.Muted);

            Label lv = Ui.Text(this, Ui.Pad, 70, 60, 22, "Threads:", Ui.Base(), Ui.Fg);
            lv.TextAlign = ContentAlignment.MiddleLeft;

            _spin = new NumericUpDown();
            _spin.SetBounds(Ui.Pad + 62, 68, 70, 24);
            _spin.Minimum = AppSettings.MinThreads;
            _spin.Maximum = AppSettings.MaxThreads;
            _spin.Value = AppSettings.Clamp(AppSettings.Threads);
            _spin.TextAlign = HorizontalAlignment.Center;
            _spin.ValueChanged += delegate { FromSpin(); };
            Controls.Add(_spin);

            Ui.Text(this, Ui.Pad + 140, 72, 200, 18,
                "Range " + AppSettings.MinThreads + "-" + AppSettings.MaxThreads +
                ", default " + AppSettings.DefaultThreads + ".", Ui.Small(), Ui.Muted);

            _slider = new TrackBar();
            _slider.SetBounds(Ui.Pad - 6, 100, inner + 12, 42);
            _slider.Minimum = AppSettings.MinThreads;
            _slider.Maximum = AppSettings.MaxThreads;
            _slider.TickFrequency = 8;
            _slider.LargeChange = 8;
            _slider.Value = AppSettings.Clamp(AppSettings.Threads);
            _slider.ValueChanged += delegate { FromSlider(); };
            Controls.Add(_slider);

            _advice = Ui.Text(this, Ui.Pad, 146, inner, 18, "", Ui.Base(), Ui.Primary);

            Ui.Text(this, Ui.Pad, 176, inner, 18, "Presets", Ui.Small(), Ui.Muted);
            AddPreset(Ui.Pad, 196, 116, "HDD / USB (2)", 2);
            AddPreset(Ui.Pad + 122, 196, 116, "Balanced (16)", 16);
            AddPreset(Ui.Pad + 244, 196, 116, "SSD (64)", 64);
            AddPreset(Ui.Pad + 366, 196, 100, "NVMe (128)", 128);

            Ui.Text(this, Ui.Pad, 234, inner, 34,
                "More threads help SSD and NVMe drives with many small files. " +
                "Hard drives, USB sticks and network shares are usually faster with 1-4.",
                Ui.Small(), Ui.Muted);

            int footTop = ClientSize.Height - 56;
            if (duringTransfer)
            {
                Ui.Text(this, Ui.Pad, footTop - 22, inner, 18,
                    "Changes apply to the next transfer.", Ui.Small(), Ui.Muted);
            }

            Panel strip = Ui.Strip(this, footTop, w, 56);

            Button reset = Ui.Btn(strip, Ui.Pad, 13, 130, 30, "&Restore default");
            reset.Click += delegate { _spin.Value = AppSettings.DefaultThreads; };

            Button cancel = Ui.Btn(strip, w - Ui.Pad - 100, 13, 100, 30, "Cancel");
            cancel.Click += delegate { Close(); };

            Button save = Ui.Btn(strip, w - Ui.Pad - 208, 13, 100, 30, "&Save");
            save.Click += delegate { DoSave(); };

            AcceptButton = save;
            CancelButton = cancel;
            ActiveControl = _spin;

            UpdateAdvice();
        }

        void AddPreset(int x, int y, int w, string caption, int value)
        {
            Button b = Ui.Btn(this, x, y, w, 28, caption);
            b.Click += delegate { _spin.Value = value; };
        }

        void FromSpin()
        {
            if (_sync) return;
            _sync = true;
            _slider.Value = (int)_spin.Value;
            _sync = false;
            UpdateAdvice();
        }

        void FromSlider()
        {
            if (_sync) return;
            _sync = true;
            _spin.Value = _slider.Value;
            _sync = false;
            UpdateAdvice();
        }

        void UpdateAdvice()
        {
            _advice.Text = AppSettings.Advice((int)_spin.Value);
        }

        void DoSave()
        {
            AppSettings.Threads = AppSettings.Clamp((int)_spin.Value);
            if (!AppSettings.Save())
            {
                MessageBox.Show(this,
                    "Could not write settings to:\n" + AppSettings.FilePath() +
                    "\n\nThe value will be used for this session only.",
                    "RoboDrop", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            Close();
        }
    }

    public class ConflictDialog : Form
    {
        Conflict _res = Conflict.Cancel;

        public static Conflict Ask(IWin32Window owner)
        {
            using (ConflictDialog d = new ConflictDialog())
            {
                d.ShowDialog(owner);
                return d._res;
            }
        }

        ConflictDialog()
        {
            Text = "Files already exist - RoboDrop";
            ClientSize = new Size(480, 190);
            Ui.Brand(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = Ui.Base();
            BackColor = Ui.Surface;
            ForeColor = Ui.Fg;

            int w = ClientSize.Width;
            int inner = w - Ui.Pad * 2;

            Ui.Text(this, Ui.Pad, 16, inner, 22,
                "The destination already has files with these names", Ui.Head(), Ui.Fg);
            Ui.Text(this, Ui.Pad, 40, inner, 18,
                "Choose what to do with the existing files.", Ui.Small(), Ui.Muted);

            Button b1 = Ui.Btn(this, Ui.Pad, 70, inner, 32, "&Replace them");
            b1.Click += delegate { _res = Conflict.Overwrite; Close(); };

            Button b2 = Ui.Btn(this, Ui.Pad, 106, inner, 32, "&Skip existing files");
            b2.Click += delegate { _res = Conflict.Skip; Close(); };

            Panel strip = Ui.Strip(this, ClientSize.Height - 56, w, 56);
            Button b3 = Ui.Btn(strip, w - Ui.Pad - 110, 13, 110, 30, "Cancel");
            b3.Click += delegate { _res = Conflict.Cancel; Close(); };

            AcceptButton = b1;
            CancelButton = b3;
            ActiveControl = b1;
        }
    }
}
