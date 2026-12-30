# Tries what people download on this PC: installs the setup program silently, starts the installed Bracepad, removes it
# again, then starts the portable copy. Needs a desktop and an account without Bracepad, because installing registers it.
# It opens windows and takes pictures of the screen, so it is meant for a throwaway machine. See .github/workflows/build.yml.
param(
    [Parameter(Mandatory)][string]$Packages,
    [ValidateSet('x64', 'arm64')][string]$Architecture = 'arm64',
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'bracepad-packages'),
    [string]$Results = (Join-Path $Work 'results')
)
$ErrorActionPreference = 'Stop'
$machine = @{ x64 = 0x8664; arm64 = 0xAA64 }[$Architecture]
$native = 'WinUIEditor.dll', 'Lexilla.dll'   # Scintilla inside its WinUI control, and the lexers
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Bracepad'
$menuKey = 'HKCU:\Software\Classes\*\shell\Bracepad'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Bracepad.lnk'
$roaming = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Bracepad'
$running = [Collections.Generic.List[Diagnostics.Process]]::new()

function Say([string]$Text) { $Text; Add-Content -LiteralPath "$Results/summary.txt" $Text }
function Check([string]$What, [bool]$Ok) { if (-not $Ok) { throw "Failed: $What" }; Say "ok  $What" }
function Launch([string]$File, [string[]]$Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new($File)
    foreach ($a in $Arguments) { $start.ArgumentList.Add($a) }
    $process = [Diagnostics.Process]::Start($start); $running.Add($process); $process
}
function Complete([Diagnostics.Process]$Process, [string]$What, [int]$Seconds) {
    if (-not $Process.WaitForExit($Seconds * 1000)) { throw "Failed: $What did not end within $Seconds seconds" }
    Check "$What ended with exit code $($Process.ExitCode), expected 0" ($Process.ExitCode -eq 0)
}
function WaitUntil([scriptblock]$Condition, [int]$Seconds) {
    for ($clock = [Diagnostics.Stopwatch]::StartNew(); $clock.Elapsed.TotalSeconds -lt $Seconds; Start-Sleep -Milliseconds 250) { if (& $Condition) { return $true } }
    [bool](& $Condition)
}
function FilesIn([string]$Folder) { @(Get-ChildItem -LiteralPath $Folder -Recurse -File -Force | ForEach-Object { [IO.Path]::GetRelativePath($Folder, $_.FullName) } | Sort-Object) }
function MachineOf([string]$File) {
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($File))
    try { $reader.BaseStream.Position = 0x3C; $reader.BaseStream.Position = $reader.ReadInt32() + 4; [int]$reader.ReadUInt16() } finally { $reader.Dispose() }
}
function Photograph([string]$Name) {
    # A picture helps a person; the checks don't depend on it.
    try {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $picture = [Drawing.Bitmap]::new($area.Width, $area.Height)
        $canvas = [Drawing.Graphics]::FromImage($picture); $canvas.CopyFromScreen($area.Location, [Drawing.Point]::Empty, $area.Size)
        $picture.Save("$Results/$Name.png"); $canvas.Dispose(); $picture.Dispose()
    } catch { "No picture of the screen: $($_.Exception.Message)" }
}
# Opens a C++ file, so that the editor control and a lexer both have to work, then closes the window as a user would.
function TryApp([string]$Name, [string]$Folder, [string[]]$Arguments, [string]$Settings) {
    foreach ($file in @('Bracepad.exe') + $native) { Check "$Name`: $file is built for $Architecture" ((MachineOf "$Folder/$file") -eq $machine) }
    $app = Launch "$Folder/Bracepad.exe" ($Arguments + $sample)
    try {
        $opened = WaitUntil { $app.Refresh(); $app.HasExited -or ($app.MainWindowHandle -ne 0 -and $app.MainWindowTitle -like '*sample.cpp*') } 120
        if ($app.HasExited) { throw "Failed: ${Name}: Bracepad ended with exit code $($app.ExitCode) before its window opened" }
        Check "$Name`: the window opened with the file, title '$($app.MainWindowTitle)'" $opened
        foreach ($file in $native) {
            $found = WaitUntil { $app.Refresh(); $app.Modules.FileName -contains (Join-Path $Folder $file) } 30
            Check "$Name`: $file is loaded from the program's folder" $found
        }
        Start-Sleep -Seconds 5   # a late crash, and time to draw for the picture
        $app.Refresh(); Check "$Name`: still running and responding" (-not $app.HasExited -and $app.Responding)
        Photograph $Name
        Check "$Name`: the window accepts closing" $app.CloseMainWindow()
        Complete $app "$Name`: Bracepad" 60
    } finally {
        if (Test-Path "$Settings/bracepad.log") { Copy-Item "$Settings/bracepad.log" "$Results/$Name-bracepad.log"; Get-Content "$Settings/bracepad.log" }
    }
    Check "$Name`: settings were written to $Settings" (Test-Path "$Settings/config.json")
    Check "$Name`: no errors were logged" (-not (Test-Path "$Settings/bracepad.log"))
}

