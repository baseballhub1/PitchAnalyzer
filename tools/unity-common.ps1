$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$unityProject = Join-Path $repoRoot 'UnityProject'
$unityAssets = Join-Path $unityProject 'Assets/PitchAnalyzer'
$unityLogs = Join-Path $repoRoot 'BuildLogs'

function Resolve-UnityEditor([string]$ExplicitPath) {
    if ($ExplicitPath) {
        if (-not (Test-Path -LiteralPath $ExplicitPath -PathType Leaf)) { throw "Unity executable not found: $ExplicitPath" }
        return (Resolve-Path -LiteralPath $ExplicitPath).Path
    }

    $editorHome = Join-Path $env:ProgramFiles 'Unity/Hub/Editor'
    $versionFile = Join-Path $unityProject 'ProjectSettings/ProjectVersion.txt'
    if (Test-Path -LiteralPath $versionFile) {
        $version = [regex]::Match([IO.File]::ReadAllText($versionFile), '(?m)^m_EditorVersion: (\S+)').Groups[1].Value
        if ($version) {
            $installed = Join-Path $editorHome "$version/Editor/Unity.exe"
            if (Test-Path -LiteralPath $installed -PathType Leaf) { return $installed }
            throw "Unity $version required by this project was not found. Supply -UnityExe to select an installation."
        }
    }

    $installed = Get-ChildItem -LiteralPath $editorHome -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^6000\.' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Editor/Unity.exe') -PathType Leaf) } |
        Sort-Object { [version](($_.Name -split '[abfp]')[0]) } -Descending | Select-Object -First 1
    if ($installed) { return (Join-Path $installed.FullName 'Editor/Unity.exe') }
    $command = Get-Command Unity.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    throw 'Unity Editor executable not found. Install Unity 6 or pass -UnityExe.'
}

function Assert-UnityProjectClosed {
    $lockPath = Join-Path $unityProject 'Temp/UnityLockfile'
    if (Test-Path -LiteralPath $lockPath) {
        throw "UnityProject has a lock file. Close that Editor before using this script. Lock: $lockPath"
    }
    $editors = Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'"
    foreach ($editor in $editors) {
        if ($editor.CommandLine -and $editor.CommandLine.IndexOf($unityProject, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
            throw "UnityProject is open in Editor process $($editor.ProcessId)."
        }
    }
}

function Invoke-UnityBatch {
    param([string]$Executable, [string]$Arguments, [string]$LogName, [int]$TimeoutSeconds = 300, [switch]$Graphics)
    [void][IO.Directory]::CreateDirectory($unityLogs)
    $logPath = Join-Path $unityLogs "$LogName-$([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')).log"
    $graphicsFlag = if ($Graphics) { "" } else { "-nographics" }
    $process = Start-Process -FilePath $Executable -ArgumentList "-batchmode $graphicsFlag $Arguments -logFile `"$logPath`"" -PassThru -WindowStyle Hidden
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
        throw "Unity batch timed out. Log: $logPath"
    }
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $logPath)) {
        throw "Unity batch failed (exit $($process.ExitCode)). Log: $logPath"
    }
    if (Select-String -LiteralPath $logPath -Pattern 'error CS\d+|Scripts have compiler errors|Aborting batchmode due to failure|No valid Unity Editor license' -Quiet) {
        throw "Unity compiler, license or batch error. Log: $logPath"
    }
    Write-Host "Unity log: $logPath"
    return $logPath
}
