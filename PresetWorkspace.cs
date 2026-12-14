using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ACLauncher;

/// <summary>
/// Direct access to Content Manager's on-disk preset folders.
/// INI edits are line-based: comments, key order, unknown keys and unrelated sections survive.
/// </summary>
public sealed class PresetWorkspace
{
    private readonly string _backupRoot;
    public PresetWorkspace(string localDataDirectory)
    {
        _backupRoot = Path.Combine(localDataDirectory, "PresetBackups");
        Directory.CreateDirectory(_backupRoot);
    }

    public static string? FindPresetsDirectory(string? serverDirectory, string? acDirectory)
    {
        foreach (var candidate in new[]
        {
            string.IsNullOrWhiteSpace(serverDirectory) ? null : Path.Combine(serverDirectory, "presets"),
            string.IsNullOrWhiteSpace(serverDirectory) ? null : Path.Combine(serverDirectory, "server", "presets"),
            string.IsNullOrWhiteSpace(acDirectory) ? null : Path.Combine(acDirectory, "server", "presets")
        })
            if (candidate is not null && Directory.Exists(candidate)) return Path.GetFullPath(candidate);
        return null;
    }

    public static string ReadIniValue(string path, string section, string key)
    {
        if (!File.Exists(path)) return "";
        return ReadIniValueFromText(File.ReadAllText(path), section, key);
    }

