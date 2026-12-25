# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
# Runs the Unity editor in batch mode on this repository and waits for it, which PowerShell does not do for a GUI program.
#   Tools/ci/unity.ps1 <log name> <Unity arguments...>
# The log goes to Logs/ci/<log name>.log. The editor is $env:UNITY_EXE or the Hub's 2022.3.22f1.
$ErrorActionPreference = 'Stop'
if ($args.Count -lt 1) { throw 'usage: unity.ps1 <log name> <Unity arguments...>' }
$name = $args[0]
$rest = @($args | Select-Object -Skip 1)

$unity = $env:UNITY_EXE
if (-not $unity) { $unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$logs = Join-Path $root 'Logs\ci'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$log = Join-Path $logs "$name.log"

$arguments = @('-batchmode', '-projectPath', "`"$root`"", '-logFile', "`"$log`"") + $rest
$process = Start-Process -FilePath $unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) {
    if (Test-Path $log) { Get-Content $log -Tail 60 }
    Write-Host "::error::Unity ($name) exited with code $($process.ExitCode)"
    exit $process.ExitCode
}
