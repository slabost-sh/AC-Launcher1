param(
    [Parameter(Mandatory=$true)][int]$ProcessId,
    [Parameter(Mandatory=$true)][string]$ArchivePath,
    [Parameter(Mandatory=$true)][string]$InstallDir,
    [Parameter(Mandatory=$true)][string]$ExeName
)
$ErrorActionPreference = "Stop"
try {
    try { Wait-Process -Id $ProcessId -Timeout 90 -ErrorAction Stop } catch {
        if (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) { throw "Лаунчер не завершился за отведённое время." }
    }
    if (-not (Test-Path -LiteralPath $ArchivePath)) { throw "Архив обновления не найден." }
    $backupDir = Join-Path $InstallDir ("backup-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
    New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
    $existingExe = Join-Path $InstallDir $ExeName
    $backupExe = Join-Path $backupDir $ExeName
    if (Test-Path -LiteralPath $existingExe) { Copy-Item -LiteralPath $existingExe -Destination $backupExe -Force }
    $extractDir = Join-Path $env:TEMP ("ACLauncher-update-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $extractDir -Force | Out-Null
    Expand-Archive -LiteralPath $ArchivePath -DestinationPath $extractDir -Force
    $newExe = Join-Path $extractDir $ExeName
    if (-not (Test-Path -LiteralPath $newExe)) { throw "В архиве отсутствует $ExeName." }
    Get-ChildItem -LiteralPath $extractDir -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $InstallDir -Recurse -Force
    }
    Remove-Item -LiteralPath $ArchivePath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $extractDir -Recurse -Force -ErrorAction SilentlyContinue
    Start-Process -FilePath (Join-Path $InstallDir $ExeName) -WorkingDirectory $InstallDir
} catch {
    Add-Type -AssemblyName PresentationFramework
    [System.Windows.MessageBox]::Show("Не удалось установить обновление: $($_.Exception.Message). Резервная копия старого EXE находится в папке backup-*.", "AC Launcher — ошибка обновления", "OK", "Error") | Out-Null
    $fallback = Join-Path $InstallDir $ExeName
    $backupExe = Join-Path $backupDir $ExeName
    if (Test-Path -LiteralPath $backupExe) {
        Copy-Item -LiteralPath $backupExe -Destination $fallback -Force
    }
    if (Test-Path -LiteralPath $fallback) { Start-Process -FilePath $fallback -WorkingDirectory $InstallDir }
    exit 1
}
