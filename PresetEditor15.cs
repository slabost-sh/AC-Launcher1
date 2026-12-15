using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace ACLauncher;

public partial class MainWindow
{
    private readonly PresetWorkspace _workspace = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACLauncher"));
    private readonly Dictionary<string, DataGrid> _sectionGrids15 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBox> _sectionSearch15 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ICollectionView> _sectionViews15 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ObservableCollection<IniKeyRow15>> _sectionRows15 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<string, string, bool>> _sectionFilters15 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Path, string Hash)> _sectionSnapshots15 = new(StringComparer.Ordinal);
    private TextBox? _extraCfgEditor15;
    private TextBox? _detailsEditor15;
    private (string Path, string Hash)? _detailsJsonSnapshot15;
    private readonly Dictionary<string, TextBox> _rawPresetEditors15 = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Path, string Hash)> _rawPresetSnapshots15 = new(StringComparer.OrdinalIgnoreCase);

    private void InitializePresetEditor15()
    {
        BuildIniEditor15(RulesEditorHost, "RULES", IsRulesKey15);
        BuildIniEditor15(ConditionsEditorHost, "CONDITIONS", IsConditionsKey15);
        BuildIniEditor15(SessionsEditorHost, "SESSIONS", IsSessionsKey15);
        BuildIniEditor15(AdvancedEditorHost, "ADVANCED", IsAdvancedKey15);
        BuildIniEditor15(DetailsEditorHost, "DETAILS", IsDetailsKey15);
    }

    private void BuildIniEditor15(ContentControl host, string category, Func<string,string,bool> filter)
    {
        var root = new DockPanel { Margin = new Thickness(10) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var add = new Button { Content = "＋ ДОБАВИТЬ ПАРАМЕТР", Margin = new Thickness(0,0,6,0) };
        add.Click += (_, _) => AddIniKey15(category);
        actions.Children.Add(add);
        var save = new Button { Content = "СОХРАНИТЬ " + category, Background = (System.Windows.Media.Brush)FindResource("AccentBrush") };
        save.Click += (_, _) => SaveIniCategory15(category);
        var reload = new Button { Content = "ПЕРЕЧИТАТЬ" };
        reload.Click += (_, _) => LoadIniCategory15(category);
        actions.Children.Add(save); actions.Children.Add(reload);
        DockPanel.SetDock(actions, Dock.Top); root.Children.Add(actions);
        var search = new TextBox { MinWidth = 240, Margin = new Thickness(0, 0, 0, 6),
            ToolTip = "Поиск по разделу, ключу или значению",
            Background = (System.Windows.Media.Brush)FindResource("PanelBrush"),
            Foreground = (System.Windows.Media.Brush)FindResource("TextBrush") };
        search.TextChanged += (_, _) => { if (_sectionViews15.TryGetValue(category, out var view)) view.Refresh(); };
        _sectionSearch15[category] = search;
        DockPanel.SetDock(search, Dock.Top); root.Children.Add(search);
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = false,
            HeadersVisibility = DataGridHeadersVisibility.Column, Margin = new Thickness(0,8,0,0),
            Background = (System.Windows.Media.Brush)FindResource("PanelBrush"), Foreground = (System.Windows.Media.Brush)FindResource("TextBrush") };
        grid.Columns.Add(new DataGridTextColumn { Header = "SECTION", Binding = new Binding(nameof(IniKeyRow15.Section)), IsReadOnly = true, Width = 150 });
        grid.Columns.Add(new DataGridTextColumn { Header = "KEY", Binding = new Binding(nameof(IniKeyRow15.Key)), IsReadOnly = true, Width = 210 });
        grid.Columns.Add(new DataGridTextColumn { Header = "DESCRIPTION", Binding = new Binding(nameof(IniKeyRow15.Description)), IsReadOnly = true, Width = 260 });
        grid.Columns.Add(CreateIniValueColumn15());
        if (category is "ADVANCED" or "DETAILS")
        {
            grid.Height = 210;
            DockPanel.SetDock(grid, Dock.Top);
        }
        root.Children.Add(grid);
        _sectionGrids15[category] = grid;
        _sectionFilters15[category] = filter;
        if (category == "ADVANCED")
        {
            var rawTabs = new TabControl { MinHeight = 240, Margin = new Thickness(0,10,0,0) };
            foreach (var fileName in new[] { "extra_cfg.yml", "csp_extra_options.ini", "data_track_params.ini" })
            {
                var panel = new DockPanel { Margin = new Thickness(6) };
                var editor = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas") };
                _rawPresetEditors15[fileName] = editor;
                if (fileName == "extra_cfg.yml") _extraCfgEditor15 = editor;
                var saveRaw = new Button { Content = "СОХРАНИТЬ " + fileName, HorizontalAlignment = HorizontalAlignment.Left };
                saveRaw.Click += (_, _) => SaveRawPresetFile15(fileName);
                DockPanel.SetDock(saveRaw, Dock.Bottom); panel.Children.Add(saveRaw); panel.Children.Add(editor);
                rawTabs.Items.Add(new TabItem { Header = fileName, Content = panel });
            }
            DockPanel.SetDock(rawTabs, Dock.Bottom); root.Children.Add(rawTabs);
        }
        if (category == "DETAILS")
        {
            var detailPanel = new StackPanel { Margin = new Thickness(0,10,0,0) };
            detailPanel.Children.Add(new TextBlock { Text = "cm_content • JSON содержимого пресета", FontWeight = FontWeights.Bold });
            _detailsEditor15 = new TextBox { AcceptsReturn = true, IsReadOnly = false, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, MinHeight = 150, MaxHeight = 210, FontFamily = new System.Windows.Media.FontFamily("Consolas") };
            detailPanel.Children.Add(_detailsEditor15);
            var saveDetails = new Button { Content = "СОХРАНИТЬ content.json", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,6,0,0) };
            saveDetails.Click += (_, _) => SaveCmContentJson15();
            detailPanel.Children.Add(saveDetails);
            DockPanel.SetDock(detailPanel, Dock.Bottom); root.Children.Add(detailPanel);
        }
        host.Content = root;
    }


    private static DataGridTemplateColumn CreateIniValueColumn15()
    {
        var displayRoot = new FrameworkElementFactory(typeof(Grid));
        var displayText = new FrameworkElementFactory(typeof(TextBlock));
        displayText.SetBinding(TextBlock.TextProperty, new Binding(nameof(IniKeyRow15.Value)));
        var displayTextStyle = new Style(typeof(TextBlock));
        displayTextStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
        var hideDisplayText = new DataTrigger { Binding = new Binding(nameof(IniKeyRow15.IsChoice)), Value = true };
        hideDisplayText.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        displayTextStyle.Triggers.Add(hideDisplayText);
        displayText.SetValue(FrameworkElement.StyleProperty, displayTextStyle);
        displayRoot.AppendChild(displayText);

        // Render known values as live selectors, not hidden editors requiring
        // a double-click. Arbitrary/unknown keys retain the text editor below.
        var displayCombo = new FrameworkElementFactory(typeof(ComboBox));
        displayCombo.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(IniKeyRow15.ValueOptions)));
        displayCombo.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(IniKeyRow15.Value))
            { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var displayComboStyle = new Style(typeof(ComboBox));
        displayComboStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        var showDisplayCombo = new DataTrigger { Binding = new Binding(nameof(IniKeyRow15.IsChoice)), Value = true };
        showDisplayCombo.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
        displayComboStyle.Triggers.Add(showDisplayCombo);
        displayCombo.SetValue(FrameworkElement.StyleProperty, displayComboStyle);
        displayRoot.AppendChild(displayCombo);

        var editorRoot = new FrameworkElementFactory(typeof(Grid));
        var textBox = new FrameworkElementFactory(typeof(TextBox));
        textBox.SetBinding(TextBox.TextProperty, new Binding(nameof(IniKeyRow15.Value))
            { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var textStyle = new Style(typeof(TextBox));
        textStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
        var hideTextForChoice = new DataTrigger { Binding = new Binding(nameof(IniKeyRow15.IsChoice)), Value = true };
        hideTextForChoice.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        textStyle.Triggers.Add(hideTextForChoice);
        textBox.SetValue(FrameworkElement.StyleProperty, textStyle);
        editorRoot.AppendChild(textBox);

        var combo = new FrameworkElementFactory(typeof(ComboBox));
        combo.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(IniKeyRow15.ValueOptions)));
        combo.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(IniKeyRow15.Value))
            { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var comboStyle = new Style(typeof(ComboBox));
        comboStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        var showCombo = new DataTrigger { Binding = new Binding(nameof(IniKeyRow15.IsChoice)), Value = true };
        showCombo.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
        comboStyle.Triggers.Add(showCombo);
        combo.SetValue(FrameworkElement.StyleProperty, comboStyle);
        editorRoot.AppendChild(combo);

        return new DataGridTemplateColumn
        {
            Header = "VALUE",
            CellTemplate = new DataTemplate { VisualTree = displayRoot },
            CellEditingTemplate = new DataTemplate { VisualTree = editorRoot },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        };
    }

    private void ApplyPresetEditorLanguage15()
    {
        if (EntryGrid.Columns.Count > 8)
            EntryGrid.Columns[8].Header = _language == "en" ? "AI MODE*" : "РЕЖИМ AI*";
        if (EntryGrid.Columns.Count > 9)
            EntryGrid.Columns[9].Header = _language == "en" ? "CSP FLAGS" : "ФЛАГИ CSP";
        foreach (var grid in _sectionGrids15.Values)
        {
            if (grid.Columns.Count < 4) continue;
            grid.Columns[0].Header = _language == "en" ? "SECTION" : "РАЗДЕЛ";
            grid.Columns[1].Header = _language == "en" ? "KEY" : "КЛЮЧ";
            grid.Columns[2].Header = _language == "en" ? "DESCRIPTION" : "ОПИСАНИЕ";
            grid.Columns[3].Header = _language == "en" ? "VALUE" : "ЗНАЧЕНИЕ";
        }
        foreach (var rows in _sectionRows15.Values)
            foreach (var row in rows) row.Description = DescribeIniKey15(row.Section, row.Key, _language == "en");
    }

    private void OnPresetSelected15()
    {
        foreach (var category in _sectionGrids15.Keys.ToArray()) LoadIniCategory15(category);
        var folder = SelectedPresetPath;
        if (folder == null) return;
        foreach (var pair in _rawPresetEditors15)
        {
            var rawPath = Path.GetFullPath(Path.Combine(folder, pair.Key));
            pair.Value.Text = File.Exists(rawPath) ? File.ReadAllText(rawPath) : "";
            _rawPresetSnapshots15[pair.Key] = (rawPath, File.Exists(rawPath) ? HashFile15(rawPath) : "<missing>");
        }
        var json = Path.GetFullPath(Path.Combine(folder, "cm_content", "content.json"));
        if (_detailsEditor15 != null)
        {
            _detailsEditor15.Text = File.Exists(json) ? File.ReadAllText(json) : "";
            _detailsJsonSnapshot15 = (json, File.Exists(json) ? HashFile15(json) : "<missing>");
        }
    }

    private void LoadIniCategory15(string category)
    {
        if (!_sectionGrids15.TryGetValue(category, out var grid)) return;
        var cfg = SelectedPresetCfg;
        if (cfg == null || !File.Exists(cfg)) { grid.ItemsSource = null; _sectionSnapshots15.Remove(category); return; }
        var serverRoot = Path.GetDirectoryName(ServerExeBox.Text.Trim()) ?? ServerFolderBox.Text.Trim();
        var serverContent = Path.Combine(serverRoot, "content");
        var clientContent = string.IsNullOrWhiteSpace(AcPath) ? "" : Path.Combine(AcPath, "content");
        var contentRoot = Directory.Exists(serverContent) ? serverContent : clientContent;
        var weatherRoot = Path.Combine(contentRoot, "weather");
        IniKeyRow15.InstalledWeatherOptions = Directory.Exists(weatherRoot)
            ? Directory.GetDirectories(weatherRoot).Select(Path.GetFileName).Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();

        var rows = new ObservableCollection<IniKeyRow15>();
        foreach (var section in PresetWorkspace.ReadIniSections(cfg))
        foreach (var item in section.Items)
        {
            var include = category switch
            {
                "RULES" => IsRulesKey15(section.Name, item.Key),
                "CONDITIONS" => IsConditionsKey15(section.Name, item.Key),
                "SESSIONS" => IsSessionsKey15(section.Name, item.Key),
                "ADVANCED" => IsAdvancedKey15(section.Name, item.Key),
                "DETAILS" => IsDetailsKey15(section.Name, item.Key),
                _ => false
            };
            if (include) rows.Add(new IniKeyRow15(section.Name, item.Key, item.Value, DescribeIniKey15(section.Name, item.Key, _language == "en")));
        }
        // Show documented/common controls even when a preset omits their keys.
        // Virtual rows are not written unless the user changes their value.
        var existing = rows.Select(x => x.Section + "\\0" + x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in GetCategoryDefaults15(category))
        {
            var identity = item.Section + "\\0" + item.Key;
            if (existing.Add(identity))
                rows.Add(new IniKeyRow15(item.Section, item.Key, item.Value,
                    DescribeIniKey15(item.Section, item.Key, _language == "en")) { IsVirtual = true, InitialValue = item.Value });
        }
        _sectionRows15[category] = rows;
        _sectionSnapshots15[category] = (Path.GetFullPath(cfg), HashFile15(cfg));
        var view = CollectionViewSource.GetDefaultView(rows);
        view.Filter = item =>
        {
            var row = (IniKeyRow15)item;
            var query = _sectionSearch15.TryGetValue(category, out var box) ? box.Text.Trim() : "";
            return query.Length == 0 || row.Section.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                row.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (row.Value ?? "").Contains(query, StringComparison.OrdinalIgnoreCase);
        };
        _sectionViews15[category] = view;
        grid.ItemsSource = view;
    }

    private void AddIniKey15(string category)
    {
        var path = SelectedPresetCfg;
        if (path == null || !File.Exists(path) || !_sectionRows15.TryGetValue(category, out var rows)) return;
        var sections = PresetWorkspace.ReadIniSections(path).Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (sections.Length == 0)
        {
            MessageBox.Show(_language == "en" ? "The preset has no INI sections yet." : "В INI-файле пока нет разделов.");
            return;
        }
        var selectedSection = (_sectionGrids15[category].SelectedItem as IniKeyRow15)?.Section ?? sections[0];
        var section = Microsoft.VisualBasic.Interaction.InputBox(
            (_language == "en" ? "Existing section name (choose one): " : "Имя существующего раздела (выбери один): ") + string.Join(", ", sections),
            _language == "en" ? "Add setting — section" : "Добавить параметр — раздел", selectedSection).Trim();
        if (section.Length == 0) return;
        if (!sections.Contains(section, StringComparer.OrdinalIgnoreCase))
        {
            MessageBox.Show(_language == "en" ? "Create settings only inside an existing INI section." : "Добавлять параметры можно только в существующий раздел INI.");
            return;
        }
        var key = Microsoft.VisualBasic.Interaction.InputBox(
            _language == "en" ? "INI key name:" : "Имя ключа INI:",
            _language == "en" ? "Add setting — key" : "Добавить параметр — ключ", "").Trim();
        if (key.Length == 0) return;
        if (key.Contains('=') || key.Contains('[') || key.Contains(']') || key.Any(char.IsWhiteSpace))
        {
            MessageBox.Show(_language == "en" ? "Key names cannot contain spaces, '=', '[' or ']'." : "Имя ключа не должно содержать пробелы, '=', '[' или ']'.");
            return;
        }
        if (!_sectionFilters15.TryGetValue(category, out var belongs) || !belongs(section, key))
        {
            MessageBox.Show(_language == "en"
                ? "This key does not belong to the selected editor category. Choose a key for " + category + "."
                : "Этот ключ не относится к выбранной категории редактора. Выбери параметр для " + category + ".");
            return;
        }
        if (rows.Any(x => x.Section.Equals(section, StringComparison.OrdinalIgnoreCase) && x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(_language == "en" ? "This key is already present in the editor." : "Этот ключ уже есть в редакторе.");
            return;
        }
        var value = Microsoft.VisualBasic.Interaction.InputBox(
            _language == "en" ? "Initial value (leave empty to use the server default):" : "Начальное значение (оставь пустым для значения сервера по умолчанию):",
            _language == "en" ? "Add setting — value" : "Добавить параметр — значение", "");
        rows.Add(new IniKeyRow15(section, key, value, DescribeIniKey15(section, key, _language == "en")));
        _sectionViews15[category].Refresh();
        _sectionGrids15[category].SelectedItem = rows.Last();
        _sectionGrids15[category].ScrollIntoView(rows.Last());
    }

    private void SaveIniCategory15(string category)
    {
        var path = SelectedPresetCfg;
        if (path == null || !File.Exists(path)) return;
        if (!_sectionGrids15.TryGetValue(category, out var grid)) return;
        try
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true); grid.CommitEdit(DataGridEditingUnit.Row, true);
            if (_sectionSnapshots15.TryGetValue(category, out var snapshot) &&
                string.Equals(snapshot.Path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(snapshot.Hash, HashFile15(path), StringComparison.Ordinal))
            {
                var message = _language == "en"
                    ? "This preset file changed after it was loaded (possibly by Content Manager). Reload this category before saving? Choose No only if you intentionally want to overwrite those external changes."
                    : "Файл пресета изменился после загрузки (возможно, его изменил Content Manager). Перечитать категорию перед сохранением? Выбирай «Нет» только если намеренно хочешь перезаписать внешние изменения.";
                var answer = MessageBox.Show(message, _language == "en" ? "External changes detected" : "Обнаружены внешние изменения",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Yes);
                if (answer == MessageBoxResult.Yes) { LoadIniCategory15(category); return; }
                if (answer != MessageBoxResult.No) return;
            }
            if (_sectionRows15.TryGetValue(category, out var validationRows))
            {
                foreach (var row in validationRows)
                {
                    if (!IsNumericIniKey15(row.Key) || string.IsNullOrWhiteSpace(row.Value)) continue;
                    if (!double.TryParse(row.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
                    {
                        var message = _language == "en"
                            ? $"[{row.Section}] {row.Key} must be a number. Use a dot for the decimal separator."
                            : $"Параметр [{row.Section}] {row.Key} должен содержать число. Используй точку для десятичной части.";
                        MessageBox.Show(message, _language == "en" ? "Settings validation" : "Проверка настроек",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
            }
            _workspace.BackupPreset(SelectedPresetPath!);
            var text = File.ReadAllText(path);
            // Save the complete category collection, not the filtered view: search must never
            // cause hidden rows to be skipped when committing edits.
            if (_sectionRows15.TryGetValue(category, out var rows))
                foreach (var row in rows)
                {
                    if (row.IsVirtual && string.Equals(row.Value ?? "", row.InitialValue, StringComparison.Ordinal)) continue;
                    text = PresetWorkspace.SetIniValue(text, row.Section, row.Key, row.Value ?? "");
                }
            File.WriteAllText(path, text, new UTF8Encoding(false));
            Log("Сохранён раздел " + category + " в " + Path.GetFileName(SelectedPresetPath));
            MessageBox.Show("Параметры " + category + " сохранены. Создана резервная копия всей папки пресета.");
            RefreshPresets(showMessages: false);
            OnPresetSelected15();
        }
        catch (Exception ex) { MessageBox.Show("Не удалось сохранить " + category + ": " + ex.Message); }
    }

    private void SaveExtraCfg15() => SaveRawPresetFile15("extra_cfg.yml");

    private void SaveRawPresetFile15(string fileName)
    {
        var folder = SelectedPresetPath;
        if (folder == null || !_rawPresetEditors15.TryGetValue(fileName, out var editor)) return;
        var path = Path.GetFullPath(Path.Combine(folder, fileName));
        try
        {
            var currentHash = File.Exists(path) ? HashFile15(path) : "<missing>";
            if (_rawPresetSnapshots15.TryGetValue(fileName, out var snapshot) &&
                string.Equals(snapshot.Path, path, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(snapshot.Hash, currentHash, StringComparison.Ordinal))
            {
                var message = _language == "en"
                    ? fileName + " changed on disk after it was loaded (possibly by Content Manager or another editor). Reload it before saving? Choose No only to intentionally overwrite the external changes."
                    : fileName + " изменился на диске после загрузки (возможно, его изменил Content Manager или другой редактор). Перечитать файл перед сохранением? Выбирай «Нет» только если намеренно хочешь перезаписать внешние изменения.";
                var answer = MessageBox.Show(message, _language == "en" ? "External changes detected" : "Обнаружены внешние изменения",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Yes);
                if (answer == MessageBoxResult.Yes)
                {
                    editor.Text = File.Exists(path) ? File.ReadAllText(path) : "";
                    _rawPresetSnapshots15[fileName] = (path, File.Exists(path) ? HashFile15(path) : "<missing>");
                    return;
                }
                if (answer != MessageBoxResult.No) return;
            }

            // Preserve a whole-preset recovery point before changing any CSP/AssettoServer file.
            _workspace.BackupPreset(folder);
            File.WriteAllText(path, editor.Text, new UTF8Encoding(false));
            _rawPresetSnapshots15[fileName] = (path, HashFile15(path));
            Log("Сохранён " + fileName + " выбранного пресета.");
            MessageBox.Show(fileName + " сохранён. Перед записью создана полная резервная копия пресета.");
        }
        catch (Exception ex) { MessageBox.Show("Ошибка сохранения " + fileName + ": " + ex.Message); }
    }

    private void SaveCmContentJson15()
    {
        var folder = SelectedPresetPath;
        if (folder == null || _detailsEditor15 == null) return;
        var path = Path.GetFullPath(Path.Combine(folder, "cm_content", "content.json"));
        try
        {
            using (System.Text.Json.JsonDocument.Parse(_detailsEditor15.Text)) { }
            var currentHash = File.Exists(path) ? HashFile15(path) : "<missing>";
            if (_detailsJsonSnapshot15 is { } snapshot &&
                string.Equals(snapshot.Path, path, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(snapshot.Hash, currentHash, StringComparison.Ordinal))
            {
                var answer = MessageBox.Show(
                    _language == "en"
                        ? "content.json changed on disk after it was loaded. Reload it before saving? Choose No only to overwrite those external changes."
                        : "content.json изменился на диске после загрузки. Перечитать его перед сохранением? Выбирай «Нет» только для намеренной перезаписи внешних изменений.",
                    _language == "en" ? "External changes detected" : "Обнаружены внешние изменения",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Yes);
                if (answer == MessageBoxResult.Yes) { OnPresetSelected15(); return; }
                if (answer != MessageBoxResult.No) return;
            }
            _workspace.BackupPreset(folder);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, _detailsEditor15.Text, new UTF8Encoding(false));
            _detailsJsonSnapshot15 = (path, HashFile15(path));
            Log("Сохранён cm_content/content.json выбранного пресета.");
            MessageBox.Show(_language == "en"
                ? "content.json saved. A full preset backup was created first."
                : "content.json сохранён. Перед записью создана полная резервная копия пресета.");
        }
        catch (System.Text.Json.JsonException ex)
        {
            MessageBox.Show((_language == "en" ? "Invalid JSON: " : "Некорректный JSON: ") + ex.Message);
        }
        catch (Exception ex) { MessageBox.Show((_language == "en" ? "Could not save content.json: " : "Не удалось сохранить content.json: ") + ex.Message); }
    }

    private static string HashFile15(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static (string Section, string Key, string Value)[] GetCategoryDefaults15(string category) => category switch
    {
        "RULES" => new[]
        {
            ("SERVER","ABS_ALLOWED","1"), ("SERVER","TC_ALLOWED","1"),
            ("SERVER","STABILITY_ALLOWED","0"), ("SERVER","AUTOCLUTCH_ALLOWED","0"),
            ("SERVER","TYRE_BLANKETS_ALLOWED","1"), ("SERVER","VIRTUAL_MIRROR_ALLOWED","1"),
            ("SERVER","FUEL_RATE","1"), ("SERVER","DAMAGE_MULTIPLIER","100"),
            ("SERVER","TYRE_WEAR_RATE","1"), ("SERVER","ALLOWED_TYRES_OUT","2"),
            ("SERVER","MAX_CONTACTS_PER_KM","0"),
            ("SERVER","KICK_QUORUM","50"), ("SERVER","VOTING_QUORUM","50"),
            ("SERVER","START_RULE","0"), ("SERVER","RACE_GAS_PENALTY_DISABLED","0")
        },
        "CONDITIONS" => new[]
        {
            ("DYNAMIC_TRACK","SESSION_START","80"), ("DYNAMIC_TRACK","SESSION_TRANSFER","90"),
            ("DYNAMIC_TRACK","LAP_GAIN","1"), ("DYNAMIC_TRACK","RANDOMNESS","1"),
            ("DYNAMIC_TRACK","__CM_DYNAMIC_TRACK_OFF","0"),
            ("WEATHER_0","GRAPHICS",""), ("WEATHER_0","BASE_TEMPERATURE_AMBIENT","20"),
            ("WEATHER_0","BASE_TEMPERATURE_ROAD","26"), ("WEATHER_0","VARIATION_AMBIENT","0"),
            ("WEATHER_0","VARIATION_ROAD","0"), ("WEATHER_0","WIND_BASE_SPEED_MIN","0"),
            ("WEATHER_0","WIND_BASE_SPEED_MAX","0"), ("WEATHER_0","WIND_BASE_DIRECTION","0"),
            ("WEATHER_0","WIND_VARIATION_DIRECTION","0")
        },
        "SESSIONS" => new[]
        {
            ("BOOK","NAME","Booking"), ("BOOK","TIME","0"), ("BOOK","IS_OPEN","1"),
            ("PRACTICE","NAME","Practice"), ("PRACTICE","TIME","10"), ("PRACTICE","IS_OPEN","1"),
            ("QUALIFY","NAME","Qualifying"), ("QUALIFY","TIME","10"), ("QUALIFY","IS_OPEN","1"),
            ("RACE","NAME","Race"), ("RACE","LAPS","5"), ("RACE","TIME","0"),
            ("RACE","WAIT_TIME","60"), ("RACE","IS_OPEN","1"),
            ("SERVER","PICKUP_MODE_ENABLED","0"), ("SERVER","LOCKED_ENTRY_LIST","0"),
            ("SERVER","LOOP_MODE","0"), ("SERVER","REGISTER_TO_LOBBY","1"),
            ("SERVER","PIT_STOP_MANDATORY","0"), ("SERVER","REVERSED_GRID","0")
        },
        "DETAILS" => new[]
        {
            ("SERVER","DESCRIPTION",""), ("SERVER","DETAILS",""),
            ("SERVER","URL",""), ("SERVER","ALLOW_DOWNLOADS","0"),
            ("SERVER","CONTENT_MANAGER_ID","")
        },
        _ => Array.Empty<(string, string, string)>()
    };

    private static bool IsNumericIniKey15(string key) => key.ToUpperInvariant() is
        "FUEL_RATE" or "DAMAGE_MULTIPLIER" or "TYRE_WEAR_RATE" or "SUN_ANGLE" or "TIME_OF_DAY_MULT" or
        "TIME" or "WAIT_TIME" or "LAPS" or "DURATION" or "ALLOWED_TYRES_OUT" or "MAX_CONTACTS_PER_KM" or
        "MAX_BALLAST" or "MAX_BALLAST_KG" or "KICK_QUORUM" or "VOTING_QUORUM" or
        "BASE_TEMPERATURE_AMBIENT" or "BASE_TEMPERATURE_ROAD" or "VARIATION_AMBIENT" or "VARIATION_ROAD" or
        "WIND_BASE_SPEED_MIN" or "WIND_BASE_SPEED_MAX" or "WIND_BASE_DIRECTION" or "WIND_VARIATION_DIRECTION" or
        "SESSION_START" or "SESSION_TRANSFER" or "LAP_GAIN" or "RANDOMNESS";

    private static string DescribeIniKey15(string section, string key, bool english)
    {
        var k = key.ToUpperInvariant();
        var ru = k switch
        {
            "NAME" => "Название сервера или сессии", "TRACK" => "Идентификатор папки трассы",
            "CONFIG_TRACK" => "Конфигурация трассы", "CARS" => "Разрешённые модели автомобилей",
            "MAX_CLIENTS" => "Максимальное число игроков", "PASSWORD" => "Пароль для входа",
            "ADMIN_PASSWORD" => "Пароль администратора", "UDP_PORT" => "UDP-порт игрового трафика",
            "TCP_PORT" => "TCP-порт сервера", "HTTP_PORT" => "HTTP-порт сервера",
            "ABS_ALLOWED" => "ABS: 0 — запрещён, 1 — заводской, 2 — разрешён", "TC_ALLOWED" => "Контроль тяги: 0 — запрещён, 1 — заводской, 2 — разрешён",
            "STABILITY_ALLOWED" => "Разрешить стабилизацию", "AUTOCLUTCH_ALLOWED" => "Разрешить автоматическое сцепление",
            "TYRE_BLANKETS_ALLOWED" => "Разрешить прогрев шин", "VIRTUAL_MIRROR_ALLOWED" => "Разрешить виртуальное зеркало",
            "FUEL_RATE" => "Множитель расхода топлива", "DAMAGE_MULTIPLIER" => "Множитель повреждений",
            "TYRE_WEAR_RATE" => "Множитель износа шин", "SUN_ANGLE" => "Положение солнца",
            "TIME_OF_DAY_MULT" => "Скорость изменения времени суток", "PICKUP_MODE_ENABLED" => "Режим свободного выбора автомобиля",
            "LOCKED_ENTRY_LIST" => "Заблокировать список участников", "LOOP_MODE" => "Повторять расписание сессий",
            "PIT_STOP_MANDATORY" => "Обязательный пит-стоп", "FIXED_SETUP" => "Использовать фиксированные настройки машины",
            "__CM_DYNAMIC_TRACK_OFF" => "Отключить динамическое состояние трассы",
            "TIME" => "Продолжительность сессии (минуты)", "IS_OPEN" => "Подключение во время сессии: 0 — закрыто, 1 — открыто, 2 — до последнего момента",
            "WAIT_TIME" => "Задержка перед стартом (секунды)", "LAPS" => "Лимит кругов", "DURATION" => "Лимит времени",
            "REVERSED_GRID" => "Обратная стартовая решётка", "MAX_BALLAST" or "MAX_BALLAST_KG" => "Максимальный балласт на автомобиль (кг)",
            "LEGAL_TYRES" => "Разрешённые типы шин (коды через ;)",
            "ALLOWED_TYRES_OUT" => "Допустимое число колёс за пределами трассы",
            "RACE_GAS_PENALTY_DISABLED" => "Отключить штраф сбросом газа за срез",
            "START_RULE" => "Правило старта и штраф за фальстарт",
            "BLACKLIST_MODE" => "Режим применения чёрного списка",
            "KICK_QUORUM" => "Процент голосов для исключения игрока",
            "VOTING_QUORUM" => "Процент голосов для голосования",
            "MAX_CONTACTS_PER_KM" => "Лимит контактов на километр",
            "REGISTER_TO_LOBBY" => "Публиковать сервер в общем списке",
            "INFINITE" => "Бесконечная сессия (без автоматического завершения)",
            "RACE_PIT_WINDOW_START" => "Начало окна обязательного пит-стопа",
            "RACE_PIT_WINDOW_END" => "Конец окна обязательного пит-стопа",
            "GRAPHICS" => "Идентификатор погоды WeatherFX из папки content/weather",
            "BASE_TEMPERATURE_AMBIENT" => "Базовая температура воздуха (°C)",
            "BASE_TEMPERATURE_ROAD" => "Базовая температура покрытия (°C)",
            "VARIATION_AMBIENT" => "Диапазон изменения температуры воздуха (°C)",
            "VARIATION_ROAD" => "Диапазон изменения температуры покрытия (°C)",
            "WIND_BASE_SPEED_MIN" => "Минимальная базовая скорость ветра",
            "WIND_BASE_SPEED_MAX" => "Максимальная базовая скорость ветра",
            "WIND_BASE_DIRECTION" => "Основное направление ветра (градусы)",
            "WIND_VARIATION_DIRECTION" => "Изменение направления ветра",
            "SESSION_START" => "Начальное сцепление трассы (%)",
            "SESSION_TRANSFER" => "Передача сцепления между сессиями (%)",
            "LAP_GAIN" => "Число кругов для прироста сцепления на 1%",
            "RANDOMNESS" => "Случайное изменение начального сцепления (%)", _ => "Параметр конфигурации сервера"
        };
        if (!english) return ru;
        return k switch
        {
            "NAME" => "Server or session name", "TRACK" => "Track folder identifier",
            "CONFIG_TRACK" => "Track configuration", "CARS" => "Allowed car models",
            "MAX_CLIENTS" => "Maximum players", "PASSWORD" => "Join password",
            "ADMIN_PASSWORD" => "Administrator password", "UDP_PORT" => "Game traffic UDP port",
            "TCP_PORT" => "Server TCP port", "HTTP_PORT" => "Server HTTP port",
            "ABS_ALLOWED" => "ABS: 0 disabled, 1 factory, 2 allowed", "TC_ALLOWED" => "Traction control: 0 disabled, 1 factory, 2 allowed",
            "STABILITY_ALLOWED" => "Allow stability control", "AUTOCLUTCH_ALLOWED" => "Allow automatic clutch",
            "TYRE_BLANKETS_ALLOWED" => "Allow tyre blankets", "VIRTUAL_MIRROR_ALLOWED" => "Allow virtual mirror",
            "FUEL_RATE" => "Fuel consumption multiplier", "DAMAGE_MULTIPLIER" => "Damage multiplier",
            "TYRE_WEAR_RATE" => "Tyre wear multiplier", "SUN_ANGLE" => "Sun position",
            "TIME_OF_DAY_MULT" => "Time progression multiplier", "PICKUP_MODE_ENABLED" => "Enable pickup mode",
            "LOCKED_ENTRY_LIST" => "Lock entry list", "LOOP_MODE" => "Loop session schedule",
            "PIT_STOP_MANDATORY" => "Mandatory pit stop", "FIXED_SETUP" => "Use fixed car setups",
            "__CM_DYNAMIC_TRACK_OFF" => "Disable dynamic track state",
            "TIME" => "Session duration (minutes)", "IS_OPEN" => "Joining: 0 closed, 1 open, 2 open until the final moments",
            "WAIT_TIME" => "Pre-session delay (seconds)", "LAPS" => "Lap limit", "DURATION" => "Time limit",
            "REVERSED_GRID" => "Reverse starting grid", "MAX_BALLAST" or "MAX_BALLAST_KG" => "Maximum per-car ballast (kg)",
            "LEGAL_TYRES" => "Allowed tyre compounds (semicolon-separated codes)",
            "ALLOWED_TYRES_OUT" => "Allowed wheels outside track limits",
            "RACE_GAS_PENALTY_DISABLED" => "Disable lift-off penalty for cutting",
            "START_RULE" => "Start rule and jump-start penalty",
            "BLACKLIST_MODE" => "Blacklist handling mode",
            "KICK_QUORUM" => "Percentage of votes required to kick a player",
            "VOTING_QUORUM" => "Percentage of votes required for a vote",
            "MAX_CONTACTS_PER_KM" => "Contacts per kilometre limit",
            "REGISTER_TO_LOBBY" => "Publish server in the public lobby",
            "INFINITE" => "Infinite session (does not end automatically)",
            "RACE_PIT_WINDOW_START" => "Mandatory pit-stop window start",
            "RACE_PIT_WINDOW_END" => "Mandatory pit-stop window end",
            "GRAPHICS" => "WeatherFX identifier from content/weather",
            "BASE_TEMPERATURE_AMBIENT" => "Base ambient temperature (°C)",
            "BASE_TEMPERATURE_ROAD" => "Base road temperature (°C)",
            "VARIATION_AMBIENT" => "Ambient temperature variation (°C)",
            "VARIATION_ROAD" => "Road temperature variation (°C)",
            "WIND_BASE_SPEED_MIN" => "Minimum base wind speed",
            "WIND_BASE_SPEED_MAX" => "Maximum base wind speed",
            "WIND_BASE_DIRECTION" => "Base wind direction (degrees)",
            "WIND_VARIATION_DIRECTION" => "Wind direction variation",
            "SESSION_START" => "Initial track grip (%)",
            "SESSION_TRANSFER" => "Grip transfer between sessions (%)",
            "LAP_GAIN" => "Laps required for 1% grip gain",
            "RANDOMNESS" => "Random variation of initial grip (%)", _ => "Server configuration parameter"
        };
    }
    private static bool IsRulesKey15(string section, string key)
    {
        var k = key.ToUpperInvariant();
        return section.Equals("SERVER", StringComparison.OrdinalIgnoreCase) &&
            (k.Contains("ALLOWED") || k.Contains("VOTE") || k.Contains("KICK") || k.Contains("BAN") ||
             k.Contains("CONTACT") || k.Contains("FUEL") || k.Contains("DAMAGE") || k.Contains("TYRE") ||
             k.Contains("TIRE") || k.Contains("BALLAST") || k.Contains("JUMP") || k.Contains("GAS_CUT") ||
             k.Contains("PENALTY") || k.Contains("STABILITY") || k.Contains("START_RULE") || k.Contains("BLACKLIST") || k.Contains("QUORUM") || k.Contains("CLUTCH") || k.Contains("MIRROR") ||
             k.Contains("BLANKET") || k.Contains("ABS") || k.Contains("TC_"));
    }
    private static bool IsConditionsKey15(string section, string key)
    {
        var s = section.ToUpperInvariant(); var k = key.ToUpperInvariant();
        return s == "DYNAMIC_TRACK" || s.StartsWith("WEATHER", StringComparison.Ordinal) ||
            k.Contains("WEATHER") || k.Contains("SUN_ANGLE") || k.Contains("TIME_OF_DAY") ||
            k.Contains("AMBIENT") || k.Contains("ROAD_TEMP") || k.Contains("WIND") ||
            k.Contains("DYNAMIC_TRACK") || k.Contains("RANDOMNESS") || k.Contains("TRANSFERRED") ||
            k.Contains("LAPS_TO_IMPROVE");
    }
    private static bool IsSessionsKey15(string section, string key)
    {
        var s = section.ToUpperInvariant(); var k = key.ToUpperInvariant();
        if (s == "DYNAMIC_TRACK") return false;
        return s is "BOOK" or "PRACTICE" or "QUALIFY" or "RACE" ||
            k.Contains("PRACTICE") || k.Contains("QUALIFY") || k.Contains("RACE") ||
            k.Contains("REGISTRATION") || k.Contains("PICKUP") || k.Contains("LOOP") ||
            k.Contains("JOIN") || k.Contains("PIT") || k.Contains("REVERSED") || k.Contains("RESULT") || k.Contains("INFINITE") || k.Contains("SESSION_START") || k.Contains("SESSION_TRANSFER") || k.Contains("LAP_GAIN") ||
            k is "__CM_BOOK_OFF" or "__CM_QUALIFY_OFF" or "__CM_RACE_OFF";
    }
    private static bool IsAdvancedKey15(string section, string key)
    {
        var s = section.ToUpperInvariant(); var k = key.ToUpperInvariant();

        // These fields already have dedicated controls in MAIN. Keeping them out of
        // the fallback ADVANCED bucket prevents two editors from writing the same key.
        if (s == "SERVER" && k is "NAME" or "TRACK" or "CONFIG_TRACK" or "CARS" or
            "MAX_CLIENTS" or "PASSWORD" or "ADMIN_PASSWORD" or "UDP_PORT" or "TCP_PORT" or "HTTP_PORT")
            return false;

        // Explicit category matches take precedence over the broad CSP/CM fallback.
        if (IsRulesKey15(section, key) || IsConditionsKey15(section, key) ||
            IsSessionsKey15(section, key) || IsDetailsKey15(section, key))
            return false;

        return s.Contains("FTP") || s.Contains("PLUGIN") || s.Contains("CM_") ||
            k.Contains("FTP") || k.Contains("PLUGIN") || k.Contains("WEB") || k.Contains("HTTP") ||
            k.Contains("PORT") || k.Contains("AUTH") || k.StartsWith("__CM_") ||
            (!IsRulesKey15(section, key) && !IsConditionsKey15(section, key) &&
             !IsSessionsKey15(section, key) && !IsDetailsKey15(section, key));
    }
    private static bool IsDetailsKey15(string section, string key)
    {
        var k = key.ToUpperInvariant();
        return section.Equals("SERVER", StringComparison.OrdinalIgnoreCase) &&
            (k.Contains("DESCRIPTION") || k.Contains("DETAIL") || k.Contains("DOWNLOAD") ||
             k.Contains("CONTENT") || k.Equals("ID", StringComparison.Ordinal) ||
             k.EndsWith("_ID", StringComparison.Ordinal));
    }

    private void CreatePreset_Click(object sender, RoutedEventArgs e)
    {
        var root = PresetsDirectory;
        if (root == null) { MessageBox.Show("Сначала укажи папку server/presets в настройках."); return; }
        var name = Microsoft.VisualBasic.Interaction.InputBox("Имя новой папки пресета:", "Создать пресет", "Новый сервер");
        if (string.IsNullOrWhiteSpace(name)) return;
        try { var path = _workspace.CreatePreset(root, name); RefreshPresets(false); PresetsList.SelectedItem = _presetFolders.FirstOrDefault(x => x.FullPath == path); }
        catch (Exception ex) { MessageBox.Show("Не удалось создать пресет: " + ex.Message); }
    }

    private void DuplicatePreset_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPresetPath == null) { MessageBox.Show("Выбери пресет."); return; }
        var defaultName = Path.GetFileName(SelectedPresetPath) + " - копия";
        var name = Microsoft.VisualBasic.Interaction.InputBox("Имя папки копии:", "Копировать пресет", defaultName);
        if (string.IsNullOrWhiteSpace(name)) return;
        try { var path = _workspace.DuplicatePreset(SelectedPresetPath, name); RefreshPresets(false); PresetsList.SelectedItem = _presetFolders.FirstOrDefault(x => x.FullPath == path); }
        catch (Exception ex) { MessageBox.Show("Не удалось скопировать пресет: " + ex.Message); }
    }

    private void DeletePreset_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPresetPath == null) return;
        var answer = MessageBox.Show("Удалить папку пресета «" + Path.GetFileName(SelectedPresetPath) + "»? Перед удалением будет создана ручная резервная копия.", "Удаление пресета", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        try { _workspace.DeletePreset(SelectedPresetPath); RefreshPresets(false); }
        catch (Exception ex) { MessageBox.Show("Не удалось удалить пресет: " + ex.Message); }
    }

    private void ManualBackupPreset_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPresetPath == null) return;
        try { _workspace.BackupPreset(SelectedPresetPath, manual: true); MessageBox.Show("Ручная копия всей папки пресета сохранена в %LOCALAPPDATA%\\ACLauncher\\PresetBackups."); }
        catch (Exception ex) { MessageBox.Show("Ошибка резервного копирования: " + ex.Message); }
    }

    private void RestorePresetFile_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPresetPath == null) return;
        var backups = _workspace.ListBackups(Path.GetFileName(SelectedPresetPath));
        var latest = backups.FirstOrDefault();
        var choices = string.Join(Environment.NewLine, backups.Take(8).Select(x => x.Created.ToString("yyyy-MM-dd HH:mm:ss") + "  " + x.Directory));
        var backup = Microsoft.VisualBasic.Interaction.InputBox(
            "Последние резервные копии:" + Environment.NewLine + choices + Environment.NewLine + Environment.NewLine + "Путь к папке копии:",
            "Восстановить отдельный файл", latest?.Directory ?? "");
        if (string.IsNullOrWhiteSpace(backup)) return;
        var relative = Microsoft.VisualBasic.Interaction.InputBox(
            "Относительный путь файла внутри копии, например server_cfg.ini или extra_cfg.yml:",
            "Выбрать файл для восстановления", "server_cfg.ini");
        if (string.IsNullOrWhiteSpace(relative)) return;
        var answer = MessageBox.Show("Восстановить файл «" + relative + "»? Текущий пресет сначала будет сохранён целиком.",
            "Восстановление файла", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            _workspace.RestoreBackupFile(backup, relative, SelectedPresetPath);
            LoadPresetEditor();
            OnPresetSelected15();
            MessageBox.Show("Файл восстановлен.");
        }
        catch (Exception ex) { MessageBox.Show("Не удалось восстановить файл: " + ex.Message); }
    }

    private void RestorePresetBackup_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPresetPath == null) return;
        var backups = _workspace.ListBackups(Path.GetFileName(SelectedPresetPath));
        var latest = backups.FirstOrDefault();
        var choices = string.Join(Environment.NewLine, backups.Take(10).Select(x =>
            (x.Manual ? "[РУЧНАЯ] " : "[АВТО] ") + x.Created.ToString("yyyy-MM-dd HH:mm:ss") + "  " + x.Directory));
        var folder = Microsoft.VisualBasic.Interaction.InputBox(
            "Найденные копии:" + Environment.NewLine + choices + Environment.NewLine + Environment.NewLine + "Путь к папке копии:",
            "Восстановить пресет", latest?.Directory ?? "");
        if (string.IsNullOrWhiteSpace(folder)) return;
        var answer = MessageBox.Show("Заменить содержимое выбранного пресета этой копией? Текущее состояние сначала будет сохранено автоматически.", "Восстановление пресета", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        try { _workspace.RestoreBackup(folder, SelectedPresetPath); RefreshPresets(false); OnPresetSelected15(); MessageBox.Show("Пресет восстановлен."); }
        catch (Exception ex) { MessageBox.Show("Не удалось восстановить пресет: " + ex.Message); }
    }
}

