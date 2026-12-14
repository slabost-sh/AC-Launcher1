using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text;
using MessageBox = System.Windows.MessageBox;

namespace ACLauncher;

public partial class MainWindow : System.Windows.Window
{
    private Process? _serverProcess;
    // Пользовательские данные хранятся отдельно от EXE и не затираются обновлениями.
    private readonly string _dataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACLauncher");
    private string SettingsFile => Path.Combine(_dataDir, "settings.json");
    private string ProfileFile => Path.Combine(_dataDir, "race_profile.json");
    private string? AcPath => AcPathBox.Text.Trim().Length == 0 ? null : AcPathBox.Text.Trim();

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(_dataDir);
        LoadSettings();
        LoadProfile();
        TryAutoDetect();
    }

    private void Log(string message)
    {
        Dispatcher.Invoke(() =>
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        });
    }

    private void TryAutoDetect()
    {
        if (string.IsNullOrWhiteSpace(AcPathBox.Text))
        {
            string[] candidates = {
                @"C:\Program Files (x86)\Steam\steamapps\common\assettocorsa",
                @"C:\Program Files\Steam\steamapps\common\assettocorsa",
                @"D:\SteamLibrary\steamapps\common\assettocorsa",
                @"D:\Steam\steamapps\common\assettocorsa"
            };
            var found = candidates.FirstOrDefault(Directory.Exists);
            if (found != null) AcPathBox.Text = found;
        }
        if (string.IsNullOrWhiteSpace(ServerExeBox.Text) && AcPath != null)
        {
            var exe = Path.Combine(AcPath, "server", "acServer.exe");
            if (File.Exists(exe)) ServerExeBox.Text = exe;
        }
        if (string.IsNullOrWhiteSpace(ServerFolderBox.Text) && !string.IsNullOrWhiteSpace(ServerExeBox.Text))
            ServerFolderBox.Text = Path.GetDirectoryName(ServerExeBox.Text) ?? "";
    }

    private void BrowseServer_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Assetto Corsa server (acServer.exe)|acServer.exe|Executable (*.exe)|*.exe" };
        if (d.ShowDialog() == true)
        {
            ServerExeBox.Text = d.FileName;
            if (string.IsNullOrWhiteSpace(ServerFolderBox.Text))
                ServerFolderBox.Text = Path.GetDirectoryName(d.FileName) ?? "";
        }
    }

    private void BrowseAc_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Select Assetto Corsa installation folder" };
        if (d.ShowDialog() == true) { AcPathBox.Text = d.FolderName; ScanCars(); }
    }

    private void BrowseServerFolder_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Select Dedicated Server folder" };
        if (d.ShowDialog() == true)
        {
            ServerFolderBox.Text = d.FolderName;
            var exe = Path.Combine(d.FolderName, "acServer.exe");
            if (File.Exists(exe)) ServerExeBox.Text = exe;
        }
    }

    private void StartServer_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var exe = ServerExeBox.Text.Trim();
        if (!File.Exists(exe)) { System.Windows.MessageBox.Show("Select a valid acServer.exe first."); return; }
        if (_serverProcess is { HasExited: false }) return;
        try
        {
            SaveSettings();
            var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            _serverProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _serverProcess.OutputDataReceived += (_, a) => { if (a.Data != null) Log(a.Data); };
            _serverProcess.ErrorDataReceived += (_, a) => { if (a.Data != null) Log("[ERR] " + a.Data); };
            _serverProcess.Exited += (_, _) => Dispatcher.Invoke(SetServerStopped);
            _serverProcess.Start();
            _serverProcess.BeginOutputReadLine();
            _serverProcess.BeginErrorReadLine();
            StatusText.Text = "● SERVER RUNNING"; StatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
            StartButton.IsEnabled = false; StopButton.IsEnabled = true;
            Log("Server process started: " + exe);
        }
        catch (Exception ex) { System.Windows.MessageBox.Show("Could not start server:\n" + ex.Message); }
    }

    private void StopServer_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        try { if (_serverProcess is { HasExited: false }) _serverProcess.Kill(true); }
        catch (Exception ex) { Log("Stop error: " + ex.Message); }
        SetServerStopped();
    }

    private void SetServerStopped()
    {
        StatusText.Text = "● SERVER OFFLINE"; StatusText.Foreground = System.Windows.Media.Brushes.Orange;
        StartButton.IsEnabled = true; StopButton.IsEnabled = false;
        Log("Server process stopped.");
    }

    private void ScanCars_Click(object sender, System.Windows.RoutedEventArgs e) => ScanCars();
    private void ScanCars()
    {
        CarsList.Items.Clear();
        if (AcPath == null) { System.Windows.MessageBox.Show("Select Assetto Corsa folder first."); return; }
        var folder = Path.Combine(AcPath, "content", "cars");
        if (!Directory.Exists(folder)) { System.Windows.MessageBox.Show("Could not find content\\cars."); return; }
        foreach (var dir in Directory.GetDirectories(folder).OrderBy(Path.GetFileName))
        {
            var carId = Path.GetFileName(dir);
            CarsList.Items.Add(carId);
            if (_savedCars.Contains(carId)) CarsList.SelectedItems.Add(carId);
        }
        CarsCountText.Text = $"{CarsList.Items.Count} car folders found. Select multiple for Mixed.";
        Log($"Scanned cars: {CarsList.Items.Count}");
    }
    private void SelectAllCars_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        for (int i = 0; i < CarsList.Items.Count; i++) CarsList.SelectedItems.Add(CarsList.Items[i]);
    }
    private void ClearCars_Click(object sender, System.Windows.RoutedEventArgs e) => CarsList.SelectedItems.Clear();

    private int NumberFrom(System.Windows.Controls.TextBox box, int fallback, int min, int max)
        => int.TryParse(box.Text, out int n) ? Math.Clamp(n, min, max) : fallback;

    private object CurrentProfile() => new
    {
        serverName = ServerNameBox.Text,
        track = TrackBox.Text,
        layout = LayoutBox.Text,
        slots = NumberFrom(SlotsBox, 8, 1, 48),
        practice = NumberFrom(PracticeBox, 10, 0, 240),
        qualifying = NumberFrom(QualifyingBox, 10, 0, 120),
        laps = NumberFrom(LapsBox, 5, 1, 200),
        password = PasswordBox.Password,
        cars = CarsList.SelectedItems.Cast<string>().ToArray()
    };

    private void SaveProfile_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        File.WriteAllText(ProfileFile, JsonSerializer.Serialize(CurrentProfile(), new JsonSerializerOptions { WriteIndented = true }));
        Log("Race profile saved.");
        System.Windows.MessageBox.Show("Race profile saved.");
    }

    private void LoadProfile()
    {
        if (!File.Exists(ProfileFile)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ProfileFile));
            var r = doc.RootElement;
            ServerNameBox.Text = GetString(r, "serverName", "My Mixed AC Server");
            TrackBox.Text = GetString(r, "track", "ks_nurburgring");
            LayoutBox.Text = GetString(r, "layout", "");
            SlotsBox.Text = GetInt(r, "slots", 8).ToString();
            PracticeBox.Text = GetInt(r, "practice", 10).ToString();
            QualifyingBox.Text = GetInt(r, "qualifying", 10).ToString();
            LapsBox.Text = GetInt(r, "laps", 5).ToString();
            PasswordBox.Password = GetString(r, "password", "");
            _savedCars = r.TryGetProperty("cars", out var arr) && arr.ValueKind == JsonValueKind.Array
                ? arr.EnumerateArray().Select(x => x.GetString() ?? "").ToHashSet() : new HashSet<string>();
        }
        catch { Log("Could not read saved race profile."); }
    }
    private HashSet<string> _savedCars = new();
    private static string GetString(JsonElement e, string key, string fallback)
        => e.TryGetProperty(key, out var v) ? v.GetString() ?? fallback : fallback;
    private static int GetInt(JsonElement e, string key, int fallback)
        => e.TryGetProperty(key, out var v) && v.TryGetInt32(out int n) ? n : fallback;

    private void GenerateConfig_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var serverFolder = ServerFolderBox.Text.Trim();
        var cfg = Path.Combine(serverFolder, "cfg");
        var cars = CarsList.SelectedItems.Cast<string>().ToArray();
        var track = TrackBox.Text.Trim();
        if (!File.Exists(Path.Combine(serverFolder, "acServer.exe")) || !Directory.Exists(cfg))
        { System.Windows.MessageBox.Show("Server folder must contain acServer.exe and cfg\\."); return; }
        if (string.IsNullOrWhiteSpace(track) || cars.Length == 0)
        { System.Windows.MessageBox.Show("Enter Track ID and select at least one car."); return; }
        if (_serverProcess is { HasExited: false })
        { System.Windows.MessageBox.Show("Stop the server before generating config."); return; }

        int slots = NumberFrom(SlotsBox, 8, 1, 48);
        var server = new StringBuilder();
        server.AppendLine("[SERVER]");
        server.AppendLine($"NAME={ServerNameBox.Text.Trim()}");
        server.AppendLine($"PASSWORD={PasswordBox.Password}");
        server.AppendLine("ADMIN_PASSWORD=change_this_password");
        server.AppendLine("REGISTER_TO_LOBBY=1");
        server.AppendLine("PICKUP_MODE_ENABLED=1");
        server.AppendLine("LOCKED_ENTRY_LIST=0");
        server.AppendLine($"CARS={string.Join(';', cars)}");
        server.AppendLine($"TRACK={track}");
        server.AppendLine($"CONFIG_TRACK={LayoutBox.Text.Trim()}");
        server.AppendLine($"MAX_CLIENTS={slots}");
        server.AppendLine("UDP_PORT=9600");
        server.AppendLine("TCP_PORT=9600");
        server.AppendLine("HTTP_PORT=8081");
        server.AppendLine();

        if (NumberFrom(PracticeBox, 10, 0, 240) > 0)
        { server.AppendLine("[PRACTICE]"); server.AppendLine("NAME=Practice"); server.AppendLine($"TIME={NumberFrom(PracticeBox,10,0,240)}"); server.AppendLine("IS_OPEN=1"); server.AppendLine(); }
        if (NumberFrom(QualifyingBox, 10, 0, 120) > 0)
        { server.AppendLine("[QUALIFY]"); server.AppendLine("NAME=Qualifying"); server.AppendLine($"TIME={NumberFrom(QualifyingBox,10,0,120)}"); server.AppendLine("IS_OPEN=1"); server.AppendLine(); }
        server.AppendLine("[RACE]"); server.AppendLine("NAME=Race");
        server.AppendLine($"LAPS={NumberFrom(LapsBox,5,1,200)}"); server.AppendLine("TIME=0"); server.AppendLine("WAIT_TIME=60"); server.AppendLine("IS_OPEN=0");

        var entries = new StringBuilder();
        for (int i = 0; i < slots; i++)
        {
            entries.AppendLine($"[CAR_{i}]");
            entries.AppendLine($"MODEL={cars[i % cars.Length]}");
            entries.AppendLine("SKIN=");
            entries.AppendLine("SPECTATOR_MODE=0");
            entries.AppendLine("DRIVERNAME=");
            entries.AppendLine("TEAM=");
            entries.AppendLine("GUID=");
            entries.AppendLine("BALLAST=0");
            entries.AppendLine("RESTRICTOR=0");
            entries.AppendLine();
        }

        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            BackupIfExists(Path.Combine(cfg, "server_cfg.ini"), stamp);
            BackupIfExists(Path.Combine(cfg, "entry_list.ini"), stamp);
            File.WriteAllText(Path.Combine(cfg, "server_cfg.ini"), server.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(cfg, "entry_list.ini"), entries.ToString(), new UTF8Encoding(false));
            SaveProfile_Click(this, new System.Windows.RoutedEventArgs());
            Log("Server INI files generated with backups.");
            System.Windows.MessageBox.Show("Configuration generated.\nBackups of previous INI files were created.\n\nCheck track/layout IDs, car availability and pit-box count before hosting.");
        }
        catch (Exception ex) { System.Windows.MessageBox.Show("Could not write config:\n" + ex.Message); }
    }

    private static void BackupIfExists(string path, string stamp)
    {
        if (File.Exists(path)) File.Copy(path, path + ".backup_" + stamp, false);
    }

    private void CheckUpdates_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        MessageBox.Show(
            "Установлена версия 1.1.0.\\n\\nПроверка обновлений подготовлена в интерфейсе, но для автоматической загрузки нужно опубликовать релизы и подключить адрес репозитория.\\n\\nНастройки и профили уже хранятся отдельно от EXE и сохранятся при ручной замене файла.",
            "Обновления AC Launcher",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private void SaveSettings_Click(object sender, System.Windows.RoutedEventArgs e) => SaveSettings();
    private void SaveSettings()
    {
        var data = new { acPath = AcPathBox.Text.Trim(), serverExe = ServerExeBox.Text.Trim(), serverFolder = ServerFolderBox.Text.Trim() };
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        Log("Settings saved.");
    }
    private void LoadSettings()
    {
        if (!File.Exists(SettingsFile)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            var r = doc.RootElement;
            AcPathBox.Text = GetString(r, "acPath", "");
            ServerExeBox.Text = GetString(r, "serverExe", "");
            ServerFolderBox.Text = GetString(r, "serverFolder", "");
        }
        catch { }
    }
}
