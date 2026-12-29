# Builds what people download, into artifacts/: a setup program and a portable archive. Both bring .NET and the Windows App SDK along.
# Without a version it takes the one in Directory.Build.props.
param([ValidateSet('x64', 'arm64')][string[]]$Architecture = @('x64'), [string]$Version)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'artifacts'
if (-not $Version) { $Version = (Select-Xml "$root/Directory.Build.props" -XPath '//Version').Node.InnerText }
New-Item -ItemType Directory -Force $out | Out-Null

function Publish([string]$Project, [string]$Folder, [string[]]$More) {
    dotnet publish "$root/src/$Project" -c Release -r $rid -o $Folder -v q -nologo --self-contained -p:DebugType=none "-p:Version=$Version" @More
    if ($LASTEXITCODE) { throw "Publishing $Project failed." }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
# Publishing the setup program embeds the whole app, so its build folders grow to nearly 1 GB. Packaging is the only
# thing that builds it, so they are removed at the end, even when a step fails.
$setupLeftovers = "$root/src/Caret.Setup/bin/Release", "$root/src/Caret.Setup/obj/Release"
try {
    foreach ($a in $Architecture) {
        $rid = "win-$a"
        $work = Join-Path $out "build-$a"
        if (Test-Path $work) { Remove-Item -Recurse -Force $work }
        $program = Join-Path $work 'Bracepad'
        # The usual output folder is shared by both architectures, so packaging uses one of its own.
        Publish 'Bracepad' $program @("-p:Platform=$(if ($a -eq 'arm64') { 'ARM64' } else { 'x64' })", "-p:OutputPath=$work/bin/")
        foreach ($file in 'Bracepad.exe', 'Lexilla.dll', 'WinUIEditor.dll', 'Bracepad.pri', 'Assets/caret.png', 'Data/langs.model.xml') {
            if (-not (Test-Path "$program/$file")) { throw "$file is missing from the published program." }
        }
        Get-ChildItem $program -Recurse -Filter *.pdb | Remove-Item   # nearly 100 MB that only a debugger reads
        Copy-Item "$root/LICENSE" "$program/LICENSE.txt"
        Copy-Item "$root/NOTICE.md" $program
        Copy-Item "$root/licenses" $program -Recurse

        $payload = Join-Path $work 'program.zip'
        [IO.Compression.ZipFile]::CreateFromDirectory($program, $payload, 'Optimal', $false)
        Publish 'Caret.Setup' "$work/setup" @("-p:Payload=$payload", "-p:OutputPath=$work/setup-bin/")
        Copy-Item "$work/setup/Bracepad-Setup.exe" "$out/Bracepad-$Version-$a-Setup.exe" -Force

        # With this file beside it, Bracepad keeps its settings in its own folder, as Notepad++ does.
        New-Item -ItemType File "$program/doLocalConf.xml" | Out-Null
        $zip = "$out/Bracepad-$Version-$a-Portable.zip"
        if (Test-Path $zip) { Remove-Item $zip }
        [IO.Compression.ZipFile]::CreateFromDirectory($program, $zip, 'Optimal', $true)
        Remove-Item -Recurse -Force $work
    }
} finally {
    foreach ($folder in $setupLeftovers) { if (Test-Path $folder) { Remove-Item -Recurse -Force $folder } }
}
Get-ChildItem $out -File -Filter "Bracepad-$Version-*" | ForEach-Object { '{0}  {1:N1} MB  SHA-256 {2}' -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_).Hash }
