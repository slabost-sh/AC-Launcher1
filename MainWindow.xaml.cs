using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Data;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxResult = System.Windows.MessageBoxResult;
using MessageBoxImage = System.Windows.MessageBoxImage;

namespace ACLauncher;

public partial class MainWindow : System.Windows.Window
{
    private Process? _serverProcess;
    // Пользовательские данные хранятся отдельно от EXE и не затираются обновлениями.
    private readonly string _dataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACLauncher");
    private string SettingsFile => Path.Combine(_dataDir, "settings.json");
    private string ProfileFile => Path.Combine(_dataDir, "race_profile.json");
    private string ServersFile => Path.Combine(_dataDir, "servers.json");
    private readonly List<ServerProfile> _profiles = new();
    private string? _activeProfileId;
    private bool _profilesReady;

    public string[] AiModeOptions { get; } = { "none", "auto", "fixed" };

    private string _language = "ru";
    private bool _languageReady;
    private List<PresetFolder> _presetFolders = new();
    private static readonly Dictionary<string, string> EnglishText = new(StringComparer.Ordinal)
    {
        ["AC LAUNCHER • УПРАВЛЕНИЕ СЕРВЕРОМ"] = "ASSETTO CORSA • SERVER MANAGEMENT",
        ["ПРОВЕРИТЬ ОБНОВЛЕНИЯ"] = "CHECK FOR UPDATES",
        ["● СЕРВЕР НЕ ЗАПУЩЕН"] = "● SERVER STOPPED",
        ["Обзор"] = "Overview", ["Настройка гонки"] = "Race setup", ["Настройки"] = "Settings",
        ["ОСНОВНОЕ"] = "MAIN", ["СПИСОК УЧАСТНИКОВ"] = "ENTRY LIST",
        ["ПРАВИЛА"] = "RULES", ["УСЛОВИЯ"] = "CONDITIONS", ["СЕССИИ"] = "SESSIONS",
        ["ДОПОЛНИТЕЛЬНО"] = "ADVANCED", ["ДЕТАЛИ"] = "DETAILS",
        ["ИГРА"] = "GAME", ["Установка Steam"] = "Steam installation", ["ХОСТИНГ"] = "HOSTING",
        ["Этот компьютер"] = "This PC", ["Хост + игрок"] = "Host + player",
        ["СТАРТОВАЯ СЕТКА"] = "STARTING GRID", ["Смешанный класс машин"] = "Mixed car classes",
        ["Несколько выбранных моделей"] = "Multiple selected models", ["УПРАВЛЕНИЕ СЕРВЕРОМ"] = "SERVER CONTROL",
        ["ЗАПУСТИТЬ СЕРВЕР"] = "START SERVER", ["ОСТАНОВИТЬ СЕРВЕР"] = "STOP SERVER",
        ["Обзор…"] = "Browse…", ["ЖУРНАЛ СЕРВЕРА"] = "SERVER LOG",
        ["МОИ СЕРВЕРЫ"] = "MY SERVERS", ["＋ ДОБАВИТЬ"] = "＋ ADD",
        ["КОПИРОВАТЬ"] = "DUPLICATE", ["УДАЛИТЬ"] = "DELETE",
        ["У каждого профиля свои трасса, машины и параметры заезда."] = "Each profile has its own track, cars and session settings.",
        ["ПРОФИЛЬ ЗАЕЗДА"] = "SESSION PROFILE", ["Название сервера"] = "Server name",
        ["Трасса (ID папки)"] = "Track (folder ID)",
        ["Модели машин (выбери несколько)"] = "Cars (select multiple)", ["СКАНИРОВАТЬ"] = "SCAN",
        ["Трассы ещё не просканированы"] = "Tracks have not been scanned yet",
        ["ID конфигурации трассы (необязательно)"] = "Track configuration ID (optional)",
        ["Слоты для игроков (включая хоста)"] = "Player slots (including host)",
        ["Практика, минут (0 = выкл.)"] = "Practice, minutes (0 = off)",
        ["Квалификация, минут (0 = выкл.)"] = "Qualifying, minutes (0 = off)",
        ["Круги гонки"] = "Race laps", ["Пароль сервера (необязательно)"] = "Server password (optional)",
        ["СОХРАНИТЬ СЕРВЕР"] = "SAVE SERVER", ["СОЗДАТЬ КОНФИГ"] = "GENERATE CONFIG",
        ["УСТАНОВЛЕННЫЕ МАШИНЫ — СМЕШАННАЯ СЕТКА"] = "INSTALLED CARS — MIXED GRID",
        ["НАЙТИ МАШИНЫ"] = "FIND CARS", ["ВЫБРАТЬ ВСЕ"] = "SELECT ALL",
        ["ОЧИСТИТЬ"] = "CLEAR", ["Машины ещё не найдены"] = "Cars have not been found yet",
        ["ПУТИ К ПАПКАМ"] = "FOLDER PATHS", ["Папка установки Assetto Corsa"] = "Assetto Corsa installation folder",
        ["Папка Dedicated Server (содержит acServer.exe и cfg)"] = "Dedicated Server folder (contains acServer.exe and cfg)",
        ["СОХРАНИТЬ НАСТРОЙКИ"] = "SAVE SETTINGS",
        ["Перед заменой INI-файлов создаются резервные копии. Сначала проверяйте конфигурацию на копии папки сервера. Проверьте ID трассы и конфигурации, число пит-боксов, порты и наличие выбранных машин."] = "INI files are backed up before replacement. Test on a copy of the server folder first. Check track/layout IDs, pit-box count, ports and selected cars.",
        ["Версия 1.5.2"] = "Version 1.5.2",
        ["AC LAUNCHER • WPF • AI TRAFFIC: ASSETTOSERVER"] = "AC LAUNCHER • WPF • AI TRAFFIC: ASSETTOSERVER",
        ["ЯЗЫК"] = "LANGUAGE",
        ["＋ СОЗДАТЬ"] = "＋ CREATE", ["КОПИЯ"] = "DUPLICATE",
        ["РЕЗЕРВНАЯ КОПИЯ"] = "BACK UP", ["ВОССТАНОВИТЬ"] = "RESTORE",
        ["ОБНОВИТЬ СПИСОК"] = "REFRESH LIST", ["ОТКРЫТЬ ПАПКУ"] = "OPEN FOLDER",
        ["ОТКРЫТЬ ПАПКУ PRESETS"] = "OPEN PRESETS FOLDER",
        ["＋ ДОБАВИТЬ ПАРАМЕТР"] = "＋ ADD SETTING",
        ["СЛУЧАЙНЫЕ СКИНЫ"] = "RANDOM SKINS",
        ["Выбрать случайный скин для каждой машины из установленного серверного контента"] = "Pick a random skin for each car from the installed server content",
        ["ACA3: teleport; ABAH: color change; ADAn: both"] = "ACA3: телепортация; ABAH: смена цвета; ADAn: оба параметра",
        ["ПЕРЕЧИТАТЬ"] = "RELOAD", ["СОХРАНИТЬ RULES"] = "SAVE RULES",
        ["СОХРАНИТЬ CONDITIONS"] = "SAVE CONDITIONS", ["СОХРАНИТЬ SESSIONS"] = "SAVE SESSIONS",
        ["СОХРАНИТЬ ADVANCED"] = "SAVE ADVANCED", ["СОХРАНИТЬ DETAILS"] = "SAVE DETAILS",
        ["СОХРАНИТЬ extra_cfg.yml"] = "SAVE extra_cfg.yml",
        ["СОХРАНИТЬ csp_extra_options.ini"] = "SAVE csp_extra_options.ini",
        ["СОХРАНИТЬ data_track_params.ini"] = "SAVE data_track_params.ini",
        ["ВОССТАНОВИТЬ ФАЙЛ"] = "RESTORE FILE",
        ["КОПИРОВАТЬ МАШИНУ"] = "CLONE CAR", ["УДАЛИТЬ ВСЕ"] = "DELETE ALL",
        ["＋ МАШИНА"] = "＋ ADD CAR", ["СОХРАНИТЬ ENTRY LIST"] = "SAVE ENTRY LIST",
        ["Фильтр по модели, скину, пилоту, команде или GUID"] = "Filter by car, skin, driver, team or GUID",
        ["Фильтр по пилотам из всех локальных пресетов"] = "Filter by drivers found in all local presets",
        ["AI=auto и AI=fixed работают только на AssettoServer при включённом EnableAi в extra_cfg.yml. Стандартный Kunos Dedicated Server не запускает AI-соперников."] = "AI=auto and AI=fixed only work on AssettoServer with EnableAi set in extra_cfg.yml. The stock Kunos Dedicated Server does not run AI opponents.",
        ["РАЗДЕЛ"] = "SECTION", ["КЛЮЧ"] = "KEY", ["ЗНАЧЕНИЕ"] = "VALUE",
        ["cm_content • JSON содержимого пресета (только просмотр)"] = "cm_content • preset content JSON (read-only)",
        ["ВАЖНО ОБ AI: стандартный Kunos Dedicated Server не запускает ИИ-соперников. Значения AI=auto и AI=fixed работают только при поддержке AssettoServer и включённом AI Traffic в extra_cfg.yml."] = "AI NOTE: the stock Kunos Dedicated Server does not run AI opponents. AI=auto and AI=fixed require AssettoServer support and AI Traffic enabled in extra_cfg.yml."
    };

