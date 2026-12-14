using System;
using System.IO;
using System.Linq;
using System.Threading;
using ACLauncher;

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception("FAILED: " + message);
}

var ini = "; header\r\n[SERVER]\r\nNAME = Old ; keep comment\r\nUNKNOWN=preserve\r\n[NEXT]\r\nVALUE=1\r\n";
var edited = PresetWorkspace.SetIniValue(ini, "SERVER", "NAME", "New");
Assert(edited.Contains("NAME = New ; keep comment", StringComparison.Ordinal), "inline comments and spacing survive value update");
Assert(edited.Contains("UNKNOWN=preserve", StringComparison.Ordinal), "unknown keys survive value update");
Assert(edited.Contains("[NEXT]\r\nVALUE=1", StringComparison.Ordinal), "unrelated sections survive value update");
var appended = PresetWorkspace.SetIniValue(ini, "SERVER", "NEW_KEY", "42");
Assert(appended.Contains("NEW_KEY=42", StringComparison.Ordinal), "missing key is added to existing section");
var parserTestRoot = Path.Combine(Path.GetTempPath(), "ACLauncher-ini-parse-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(parserTestRoot);
try
{
    var parserTestFile = Path.Combine(parserTestRoot, "server_cfg.ini");
    File.WriteAllText(parserTestFile, "[SERVER]\nNAME=Visible ; keep this comment\nHASH=value#literal\n");
    var parsedRows = PresetWorkspace.ReadIniSections(parserTestFile).Single().Items;
    Assert(parsedRows.Single(x => x.Key == "NAME").Value == "Visible", "inline comments are excluded from editable values");
    Assert(parsedRows.Single(x => x.Key == "HASH").Value == "value#literal", "comment marker without preceding whitespace remains part of value");
    Assert(PresetWorkspace.ReadIniValue(parserTestFile, "SERVER", "NAME") == "Visible", "single-value reader excludes inline comments");
    Assert(PresetWorkspace.ReadIniValue(parserTestFile, "SERVER", "HASH") == "value#literal", "single-value reader preserves unspaced comment marker");
}
finally { Directory.Delete(parserTestRoot, true); }

var temp = Path.Combine(Path.GetTempPath(), "ACLauncher-workspace-tests-" + Guid.NewGuid().ToString("N"));
var presetsRoot = Path.Combine(temp, "presets");
var localData = Path.Combine(temp, "local-data");
Directory.CreateDirectory(presetsRoot);
try
{
    var workspace = new PresetWorkspace(localData);
    var preset = workspace.CreatePreset(presetsRoot, "SmokeTest");
    File.WriteAllText(Path.Combine(preset, "server_cfg.ini"), "[SERVER]\r\nNAME=Before\r\n");
    File.WriteAllText(Path.Combine(preset, "entry_list.ini"), "[CAR_0]\r\nMODEL=ks_abarth500\r\n");
    workspace.BackupPreset(preset, manual: true);
    var backup = workspace.ListBackups("SmokeTest").Single();
    File.WriteAllText(Path.Combine(preset, "server_cfg.ini"), "[SERVER]\r\nNAME=After\r\n");
    workspace.RestoreBackupFile(backup.Directory, "server_cfg.ini", preset);
    Assert(PresetWorkspace.ReadIniValue(Path.Combine(preset, "server_cfg.ini"), "SERVER", "NAME") == "Before", "individual file restore works");
    File.WriteAllText(Path.Combine(preset, "server_cfg.ini"), "[SERVER]\r\nNAME=ChangedAgain\r\n");
    workspace.RestoreBackup(backup.Directory, preset);
    Assert(PresetWorkspace.ReadIniValue(Path.Combine(preset, "server_cfg.ini"), "SERVER", "NAME") == "Before", "full preset restore works");
    var other = workspace.CreatePreset(presetsRoot, "OtherPreset");
    var crossPresetRejected = false;
    try { workspace.RestoreBackup(backup.Directory, other); }
    catch (InvalidOperationException) { crossPresetRejected = true; }
    Assert(crossPresetRejected, "backup cannot be restored over another preset");
    var traversalRejected = false;
    try { workspace.RestoreBackupFile(backup.Directory, "../outside.txt", preset); }
    catch (FileNotFoundException) { traversalRejected = true; }
    Assert(traversalRejected, "file restore rejects path traversal");
    for (var i = 0; i < 22; i++)
    {
        File.WriteAllText(Path.Combine(preset, "server_cfg.ini"), "[SERVER]\nNAME=Auto" + i + "\n");
        workspace.BackupPreset(preset);
        Thread.Sleep(3);
    }
    var retained = workspace.ListBackups("SmokeTest");
    Assert(retained.Count(x => !x.Manual) <= 20, "automatic backups are capped at 20");
    Assert(retained.Any(x => x.Manual), "manual backups are retained during automatic pruning");
    Console.WriteLine("PresetWorkspace smoke tests passed.");
}
finally
{
    try { Directory.Delete(temp, true); } catch { }
}