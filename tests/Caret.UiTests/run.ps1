# Builds Bracepad and the UI tests, runs them in a real window with a throwaway settings folder, prints the result.
param([string]$Work = (Join-Path ([IO.Path]::GetTempPath()) "caret-uitest"), [int]$Minutes = 25)
$root = Resolve-Path "$PSScriptRoot\..\.."; dotnet build "$root\src\Caret" -v q -nologo -clp:ErrorsOnly; if ($LASTEXITCODE) { exit 1 }
dotnet build $PSScriptRoot -v q -nologo -clp:ErrorsOnly; if ($LASTEXITCODE) { exit 1 }
$cfg = "$Work\cfg"; if (Test-Path $cfg) { Remove-Item $cfg -Recurse -Force }; New-Item -ItemType Directory -Force "$cfg\plugins\Caret.UiTests" | Out-Null
Copy-Item "$PSScriptRoot\bin\Debug\net11.0-windows10.0.26100.0\win-x64\Caret.UiTests.*" "$cfg\plugins\Caret.UiTests"
$out = "$Work\result.txt"; $prog = "$Work\progress.txt"; $sofar = "$Work\sofar.txt"; Remove-Item $out, $prog, $sofar -ErrorAction Ignore; $env:CARET_UITEST = $out
$p = Start-Process "$root\src\Caret\bin\Debug\net11.0-windows10.0.26100.0\win-x64\Bracepad.exe" -ArgumentList "-settingsDir=`"$cfg`" -nosession -multiInst" -PassThru
if (-not $p.WaitForExit($Minutes * 60000)) { Stop-Process -Id $p.Id; "Timed out" }; if (Test-Path $out) { Get-Content $out } else { "No result; exit $($p.ExitCode); last step: $(if (Test-Path $prog) { Get-Content $prog -Tail 1 } else { 'none started' })"; if (Test-Path $sofar) { Get-Content $sofar }; if (Test-Path "$cfg\bracepad.log") { Get-Content "$cfg\bracepad.log" -Tail 40 } }
# Second part: leave unsaved work, start again, and open a file from another process.
$bad = $p.ExitCode; $env:CARET_UITEST = ''; $env:CARET_UIOUT = "$Work\restart.txt"; $exe = $p.Path ?? "$root\src\Caret\bin\Debug\net11.0-windows10.0.26100.0\win-x64\Bracepad.exe"; Remove-Item "$Work\restart.txt", "$Work\ready" -ErrorAction Ignore; Set-Content "$Work\second.txt" "1`n2`n3"
foreach ($stage in 'write', 'read') {
    $env:CARET_UISTAGE = $stage; $q = Start-Process $exe -ArgumentList "-settingsDir=`"$cfg`"" -PassThru
    if ($stage -eq 'read') { for ($i = 0; $i -lt 60 -and -not (Test-Path "$Work\ready"); $i++) { Start-Sleep -Milliseconds 250 }; $env:CARET_UISTAGE = ''; $o = Start-Process $exe -ArgumentList "-settingsDir=`"$cfg`" -n3 `"$Work\second.txt`"" -PassThru; if (-not $o.WaitForExit(20000)) { 'The second process stayed open'; Stop-Process -Id $o.Id } }
    if (-not $q.WaitForExit(40000)) { "Timed out ($stage)"; Stop-Process -Id $q.Id; $bad = 1 }
}
Get-Content "$Work\restart.txt"; if ($q.ExitCode) { $bad = 1 }; exit $bad
