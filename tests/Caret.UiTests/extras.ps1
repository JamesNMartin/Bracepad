# Runs the slower checks: large files, notification icon, file types, settings import, map and print previews.
param([string]$Work = (Join-Path ([IO.Path]::GetTempPath()) "caret-uitest"))
$root = Resolve-Path "$PSScriptRoot\..\.."; dotnet build "$root\src\Caret" -v q -nologo -clp:ErrorsOnly; if ($LASTEXITCODE) { exit 1 }
dotnet build $PSScriptRoot -v q -nologo -clp:ErrorsOnly; if ($LASTEXITCODE) { exit 1 }
$cfg = "$Work\cfg"; if (Test-Path $cfg) { Remove-Item $cfg -Recurse -Force }; New-Item -ItemType Directory -Force "$cfg\plugins\Caret.UiTests" | Out-Null
Copy-Item "$PSScriptRoot\bin\Debug\net11.0-windows10.0.26100.0\win-x64\Caret.UiTests.*" "$cfg\plugins\Caret.UiTests"
$out = "$Work\result.txt"; $prog = "$Work\progress.txt"; Remove-Item $out, $prog -ErrorAction Ignore; $env:CARET_UITEST = $out
$env:CARET_UITEST = ''; $env:CARET_UISTAGE = 'extras'; $env:CARET_UIOUT = "$Work\extras.txt"; Remove-Item $env:CARET_UIOUT -ErrorAction Ignore
$p = Start-Process "$root\src\Caret\bin\Debug\net11.0-windows10.0.26100.0\win-x64\Bracepad.exe" -ArgumentList "-settingsDir=`"$cfg`" -nosession -multiInst" -PassThru
if (-not $p.WaitForExit(420000)) { Stop-Process -Id $p.Id; "Timed out; last step: $(Get-Content "$Work\progress.txt" -Tail 1)" }; if (Test-Path $env:CARET_UIOUT) { Get-Content $env:CARET_UIOUT }; exit $p.ExitCode