    public static string ReadIniValueFromText(string text, string section, string key)
    {
        var current = "";
        foreach (var raw in SplitLines(text))
        {
            var line = raw.Trim();
            if (IsSection(line)) { current = line[1..^1].Trim(); continue; }
            if (!current.Equals(section, StringComparison.OrdinalIgnoreCase)) continue;
            var equals = raw.IndexOf('=');
            if (equals <= 0) continue;
            if (raw[..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                var rawValue = raw[(equals + 1)..].Trim();
                var inlineComment = Regex.Match(rawValue, @"\s+[;#]");
                return inlineComment.Success ? rawValue[..inlineComment.Index].TrimEnd() : rawValue;
            }
        }
        return "";
    }

    public static string SetIniValue(string text, string section, string key, string value)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = SplitLines(text).ToList();
        var current = "";
        var sectionStart = -1;
        var sectionEnd = lines.Count;
        var found = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (IsSection(trimmed))
            {
                if (current.Equals(section, StringComparison.OrdinalIgnoreCase)) { sectionEnd = i; break; }
                current = trimmed[1..^1].Trim();
                if (current.Equals(section, StringComparison.OrdinalIgnoreCase)) sectionStart = i;
                continue;
            }
            if (!current.Equals(section, StringComparison.OrdinalIgnoreCase)) continue;
            var equals = lines[i].IndexOf('=');
            if (equals <= 0 || !lines[i][..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            lines[i] = ReplaceIniValueLine(lines[i], key, value);
            found = true;
            break;
        }
        if (!found)
        {
            if (sectionStart < 0)
            {
                if (lines.Count > 0 && lines[^1].Length != 0) lines.Add("");
                lines.Add("[" + section + "]");
                lines.Add(key + "=" + value);
            }
            else lines.Insert(sectionEnd, key + "=" + value);
        }
        var result = string.Join(newline, lines);
        if (text.EndsWith("\n", StringComparison.Ordinal) && !result.EndsWith(newline, StringComparison.Ordinal)) result += newline;
        return result;
    }

    public static string ReplaceIniValueLine(string line, string key, string value)
    {
        var equals = line.IndexOf('=');
        if (equals <= 0 || !line[..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return line;
        var left = line[..(equals + 1)];
        var oldValue = line[(equals + 1)..];
        var comment = Regex.Match(oldValue, @"\s+[;#].*$");
        var valuePart = comment.Success ? oldValue[..comment.Index] : oldValue;
        var suffix = comment.Success ? oldValue[comment.Index..] : "";
        var leading = valuePart.Length - valuePart.TrimStart().Length;
        var trailing = valuePart.Length - valuePart.TrimEnd().Length;
        var trailingText = trailing > 0 ? valuePart[^trailing..] : "";
        return left + valuePart[..leading] + value + trailingText + suffix;
    }

    public static IReadOnlyList<IniSection> ReadIniSections(string path)
    {
        var result = new List<IniSection>();
        if (!File.Exists(path)) return result;
        IniSection? section = null;
        foreach (var raw in SplitLines(File.ReadAllText(path)))
        {
            var trimmed = raw.Trim();
            if (IsSection(trimmed))
            {
                section = new IniSection(trimmed[1..^1].Trim());
                result.Add(section);
                continue;
            }
            if (section is null || trimmed.Length == 0 || trimmed.StartsWith(";") || trimmed.StartsWith("#")) continue;
            var equals = raw.IndexOf('=');
            if (equals <= 0) continue;
            var rawValue = raw[(equals + 1)..].Trim();
            var inlineComment = Regex.Match(rawValue, @"\s+[;#]");
            var value = inlineComment.Success ? rawValue[..inlineComment.Index].TrimEnd() : rawValue;
            section.Items.Add(new IniItem(raw[..equals].Trim(), value));
        }
        return result;
    }

    public void BackupPreset(string presetPath, bool manual = false)
    {
        if (!Directory.Exists(presetPath)) throw new DirectoryNotFoundException(presetPath);
        var folderName = Path.GetFileName(Path.GetFullPath(presetPath).TrimEnd(Path.DirectorySeparatorChar));
        var targetRoot = Path.Combine(_backupRoot, SafeName(folderName));
        Directory.CreateDirectory(targetRoot);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        var target = Path.Combine(targetRoot, (manual ? "manual_" : "auto_") + stamp);
        CopyDirectory(presetPath, target, excludeBackupFolders: true);
        File.WriteAllText(Path.Combine(target, "backup-info.json"),
            JsonSerializer.Serialize(new { folderName, created = DateTimeOffset.Now, manual, source = Path.GetFullPath(presetPath) },
                new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        if (!manual) PruneAutomaticBackups(targetRoot, 20);
    }

    public IReadOnlyList<PresetBackup> ListBackups(string presetFolderName)
    {
        var root = Path.Combine(_backupRoot, SafeName(presetFolderName));
        if (!Directory.Exists(root)) return Array.Empty<PresetBackup>();
        return Directory.EnumerateDirectories(root).Select(path =>
        {
            var manual = Path.GetFileName(path).StartsWith("manual_", StringComparison.OrdinalIgnoreCase);
            var info = Path.Combine(path, "backup-info.json");
            var created = Directory.GetCreationTime(path);
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(info));
                if (doc.RootElement.TryGetProperty("created", out var date) && date.TryGetDateTimeOffset(out var dto)) created = dto.LocalDateTime;
            }
            catch { }
            return new PresetBackup(path, created, manual);
        }).OrderByDescending(x => x.Created).ToArray();
    }

    private void ValidateBackupDirectory(string backupDirectory, string destinationPresetPath)
    {
        if (string.IsNullOrWhiteSpace(backupDirectory)) throw new ArgumentException("Не выбрана резервная копия.");
        var root = Path.GetFullPath(_backupRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(backupDirectory).TrimEnd(Path.DirectorySeparatorChar);
        var infoPath = Path.Combine(full, "backup-info.json");
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(infoPath))
            throw new UnauthorizedAccessException("Можно восстанавливать только резервные копии, созданные лаунчером.");
        using var info = JsonDocument.Parse(File.ReadAllText(infoPath));
        var backupName = info.RootElement.TryGetProperty("folderName", out var name) ? name.GetString() : null;
        var destinationName = Path.GetFileName(Path.GetFullPath(destinationPresetPath).TrimEnd(Path.DirectorySeparatorChar));
        if (!string.Equals(backupName, destinationName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Резервная копия принадлежит другому пресету.");
    }
    public void RestoreBackup(string backupDirectory, string destinationPresetPath)
    {
        ValidateBackupDirectory(backupDirectory, destinationPresetPath);
        if (!Directory.Exists(backupDirectory)) throw new DirectoryNotFoundException(backupDirectory);
        BackupPreset(destinationPresetPath);
        var temp = destinationPresetPath + ".restore_" + Guid.NewGuid().ToString("N");
        CopyDirectory(backupDirectory, temp, excludeBackupFolders: false, excludeMetadata: true);
        var old = destinationPresetPath + ".before_restore_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        Directory.Move(destinationPresetPath, old);
        try { Directory.Move(temp, destinationPresetPath); }
        catch { Directory.Move(old, destinationPresetPath); throw; }
        try { Directory.Delete(old, true); } catch { }
    }

    public void RestoreBackupFile(string backupDirectory, string relativeFilePath, string destinationPresetPath)
    {
        ValidateBackupDirectory(backupDirectory, destinationPresetPath);
        if (!Directory.Exists(backupDirectory)) throw new DirectoryNotFoundException(backupDirectory);
        if (string.IsNullOrWhiteSpace(relativeFilePath) || Path.IsPathRooted(relativeFilePath))
            throw new ArgumentException("Укажи относительный путь к файлу внутри пресета.");
        var backupRoot = Path.GetFullPath(backupDirectory) + Path.DirectorySeparatorChar;
        var source = Path.GetFullPath(Path.Combine(backupDirectory, relativeFilePath));
        if (!source.StartsWith(backupRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(source))
            throw new FileNotFoundException("Файл отсутствует в выбранной резервной копии или путь недопустим.", relativeFilePath);
        var destinationRoot = Path.GetFullPath(destinationPresetPath) + Path.DirectorySeparatorChar;
        var destination = Path.GetFullPath(Path.Combine(destinationPresetPath, relativeFilePath));
        if (!destination.StartsWith(destinationRoot, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Недопустимый путь восстановления.");
        BackupPreset(destinationPresetPath);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, true);
    }

    public string CreatePreset(string presetsRoot, string folderName)
    {
        var safe = ValidateFolderName(folderName);
        var path = Path.Combine(presetsRoot, safe);
        if (Directory.Exists(path)) throw new IOException("Папка с таким именем уже существует.");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "server_cfg.ini"), "[SERVER]" + Environment.NewLine + "NAME=" + safe + Environment.NewLine,
            new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(path, "entry_list.ini"), "", new UTF8Encoding(false));
        return path;
    }

    public string DuplicatePreset(string sourcePath, string newFolderName)
    {
        if (!Directory.Exists(sourcePath)) throw new DirectoryNotFoundException(sourcePath);
        var target = Path.Combine(Path.GetDirectoryName(sourcePath)!, ValidateFolderName(newFolderName));
        if (Directory.Exists(target)) throw new IOException("Папка с таким именем уже существует.");
        CopyDirectory(sourcePath, target, excludeBackupFolders: true);
        return target;
    }

    public void DeletePreset(string presetPath)
    {
        if (!Directory.Exists(presetPath)) throw new DirectoryNotFoundException(presetPath);
        BackupPreset(presetPath, manual: true);
        Directory.Delete(presetPath, true);
    }

    private static string ValidateFolderName(string name)
    {
        var value = name.Trim();
        if (value.Length == 0 || value is "." or ".." || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Недопустимое имя папки пресета.");
        return value;
    }
    private static string SafeName(string value) => Regex.Replace(value, @"[^a-zA-Z0-9._-]+", "_");
    private static bool IsSection(string value) => value.Length >= 3 && value[0] == '[' && value[^1] == ']';
    private static IEnumerable<string> SplitLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static void CopyDirectory(string source, string destination, bool excludeBackupFolders, bool excludeMetadata = false)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            var name = Path.GetFileName(file);
            if (excludeMetadata && name.Equals("backup-info.json", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(destination, name), true);
        }
        foreach (var dir in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(dir);
            if (excludeBackupFolders && (name.Equals("backups", StringComparison.OrdinalIgnoreCase) || name.Equals("PresetBackups", StringComparison.OrdinalIgnoreCase))) continue;
            CopyDirectory(dir, Path.Combine(destination, name), excludeBackupFolders, excludeMetadata);
        }
    }

    private static void PruneAutomaticBackups(string root, int keep)
    {
        var automatic = Directory.EnumerateDirectories(root)
            .Where(x => Path.GetFileName(x).StartsWith("auto_", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(Directory.GetCreationTimeUtc).ToList();
        foreach (var old in automatic.Skip(keep))
            try { Directory.Delete(old, true); } catch { }
    }
}

public sealed class IniSection(string name)
{
    public string Name { get; } = name;
    public List<IniItem> Items { get; } = new();
}
public sealed record IniItem(string Key, string Value);
public sealed record PresetBackup(string Directory, DateTime Created, bool Manual);