    private static string Localize(string text, string language)
    {
        if (language == "en")
            return EnglishText.TryGetValue(text, out var translated) ? translated : text;
        return EnglishText.FirstOrDefault(kv => kv.Value == text).Key ?? text;
    }

    private void ApplyLanguage()
    {
        _languageReady = false;
        foreach (var item in WalkLogical(this))
        {
            if (item is System.Windows.Controls.TextBlock tb) tb.Text = Localize(tb.Text, _language);
            if (item is System.Windows.Controls.ContentControl cc && cc.Content is string content)
                cc.Content = Localize(content, _language);
            if (item is System.Windows.Controls.HeaderedContentControl hc && hc.Header is string header)
                hc.Header = Localize(header, _language);
            if (item is System.Windows.FrameworkElement fe && fe.ToolTip is string tip)
                fe.ToolTip = Localize(tip, _language);
        }
        LanguageBox.SelectedIndex = _language == "en" ? 1 : 0;
        ApplyPresetEditorLanguage15();
        LoadKnownDriversFilter();
        _languageReady = true;
    }

    private static IEnumerable<object> WalkLogical(System.Windows.DependencyObject root)
    {
        yield return root;
        foreach (var child in System.Windows.LogicalTreeHelper.GetChildren(root).Cast<object>())
            if (child is System.Windows.DependencyObject dependencyChild)
                foreach (var nested in WalkLogical(dependencyChild)) yield return nested;
    }