public sealed class IniKeyRow15(string section, string key, string value, string description)
{
    public static string[] InstalledWeatherOptions { get; set; } = Array.Empty<string>();
    private static readonly string[] BooleanKeys =
    {
        "LOCKED_ENTRY_LIST", "LOOP_MODE", "PICKUP_MODE_ENABLED", "RANDOMIZE", "RANDOM_SKIN",
        "REGISTER_TO_LOBBY", "INFINITE", "PIT_STOP_MANDATORY", "FIXED_SETUP",
        "RACE_GAS_PENALTY_DISABLED", "__CM_DYNAMIC_TRACK_OFF", "__CM_BOOK_OFF",
        "__CM_QUALIFY_OFF", "__CM_RACE_OFF"
    };

    private static readonly string[] MultiplierKeys = { "FUEL_RATE", "TYRE_WEAR_RATE", "TIRE_WEAR_RATE" };
    private static readonly string[] DamageKeys = { "DAMAGE_MULTIPLIER" };
    private static readonly string[] SessionTimeKeys = { "TIME", "WAIT_TIME", "DURATION" };
    private static readonly string[] LapCountKeys = { "LAPS" };
    private static readonly Dictionary<string, string[]> NumericChoices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SUN_ANGLE"] = Enumerable.Range(0, 24).Select(i => (i * 15).ToString()).ToArray(),
        ["TIME_OF_DAY_MULT"] = new[] { "0", "0.5", "1", "2", "4", "8" },
        ["ALLOWED_TYRES_OUT"] = new[] { "0", "1", "2", "3", "4", "5" },
        ["MAX_CONTACTS_PER_KM"] = new[] { "0", "1", "2", "3", "5", "10" },
        ["KICK_QUORUM"] = new[] { "0", "10", "20", "25", "30", "40", "50", "60", "75", "80", "90", "100" },
        ["VOTING_QUORUM"] = new[] { "0", "10", "20", "25", "30", "40", "50", "60", "75", "80", "90", "100" },
        ["BASE_TEMPERATURE_AMBIENT"] = new[] { "-10", "-5", "0", "5", "10", "15", "20", "25", "30", "35", "40" },
        ["BASE_TEMPERATURE_ROAD"] = new[] { "-10", "0", "10", "20", "26", "30", "40", "50", "60" },
        ["VARIATION_AMBIENT"] = new[] { "0", "1", "2", "3", "5", "10" },
        ["VARIATION_ROAD"] = new[] { "0", "1", "2", "3", "5", "10" },
        ["WIND_BASE_SPEED_MIN"] = new[] { "0", "1", "2", "5", "10", "15", "20" },
        ["WIND_BASE_SPEED_MAX"] = new[] { "0", "1", "2", "5", "10", "15", "20" },
        ["WIND_BASE_DIRECTION"] = Enumerable.Range(0, 8).Select(i => (i * 45).ToString()).ToArray(),
        ["WIND_VARIATION_DIRECTION"] = new[] { "0", "15", "30", "45", "60", "90", "120", "180" },
        ["SESSION_START"] = new[] { "50", "60", "70", "80", "85", "90", "95", "98", "100" },
        ["SESSION_TRANSFER"] = new[] { "0", "25", "50", "75", "90", "100" },
        ["LAP_GAIN"] = new[] { "0", "1", "2", "3", "5", "10" },
        ["RANDOMNESS"] = new[] { "0", "1", "2", "5", "10" }
    };

    public string Section { get; } = section;
    public string Key { get; } = key;
    public string Description { get; set; } = description;
    public string Value { get; set; } = value;
    public bool IsVirtual { get; set; }
    public string InitialValue { get; set; } = value;

    // Known settings are selected from lists. Unknown INI keys remain editable
    // because their accepted values cannot safely be inferred.
    public bool IsChoice
    {
        get
        {
            var k = Key.ToUpperInvariant();
            var v = Value.Trim().ToLowerInvariant();
            if (k is "ABS_ALLOWED" or "TC_ALLOWED" or "IS_OPEN" or "AI") return true;
            if (k == "GRAPHICS" && InstalledWeatherOptions.Length > 0) return true;
            if (BooleanKeys.Contains(k, StringComparer.Ordinal)) return true;
            if (k.EndsWith("_ALLOWED", StringComparison.Ordinal) &&
                (v is "" or "0" or "1" or "true" or "false" or "yes" or "no" or "on" or "off"))
                return true;
            return MultiplierKeys.Contains(k, StringComparer.Ordinal) ||
                DamageKeys.Contains(k, StringComparer.Ordinal) ||
                SessionTimeKeys.Contains(k, StringComparer.Ordinal) ||
                LapCountKeys.Contains(k, StringComparer.Ordinal) || NumericChoices.ContainsKey(k);
        }
    }

    public string[] ValueOptions
    {
        get
        {
            var k = Key.ToUpperInvariant();
            var v = Value.Trim();
            var normalized = v.ToLowerInvariant();
            string[] AddCurrent(string[] options) =>
                v.Length > 0 && !options.Contains(v, StringComparer.OrdinalIgnoreCase)
                    ? options.Append(v).ToArray() : options;

            if (k == "GRAPHICS") return AddCurrent(InstalledWeatherOptions);
            if (k is "ABS_ALLOWED" or "TC_ALLOWED" or "IS_OPEN") return new[] { "0", "1", "2" };
            if (k == "AI") return new[] { "none", "auto", "fixed" };
            if (BooleanKeys.Contains(k, StringComparer.Ordinal) || k.EndsWith("_ALLOWED", StringComparison.Ordinal))
            {
                if (normalized is "true" or "false") return new[] { "false", "true" };
                if (normalized is "yes" or "no") return new[] { "no", "yes" };
                if (normalized is "on" or "off") return new[] { "off", "on" };
                return new[] { "0", "1" };
            }
            if (DamageKeys.Contains(k, StringComparer.Ordinal))
                return AddCurrent(new[] { "0", "25", "50", "75", "100", "125", "150", "200", "300", "500" });
            if (MultiplierKeys.Contains(k, StringComparer.Ordinal))
                return AddCurrent(new[] { "0", "0.25", "0.5", "0.75", "1", "1.25", "1.5", "2", "3", "5" });
            if (SessionTimeKeys.Contains(k, StringComparer.Ordinal))
                return AddCurrent(new[] { "0", "5", "10", "15", "20", "30", "45", "60", "90", "120" });
            if (LapCountKeys.Contains(k, StringComparer.Ordinal))
                return AddCurrent(new[] { "1", "3", "5", "8", "10", "15", "20", "30", "50" });
            if (NumericChoices.TryGetValue(k, out var choices)) return AddCurrent(choices);
            return v.Length == 0 ? Array.Empty<string>() : new[] { v };
        }
    }
}
