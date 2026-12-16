param(
    [Parameter(Mandatory=$true)][int]$ProcessId,
    [Parameter(Mandatory=$true)][string]$InstallDir,
    [Parameter(Mandatory=$true)][string]$ZipPath,
    [Parameter(Mandatory=$true)][string]$Executable,
    [string]$ExpectedVersion = "",
    [string]$LogPath = ""
)
$ErrorActionPreference = 'Stop'
if (-not $LogPath) { $LogPath = Join-Path $env:LOCALAPPDATA 'Browser\update-updater.log' }

function Write-Log([string]$Text) {
    try {
        $dir = Split-Path -Parent $LogPath
        if ($dir) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
        Add-Content -LiteralPath $LogPath -Value (("{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date), $Text)) -Encoding UTF8
    } catch { }
}

function Get-StampVersion([string]$Dir) {
    $path = Join-Path $Dir 'VERSION.txt'
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    $text = Get-Content -LiteralPath $path -Raw
    $match = [regex]::Match($text, 'Version:\s*([^\s;]+)')
    if ($match.Success) { return $match.Groups[1].Value.Trim() }
    return $null
}

$stage = Join-Path $env:TEMP ("PacketStauzer-Stage-" + [guid]::NewGuid().ToString('N'))
$backup = Join-Path $env:TEMP ("PacketStauzer-Backup-" + [guid]::NewGuid().ToString('N'))
$exeName = Split-Path -Leaf $Executable

try {
    Write-Log "Update started. InstallDir=$InstallDir ExpectedVersion=$ExpectedVersion Zip=$ZipPath"

    # Wait until the running browser has fully released its files.
    $deadline = (Get-Date).AddSeconds(45)
    while ((Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 300
    }
    Start-Sleep -Milliseconds 700

    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    Expand-Archive -LiteralPath $ZipPath -DestinationPath $stage -Force
    if (-not (Test-Path -LiteralPath (Join-Path $stage $exeName))) {
        throw "В архиве обновления нет $exeName."
    }
    if ($ExpectedVersion) {
        $packed = Get-StampVersion $stage
        if ($packed -ne $ExpectedVersion) {
            throw "Версия в архиве ($packed) не совпадает с ожидаемой ($ExpectedVersion)."
        }
    }

    # Keep a full copy of the working version so a failed replacement can be rolled back.
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    Get-ChildItem -LiteralPath $InstallDir -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $backup -Recurse -Force
    }

    try {
        Get-ChildItem -LiteralPath $stage -Force | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $InstallDir -Recurse -Force
        }
        $installed = Get-StampVersion $InstallDir
        if ($ExpectedVersion -and $installed -ne $ExpectedVersion) {
            throw "После замены файлов версия в папке ($installed) не совпадает с ожидаемой ($ExpectedVersion)."
        }

        $newProcess = Start-Process -FilePath (Join-Path $InstallDir $exeName) -WorkingDirectory $InstallDir -PassThru
        Start-Sleep -Seconds 4
        if ($newProcess.HasExited -and $newProcess.ExitCode -ne 0) {
            throw "Новая версия завершилась с кодом $($newProcess.ExitCode) сразу после запуска."
        }
        Write-Log "Update installed. Version=$installed ProcessId=$($newProcess.Id)"
    }
    catch {
        Write-Log "Install failed: $($_.Exception.Message). Restoring backup."
        Get-ChildItem -LiteralPath $backup -Force | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $InstallDir -Recurse -Force
        }
        $oldExe = Join-Path $InstallDir $exeName
        if (Test-Path -LiteralPath $oldExe) {
            Start-Process -FilePath $oldExe -WorkingDirectory $InstallDir | Out-Null
            Write-Log "Previous version restored and started."
        }
        throw
    }
}
catch {
    Write-Log "Update failed: $($_.Exception.Message)"
    Add-Type -AssemblyName PresentationFramework
    [System.Windows.MessageBox]::Show(
        "Не удалось установить обновление PacketStauzer: " + $_.Exception.Message + " Предыдущая версия восстановлена.",
        "PacketStauzer Update")
}
finally {
    Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $backup -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Split-Path -Parent $ZipPath) -Recurse -Force -ErrorAction SilentlyContinue
}