    private void LanguageBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_languageReady || LanguageBox.SelectedItem is not System.Windows.Controls.ComboBoxItem item) return;
        _language = item.Tag?.ToString() == "en" ? "en" : "ru";
        ApplyLanguage();
        SaveSettings();
    }

    private string? AcPath => AcPathBox.Text.Trim().Length == 0 ? null : AcPathBox.Text.Trim();

    public MainWindow()
    {
        InitializeComponent();
        if (EntryGrid.Columns.OfType<System.Windows.Controls.DataGridComboBoxColumn>().FirstOrDefault() is { } aiModeColumn)
            aiModeColumn.ItemsSource = AiModeOptions;
        Directory.CreateDirectory(_dataDir);
        LoadSettings();
        TryAutoDetect();
        LoadProfiles();
        ScanTracks(showMessages: false);
        RefreshPresets(showMessages: false);
        InitializePresetEditor15();
        OnPresetSelected15();
        ApplyLanguage();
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
        if (PresetsList.SelectedItem is PresetFolder) { LaunchSelectedPreset(); return; }
        var exe = ServerExeBox.Text.Trim();
        if (!File.Exists(exe)) { System.Windows.MessageBox.Show("Select a valid acServer.exe first."); return; }
        if (_serverProcess is { HasExited: false }) return;
        try
        {
            SaveSettings();
            SaveActiveProfile();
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
    private void ScanTracks_Click(object sender, System.Windows.RoutedEventArgs e) => ScanTracks(showMessages: true);

    private void ScanTracks(bool showMessages)
    {
        var currentTrack = TrackBox.Text.Trim();
        TrackBox.Items.Clear();

        if (AcPath == null)
        {
            TracksCountText.Text = "Сначала укажи папку Assetto Corsa в настройках.";
            if (showMessages) System.Windows.MessageBox.Show("Select Assetto Corsa folder first.");
            return;
        }

        var tracksFolder = Path.Combine(AcPath, "content", "tracks");
        if (!Directory.Exists(tracksFolder))
        {
            TracksCountText.Text = "Папка content\\tracks не найдена.";
            if (showMessages) System.Windows.MessageBox.Show("Could not find content\\tracks.");
            return;
        }

        var trackIds = Directory.GetDirectories(tracksFolder)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var trackId in trackIds)
            TrackBox.Items.Add(trackId);

        // Editable ComboBox keeps custom IDs and profile values even if a track
        // is not present in the current installation.
        TrackBox.Text = currentTrack;
        TracksCountText.Text = $"Найдено трасс: {trackIds.Length}. Можно выбрать из списка или ввести ID вручную.";
        Log($"Scanned tracks: {trackIds.Length}");

        if (showMessages)
            System.Windows.MessageBox.Show($"Найдено трасс: {trackIds.Length}", "Сканирование трасс",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
    }

    private void SelectAllCars_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        for (int i = 0; i < CarsList.Items.Count; i++) CarsList.SelectedItems.Add(CarsList.Items[i]);
    }
    private void ClearCars_Click(object sender, System.Windows.RoutedEventArgs e) => CarsList.SelectedItems.Clear();

    private int NumberFrom(System.Windows.Controls.TextBox box, int fallback, int min, int max)
        => int.TryParse(box.Text, out int n) ? Math.Clamp(n, min, max) : fallback;

    private HashSet<string> _savedCars = new();

    private void LoadProfiles()
    {
        try
        {
            if (File.Exists(ServersFile))
                _profiles.AddRange(JsonSerializer.Deserialize<List<ServerProfile>>(File.ReadAllText(ServersFile)) ?? new());
        }
        catch (Exception ex) { Log("Не удалось прочитать список серверов: " + ex.Message); }

        if (_profiles.Count == 0)
        {
            var legacy = new ServerProfile { Id = Guid.NewGuid().ToString("N"), Name = "Мой сервер" };
            if (File.Exists(ProfileFile))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(ProfileFile));
                    var r = doc.RootElement;
                    legacy.Name = GetString(r, "serverName", legacy.Name);
                    legacy.Track = GetString(r, "track", legacy.Track);
                    legacy.Layout = GetString(r, "layout", "");
                    legacy.Slots = GetInt(r, "slots", 8);
                    legacy.Practice = GetInt(r, "practice", 10);
                    legacy.Qualifying = GetInt(r, "qualifying", 10);
                    legacy.Laps = GetInt(r, "laps", 5);
                    legacy.Password = GetString(r, "password", "");
                    if (r.TryGetProperty("cars", out var arr) && arr.ValueKind == JsonValueKind.Array)
                        legacy.Cars = arr.EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                }
                catch { Log("Старый профиль прочитать не удалось; создан новый."); }
            }
            _profiles.Add(legacy);
            SaveProfiles();
        }

        _profilesReady = true;
        RefreshServerList(_profiles[0].Id);
    }

    private void SaveProfiles() =>
        File.WriteAllText(ServersFile, JsonSerializer.Serialize(_profiles, new JsonSerializerOptions { WriteIndented = true }));

    private void RefreshServerList(string? selectId)
    {
        ServersList.ItemsSource = null;
        ServersList.ItemsSource = _profiles;
        ServersList.DisplayMemberPath = "Name";
        var selected = _profiles.FirstOrDefault(p => p.Id == selectId) ?? _profiles.FirstOrDefault();
        ServersList.SelectedItem = selected;
    }

    private ServerProfile ReadEditor() => new()
    {
        Id = _activeProfileId ?? Guid.NewGuid().ToString("N"),
        Name = string.IsNullOrWhiteSpace(ServerNameBox.Text) ? "Новый сервер" : ServerNameBox.Text.Trim(),
        Track = TrackBox.Text.Trim(), Layout = LayoutBox.Text.Trim(),
        Slots = NumberFrom(SlotsBox, 8, 1, 48), Practice = NumberFrom(PracticeBox, 10, 0, 240),
        Qualifying = NumberFrom(QualifyingBox, 10, 0, 120), Laps = NumberFrom(LapsBox, 5, 1, 200),
        Password = PasswordBox.Password, Cars = CarsList.SelectedItems.Cast<string>().ToList()
    };

    private void SaveActiveProfile()
    {
        if (!_profilesReady || _activeProfileId == null) return;
        var index = _profiles.FindIndex(p => p.Id == _activeProfileId);
        if (index < 0) return;
        _profiles[index] = ReadEditor();
        SaveProfiles();
    }

    private void ApplyProfile(ServerProfile p)
    {
        _activeProfileId = p.Id;
        ServerNameBox.Text = p.Name; TrackBox.Text = p.Track; LayoutBox.Text = p.Layout;
        SlotsBox.Text = p.Slots.ToString(); PracticeBox.Text = p.Practice.ToString();
        QualifyingBox.Text = p.Qualifying.ToString(); LapsBox.Text = p.Laps.ToString();
        PasswordBox.Password = p.Password;
        _savedCars = p.Cars.ToHashSet();
        if (CarsList.Items.Count > 0) ScanCars();
    }

    private void ServersList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_profilesReady || ServersList.SelectedItem is not ServerProfile selected || selected.Id == _activeProfileId) return;
        var oldId = _activeProfileId;
        if (oldId != null)
        {
            var index = _profiles.FindIndex(p => p.Id == oldId);
            if (index >= 0) { _profiles[index] = ReadEditor(); SaveProfiles(); }
        }
        ApplyProfile(selected);
    }

    private void AddServer_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (!_profilesReady) return;
        SaveActiveProfile();
        var p = new ServerProfile { Id = Guid.NewGuid().ToString("N"), Name = "Новый сервер " + (_profiles.Count + 1) };
        _profiles.Add(p); SaveProfiles(); RefreshServerList(p.Id); ApplyProfile(p);
        Log("Создан новый профиль сервера.");
    }

    private void DuplicateServer_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (!_profilesReady) return;
        SaveActiveProfile();
        var source = _profiles.FirstOrDefault(p => p.Id == _activeProfileId);
        if (source == null) return;
        var copy = JsonSerializer.Deserialize<ServerProfile>(JsonSerializer.Serialize(source))!;
        copy.Id = Guid.NewGuid().ToString("N"); copy.Name += " — копия";
        _profiles.Add(copy); SaveProfiles(); RefreshServerList(copy.Id); ApplyProfile(copy);
    }

    private void DeleteServer_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_profiles.Count <= 1) { MessageBox.Show("Нельзя удалить последний профиль."); return; }
        if (ServersList.SelectedItem is not ServerProfile selected) return;
        if (MessageBox.Show($"Удалить профиль «{selected.Name}»?", "Удаление сервера", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _profiles.Remove(selected); SaveProfiles();
        var next = _profiles[0]; RefreshServerList(next.Id); ApplyProfile(next);
    }

    private void SaveProfile_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        SaveActiveProfile();
        Log("Профиль сервера сохранён.");
        MessageBox.Show("Настройки сервера сохранены.");
    }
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
            SaveActiveProfile();
            Log("Server INI files generated with backups.");
            System.Windows.MessageBox.Show("Configuration generated.\nBackups of previous INI files were created.\n\nCheck track/layout IDs, car availability and pit-box count before hosting.");
        }
        catch (Exception ex) { System.Windows.MessageBox.Show("Could not write config:\n" + ex.Message); }
    }

    private static void BackupIfExists(string path, string stamp)
    {
        if (File.Exists(path)) File.Copy(path, path + ".backup_" + stamp, false);
    }

    private static readonly HttpClient UpdateHttp = new();
    private const string GitHubLatestReleaseApi = "https://api.github.com/repos/slabost-sh/AC-Launcher1/releases/latest";
    private const string UpdateZipName = "ACLauncher-win-x64.zip";
    private const string UpdateChecksumName = "ACLauncher-win-x64.zip.sha256";

    private async void CheckUpdates_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var updateButton = sender as System.Windows.Controls.Button;
        if (updateButton != null) updateButton.IsEnabled = false;
        try
        {
            Log("Проверяем обновления на GitHub...");
            if (!UpdateHttp.DefaultRequestHeaders.UserAgent.Any())
                UpdateHttp.DefaultRequestHeaders.UserAgent.ParseAdd("ACLauncher-Updater/1.0");
            using var response = await UpdateHttp.GetAsync(GitHubLatestReleaseApi);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            var tag = root.GetProperty("tag_name").GetString() ?? "";
            var remoteText = tag.TrimStart('v', 'V');
            var localVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 1, 0);
            if (!Version.TryParse(remoteText, out var remoteVersion))
                throw new InvalidDataException("GitHub вернул некорректный номер версии: " + tag);

            if (remoteVersion <= localVersion)
            {
                MessageBox.Show($"Установлена последняя версия ({localVersion}).", "Обновления AC Launcher",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                Log("Обновлений нет.");
                return;
            }

            var assets = root.GetProperty("assets").EnumerateArray().ToArray();
            string? FindAssetUrl(string name)
            {
                foreach (var asset in assets)
                    if (string.Equals(asset.GetProperty("name").GetString(), name, StringComparison.OrdinalIgnoreCase))
                        return asset.GetProperty("browser_download_url").GetString();
                return null;
            }
            var zipUrl = FindAssetUrl(UpdateZipName);
            var checksumUrl = FindAssetUrl(UpdateChecksumName);
            if (string.IsNullOrWhiteSpace(zipUrl) || string.IsNullOrWhiteSpace(checksumUrl))
                throw new InvalidDataException("В релизе отсутствует архив или файл контрольной суммы.");

            var answer = MessageBox.Show(
                $"Доступна новая версия {remoteVersion}.\\nУстановленная версия: {localVersion}.\\n\\nСкачать и установить обновление?",
                "Обновление AC Launcher", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
            if (answer != System.Windows.MessageBoxResult.Yes) return;

            var updateDir = Path.Combine(_dataDir, "updates");
            Directory.CreateDirectory(updateDir);
            var archivePath = Path.Combine(updateDir, UpdateZipName);
            Log("Скачиваем обновление...");
            var archiveBytes = await UpdateHttp.GetByteArrayAsync(zipUrl);
            var checksumText = await UpdateHttp.GetStringAsync(checksumUrl);
            var expectedHash = checksumText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0]
                .Trim().ToLowerInvariant();
            var actualHash = Convert.ToHexString(SHA256.HashData(archiveBytes)).ToLowerInvariant();
            if (expectedHash.Length != 64 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expectedHash), Encoding.ASCII.GetBytes(actualHash)))
                throw new InvalidDataException("Контрольная сумма обновления не совпала. Установка отменена.");

            await File.WriteAllBytesAsync(archivePath, archiveBytes);
            var appPath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrWhiteSpace(appPath)) throw new InvalidOperationException("Не удалось определить путь к лаунчеру.");
            // Загружаем помощник отдельно: он нужен и пользователям предыдущих версий лаунчера.
            var updaterPath = Path.Combine(updateDir, "Updater.ps1");
            var updaterUrl = "https://raw.githubusercontent.com/slabost-sh/AC-Launcher1/main/Updater.ps1";
            await File.WriteAllTextAsync(updaterPath, await UpdateHttp.GetStringAsync(updaterUrl), Encoding.UTF8);

            var start = new ProcessStartInfo { FileName = "powershell.exe", UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-ExecutionPolicy");
            start.ArgumentList.Add("Bypass");
            start.ArgumentList.Add("-File");
            start.ArgumentList.Add(updaterPath);
            start.ArgumentList.Add("-ProcessId");
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            start.ArgumentList.Add("-ArchivePath");
            start.ArgumentList.Add(archivePath);
            start.ArgumentList.Add("-InstallDir");
            start.ArgumentList.Add(AppContext.BaseDirectory);
            start.ArgumentList.Add("-ExeName");
            start.ArgumentList.Add(Path.GetFileName(appPath));

            var updaterProcess = Process.Start(start);
            if (updaterProcess == null) throw new InvalidOperationException("Не удалось запустить помощник обновления.");
            Log("Обновление проверено. Закрываем лаунчер для установки...");
            Close();
        }
        catch (Exception ex)
        {
            Log("Ошибка обновления: " + ex.Message);
            MessageBox.Show("Не удалось проверить или установить обновление.\\n\\n" + ex.Message,
                "Обновления AC Launcher", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
        finally
        {
            if (updateButton != null && IsLoaded) updateButton.IsEnabled = true;
        }
    }


    private string? PresetsDirectory => PresetWorkspace.FindPresetsDirectory(ServerFolderBox.Text.Trim(), AcPath);

    private void RefreshPresets_Click(object sender, System.Windows.RoutedEventArgs e) => RefreshPresets(showMessages: true);

    private void RefreshPresets(bool showMessages)
    {
        var previousSelection = SelectedPresetPath;
        var root = PresetsDirectory;
        PresetsPathText.Text = root ?? "Папка server\\presets не найдена. Укажи путь к Assetto Corsa или Dedicated Server в настройках.";
        _presetFolders = new List<PresetFolder>();
        if (root != null)
        {
            foreach (var dir in Directory.EnumerateDirectories(root).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                var cfg = Path.Combine(dir, "server_cfg.ini");
                if (!File.Exists(cfg)) continue;
                var serverName = ReadIniValue(cfg, "SERVER", "NAME");
                var display = string.IsNullOrWhiteSpace(serverName) ? Path.GetFileName(dir) : serverName;
                _presetFolders.Add(new PresetFolder
                {
                    FolderName = Path.GetFileName(dir) ?? dir,
                    DisplayName = display == Path.GetFileName(dir) ? display : display + "  [" + Path.GetFileName(dir) + "]",
                    FullPath = dir,
                    ServerName = display,
                    HasEntryList = File.Exists(Path.Combine(dir, "entry_list.ini")),
                    HasExtraCfg = File.Exists(Path.Combine(dir, "extra_cfg.yml")),
                    HasCmContent = Directory.Exists(Path.Combine(dir, "cm_content"))
                });
            }
        }
        PresetsList.ItemsSource = null;
        PresetsList.ItemsSource = _presetFolders;
        LoadKnownDriversFilter();
        var restoredSelection = _presetFolders.FirstOrDefault(x =>
            string.Equals(x.FullPath, previousSelection, StringComparison.OrdinalIgnoreCase));
        if (restoredSelection != null) PresetsList.SelectedItem = restoredSelection;
        else if (_presetFolders.Count > 0) PresetsList.SelectedIndex = 0;
        else PresetDetailsText.Text = "Пресеты с server_cfg.ini не найдены.";
        if (showMessages) Log($"Найдено пресетов: {_presetFolders.Count}.");
    }

    private static string ReadIniValue(string path, string section, string key)
    {
        try { return PresetWorkspace.ReadIniValue(path, section, key); }
        catch { return ""; }
    }

    private void PresetsList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (PresetsList.SelectedItem is not PresetFolder preset) return;
        LoadPresetEditor();
        OnPresetSelected15();
        var cfg = Path.Combine(preset.FullPath, "server_cfg.ini");
        var entry = Path.Combine(preset.FullPath, "entry_list.ini");
        var carCount = 0;
        if (File.Exists(entry))
        {
            try { carCount = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(entry), @"(?m)^\s*\[CAR_").Count; }
            catch { }
        }
        var files = Directory.EnumerateFiles(preset.FullPath, "*", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName).Where(n => n != null).OrderBy(n => n).ToArray();
        PresetDetailsText.Text =
            $"Отображаемое имя: {preset.ServerName}{Environment.NewLine}" +
            $"Имя папки: {preset.FolderName}{Environment.NewLine}" +
            $"Трасса: {ReadIniValue(cfg, "SERVER", "TRACK")}{Environment.NewLine}" +
            $"Конфигурация: {ReadIniValue(cfg, "SERVER", "CONFIG_TRACK")}{Environment.NewLine}" +
            $"Слоты: {ReadIniValue(cfg, "SERVER", "MAX_CLIENTS")}{Environment.NewLine}" +
            $"Модели в CARS: {ReadIniValue(cfg, "SERVER", "CARS")}{Environment.NewLine}" +
            $"Записей CAR в entry_list.ini: {carCount}{Environment.NewLine}" +
            $"entry_list.ini: {(preset.HasEntryList ? "есть" : "нет")}{Environment.NewLine}" +
            $"extra_cfg.yml: {(preset.HasExtraCfg ? "есть" : "нет")}{Environment.NewLine}" +
            $"cm_content: {(preset.HasCmContent ? "есть" : "нет")}{Environment.NewLine}{Environment.NewLine}" +
            "Файлы в корне пресета:" + Environment.NewLine + string.Join(Environment.NewLine, files);
    }


    private readonly System.Collections.ObjectModel.ObservableCollection<EntryRow> _entryRows = new();
    private System.ComponentModel.ICollectionView? _entryRowsView;
    private (string Path, string Hash)? _mainPresetSnapshot15;
    private (string Path, string Hash)? _entryPresetSnapshot15;
    private string? SelectedPresetPath => (PresetsList.SelectedItem as PresetFolder)?.FullPath;
    private string? SelectedPresetCfg => SelectedPresetPath == null ? null : Path.Combine(SelectedPresetPath, "server_cfg.ini");

    private void ReloadPresetEditor_Click(object sender, System.Windows.RoutedEventArgs e) => LoadPresetEditor();
    private void LoadPresetEditor()
    {
        var path=SelectedPresetCfg; if(path==null || !File.Exists(path)) return;
        EditServerName.Text=ReadIniValue(path,"SERVER","NAME");
        EditTrack.Text=ReadIniValue(path,"SERVER","TRACK");
        EditTrackConfig.Text=ReadIniValue(path,"SERVER","CONFIG_TRACK");
        LoadMainSelectors15(path);
        EditMaxClients.Text=ReadIniValue(path,"SERVER","MAX_CLIENTS");
        EditUdpPort.Text=ReadIniValue(path,"SERVER","UDP_PORT");
        EditTcpPort.Text=ReadIniValue(path,"SERVER","TCP_PORT");
        EditHttpPort.Text=ReadIniValue(path,"SERVER","HTTP_PORT");
        EditPassword.Text=ReadIniValue(path,"SERVER","PASSWORD");
        _mainPresetSnapshot15 = (Path.GetFullPath(path), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
        _entryRows.Clear();
        var entry=Path.Combine(SelectedPresetPath!,"entry_list.ini");
        _entryPresetSnapshot15 = (Path.GetFullPath(entry), File.Exists(entry)
            ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry))) : "<missing>");
        if(File.Exists(entry))
        {
            var raw=File.ReadAllText(entry);
            var blocks=System.Text.RegularExpressions.Regex.Matches(raw,@"(?ms)^\s*\[CAR_\d+\]\s*(.*?)(?=^\s*\[|\z)");
            foreach(System.Text.RegularExpressions.Match b in blocks)
            {
                string V(string k)=>IniBlockValue(b.Value,k);
                var skinField = V("SKIN");
                var skinSeparator = skinField.IndexOf('/');
                var entryRow = new EntryRow{Model=V("MODEL"),Skin=skinSeparator >= 0 ? skinField[..skinSeparator] : skinField,
                    CspCode=skinSeparator >= 0 ? skinField[(skinSeparator+1)..] : "",
                    DriverName=V("DRIVERNAME"),Team=V("TEAM"),Guid=V("GUID"),Ballast=V("BALLAST"),Restrictor=V("RESTRICTOR"),
                    AiMode=string.IsNullOrWhiteSpace(V("AI"))?"none":V("AI").Trim().ToLowerInvariant(),SpectatorMode=V("SPECTATOR_MODE"),RawBlock=b.Value};
                RefreshEntrySkins15(entryRow);
                _entryRows.Add(entryRow);
            }
        }
        _entryRowsView = CollectionViewSource.GetDefaultView(_entryRows);
        _entryRowsView.Filter = item =>
        {
            if (item is not EntryRow row) return false;
            var query = EntrySearchBox.Text.Trim();
            var matchesQuery = query.Length == 0 || row.Model.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.Skin.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.DriverName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.Team.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.Guid.Contains(query, StringComparison.OrdinalIgnoreCase);
            if (!matchesQuery) return false;
            if (KnownDriverFilterBox.SelectedItem is KnownDriverOption driver)
                return row.DriverName.Equals(driver.DriverName, StringComparison.OrdinalIgnoreCase) &&
                    (driver.Guid.Length == 0 || row.Guid.Equals(driver.Guid, StringComparison.OrdinalIgnoreCase));
            return true;
        };
        EntryGrid.ItemsSource=_entryRowsView;
        RefreshEntryChoiceLists15();
        PresetDetailsText.Text=$"Папка: {Path.GetFileName(SelectedPresetPath)}\\nИзменения записываются в исходную папку пресета. Перед записью создаётся резервная копия.";
        LoadTrackPreview();
    }
    private static string IniBlockValue(string block,string key)
    {
        foreach(var line in block.Split(new[]{"\r\n","\n"},StringSplitOptions.None)){var p=line.IndexOf('=');if(p>0&&line[..p].Trim().Equals(key,StringComparison.OrdinalIgnoreCase))return line[(p+1)..].Trim();}
        return "";
    }
    private void LoadMainSelectors15(string cfgPath)
    {
        var currentTrack = ReadIniValue(cfgPath, "SERVER", "TRACK").Trim();
        var currentLayout = ReadIniValue(cfgPath, "SERVER", "CONFIG_TRACK").Trim();
        var selectedCars = ReadIniValue(cfgPath, "SERVER", "CARS")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        EditTrack.Items.Clear();
        EditTrackConfig.Items.Clear();
        EditCarsList.Items.Clear();
        EditMaxClients.ItemsSource = Enumerable.Range(1, 128).Select(n => n.ToString()).ToArray();

        var serverRoot = Path.GetDirectoryName(ServerExeBox.Text.Trim()) ?? ServerFolderBox.Text.Trim();
        var serverContent = Path.Combine(serverRoot, "content");
        var clientContent = string.IsNullOrWhiteSpace(AcPath) ? "" : Path.Combine(AcPath, "content");
        var contentRoot = Directory.Exists(serverContent) ? serverContent : clientContent;

        var tracksRoot = Path.Combine(contentRoot, "tracks");
        if (Directory.Exists(tracksRoot))
        {
            foreach (var dir in Directory.GetDirectories(tracksRoot).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
                EditTrack.Items.Add(Path.GetFileName(dir));
        }
        EditTrack.Text = currentTrack;

        var layoutsRoot = Path.Combine(tracksRoot, currentTrack, "configs");
        EditTrackConfig.Items.Add("");
        if (Directory.Exists(layoutsRoot))
            foreach (var dir in Directory.GetDirectories(layoutsRoot).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
                EditTrackConfig.Items.Add(Path.GetFileName(dir));
        EditTrackConfig.Text = currentLayout;

        var carsRoot = Path.Combine(contentRoot, "cars");
        var availableCars = Directory.Exists(carsRoot)
            ? Directory.GetDirectories(carsRoot).Select(Path.GetFileName).Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();
        foreach (var car in availableCars)
        {
            EditCarsList.Items.Add(car);
            if (selectedCars.Contains(car)) EditCarsList.SelectedItems.Add(car);
        }
        if (EntryGrid.Columns.FirstOrDefault() is System.Windows.Controls.DataGridComboBoxColumn modelColumn)
            modelColumn.ItemsSource = availableCars;
    }

    private void RefreshEntryChoiceLists15()
    {
        string[] WithCurrent(string[] defaults, Func<EntryRow, string> selector) =>
            defaults.Concat(_entryRows.Select(selector).Where(v => !string.IsNullOrWhiteSpace(v)))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (EntryGrid.Columns.Count > 7)
        {
            if (EntryGrid.Columns[5] is System.Windows.Controls.DataGridComboBoxColumn ballast)
                ballast.ItemsSource = WithCurrent(new[] { "0", "25", "50", "75", "100", "150", "200", "300" }, r => r.Ballast);
            if (EntryGrid.Columns[6] is System.Windows.Controls.DataGridComboBoxColumn restrictor)
                restrictor.ItemsSource = WithCurrent(new[] { "0", "10", "20", "30", "40", "50", "75", "100" }, r => r.Restrictor);
            if (EntryGrid.Columns[7] is System.Windows.Controls.DataGridComboBoxColumn spectator)
                spectator.ItemsSource = WithCurrent(new[] { "0", "1" }, r => r.SpectatorMode);
        }
    }

    private void EditTrack_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (EditTrackConfig == null || EditTrack == null) return;
        var track = EditTrack.SelectedItem?.ToString() ?? EditTrack.Text;
        var serverRoot = Path.GetDirectoryName(ServerExeBox.Text.Trim()) ?? ServerFolderBox.Text.Trim();
        var serverContent = Path.Combine(serverRoot, "content");
        var clientContent = string.IsNullOrWhiteSpace(AcPath) ? "" : Path.Combine(AcPath, "content");
        var contentRoot = Directory.Exists(serverContent) ? serverContent : clientContent;
        EditTrackConfig.Items.Clear();
        EditTrackConfig.Items.Add("");
        if (string.IsNullOrWhiteSpace(contentRoot) || !Directory.Exists(contentRoot))
        {
            EditTrackConfig.SelectedIndex = 0;
            return;
        }
        var layouts = Path.Combine(contentRoot, "tracks", track, "configs");
        if (Directory.Exists(layouts))
            foreach (var dir in Directory.GetDirectories(layouts).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
                EditTrackConfig.Items.Add(Path.GetFileName(dir));
        EditTrackConfig.SelectedIndex = 0;
    }

    private void RefreshEntrySkins15(EntryRow row)
    {
        var serverRoot = Path.GetDirectoryName(ServerExeBox.Text.Trim()) ?? ServerFolderBox.Text.Trim();
        var serverContent = Path.Combine(serverRoot, "content");
        var clientContent = string.IsNullOrWhiteSpace(AcPath) ? "" : Path.Combine(AcPath, "content");
        var contentRoot = Directory.Exists(serverContent) ? serverContent : clientContent;
        var safeModel = row.Model?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(contentRoot) || string.IsNullOrWhiteSpace(safeModel) ||
            !string.Equals(Path.GetFileName(safeModel), safeModel, StringComparison.Ordinal))
        {
            row.AvailableSkins = Array.Empty<string>();
            return;
        }
        var skins = Path.Combine(contentRoot, "cars", safeModel, "skins");
        row.AvailableSkins = Directory.Exists(skins)
            ? Directory.GetDirectories(skins).Select(Path.GetFileName).Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();
        if (row.Skin.Length > 0 && !row.AvailableSkins.Contains(row.Skin, StringComparer.OrdinalIgnoreCase))
            row.AvailableSkins = row.AvailableSkins.Append(row.Skin).ToArray();
    }

    private void EntryGrid_CellEditEnding(object sender, System.Windows.Controls.DataGridCellEditEndingEventArgs e)
    {
        if (e.Column.DisplayIndex != 0 || e.Row.Item is not EntryRow row) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            RefreshEntrySkins15(row);
            EntryGrid.Items.Refresh();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void LoadTrackPreview()
    {
        TrackPreview.Source=null; var id=EditTrack.Text.Trim(); if(id==""||AcPath==null)return;
        var ui=Path.Combine(AcPath,"content","tracks",id,"ui");
        var paths=new[]{Path.Combine(ui,"ui_track.png"),Path.Combine(ui,"preview.png"),Path.Combine(ui,"outline.png"),Path.Combine(AcPath,"content","tracks",id,"map.png")};
        var f=paths.FirstOrDefault(File.Exists);
        if(f==null){TrackPreviewCaption.Text="Превью трассы не найдено в локальном контенте.";return;}
        try{var b=new System.Windows.Media.Imaging.BitmapImage();b.BeginInit();b.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;b.UriSource=new Uri(f);b.DecodePixelWidth=420;b.EndInit();TrackPreview.Source=b;TrackPreviewCaption.Text=id;}catch{TrackPreviewCaption.Text="Не удалось загрузить изображение.";}
    }
    private void BackupPresetFile(string path)
    {
        if (SelectedPresetPath == null) throw new InvalidOperationException("Пресет не выбран.");
        _workspace.BackupPreset(SelectedPresetPath);
    }
    private void SaveMainPreset_Click(object sender,System.Windows.RoutedEventArgs e)
    {
        var path=SelectedPresetCfg;if(path==null||!File.Exists(path)){MessageBox.Show("Сначала выбери пресет.");return;}
        if(!int.TryParse(EditMaxClients.Text,out var n)||n<1||n>128){MessageBox.Show("Максимум игроков: число от 1 до 128.");return;}
        var currentHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        if (_mainPresetSnapshot15 is { } snapshot && string.Equals(snapshot.Path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(snapshot.Hash, currentHash, StringComparison.Ordinal))
        {
            var answer = MessageBox.Show(_language == "en"
                ? "server_cfg.ini changed outside the launcher after it was loaded. Reload MAIN instead of overwriting those changes?"
                : "server_cfg.ini изменился вне лаунчера после загрузки. Перечитать MAIN вместо перезаписи этих изменений?",
                _language == "en" ? "External changes detected" : "Обнаружены внешние изменения",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
            if (answer == MessageBoxResult.Yes) { LoadPresetEditor(); return; }
        }
        foreach(var portText in new[]{EditUdpPort.Text,EditTcpPort.Text,EditHttpPort.Text})
            if(!string.IsNullOrWhiteSpace(portText)&&(!int.TryParse(portText,out var port)||port<1||port>65535)){MessageBox.Show("Порты должны быть числами от 1 до 65535.");return;}
        try{BackupPresetFile(path);var t=File.ReadAllText(path);foreach(var kv in new[]{("NAME",EditServerName.Text),("TRACK",EditTrack.Text),("CONFIG_TRACK",EditTrackConfig.Text),("CARS",string.Join(";",EditCarsList.SelectedItems.Cast<string>())),("MAX_CLIENTS",n.ToString()),("UDP_PORT",EditUdpPort.Text),("TCP_PORT",EditTcpPort.Text),("HTTP_PORT",EditHttpPort.Text),("PASSWORD",EditPassword.Text)})t=SetIniValue(t,"SERVER",kv.Item1,kv.Item2);File.WriteAllText(path,t,new UTF8Encoding(false));_mainPresetSnapshot15=(Path.GetFullPath(path),Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));Log("Сохранён MAIN: "+Path.GetFileName(SelectedPresetPath));MessageBox.Show("Сохранено в server_cfg.ini выбранного пресета.");RefreshPresets(false);LoadPresetEditor();}catch(Exception ex){MessageBox.Show("Ошибка сохранения: "+ex.Message);}
    }
    private static string SetIniValue(string text,string section,string key,string value)
        => PresetWorkspace.SetIniValue(text,section,key,value);
    private void LoadKnownDriversFilter()
    {
        if (KnownDriverFilterBox == null) return;
        var current = KnownDriverFilterBox.SelectedItem as KnownDriverOption;
        KnownDriverFilterBox.Items.Clear();
        KnownDriverFilterBox.Items.Add(_language == "en" ? "All drivers" : "Все пилоты");
        var known = new Dictionary<string, KnownDriverOption>(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in _presetFolders)
        {
            var path = Path.Combine(preset.FullPath, "entry_list.ini");
            if (!File.Exists(path)) continue;
            var raw = File.ReadAllText(path);
            var matches = System.Text.RegularExpressions.Regex.Matches(raw, @"(?ms)^\s*\[CAR_\d+\]\s*(.*?)(?=^\s*\[|\z)");
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                var driverName = IniBlockValue(match.Groups[1].Value, "DRIVERNAME").Trim();
                var guid = IniBlockValue(match.Groups[1].Value, "GUID").Trim();
                if (driverName.Length == 0 && guid.Length == 0) continue;
                var option = new KnownDriverOption(driverName, guid);
                known[driverName + "|" + guid] = option;
            }
        }
        foreach (var option in known.Values.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase))
            KnownDriverFilterBox.Items.Add(option);
        KnownDriverFilterBox.SelectedItem = current == null ? KnownDriverFilterBox.Items[0] :
            KnownDriverFilterBox.Items.OfType<KnownDriverOption>().FirstOrDefault(x =>
                x.DriverName.Equals(current.DriverName, StringComparison.OrdinalIgnoreCase) &&
                x.Guid.Equals(current.Guid, StringComparison.OrdinalIgnoreCase)) ?? KnownDriverFilterBox.Items[0];
    }

    private void KnownDriverFilter_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => _entryRowsView?.Refresh();
    private void EntrySearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => _entryRowsView?.Refresh();
    private void AddEntry_Click(object sender,System.Windows.RoutedEventArgs e)=>_entryRows.Add(new EntryRow());
    private void RandomizeSkins_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var serverRoot = Path.GetDirectoryName(ServerExeBox.Text.Trim()) ?? ServerFolderBox.Text.Trim();
        var serverCars = Path.Combine(serverRoot, "content", "cars");
        var clientCars = AcPath == null ? "" : Path.Combine(AcPath, "content", "cars");
        var carsRoot = Directory.Exists(serverCars) ? serverCars : clientCars;
        if (!Directory.Exists(carsRoot))
        {
            MessageBox.Show(_language == "en" ? "Could not find a cars content folder in the server or client installation." : "Не найдена папка content/cars ни у сервера, ни у клиентской установки.");
            return;
        }
        EntryGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Cell, true);
        EntryGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
        var safeCarsRoot = Path.GetFullPath(carsRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var changed = 0;
        foreach (var row in _entryRows)
        {
            if (string.IsNullOrWhiteSpace(row.Model) || !string.Equals(Path.GetFileName(row.Model), row.Model, StringComparison.Ordinal)) continue;
            var carPath = Path.GetFullPath(Path.Combine(carsRoot, row.Model));
            if (!carPath.StartsWith(safeCarsRoot, StringComparison.OrdinalIgnoreCase)) continue;
            var skinsPath = Path.Combine(carPath, "skins");
            if (!Directory.Exists(skinsPath)) continue;
            var skins = Directory.GetDirectories(skinsPath).Select(Path.GetFileName)
                .Where(x => !string.IsNullOrWhiteSpace(x)).Cast<string>().ToArray();
            if (skins.Length == 0) continue;
            row.Skin = skins[Random.Shared.Next(skins.Length)];
            changed++;
        }
        EntryGrid.Items.Refresh();
        MessageBox.Show(_language == "en"
            ? $"Random skins selected for {changed} of {_entryRows.Count} entries. Save ENTRY LIST to write them to the preset."
            : $"Случайные скины выбраны для {changed} из {_entryRows.Count} записей. Нажми «СОХРАНИТЬ ENTRY LIST», чтобы записать их в пресет.");
    }
    private void DeleteEntry_Click(object sender,System.Windows.RoutedEventArgs e){if(EntryGrid.SelectedItem is EntryRow r)_entryRows.Remove(r);}
    private void CloneEntry_Click(object sender,System.Windows.RoutedEventArgs e)
    {
        if(EntryGrid.SelectedItem is not EntryRow r){MessageBox.Show("Выбери машину для копирования.");return;}
        var copy=new EntryRow{Model=r.Model,Skin=r.Skin,CspCode=r.CspCode,DriverName=r.DriverName,Team=r.Team,Guid="",Ballast=r.Ballast,Restrictor=r.Restrictor,AiMode=r.AiMode,SpectatorMode=r.SpectatorMode};
        RefreshEntrySkins15(copy);
        _entryRows.Insert(_entryRows.IndexOf(r)+1,copy);
        EntryGrid.SelectedItem=copy;
    }
    private void ClearEntries_Click(object sender,System.Windows.RoutedEventArgs e)
    {
        if(MessageBox.Show("Удалить все машины из entry_list.ini?","Очистить список",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        _entryRows.Clear();
    }
    private void SaveEntryList_Click(object sender,System.Windows.RoutedEventArgs e)
    {
        if(SelectedPresetPath==null)return;
        var path=Path.Combine(SelectedPresetPath,"entry_list.ini");
        try
        {
            var currentEntryHash = File.Exists(path) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) : "<missing>";
            if (_entryPresetSnapshot15 is { } entrySnapshot && string.Equals(entrySnapshot.Path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(entrySnapshot.Hash, currentEntryHash, StringComparison.Ordinal))
            {
                var answer = MessageBox.Show(_language == "en"
                    ? "entry_list.ini changed outside the launcher after it was loaded. Reload the entry list instead of overwriting those changes?"
                    : "entry_list.ini изменился вне лаунчера после загрузки. Перечитать список участников вместо перезаписи этих изменений?",
                    _language == "en" ? "External changes detected" : "Обнаружены внешние изменения",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
                if (answer == MessageBoxResult.Yes) { LoadPresetEditor(); return; }
            }
            foreach (var row in _entryRows)
            {
                if (string.IsNullOrWhiteSpace(row.Model))
                {
                    MessageBox.Show(_language == "en" ? "Every entry must have a car MODEL." : "У каждой записи должна быть указана MODEL автомобиля.");
                    return;
                }
                if (!int.TryParse(string.IsNullOrWhiteSpace(row.Ballast) ? "0" : row.Ballast, out var ballast) || ballast < 0 ||
                    !int.TryParse(string.IsNullOrWhiteSpace(row.Restrictor) ? "0" : row.Restrictor, out var restrictor) || restrictor < 0)
                {
                    MessageBox.Show(_language == "en" ? "BALLAST and RESTRICTOR must be non-negative whole numbers." : "BALLAST и RESTRICTOR должны быть целыми неотрицательными числами.");
                    return;
                }
                if (!new[] { "none", "auto", "fixed" }.Contains((row.AiMode ?? "none").Trim(), StringComparer.OrdinalIgnoreCase))
                {
                    MessageBox.Show(_language == "en" ? "AI mode must be none, auto or fixed." : "Режим AI должен быть none, auto или fixed.");
                    return;
                }
                if ((row.CspCode ?? "").Contains('/') || (row.CspCode ?? "").Any(char.IsWhiteSpace))
                {
                    MessageBox.Show(_language == "en" ? "CSP code must be entered without slashes or spaces." : "Код CSP нужно вводить без слешей и пробелов.");
                    return;
                }
                if (!string.IsNullOrWhiteSpace(row.CspCode) && string.IsNullOrWhiteSpace(row.Skin))
                {
                    MessageBox.Show(_language == "en" ? "Select a skin before assigning CSP flags." : "Выбери скин перед назначением флагов CSP.");
                    return;
                }
            }
            var original=File.Exists(path)?File.ReadAllText(path):"";
            var matches=System.Text.RegularExpressions.Regex.Matches(original,@"(?ms)^\s*\[CAR_\d+\]\s*.*?(?=^\s*\[|\z)");
            var blocks=new List<string>();
            for(var i=0;i<_entryRows.Count;i++)
            {
                var row=_entryRows[i];
                var block=i<matches.Count?matches[i].Value:"[CAR_"+i+"]"+Environment.NewLine;
                block=System.Text.RegularExpressions.Regex.Replace(block,@"(?m)^\s*\[CAR_\d+\]\s*$","[CAR_"+i+"]");
                block=SetEntryValue15(block,"MODEL",row.Model);
                block=SetEntryValue15(block,"SKIN",string.IsNullOrWhiteSpace(row.CspCode) ? row.Skin : row.Skin.Trim()+"/"+row.CspCode.Trim());
                block=SetEntryValue15(block,"DRIVERNAME",row.DriverName);
                block=SetEntryValue15(block,"TEAM",row.Team);
                block=SetEntryValue15(block,"GUID",row.Guid);
                block=SetEntryValue15(block,"BALLAST",string.IsNullOrWhiteSpace(row.Ballast)?"0":row.Ballast);
                block=SetEntryValue15(block,"RESTRICTOR",string.IsNullOrWhiteSpace(row.Restrictor)?"0":row.Restrictor);
                var hasAiMode=System.Text.RegularExpressions.Regex.IsMatch(block,@"(?im)^\s*AI\s*=");
                if(hasAiMode||!string.Equals(row.AiMode,"none",StringComparison.OrdinalIgnoreCase))
                    block=SetEntryValue15(block,"AI",string.IsNullOrWhiteSpace(row.AiMode)?"none":row.AiMode.Trim());
                block=SetEntryValue15(block,"SPECTATOR_MODE",string.IsNullOrWhiteSpace(row.SpectatorMode)?"0":row.SpectatorMode);
                if(!block.EndsWith(Environment.NewLine,StringComparison.Ordinal))block+=Environment.NewLine;
                blocks.Add(block);
            }
            var output=new StringBuilder();var cursor=0;
            for(var i=0;i<matches.Count;i++)
            {
                var m=matches[i];
                output.Append(original,cursor,m.Index-cursor);
                if(i<blocks.Count)output.Append(blocks[i]);
                cursor=m.Index+m.Length;
            }
            output.Append(original,cursor,original.Length-cursor);
            if(blocks.Count>matches.Count)
            {
                if(output.Length>0&&!output.ToString().EndsWith(Environment.NewLine,StringComparison.Ordinal))output.AppendLine();
                for(var i=matches.Count;i<blocks.Count;i++)output.AppendLine(blocks[i]);
            }
            _workspace.BackupPreset(SelectedPresetPath);
            File.WriteAllText(path,output.ToString(),new UTF8Encoding(false));
            _entryPresetSnapshot15 = (Path.GetFullPath(path), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
            Log("Сохранён entry_list.ini выбранного пресета с сохранением неизвестных полей.");
            MessageBox.Show("Список машин сохранён. Неизвестные параметры и комментарии исходных CAR-секций сохранены.");
            LoadPresetEditor();
        }
        catch(Exception ex){MessageBox.Show("Ошибка записи: "+ex.Message);}
    }
    private static string SetEntryValue15(string block,string key,string value)
    {
        var lines=block.Replace("\r\n","\n").Split('\n').ToList();
        var found=false;
        for(var i=0;i<lines.Count;i++)
        {
            var eq=lines[i].IndexOf('=');
            if(eq<=0||!lines[i][..eq].Trim().Equals(key,StringComparison.OrdinalIgnoreCase))continue;
            lines[i]=PresetWorkspace.ReplaceIniValueLine(lines[i],key,value);found=true;break;
        }
        if(!found)
        {
            var at=lines.Count;
            while(at>0&&lines[at-1].Length==0)at--;
            lines.Insert(at,key+"="+value);
        }
        return string.Join(Environment.NewLine,lines);
    }
    private List<string> GetPresetLaunchWarnings(string presetPath)
    {
        var warnings = new List<string>();
        string T(string ru, string en) => _language == "en" ? en : ru;
        var configPath = Path.Combine(presetPath, "server_cfg.ini");
        var track = ReadIniValue(configPath, "SERVER", "TRACK").Trim();
        var layout = ReadIniValue(configPath, "SERVER", "CONFIG_TRACK").Trim();
        var maxClients = ReadIniValue(configPath, "SERVER", "MAX_CLIENTS").Trim();
        if (!int.TryParse(maxClients, out var slots) || slots < 1 || slots > 128)
            warnings.Add(T("MAX_CLIENTS должен быть числом от 1 до 128.", "MAX_CLIENTS must be a number from 1 to 128."));
        foreach (var key in new[] { "UDP_PORT", "TCP_PORT", "HTTP_PORT" })
        {
            var value = ReadIniValue(configPath, "SERVER", key).Trim();
            if (!int.TryParse(value, out var port) || port < 1 || port > 65535)
                warnings.Add(T(key + " не задан или находится вне диапазона 1–65535.", key + " is missing or outside the range 1–65535."));
        }
        var allowedCars = ReadIniValue(configPath, "SERVER", "CARS")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (allowedCars.Count == 0) warnings.Add(T("В SERVER/CARS не указаны разрешённые модели машин.", "No allowed car models are listed in SERVER/CARS."));
        var serverRoot = Path.GetDirectoryName(ServerExeBox.Text.Trim()) ?? ServerFolderBox.Text.Trim();
        var serverContent = Path.Combine(serverRoot, "content");
        var acPath = AcPath;
        var clientContent = string.IsNullOrWhiteSpace(acPath) ? "" : Path.Combine(acPath, "content");
        // Prefer the Dedicated Server's own content tree: the client installation can
        // contain cars/tracks that are not actually installed for the server.
        var contentRoot = Directory.Exists(serverContent) ? serverContent : clientContent;
        if (Directory.Exists(contentRoot))
        {
            var tracksRoot = Path.Combine(contentRoot, "tracks");
            if (track.Length == 0 || !Directory.Exists(Path.Combine(tracksRoot, track)))
                warnings.Add(T("Трасса «" + (track.Length == 0 ? "(пусто)" : track) + "» не найдена в контенте сервера.", "Track '" + (track.Length == 0 ? "(empty)" : track) + "' was not found in the server content."));
            else if (layout.Length > 0 && !Directory.Exists(Path.Combine(tracksRoot, track, "configs", layout)))
                warnings.Add(T("Конфигурация трассы «" + layout + "» не найдена в папке трассы.", "Track layout '" + layout + "' was not found in the track folder."));
            var carsRoot = Path.Combine(contentRoot, "cars");
            foreach (var car in allowedCars.Where(name => !Directory.Exists(Path.Combine(carsRoot, name))))
                warnings.Add(T("Разрешённая машина «" + car + "» не установлена в контенте сервера.", "Allowed car '" + car + "' is not installed in the server content."));
        }
        else
            warnings.Add(T("Не найдена папка content сервера или игры; наличие трассы и машин проверить нельзя.", "Could not find the server or game content folder; track and car installation cannot be verified."));
        var entryPath = Path.Combine(presetPath, "entry_list.ini");
        if (File.Exists(entryPath))
        {
            var raw = File.ReadAllText(entryPath);
            var matches = System.Text.RegularExpressions.Regex.Matches(raw, @"(?ms)^\s*\[CAR_\d+\]\s*(.*?)(?=^\s*\[|\z)");
            var requiresAssettoServerAi = false;
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                var block = match.Groups[1].Value;
                var model = IniBlockValue(block, "MODEL").Trim();
                if (model.Length == 0) warnings.Add(T("В одной из записей ENTRY LIST не указана MODEL.", "An ENTRY LIST entry has no MODEL value."));
                else if (allowedCars.Count > 0 && !allowedCars.Contains(model))
                    warnings.Add(T("Машина «" + model + "» из ENTRY LIST отсутствует в SERVER/CARS.", "Car '" + model + "' in ENTRY LIST is missing from SERVER/CARS."));
                if (Directory.Exists(contentRoot) && model.Length > 0 &&
                    !Directory.Exists(Path.Combine(contentRoot, "cars", model)))
                    warnings.Add(T("Машина «" + model + "» из ENTRY LIST не установлена в контенте сервера.", "Car '" + model + "' from ENTRY LIST is not installed in the server content."));
                var aiMode = IniBlockValue(block, "AI").Trim();
                if (aiMode.Length > 0 && !new[] { "none", "auto", "fixed" }.Contains(aiMode, StringComparer.OrdinalIgnoreCase))
                    warnings.Add(T("Неизвестный режим AI «" + aiMode + "». Допустимые значения AssettoServer: none, auto, fixed.",
                        "Unknown AI mode '" + aiMode + "'. AssettoServer values are none, auto and fixed."));
                if (aiMode.Equals("auto", StringComparison.OrdinalIgnoreCase) || aiMode.Equals("fixed", StringComparison.OrdinalIgnoreCase))
                    requiresAssettoServerAi = true;
            }
            if (requiresAssettoServerAi)
            {
                var extraCfg = Path.Combine(presetPath, "extra_cfg.yml");
                var aiEnabled = File.Exists(extraCfg) &&
                    System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(extraCfg),
                        @"(?im)^\s*EnableAi\s*:\s*true\s*(?:#.*)?$");
                if (!aiEnabled)
                    warnings.Add(T("Для AI=auto/fixed требуется AssettoServer и EnableAi: true в extra_cfg.yml.",
                        "AI=auto/fixed require AssettoServer and EnableAi: true in extra_cfg.yml."));
            }
        }
        return warnings.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
    private static void PruneServerCfgBackups(string cfgDirectory)
    {
        var root = Path.Combine(cfgDirectory, "launcher-backups");
        if (!Directory.Exists(root)) return;
        foreach (var old in Directory.EnumerateDirectories(root)
            .OrderByDescending(Path.GetFileName, StringComparer.OrdinalIgnoreCase).Skip(20))
        {
            try { Directory.Delete(old, true); } catch { }
        }
    }
    private void LaunchSelectedPreset()
    {
        if (PresetsList.SelectedItem is not PresetFolder preset)
        {
            MessageBox.Show("Выбери сервер в списке «Мои серверы».");
            return;
        }

        var exe = ServerExeBox.Text.Trim();
        if (!File.Exists(exe))
        {
            MessageBox.Show("Не найден acServer.exe. Проверь путь в настройках.");
            return;
        }
        if (_serverProcess is { HasExited: false }) return;

        var cfg = Path.Combine(Path.GetDirectoryName(exe)!, "cfg");
        if (!Directory.Exists(cfg))
        {
            MessageBox.Show("Не найдена папка cfg рядом с acServer.exe.");
            return;
        }

        // MAIN and ENTRY LIST are mandatory. Optional files absent from this preset
        // must be removed from cfg, otherwise a previous preset can leak into this run.
        var required = new[] { "server_cfg.ini", "entry_list.ini" };
        var optional = new[] { "extra_cfg.yml", "csp_extra_options.ini", "data_track_params.ini" };
        var all = required.Concat(optional).ToArray();
        var missingRequired = required.Where(name => !File.Exists(Path.Combine(preset.FullPath, name))).ToArray();
        if (missingRequired.Length > 0)
        {
            MessageBox.Show("Нельзя запустить пресет: отсутствуют обязательные файлы " +
                string.Join(", ", missingRequired) + ".", "Ошибка пресета",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var launchWarnings = GetPresetLaunchWarnings(preset.FullPath);
        if (launchWarnings.Count > 0 && MessageBox.Show(
            (_language == "en" ? "Potential preset problems detected:\n\n• " : "В пресете обнаружены потенциальные проблемы:\n\n• ") + string.Join("\n• ", launchWarnings) +
            (_language == "en" ? "\n\nStart the server anyway?" : "\n\nВсё равно запустить сервер?"),
            _language == "en" ? "Preset validation" : "Проверка пресета", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var backupDir = Path.Combine(cfg, "launcher-backups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        var changed = new List<string>();
        var backedUp = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var name in all)
            {
                var destination = Path.Combine(cfg, name);
                if (File.Exists(destination))
                {
                    Directory.CreateDirectory(backupDir);
                    File.Copy(destination, Path.Combine(backupDir, name), true);
                    backedUp.Add(name);
                }
            }

            foreach (var name in required)
            {
                File.Copy(Path.Combine(preset.FullPath, name), Path.Combine(cfg, name), true);
                changed.Add(name);
            }

            foreach (var name in optional)
            {
                var source = Path.Combine(preset.FullPath, name);
                var destination = Path.Combine(cfg, name);
                if (File.Exists(source))
                {
                    File.Copy(source, destination, true);
                    changed.Add(name);
                }
                else if (File.Exists(destination))
                {
                    File.Delete(destination);
                    changed.Add(name);
                }
            }

            StartServerProcess(exe);
            PruneServerCfgBackups(cfg);
            Log("Запущен пресет " + preset.FolderName + "; применены файлы: " +
                string.Join(", ", changed));
            if (Directory.Exists(backupDir))
                Log("Предыдущие файлы cfg сохранены: " + backupDir);
        }
        catch (Exception ex)
        {
            // Roll back every file touched during activation before showing the error.
            foreach (var name in changed.AsEnumerable().Reverse())
            {
                var destination = Path.Combine(cfg, name);
                try
                {
                    if (backedUp.Contains(name))
                        File.Copy(Path.Combine(backupDir, name), destination, true);
                    else if (File.Exists(destination))
                        File.Delete(destination);
                }
                catch (Exception rollbackError)
                {
                    Log("Ошибка отката " + name + ": " + rollbackError.Message);
                }
            }
            MessageBox.Show("Не удалось активировать пресет. Изменения cfg отменены, насколько это возможно.\n\n" +
                ex.Message + (Directory.Exists(backupDir) ? "\n\nРезервная копия: " + backupDir : ""),
                "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void StartServerProcess(string exe)
    {
        var psi=new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        _serverProcess=new Process{StartInfo=psi,EnableRaisingEvents=true};_serverProcess.OutputDataReceived+=(_,a)=>{if(a.Data!=null)Log(a.Data);};_serverProcess.ErrorDataReceived+=(_,a)=>{if(a.Data!=null)Log("[ERR] "+a.Data);};_serverProcess.Exited+=(_,_)=>Dispatcher.Invoke(SetServerStopped);
        _serverProcess.Start();_serverProcess.BeginOutputReadLine();_serverProcess.BeginErrorReadLine();StatusText.Text="● SERVER RUNNING";StatusText.Foreground=System.Windows.Media.Brushes.LightGreen;StartButton.IsEnabled=false;StopButton.IsEnabled=true;
    }

    private void OpenPresetsFolder_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var root = PresetsDirectory;
        if (root == null) { MessageBox.Show("Папка presets не найдена. Проверь путь в настройках."); return; }
        Process.Start(new ProcessStartInfo("explorer.exe", root) { UseShellExecute = true });
    }

    private void OpenSelectedPreset_Click(object sender, System.Windows.RoutedEventArgs e) => OpenSelectedPreset();

    private void PresetsList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => OpenSelectedPreset();

    private void OpenSelectedPreset()
    {
        if (PresetsList.SelectedItem is not PresetFolder preset) return;
        if (!Directory.Exists(preset.FullPath))
        {
            MessageBox.Show("Папка пресета больше не существует. Обнови каталог.");
            RefreshPresets(showMessages: false);
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", preset.FullPath) { UseShellExecute = true });
    }

    private void SaveSettings_Click(object sender, System.Windows.RoutedEventArgs e) => SaveSettings();
    private void SaveSettings()
    {
        var data = new { acPath = AcPathBox.Text.Trim(), serverExe = ServerExeBox.Text.Trim(), serverFolder = ServerFolderBox.Text.Trim(), language = _language };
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
            _language = GetString(r, "language", "ru") == "en" ? "en" : "ru";
        }
        catch { }
    }
}


public class PresetFolder
{
    public string FolderName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string FullPath { get; set; } = "";
    public string ServerName { get; set; } = "";
    public bool HasEntryList { get; set; }
    public bool HasExtraCfg { get; set; }
    public bool HasCmContent { get; set; }
}

public class ServerProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Новый сервер";
    public string Track { get; set; } = "ks_nurburgring";
    public string Layout { get; set; } = "";
    public int Slots { get; set; } = 8;
    public int Practice { get; set; } = 10;
    public int Qualifying { get; set; } = 10;
    public int Laps { get; set; } = 5;
    public string Password { get; set; } = "";
    public List<string> Cars { get; set; } = new();
}

public sealed record KnownDriverOption(string DriverName, string Guid)
{
    public string DisplayName => string.IsNullOrWhiteSpace(DriverName) ? Guid :
        string.IsNullOrWhiteSpace(Guid) ? DriverName : DriverName + " [" + Guid + "]";
}

public class EntryRow { public string[] AvailableSkins{get;set;}=Array.Empty<string>(); public string Model{get;set;}=""; public string Skin{get;set;}=""; public string CspCode{get;set;}=""; public string DriverName{get;set;}=""; public string Team{get;set;}=""; public string Guid{get;set;}=""; public string Ballast{get;set;}="0"; public string Restrictor{get;set;}="0"; public string AiMode{get;set;}="none"; public string SpectatorMode{get;set;}="0"; public string RawBlock{get;set;}=""; }