if ((Test-Path $uninstallKey) -or (Test-Path -LiteralPath $menuKey) -or (Test-Path $shortcut) -or (Test-Path $roaming)) { throw 'Bracepad is or was in use on this account. This test would change it, so it stops here.' }
if ((Test-Path $Work) -and (Get-ChildItem $Work -Force)) { throw "$Work has files in it. Choose an empty or a new folder." }
New-Item -ItemType Directory -Force $Work, $Results | Out-Null
$Work = (Resolve-Path $Work).ProviderPath; $Results = (Resolve-Path $Results).ProviderPath
$setup = @(Get-ChildItem $Packages -Filter "Bracepad-*-$Architecture-Setup.exe"); $zip = @(Get-ChildItem $Packages -Filter "Bracepad-*-$Architecture-Portable.zip")
if ($setup.Count -ne 1 -or $zip.Count -ne 1) { throw "$Packages needs one setup program and one portable archive for $Architecture." }
$sample = "$Work\sample.cpp"; Set-Content -LiteralPath $sample "// Opened by tests/Packages/run.ps1`n#include <string>`nint main() { return std::string(`"Bracepad`").size() == 8 ? 0 : 1; }"

try {
    Say "$([Runtime.InteropServices.RuntimeInformation]::OSDescription), $([Runtime.InteropServices.RuntimeInformation]::OSArchitecture); PowerShell is $([Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture)"
    Check "Windows runs on $Architecture" ("$([Runtime.InteropServices.RuntimeInformation]::OSArchitecture)" -eq $Architecture)
    [IO.Compression.ZipFile]::ExtractToDirectory($zip[0].FullName, "$Work\portable"); $portable = "$Work\portable\Bracepad"

    # ---- setup ----
    Check "$($setup[0].Name) is built for $Architecture" ((MachineOf $setup[0].FullName) -eq $machine)
    $installed = "$Work\Installed Bracepad"
    Complete (Launch $setup[0].FullName @('--silent', '--folder', $installed)) 'setup' 300
    $files = FilesIn $installed
    $expected = @(FilesIn $portable | Where-Object { $_ -ne 'doLocalConf.xml' }) + 'installed-files.txt' | Sort-Object
    Check "setup installed the $($expected.Count) files it should" (-not (Compare-Object $files $expected))
    Check 'setup registered Bracepad, its shortcut and its Explorer entry' ((Get-ItemPropertyValue $uninstallKey InstallLocation) -eq $installed -and (Test-Path $shortcut) -and (Test-Path -LiteralPath $menuKey))
    Check 'setup removed the files it unpacked' (-not (Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'Bracepad-Setup-*'))

    TryApp 'installed' $installed @('-nosession', "-settingsDir=$Work\throwaway settings") "$Work\throwaway settings"

    # Files of the user, in the program's folder, in one of its subfolders and next to it, have to survive.
    $mine = 'mine.txt', 'Data\mine.txt' | Sort-Object
    foreach ($file in $mine) { Set-Content -LiteralPath "$installed\$file" 'mine' }
    # The command that Windows has for a silent removal, exactly as registered.
    $command = Get-ItemPropertyValue $uninstallKey QuietUninstallString
    if ($command -notmatch '^"([^"]+)" (.+)$') { throw "Failed: unexpected QuietUninstallString $command" }
    Complete (Launch $Matches[1] $Matches[2].Split(' ')) 'uninstall' 60
    # A helper deletes the files after Bracepad.exe has ended. Listing a folder that it deletes at that moment fails, so look again then.
    $clean = WaitUntil { try { -not (Compare-Object (FilesIn $installed) $mine) } catch { $false } } 60
    if (-not $clean) { Compare-Object (FilesIn $installed) $mine | Out-String }
    Check "uninstall removed Bracepad's files and left the user's" $clean
    $emptied = WaitUntil { try { @(Get-ChildItem -LiteralPath $installed -Recurse -Directory).Count -eq 1 } catch { $false } } 15
    if (-not $emptied) { "Left over: $(@(Get-ChildItem -LiteralPath $installed -Recurse -Directory -ErrorAction Ignore | ForEach-Object Name) -join ', ')" }
    Check "uninstall removed the program's empty folders" $emptied
    Check 'uninstall kept the files next to the program and the settings' ((Test-Path $sample) -and (Test-Path "$Work\throwaway settings\config.json"))
    Check 'uninstall removed the registration, the shortcut and the Explorer entry' (-not ((Test-Path $uninstallKey) -or (Test-Path $shortcut) -or (Test-Path -LiteralPath $menuKey)))

    # ---- portable ----
    TryApp 'portable' $portable @() "$portable\Settings"
    Check 'nothing was written to the usual settings folder' (-not (Test-Path $roaming))
    Say "All checks passed on $Architecture."
} catch {
    Say "$($_.Exception.Message)"; Photograph 'failure'
    # Crashes of native code leave their only trace here.
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Application Error', '.NET Runtime', 'Windows Error Reporting'; StartTime = (Get-Date).AddMinutes(-15) } -ErrorAction Ignore |
        Where-Object Message -Match 'Bracepad' | ForEach-Object Message | Tee-Object "$Results/events.txt"
    throw
} finally {
    foreach ($process in $running) { if (-not $process.HasExited) { $process.Kill($true) } }
}
