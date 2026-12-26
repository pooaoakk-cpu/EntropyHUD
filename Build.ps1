$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$assets = Join-Path $root 'assets'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x compiler not found.' }
$exe = Join-Path $root 'Entropy HUD.exe'
$icon = Join-Path $assets 'EntropyHUD.ico'
$resources = @(Get-ChildItem -LiteralPath $assets -File -Filter '*.png' | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
& $compiler /nologo /target:winexe "/out:$exe" "/win32icon:$icon" @resources /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll (Join-Path $root 'EntropyHUD.cs')
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
$test = Start-Process -FilePath $exe -ArgumentList '--test' -PassThru -Wait -WindowStyle Hidden
if ($test.ExitCode -ne 0) { throw "Synthetic parser test failed: $($test.ExitCode)" }
Write-Host "Build and tests passed: $exe"