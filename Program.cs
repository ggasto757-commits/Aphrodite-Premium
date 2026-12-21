using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AphroditePremium;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

sealed class MainForm : Form
{
    readonly Label cpuValue = MetricValue(), ramValue = MetricValue(), gpuValue = MetricValue(), diskValue = MetricValue(), pingValue = MetricValue(), fpsValue = MetricValue(), frameTimeValue = MetricValue();
    readonly Label ramHint = Hint(), gpuHint = Hint(), diskHint = Hint(), pingHint = Hint(), fpsHint = Hint(), status = new();
    readonly ListView processes = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 2000 };
    readonly System.Windows.Forms.Timer pingTimer = new() { Interval = 8000 };
    readonly TextBox logBox = new();
    readonly string stateDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AphroditePremium");
    Process? presentMon;
    string? csvPath;
    long csvPosition;
    int frameTimeColumn = -1;
    double fps = double.NaN;
    readonly Queue<double> frameTimes = new();
    string? previousPowerGuid;
    string? gameExe;
    bool monitorBusy;

    public MainForm()
    {
        Text = "Aphrodite Premium 2.0";
        MinimumSize = new Size(1100, 760);
        Size = new Size(1450, 900);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(11, 9, 21);
        ForeColor = Color.FromArgb(238, 234, 250);
        Font = new Font("Segoe UI", 9);
        Directory.CreateDirectory(stateDir);
        BuildUi();
        Shown += async (_, _) => { await RefreshMetrics(); await PingNow(); LoadProcesses(); StartTimers(); };
        FormClosing += (_, _) => StopPresentMon();
    }

    static Label MetricValue() => new() { AutoSize = true, Font = new Font("Segoe UI", 21, FontStyle.Bold), ForeColor = Color.FromArgb(225, 95, 213), Text = "—" };
    static Label Hint() => new() { AutoSize = true, ForeColor = Color.FromArgb(153, 139, 169), Font = new Font("Segoe UI", 8) };

    Button MakeButton(string text, Action action, bool primary = false)
    {
        var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = primary ? Color.FromArgb(160, 49, 205) : Color.FromArgb(34, 22, 46), ForeColor = Color.White, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(4) };
        b.FlatAppearance.BorderColor = primary ? Color.FromArgb(221, 76, 174) : Color.FromArgb(87, 48, 104);
        b.Click += (_, _) => { try { action(); } catch (Exception ex) { Log("Ошибка: " + ex.Message); } };
        return b;
    }

    void BuildUi()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = BackColor };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 205));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(layout);

        var side = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(16, 13, 32), Padding = new Padding(12) };
        layout.Controls.Add(side, 0, 0);
        var sideFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        side.Controls.Add(sideFlow);
        sideFlow.Controls.Add(new Label { Text = "◆", Font = new Font("Segoe UI", 34, FontStyle.Bold), ForeColor = Color.FromArgb(216, 76, 207), AutoSize = true, Margin = new Padding(52, 5, 0, 0) });
        sideFlow.Controls.Add(new Label { Text = "APHRODITE PREMIUM", Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Color.FromArgb(230, 107, 215), AutoSize = true });
        sideFlow.Controls.Add(new Label { Text = "PERFORMANCE SUITE 2.0", Font = new Font("Segoe UI", 7), ForeColor = Color.Gray, AutoSize = true, Margin = new Padding(18, 0, 0, 18) });
        foreach (var item in new (string, Action)[] {
            ("⌂  Dashboard", () => Log("Главная панель.")),
            ("◉  Power Settings", OpenPowerSettings),
            ("▣  RAM / Processes", LoadProcesses),
            ("☷  Storage Tools", CleanTemp),
            ("▱  GPU Preference", ChooseGame),
            ("☁  Network", async () => await PingNow()),
            ("▤  Windows Game Mode", OpenGameMode),
            ("♧  Startup Apps", () => Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true }))
        })
        {
            var b = new Button { Text = item.Item1, Width = 172, Height = 38, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(24, 18, 39), ForeColor = Color.Gainsboro, Margin = new Padding(0, 3, 0, 3) };
            b.FlatAppearance.BorderColor = Color.FromArgb(61, 34, 77); b.Click += (_, _) => item.Item2(); sideFlow.Controls.Add(b);
        }

        var main = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18) };
        layout.Controls.Add(main, 1, 0);
        var stack = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        main.Controls.Add(stack);
        var head = new Panel { Width = 1180, Height = 65, BackColor = Color.FromArgb(16, 13, 32), Margin = new Padding(0, 0, 0, 10) };
        head.Controls.Add(new Label { Text = "Welcome to Aphrodite Premium", Location = new Point(15, 8), AutoSize = true, Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = Color.FromArgb(216, 91, 208) });
        head.Controls.Add(new Label { Text = "Your Windows performance companion", Location = new Point(17, 38), AutoSize = true, ForeColor = Color.Silver });
        status.Text = "● System online · live telemetry";
        status.Location = new Point(850, 23); status.AutoSize = true; status.ForeColor = Color.FromArgb(78, 213, 164); head.Controls.Add(status);
        stack.Controls.Add(head);

        var metrics = new FlowLayoutPanel { Width = 1190, Height = 145, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
        metrics.Controls.Add(MetricCard("CPU LOAD", cpuValue, new Label { Text = "Processor utilization", ForeColor = Color.Gray, AutoSize = true }));
        metrics.Controls.Add(MetricCard("RAM USED", ramValue, ramHint));
        metrics.Controls.Add(MetricCard("GPU LOAD", gpuValue, gpuHint));
        metrics.Controls.Add(MetricCard("SYSTEM DISK FREE", diskValue, diskHint));
        metrics.Controls.Add(MetricCard("NETWORK PING", pingValue, pingHint));
        metrics.Controls.Add(MetricCard("LIVE FPS", fpsValue, fpsHint));
        metrics.Controls.Add(MetricCard("FRAME TIME", frameTimeValue, Hint()));
        stack.Controls.Add(metrics);

        var gamePanel = PanelCard("⚡  GAME PERFORMANCE");
        var gameFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(6), AutoSize = false };
        gameFlow.Controls.Add(MakeButton("ACTIVATE GAME BOOST", ApplyGameBoost, true));
        gameFlow.Controls.Add(MakeButton("SELECT GAME + START FPS", ChooseGame));
        gameFlow.Controls.Add(MakeButton("STOP FPS CAPTURE", StopPresentMon));
        gameFlow.Controls.Add(MakeButton("RESTORE PREVIOUS SETTINGS", RestoreSettings));
        gameFlow.Controls.Add(MakeButton("GAME MODE SETTINGS", OpenGameMode));
        gameFlow.Controls.Add(MakeButton("POWER SETTINGS", OpenPowerSettings));
        gamePanel.Controls.Add(gameFlow); stack.Controls.Add(gamePanel);

        var procPanel = PanelCard("▣  BACKGROUND APPLICATIONS — SELECT ONLY APPS YOU RECOGNIZE");
        processes.Dock = DockStyle.Top; processes.Height = 185; processes.View = View.Details; processes.CheckBoxes = true; processes.FullRowSelect = true; processes.BackColor = Color.FromArgb(16, 13, 27); processes.ForeColor = Color.Gainsboro;
        processes.Columns.Add("Application", 400); processes.Columns.Add("PID", 100); processes.Columns.Add("Memory (MB)", 150);
        procPanel.Controls.Add(processes);
        var procButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45 };
        procButtons.Controls.Add(MakeButton("REFRESH LIST", LoadProcesses));
        procButtons.Controls.Add(MakeButton("CLOSE SELECTED APPS", CloseSelected, false));
        procPanel.Controls.Add(procButtons); stack.Controls.Add(procPanel);

        var tools = PanelCard("TOOLS");
        var toolFlow = new FlowLayoutPanel { Dock = DockStyle.Fill };
        toolFlow.Controls.Add(MakeButton("CLEAN TEMP", CleanTemp));
        toolFlow.Controls.Add(MakeButton("FLUSH DNS", FlushDns));
        toolFlow.Controls.Add(MakeButton("EMPTY RECYCLE BIN", EmptyRecycleBin));
        toolFlow.Controls.Add(MakeButton("STARTUP APPS", () => Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true })));
        toolFlow.Controls.Add(MakeButton("REFRESH METRICS", async () => await RefreshMetrics()));
        tools.Controls.Add(toolFlow); stack.Controls.Add(tools);

        var logPanel = PanelCard("ACTIVITY LOG");
        logBox.Dock = DockStyle.Fill; logBox.Multiline = true; logBox.ReadOnly = true; logBox.ScrollBars = ScrollBars.Vertical; logBox.BackColor = Color.FromArgb(9, 7, 17); logBox.ForeColor = Color.FromArgb(187, 166, 200); logBox.Font = new Font("Consolas", 9);
        logPanel.Controls.Add(logBox); stack.Controls.Add(logPanel);

        stack.Controls.Add(new Label { Text = "FPS is read from Intel PresentMon frame-time data. GPU telemetry depends on the Windows driver. Network ping is to 1.1.1.1, not the game server. No FPS gain is guaranteed.", ForeColor = Color.Gray, AutoSize = true, MaximumSize = new Size(1170, 0), Margin = new Padding(2, 8, 2, 15) });
    }

    Panel MetricCard(string title, Label value, Label hint)
    {
        var p = new Panel { Width = 188, Height = 125, BackColor = Color.FromArgb(20, 16, 32), Margin = new Padding(4), Padding = new Padding(10) };
        p.Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(190, 60, 184), 2); e.Graphics.DrawLine(pen, 0, 1, p.Width, 1); };
        p.Controls.Add(new Label { Text = title, Location = new Point(10, 9), AutoSize = true, ForeColor = Color.Gainsboro, Font = new Font("Segoe UI", 8, FontStyle.Bold) });
        value.Location = new Point(10, 37); p.Controls.Add(value); hint.Location = new Point(10, 83); p.Controls.Add(hint); return p;
    }

    Panel PanelCard(string title)
    {
        var p = new Panel { Width = 1180, Height = 245, BackColor = Color.FromArgb(19, 15, 29), Padding = new Padding(12), Margin = new Padding(0, 0, 0, 10) };
        p.Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(168, 58, 181), 2); e.Graphics.DrawLine(pen, 0, 1, p.Width, 1); };
        p.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 25, ForeColor = Color.White, Font = new Font("Segoe UI", 10, FontStyle.Bold) });
        return p;
    }

    void StartTimers()
    {
        timer.Tick += async (_, _) => await RefreshMetrics(); timer.Start();
        pingTimer.Tick += async (_, _) => await PingNow(); pingTimer.Start();
    }

    async Task RefreshMetrics()
    {
        if (monitorBusy) return; monitorBusy = true;
        try
        {
            await Task.Run(() =>
            {
                double? cpu = null, ram = null, freeDisk = null, gpu = null;
                try { using var s = new ManagementObjectSearcher("SELECT LoadPercentage FROM Win32_Processor"); var vals = s.Get().Cast<ManagementObject>().Select(x => Convert.ToDouble(x["LoadPercentage"] ?? 0)).ToArray(); if (vals.Length > 0) cpu = vals.Average(); } catch { }
                try { using var s = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem"); var x = s.Get().Cast<ManagementObject>().First(); var total = Convert.ToDouble(x["TotalVisibleMemorySize"]); var free = Convert.ToDouble(x["FreePhysicalMemory"]); ram = 100 * (1 - free / total); } catch { }
                try { var root = Path.GetPathRoot(Environment.SystemDirectory)!; var d = new DriveInfo(root); freeDisk = d.AvailableFreeSpace / 1073741824d; } catch { }
                try { using var s = new ManagementObjectSearcher("SELECT UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"); var vals = s.Get().Cast<ManagementObject>().Select(x => Convert.ToDouble(x["UtilizationPercentage"] ?? 0)).ToArray(); if (vals.Length > 0) gpu = Math.Min(100, vals.Sum()); } catch { }
                BeginInvoke(new Action(() =>
                {
                    cpuValue.Text = cpu.HasValue ? $"{cpu:0}%" : "N/A";
                    ramValue.Text = ram.HasValue ? $"{ram:0}%" : "N/A";
                    ramHint.Text = ram.HasValue ? "Physical memory in use" : "WMI unavailable";
                    gpuValue.Text = gpu.HasValue ? $"{gpu:0}%" : "N/A";
                    gpuHint.Text = gpu.HasValue ? "GPU engines (sum, capped)" : "Driver counter unavailable";
                    diskValue.Text = freeDisk.HasValue ? $"{freeDisk:0.0} GB" : "N/A";
                    diskHint.Text = "Available on system drive";
                }));
            });
        }
        catch (Exception ex) { Log("Мониторинг: " + ex.Message); }
        finally { monitorBusy = false; }
    }

    async Task PingNow()
    {
        try { using var p = new Ping(); var r = await p.SendPingAsync("1.1.1.1", 1800); pingValue.Text = r.Status == IPStatus.Success ? $"{r.RoundtripTime} ms" : "N/A"; pingHint.Text = "Ping to 1.1.1.1 (not game server)"; }
        catch { pingValue.Text = "N/A"; pingHint.Text = "Ping unavailable"; }
    }

    void LoadProcesses()
    {
        processes.Items.Clear();
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "System", "Registry", "smss", "csrss", "wininit", "services", "lsass", "svchost", "winlogon", "fontdrvhost", "dwm", "sihost", "taskhostw", "explorer", "spoolsv", "MsMpEng", "audiodg", "conhost", "SecurityHealthService" };
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id < 150 || blocked.Contains(p.ProcessName) || p.Id == Environment.ProcessId) continue;
                var item = new ListViewItem(p.ProcessName) { Tag = p.Id };
                item.SubItems.Add(p.Id.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add((p.WorkingSet64 / 1048576d).ToString("0", CultureInfo.InvariantCulture));
                processes.Items.Add(item);
            }
            catch { }
            finally { p.Dispose(); }
        }
        Log($"Список приложений обновлён: {processes.Items.Count} кандидатов. Системные процессы отфильтрованы.");
    }

    void CloseSelected()
    {
        var selected = processes.CheckedItems.Cast<ListViewItem>().ToArray();
        if (selected.Length == 0) { MessageBox.Show("Сначала отметь приложения, которые хочешь закрыть."); return; }
        if (MessageBox.Show("Завершить выбранные приложения? Несохранённые данные могут быть потеряны.", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        foreach (var row in selected)
        {
            if (row.Tag is not int id) continue;
            try { using var p = Process.GetProcessById(id); p.CloseMainWindow(); if (!p.WaitForExit(900)) p.Kill(true); Log($"Завершён процесс {row.Text} (PID {id})."); }
            catch (Exception ex) { Log($"Не удалось закрыть {row.Text}: {ex.Message}"); }
        }
        LoadProcesses();
    }

    void ApplyGameBoost()
    {
        try
        {
            var scheme = Run("powercfg", "/getactivescheme");
            var match = Regex.Match(scheme, @"([a-fA-F0-9-]{36})");
            if (match.Success) { previousPowerGuid = match.Groups[1].Value; File.WriteAllText(Path.Combine(stateDir, "power-before.txt"), previousPowerGuid); }
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar");
                var allow = key?.GetValue("AllowAutoGameMode");
                var auto = key?.GetValue("AutoGameModeEnabled");
                File.WriteAllLines(Path.Combine(stateDir, "gamebar-before.txt"), new[] {
                    allow == null ? "AllowAutoGameMode=MISSING" : "AllowAutoGameMode=" + Convert.ToString(allow, CultureInfo.InvariantCulture),
                    auto == null ? "AutoGameModeEnabled=MISSING" : "AutoGameModeEnabled=" + Convert.ToString(auto, CultureInfo.InvariantCulture)
                });
                Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar")?.SetValue("AllowAutoGameMode", 1, RegistryValueKind.DWord);
                Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar")?.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
            }
            catch (Exception ex) { Log("Game Mode registry preference: " + ex.Message); }
            Run("powercfg", "/setactive SCHEME_MIN");
            Log("Игровой профиль применён: High Performance + Game Mode preference. Это не гарантирует прирост FPS.");
            MessageBox.Show("Включён план High Performance и предпочтение Game Mode. На ноутбуке это может увеличить расход батареи и нагрев.", "Aphrodite Premium");
        }
        catch (Exception ex) { Log("Не удалось применить профиль: " + ex.Message); }
    }

    void RestoreSettings()
    {
        var file = Path.Combine(stateDir, "power-before.txt");
        if (File.Exists(file))
        {
            var guid = File.ReadAllText(file).Trim();
            if (Regex.IsMatch(guid, @"^[a-fA-F0-9-]{36}$")) { Run("powercfg", "/setactive " + guid); Log("Предыдущий план питания восстановлен."); }
        }
        var gamebarBackup = Path.Combine(stateDir, "gamebar-before.txt");
        if (File.Exists(gamebarBackup))
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar");
                foreach (var line in File.ReadAllLines(gamebarBackup))
                {
                    var parts = line.Split('=', 2);
                    if (parts.Length != 2) continue;
                    if (parts[1] == "MISSING") key?.DeleteValue(parts[0], false);
                    else if (int.TryParse(parts[1], out var value)) key?.SetValue(parts[0], value, RegistryValueKind.DWord);
                }
                Log("Предыдущие параметры GameBar восстановлены.");
            }
            catch (Exception ex) { Log("GameBar restore: " + ex.Message); }
        }
        var gpuBackup = Path.Combine(stateDir, "gpu-pref-backup.txt");
        if (File.Exists(gpuBackup))
        {
            try
            {
                var lines = File.ReadAllLines(gpuBackup);
                if (lines.Length >= 2)
                {
                    using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                    if (string.IsNullOrEmpty(lines[1])) key?.DeleteValue(lines[0], false);
                    else key?.SetValue(lines[0], lines[1], RegistryValueKind.String);
                    Log("Предпочтение GPU восстановлено.");
                }
            }
            catch (Exception ex) { Log("GPU preference restore: " + ex.Message); }
        }
    }

    void ChooseGame()
    {
        using var dlg = new OpenFileDialog { Filter = "Game executable (*.exe)|*.exe", Title = "Выбери исполняемый файл игры" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        gameExe = dlg.FileName;
        try
        {
            var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
            var old = key?.GetValue(gameExe) as string;
            File.WriteAllLines(Path.Combine(stateDir, "gpu-pref-backup.txt"), new[] { gameExe, old ?? "" });
            key?.SetValue(gameExe, "GpuPreference=2;", RegistryValueKind.String);
            Log("Windows high-performance GPU preference задана для " + Path.GetFileName(gameExe));
            StartPresentMon(gameExe);
        }
        catch (Exception ex) { Log("GPU preference: " + ex.Message); }
    }

    void StartPresentMon(string exePath)
    {
        StopPresentMon();
        var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("AphroditePremium.PresentMon.exe");
        if (resource == null) { fpsValue.Text = "N/A"; fpsHint.Text = "PresentMon not bundled in this build"; Log("PresentMon не найден. Запусти сборку через BUILD_WINDOWS.bat или GitHub Actions."); return; }
        var exe = Path.Combine(stateDir, "PresentMon.exe");
        using (var fs = File.Create(exe)) resource.CopyTo(fs);
        csvPath = Path.Combine(stateDir, "frames.csv"); if (File.Exists(csvPath)) File.Delete(csvPath);
        var psi = new ProcessStartInfo(exe, $"--process_name \"{Path.GetFileName(exePath)}\" --output_file \"{csvPath}\" --no_console_stats --v1_metrics")
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = stateDir };
        presentMon = Process.Start(psi);
        csvPosition = 0; frameTimeColumn = -1; frameTimes.Clear(); fps = double.NaN;
        fpsHint.Text = "Waiting for game frames…";
        Log("PresentMon запущен для " + Path.GetFileName(exePath) + ". Запусти игру.");
        var t = new System.Windows.Forms.Timer { Interval = 1000 };
        t.Tick += (_, _) =>
        {
            if (presentMon == null || presentMon.HasExited) { t.Stop(); t.Dispose(); return; }
            ReadPresentMonCsv();
        };
        t.Start();
    }

    void ReadPresentMonCsv()
    {
        if (csvPath == null || !File.Exists(csvPath)) return;
        try
        {
            using var fs = new FileStream(csvPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length <= csvPosition) return;
            fs.Position = csvPosition;
            using var sr = new StreamReader(fs);
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                var cols = line.Split(',');
                if (cols.Length < 2) continue;
                if (frameTimeColumn < 0 && cols.Any(x => x.Equals("Application", StringComparison.OrdinalIgnoreCase)))
                {
                    frameTimeColumn = Array.FindIndex(cols, x => x.Equals("MsBetweenPresents", StringComparison.OrdinalIgnoreCase));
                    if (frameTimeColumn < 0) frameTimeColumn = Array.FindIndex(cols, x => x.Equals("MsBetweenDisplayChange", StringComparison.OrdinalIgnoreCase));
                    continue;
                }
                if (frameTimeColumn >= 0 && frameTimeColumn < cols.Length &&
                    double.TryParse(cols[frameTimeColumn].Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) && ms > 0.1 && ms < 1000)
                {
                    frameTimes.Enqueue(ms); while (frameTimes.Count > 120) frameTimes.Dequeue();
                }
            }
            csvPosition = fs.Position;
            if (frameTimes.Count > 10)
            {
                var avg = frameTimes.Average();
                fps = 1000 / avg;
                fpsValue.Text = $"{fps:0}";
                fpsHint.Text = $"Estimated from {frameTimes.Count} recent frame intervals";
                frameTimeValue.Text = $"{avg:0.00} ms";
            }
        }
        catch { }
    }

    void StopPresentMon()
    {
        try { if (presentMon != null && !presentMon.HasExited) presentMon.Kill(true); } catch { }
        presentMon?.Dispose(); presentMon = null;
        fpsValue.Text = "N/A"; fpsHint.Text = "Capture stopped"; frameTimeValue.Text = "N/A";
    }

    void CleanTemp()
    {
        if (MessageBox.Show("Удалить временные файлы текущего пользователя? Занятые файлы будут пропущены.", "Очистка", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        int count = 0;
        foreach (var dir in new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") })
        {
            try { foreach (var file in Directory.EnumerateFiles(dir)) try { File.Delete(file); count++; } catch { } foreach (var sub in Directory.EnumerateDirectories(dir)) try { Directory.Delete(sub, true); count++; } catch { } } catch { }
        }
        Log($"Очистка завершена. Удалено элементов: {count}.");
    }

    void FlushDns() { Run("ipconfig", "/flushdns"); Log("Команда очистки DNS выполнена."); }
    void EmptyRecycleBin()
    {
        if (MessageBox.Show("Безвозвратно очистить корзину?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        { try { Run("powershell.exe", "-NoProfile -Command \"Clear-RecycleBin -Force -ErrorAction Stop\""); Log("Очистка корзины выполнена."); } catch (Exception ex) { Log(ex.Message); } }
    }
    void OpenPowerSettings() => Process.Start(new ProcessStartInfo("ms-settings:powersleep") { UseShellExecute = true });
    void OpenGameMode() => Process.Start(new ProcessStartInfo("ms-settings:gaming-gamemode") { UseShellExecute = true });

    static string Run(string file, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        var output = p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); return output;
    }

    void Log(string message)
    {
        if (logBox.IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(new Action(() => Log(message))); return; }
        logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }
}
