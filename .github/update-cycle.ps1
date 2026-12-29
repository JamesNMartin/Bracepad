$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -Namespace U -Name W -MemberDefinition '[DllImport("user32")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);'
$auto = [Windows.Automation.AutomationElement]; $tree = [Windows.Automation.TreeScope]
$root = (Get-Location).Path; $shots = "$root/shots"; $web = "$env:RUNNER_TEMP/web"; New-Item -ItemType Directory -Force $shots, $web | Out-Null
$home_ = "$env:LOCALAPPDATA\Programs\Caret"; $exe = "$home_\Caret.exe"; $cfg = "$env:APPDATA\Caret"

function Shot($n) { $b = [Windows.Forms.SystemInformation]::VirtualScreen; $i = [Drawing.Bitmap]::new($b.Width, $b.Height); $g = [Drawing.Graphics]::FromImage($i); try { $g.CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size) } catch { "no shot: $_" }; $i.Save("$shots/$n.png"); $g.Dispose(); $i.Dispose() }
function Dump { Get-CimInstance Win32_Process | Where-Object Name -match 'Caret|WerFault|consent|smartscreen' | ForEach-Object { "    process $($_.ProcessId) parent $($_.ParentProcessId) since $($_.CreationDate): $($_.CommandLine)" } | Out-Host
  $auto::RootElement.FindAll($tree::Children, [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { "    window $($_.Current.ProcessId) '$($_.Current.Name)' $($_.Current.ClassName): $((@($_.FindAll($tree::Descendants, [Windows.Automation.Condition]::TrueCondition)) | Select-Object -First 40 | ForEach-Object { $_.Current.ControlType.ProgrammaticName -replace '.*\.'; $_.Current.Name }) -join ' ')".Replace("`n", ' ') } | Out-Host
  Get-ChildItem ([IO.Path]::GetTempPath()) -Filter 'Caret-*' | ForEach-Object { "    temp $($_.Name) $($_.CreationTime)" } | Out-Host; "    now $(Get-Date)" | Out-Host }
function Wait($what, $seconds, [scriptblock]$test) { for ($t = [Diagnostics.Stopwatch]::StartNew(); $t.Elapsed.TotalSeconds -lt $seconds;) { $r = try { & $test } catch { $null }; if ($r) { return $r }; Start-Sleep -Milliseconds 300 }; Shot 'failed'; Dump; Get-Content "$cfg\caret.log" -ErrorAction Ignore | Out-Host; throw "Timed out: $what" }
function Windows_($name) { Get-Process $name -ErrorAction Ignore | ForEach-Object { $auto::RootElement.FindAll($tree::Children, [Windows.Automation.PropertyCondition]::new($auto::ProcessIdProperty, $_.Id)) } }
function Button_($proc, $name) { foreach ($w in Windows_ $proc) { $c = [Windows.Automation.AndCondition]::new([Windows.Automation.PropertyCondition]::new($auto::NameProperty, $name), [Windows.Automation.PropertyCondition]::new($auto::ControlTypeProperty, [Windows.Automation.ControlType]::Button)); $b = $w.FindFirst($tree::Descendants, $c); if ($b) { return $b } } }
function Text_($proc) { (Windows_ $proc | ForEach-Object { $_.FindAll($tree::Descendants, [Windows.Automation.PropertyCondition]::new($auto::ControlTypeProperty, [Windows.Automation.ControlType]::Text)) } | ForEach-Object { $_.Current.Name }) -join "`n" }
function Press($proc, $name, $seconds = 60) { $b = Wait "button '$name' of $proc" $seconds { $x = Button_ $proc $name; if ($x -and $x.Current.IsEnabled) { $x } }; $b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function See($proc, $text, $seconds = 60) { Wait "text '$text' in $proc" $seconds { (Text_ $proc) -like "*$text*" } | Out-Null; "    saw: $text" }
function Version_ { (Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*' }
function Registered { (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Caret).DisplayVersion }
function Expect($what, $is, $want) { if ($is -ne $want) { Shot 'failed'; throw "${what}: $is, not $want" }; "    ${what}: $is" }
function Settings($remember, $check = $true) { New-Item -ItemType Directory -Force $cfg | Out-Null; @{ UpdateFeed = 'https://localhost:8443/feed.json'; AutoUpdateCheck = $check; RememberSession = $remember; SnapshotBackup = $true } | ConvertTo-Json | Set-Content "$cfg\config.json" }
function StopCaret { Get-Process Caret -ErrorAction Ignore | Stop-Process -Force; Start-Sleep 1 }
function Leftovers { @(Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'Caret-Update-*').Count }

# An https feed on this machine, with a certificate that only this machine trusts.
$cert = New-SelfSignedCertificate -DnsName localhost -CertStoreLocation Cert:\LocalMachine\My -KeyExportPolicy Exportable
$pem = "$env:RUNNER_TEMP/cert"; New-Item -ItemType Directory -Force $pem | Out-Null
$key = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($cert)
Set-Content "$pem/s.pem" ($cert.ExportCertificatePem() + "`n" + $key.ExportPkcs8PrivateKeyPem())
Export-Certificate -Cert $cert -FilePath "$pem/s.cer" | Out-Null; Import-Certificate "$pem/s.cer" -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
$name = 'Caret-0.9.2-x64-Setup.exe'; Copy-Item "artifacts/$name" $web; $good = "$((Get-FileHash "$web/$name").Hash.ToLowerInvariant())  $name`n"
@{ tag_name = 'v0.9.2'; html_url = 'https://localhost:8443/page.html'; assets = @($name, 'SHA256SUMS.txt' | ForEach-Object { @{ name = $_; browser_download_url = "https://localhost:8443/$_" } }) } | ConvertTo-Json -Depth 5 | Set-Content "$web/feed.json"; Set-Content "$web/page.html" 'page'
Set-Content "$pem/serve.py" "import http.server,ssl,functools,sys`nh=http.server.ThreadingHTTPServer(('localhost',8443),functools.partial(http.server.SimpleHTTPRequestHandler,directory=sys.argv[1]))`nc=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);c.load_cert_chain(sys.argv[2]);h.socket=c.wrap_socket(h.socket,server_side=True);h.serve_forever()"
$server = Start-Process python -ArgumentList '-I', "$pem/serve.py", $web, "$pem/s.pem" -PassThru -NoNewWindow -RedirectStandardError "$shots/server.log"
Wait 'feed' 30 { Invoke-RestMethod https://localhost:8443/feed.json } | Out-Null

'0. Install 0.9.1'; $p = Start-Process artifacts/Caret-0.9.1-x64-Setup.exe '--silent' -PassThru -Wait; Expect 'exit code' $p.ExitCode 0; Expect 'installed' (Version_) '0.9.1'

'1. A wrong checksum is never run'; Set-Content "$web/SHA256SUMS.txt" ($good -replace '^.', { if ($_.Value -eq '0') { '1' } else { '0' } }) -NoNewline
Settings $true; Start-Process $exe; Press Caret 'Install'; See Caret 'checksum'; Shot 1; Press Caret 'Cancel'; Expect 'version' (Version_) '0.9.1'; Expect 'setup processes' @(Get-Process Caret-0.9.2* -ErrorAction Ignore).Count 0; Expect 'downloads left' (Leftovers) 0; StopCaret
Set-Content "$web/SHA256SUMS.txt" $good -NoNewline

'2. Cancel at the question about unsaved work'; Settings $false; Start-Process $exe '-qt=unsaved'; Start-Sleep 5; Shot 2a; Press Caret 'Install'; See Caret 'Save "'; Shot 2b; Press Caret 'Cancel'; Start-Sleep 3
Expect 'Caret still runs' @(Get-Process Caret).Count 1; Expect 'version' (Version_) '0.9.1'; Expect 'downloads left' (Leftovers) 0; StopCaret

'3. The installation fails after Caret closed'; Settings $true; $before = (Start-Process $exe -PassThru).Id; $lock = [IO.File]::Open("$home_\NOTICE.md", 'Open', 'Read', 'None')
Press Caret 'Install'; $box = 'Caret-0.9.2-x64-Setup'; $all = [Windows.Automation.Condition]::TrueCondition
Wait 'the message of setup' 120 { (Windows_ $box | ForEach-Object { $_.FindAll($tree::Descendants, $all) } | ForEach-Object { $_.Current.Name }) -like '*could not be updated*' }; Shot 3; $lock.Dispose()
$no = Windows_ $box | ForEach-Object { $_.FindAll($tree::Descendants, $all) } | Where-Object { $_.Current.Name -in 'No', '&No' }; [U.W]::SendMessage([IntPtr]$no.Current.NativeWindowHandle, 0xF5, 0, 0) | Out-Null   # classic buttons are only panes here
$now = Wait 'Caret reopened' 30 { Get-Process Caret -ErrorAction Ignore | Where-Object { $_.Path -eq $exe -and $_.Id -ne $before } }; Expect 'reopened from' $now.Path $exe; StopCaret
$p = Start-Process artifacts/Caret-0.9.1-x64-Setup.exe '--silent' -PassThru -Wait; Expect 'back to' (Version_) '0.9.1'

'4. The whole cycle, with unsaved work kept by the session'; Settings $true; $before = (Start-Process $exe '-qt=unsaved' -PassThru).Id; Start-Sleep 5; Press Caret 'Install'; Start-Sleep 1; Shot 4a
$now = Wait 'Caret reopened' 180 { Get-Process Caret -ErrorAction Ignore | Where-Object { $_.Path -eq $exe -and $_.Id -ne $before } }; Expect 'file version' (Version_) '0.9.2'; Expect 'registered' (Registered) '0.9.2'
Start-Sleep 8; Shot 4b; Expect 'backups kept' (@(Get-ChildItem "$cfg\backup" -File | Where-Object { (Get-Content $_ -Raw) -match 'unsaved' }).Count -ge 1) $true; Wait 'old downloads deleted' 40 { (Leftovers) -eq 0 } | Out-Null; '    downloads left: 0'; StopCaret

'5. A portable copy only gets the page'; Expand-Archive artifacts/Caret-0.9.1-x64-Portable.zip "$env:RUNNER_TEMP/portable"; $portable = (Get-ChildItem "$env:RUNNER_TEMP/portable" -Recurse -Filter Caret.exe)[0].FullName
New-Item -ItemType Directory -Force "$(Split-Path $portable)\Settings" | Out-Null; Copy-Item "$cfg\config.json" "$(Split-Path $portable)\Settings"; Settings $true; Copy-Item "$cfg\config.json" "$(Split-Path $portable)\Settings" -Force
Start-Process $portable; See Caret 'Open the download page?'; Shot 5; Expect 'Install button' ($null -eq (Button_ Caret 'Install')) $true; StopCaret
Stop-Process $server.Id; 'All steps passed.'
