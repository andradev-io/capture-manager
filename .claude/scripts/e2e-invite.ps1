# E2E for Invite (share by link) through UI Automation, against the DEBUG fake service. No network, no other program needed.
# Build Debug first, close other app instances, run: powershell -File .claude\scripts\e2e-invite.ps1
# Starts its own app instance with CAPTURE_MANAGER_FAKE_INVITE=1 and a private CAPTURE_MANAGER_DATA_DIR; stops only that instance.
# Checks: Invite -> link + time left, join prompt (does not take focus) -> Allow -> Watching, Deny, Remove, connect failure
# message, Reconnecting, Stop sharing -> state gone, expiry message, app exit calls StopAsync once. See .claude/docs/e2e-testing.md.
. "$PSScriptRoot\e2e-lib.ps1"
$dataDir = Join-Path $env:TEMP ("ccm-e2e-invite-" + [guid]::NewGuid().ToString('N'))
$ok = $true
function Check([string]$what, [bool]$cond) { if (-not $cond) { $script:ok = $false }; "{0,-6} {1}" -f $(if ($cond) { 'PASS' } else { 'FAIL' }), $what }
function Wait-For([scriptblock]$cond, [int]$seconds = 15) {
  $end = (Get-Date).AddSeconds($seconds)
  while ((Get-Date) -lt $end) { $r = & $cond; if ($r) { return $r }; Start-Sleep -Milliseconds 250 }
  $null
}
function All-ById($parent, [string]$id) { $parent.FindAll($script:Tree::Descendants, (Prop $script:UIA::AutomationIdProperty $id)) }
function Texts($els) { @($els | % { $_.Current.Name }) }
function Click-Center($el) { Start-Sleep -Milliseconds 700; $r = $el.Current.BoundingRectangle; $x = [int]($r.X + $r.Width / 2); $y = [int]($r.Y + $r.Height / 2); [void][Native]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 300; [Native]::Click($x, $y) }
function Prompt($pid2) { Find-Top 'Join request' $pid2 }
function Prompt-Names($pid2) { $p = Prompt $pid2; if ($p) { @(Texts (All-ById $p 'PromptName')) } else { @() } }
function Row-Index($invite, [string]$name) { $names = @(Texts (All-ById $invite 'ViewerName')); [array]::IndexOf($names, $name) }
function Row-Status($invite, [string]$name) { $i = Row-Index $invite $name; if ($i -lt 0) { return $null }; @(Texts (All-ById $invite 'ViewerStatus'))[$i] }
$main = $null; $app = $null; $dir0 = $null
Add-Type -AssemblyName System.Windows.Forms
function Work-Area($el) { [System.Windows.Forms.Screen]::FromHandle([IntPtr]$el.Current.NativeWindowHandle).WorkingArea }
function Inside-Work-Area($el) { $r = $el.Current.BoundingRectangle; $w = Work-Area $el; ($r.Left -ge $w.Left - 1) -and ($r.Top -ge $w.Top - 1) -and ($r.Right -le $w.Right + 1) -and ($r.Bottom -le $w.Bottom + 1) }
try {
  $env:CAPTURE_MANAGER_FAKE_INVITE = '1'
  # --- 0. Failed start: the start error is shown, and no "ended" notice (no share was ever live) ---
  $env:CAPTURE_MANAGER_FAKE_INVITE_ERROR = 'ServiceUnreachable'
  $dir0 = Join-Path $env:TEMP ("ccm-e2e-invite0-" + [guid]::NewGuid().ToString('N'))
  $app0 = Start-TestApp $dir0
  try {
    Invoke-El (ById $app0.Main 'InviteButton')
    $inv0 = Wait-For { Owned-Windows $app0.Main | ? { $_.Current.Name -eq 'Invite' } | Select-Object -First 1 } 10
    $err0 = Wait-For { $e = ById $inv0 'InviteError'; if ($e -and -not $e.Current.IsOffscreen -and $e.Current.Name -like 'Could not reach*') { $e.Current.Name } } 8
    Check "start error shown ('$err0')" ([bool]$err0)
    Start-Sleep 1.5
    $n0 = ById $inv0 'InviteNotice'; $b0 = ById $app0.Main 'InviteStatusNotice'
    Check 'no "lost the connection / ended" notice after a failed start' (($null -eq $n0 -or $n0.Current.IsOffscreen) -and ($null -eq $b0 -or $b0.Current.IsOffscreen))
  } finally {
    Stop-Process -Id $app0.Process.Id -Force -ErrorAction SilentlyContinue
    Remove-Item Env:\CAPTURE_MANAGER_FAKE_INVITE_ERROR -ErrorAction SilentlyContinue
    Start-Sleep 1
  }
  # Closing the window must really exit the app (checked at the end): seed 'keep running in the tray' off.
  New-Item -ItemType Directory -Path $dataDir | Out-Null
  '{"exitOnClose": true}' | Set-Content (Join-Path $dataDir 'settings.json')
  $app = Start-TestApp $dataDir
  $main = $app.Main; $pid2 = $app.Process.Id
  $mainHwnd = [IntPtr]$main.Current.NativeWindowHandle
  $logFile = Join-Path $dataDir 'logs\capture-manager.log'

  # --- 1. Invite -> link ---
  $inviteBtn = ById $main 'InviteButton'
  Check 'Invite button is visible' ($null -ne $inviteBtn -and -not $inviteBtn.Current.IsOffscreen)
  Check 'no Stop sharing before a share' ($null -eq (ById $main 'StopSharingButton') -or (ById $main 'StopSharingButton').Current.IsOffscreen)
  # Main window near the bottom of its screen: the Invite window must still fit the work area (Stop sharing reachable).
  $wa = Work-Area $main
  $main.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Move($main.Current.BoundingRectangle.X, $wa.Bottom - 200)
  Start-Sleep -Milliseconds 600
  Invoke-El $inviteBtn
  $invite = Wait-For { Owned-Windows $main | ? { $_.Current.Name -eq 'Invite' } | Select-Object -First 1 } 10
  Check 'Invite window opens' ($null -ne $invite)
  Start-Sleep -Milliseconds 2000
  Check "Invite window inside the work area (window $($invite.Current.BoundingRectangle), work area $(Work-Area $invite))" (Inside-Work-Area $invite)
  $link = Wait-For { $e = ById $invite 'InviteLink'; if ($e) { $v = $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value; if ($v) { $v } } } 10
  Check 'link shown (https://.../s/<code>#k=<secret>)' ($link -match '^https://[^/]+/s/[A-Za-z0-9_-]{22}#k=[A-Za-z0-9_-]{43}$')
  Check 'Copy button present' ($null -ne (ById $invite 'InviteCopyButton'))
  Check 'time left is mm:ss' ((ById $invite 'InviteTimeLeft').Current.Name -match '^\d\d:\d\d$')
  $t1 = (ById $invite 'InviteTimeLeft').Current.Name
  Check 'IP address note present' ($null -ne (Wait-For { $invite.FindAll($script:Tree::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | ? { $_.Current.Name -like '*public IP address*' } | Select-Object -First 1 } 2))
  Check 'status bar says Shared by link: 0 watching' ((ById $main 'InviteButton').Current.Name -eq 'Shared by link: 0 watching')
  Check 'Stop sharing visible in status bar' ($null -ne (ById $main 'StopSharingButton') -and -not (ById $main 'StopSharingButton').Current.IsOffscreen)

  # --- 2. Join prompt does not take focus ---
  # The main window plays the presented window: focus it BEFORE the first request arrives (the fake sends it 5 s after the link).
  for ($try = 0; $try -lt 8 -and (Prompt-Names $pid2) -notcontains 'Ana' -and (Fg) -notlike 'Captured Window*'; $try++) { Focus-Window $mainHwnd }
  $fgBefore = Fg
  if ((Prompt-Names $pid2) -contains 'Ana') { "NOTE   the first request was already shown before the test could focus the main window: the focus check below proves less" }
  $focusOk = ($fgBefore -like 'Captured Window*')   # a foreign window (for example a system dialog) holding the foreground makes foreground checks meaningless
  if (-not $focusOk) { "NOTE   could not focus the main window: a foreign window holds the foreground ('$fgBefore'); focus checks below are weaker (environment, not the app)" }
  $ana = Wait-For { (Prompt-Names $pid2) -contains 'Ana' } 12
  Check 'join prompt appears for Ana' ([bool]$ana)
  $fgAfter = Fg
  # Only "the prompt is not the foreground window" is asserted: on a shared desktop the user may switch windows meanwhile.
  if ($focusOk) { Check "join prompt did not take foreground (before='$fgBefore' after='$fgAfter')" ($fgAfter -ne 'Join request') }
  # Real mouse click on Allow: the prompt cannot be activated, so focus stays where it was.
  $prompt = Prompt $pid2
  Check "prompt shows when the request arrived ('$((ById $prompt 'PromptAsked').Current.Name)')" ((ById $prompt 'PromptAsked').Current.Name -match '^Asked at \d\d:\d\d:\d\d$')
  Click-Center (ByName $prompt 'Allow Ana')
  Start-Sleep -Milliseconds 600
  if (-not (Wait-For { (Row-Status $invite 'Ana') -eq 'Watching' } 3)) { "NOTE   the real click did not reach the prompt (foreground '$(Fg)', a foreign window may cover it); using UI Automation Invoke instead"; Invoke-El (ByName (Prompt $pid2) 'Allow Ana') }
  if ($focusOk) { Check "clicking Allow did not make the prompt foreground (now '$(Fg)')" ((Fg) -ne 'Join request') }
  Check 'Ana listed as Watching' ([bool](Wait-For { (Row-Status $invite 'Ana') -eq 'Watching' } 8))
  Check 'time left counts down' ((ById $invite 'InviteTimeLeft').Current.Name -ne $t1)
  Check 'list row shows the request time' ((@(Texts (All-ById $invite 'ViewerAsked')))[0] -match '^Asked at \d\d:\d\d:\d\d$')
  $anaRemove = ByName $invite 'Remove Ana'   # must stay valid while other rows change (rows are updated in place)

  # --- 3. Bo: markup shown as text, then Deny ---
  Focus-Window $mainHwnd
  $bo = Wait-For { (Prompt-Names $pid2) | ? { $_ -like '<b>Bo</b>*' } | Select-Object -First 1 } 12
  Check "name shown as plain text ('$bo')" ($bo -like '<b>Bo</b> dcba')
  Check "prompt did not take foreground while main window was focused (now '$(Fg)')" ((Fg) -like 'Captured Window*')
  Invoke-El (ByName (Prompt $pid2) "Deny $bo")
  Check 'denied viewer is gone' ([bool](Wait-For { (Row-Index $invite $bo) -lt 0 -and ((Prompt-Names $pid2) -notcontains $bo) } 5))

  # --- 4. Cy: Allow, Remove ---
  $cy = Wait-For { (Prompt-Names $pid2) -contains 'Cy' } 12
  Check 'join prompt appears for Cy' ([bool]$cy)
  # Keyboard focus on Cy's Allow button in the Invite window must follow the row when its buttons change.
  Focus-Window ([IntPtr]$invite.Current.NativeWindowHandle)
  $inviteFocused = $focusOk -and ((Fg) -eq 'Invite')
  if (-not $inviteFocused) { "NOTE   Invite window could not get the foreground ('$(Fg)'): keyboard focus check skipped (environment)" }
  try { (ByName $invite 'Allow Cy').SetFocus() } catch { }
  Start-Sleep -Milliseconds 300
  $focusStart = $script:UIA::FocusedElement.Current.Name
  Invoke-El (ByName (Prompt $pid2) 'Allow Cy')
  Check 'Cy reaches Watching' ([bool](Wait-For { (Row-Status $invite 'Cy') -eq 'Watching' } 8))
  Start-Sleep -Milliseconds 500
  $focusEnd = $script:UIA::FocusedElement.Current.Name
  if ($inviteFocused) { Check "keyboard focus stays on Cy's row (was '$focusStart', now '$focusEnd')" ($focusStart -eq 'Allow Cy' -and $focusEnd -eq 'Remove Cy') }
  Check 'rows keep their order (Ana before Cy)' ((Row-Index $invite 'Ana') -ge 0 -and (Row-Index $invite 'Ana') -lt (Row-Index $invite 'Cy'))
  Check 'earlier row element is still valid (updated in place)' (($anaRemove.Current.Name) -eq 'Remove Ana')
  Invoke-El (ByName $invite 'Remove Cy')
  Check 'Cy removed' ([bool](Wait-For { (Row-Index $invite 'Cy') -lt 0 } 5))

  # --- 5. Dee: cannot connect ---
  $dee = Wait-For { (Prompt-Names $pid2) -contains 'Dee' } 12
  Check 'join prompt appears for Dee' ([bool]$dee)
  Invoke-El (ByName (Prompt $pid2) 'Allow Dee')
  Check 'Dee shows Connecting' ([bool](Wait-For { (Row-Status $invite 'Dee') -eq 'Connecting' } 4))
  $msg = Wait-For { $n = ById $invite 'InviteNotice'; if ($n -and $n.Current.Name -like 'Dee could not connect directly*') { $n.Current.Name } } 8
  Check "connect failed message ('$msg')" ($msg -eq "Dee could not connect directly. Share this app's window in your meeting tool instead.")
  Check 'Dee slot freed' ((Row-Index $invite 'Dee') -lt 0)
  # --- 5b. Eve and Fay connect, then both drop; Gus is denied. Two drops close together give ONE combined notice ---
  $eve = Wait-For { (Prompt-Names $pid2) -contains 'Eve' -and (Prompt-Names $pid2) -contains 'Fay' -and (Prompt-Names $pid2) -contains 'Gus' } 15
  Check 'join prompts appear for Eve, Fay and Gus' ([bool]$eve)
  Check 'Invite window still inside the work area with a longer list, Stop sharing visible' ((Inside-Work-Area $invite) -and -not (ById $invite 'InviteStopButton').Current.IsOffscreen)
  Invoke-El (ByName (Prompt $pid2) 'Deny Gus')
  Invoke-El (ByName (Prompt $pid2) 'Allow Eve')
  Invoke-El (ByName (Prompt $pid2) 'Allow Fay')
  Check 'Eve and Fay reach Watching' ([bool](Wait-For { (Row-Status $invite 'Eve') -eq 'Watching' -and (Row-Status $invite 'Fay') -eq 'Watching' } 8))
  $lost = Wait-For { $n = ById $invite 'InviteNotice'; if ($n -and $n.Current.Name -like 'Eve and Fay lost the connection. They can ask to join again.*') { $n.Current.Name } } 12
  Check "one combined lost-connection message ('$lost')" ([bool]$lost)
  Check 'prompt closed when nobody waits' ($null -eq (Prompt $pid2) -or (Prompt $pid2).Current.IsOffscreen)
  Check 'status bar: Shared by link: 1 watching' ([bool](Wait-For { (ById $main 'InviteButton').Current.Name -like 'Shared by link: 1 watching*' } 3))

  # --- 6. Reconnecting (fake drops the service connection at 18 s for 5 s, every 20 s) ---
  Check 'Reconnecting shown in status bar' ([bool](Wait-For { (ById $main 'InviteButton').Current.Name -like '*reconnecting*' } 25))
  Check 'Reconnecting shown in Invite window' ([bool](Wait-For { $r = ById $invite 'InviteReconnecting'; $r -and -not $r.Current.IsOffscreen } 3))

  # --- 7. Stop sharing -> state gone ---
  $live = Wait-For { (ById $main 'InviteButton').Current.Name -notlike '*reconnecting*' } 10
  Invoke-El (ById $main 'StopSharingButton')
  Start-Sleep 1.5
  Check 'status bar back to Invite' ((ById $main 'InviteButton').Current.Name -eq 'Invite')
  $nStop = ById $invite 'InviteNotice'; $bStop = ById $main 'InviteStatusNotice'
  Check 'viewer notices cleared after Stop sharing (Invite window and status bar)' (($null -eq $nStop -or $nStop.Current.IsOffscreen) -and ($null -eq $bStop -or $bStop.Current.IsOffscreen))
  Check 'Stop sharing gone' ($null -eq (ById $main 'StopSharingButton') -or (ById $main 'StopSharingButton').Current.IsOffscreen)
  Check 'viewer list empty' ((All-ById $invite 'ViewerName').Count -eq 0)
  Check 'Invite window offers a new link' ($null -ne (ById $invite 'InviteRetryButton') -and -not (ById $invite 'InviteRetryButton').Current.IsOffscreen)
  $stops = @(Select-String -Path $logFile -Pattern 'Fake invite: StopAsync\(UserStopped\)').Count
  Check "StopAsync(UserStopped) called once (log count $stops)" ($stops -eq 1)

  # --- 8. Expiry message (second share lasts 15 s in the fake) ---
  Invoke-El (ById $invite 'InviteRetryButton')
  Check 'second link is shown' ([bool](Wait-For { $e = ById $invite 'InviteLink'; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } } 8))
  $expired = Wait-For { $n = ById $main 'InviteStatusNotice'; if ($n -and -not $n.Current.IsOffscreen -and $n.Current.Name -like '*expired*') { $n.Current.Name } } 25
  Check "expiry message in status bar once ('$expired')" ([bool]$expired)
  Invoke-El (ById $main 'InviteStatusNoticeDismiss')
  Check 'message dismissed' ([bool](Wait-For { $n = ById $main 'InviteStatusNotice'; -not $n -or $n.Current.IsOffscreen } 3))

  # --- 9. Settings: Invite section, clamping ---
  Invoke-El (ById $main 'SettingsButton'); Start-Sleep 2
  $settings = Owned-Windows $main | ? { $_.Current.Name -eq 'Settings' } | Select-Object -First 1
  $nav = ById $settings 'InviteNav'
  Check 'Settings has Invite section' ($null -ne $nav -and -not $nav.Current.IsOffscreen)
  $nav.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1
  Focus-Window ([IntPtr]$settings.Current.NativeWindowHandle)
  $limit = Wait-For { ById $settings 'InviteViewerLimit' } 5
  $limit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('99')
  $limit.SetFocus(); (ById $settings 'InviteLifetime').SetFocus(); Start-Sleep -Milliseconds 400
  Check 'viewer limit 99 clamps to 10' ($limit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -eq '10')
  $life = ById $settings 'InviteLifetime'
  $life.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('1')
  $limit.SetFocus(); Start-Sleep -Milliseconds 400
  Check 'lifetime 1 clamps to 5' ($life.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -eq '5')
  $settings.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep 1

  # --- 10. App exit stops the share once ---
  Invoke-El (ById $invite 'InviteRetryButton')
  Check 'third link is shown' ([bool](Wait-For { $e = ById $invite 'InviteLink'; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } } 8))
  $main.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
  Check 'app exits when the window closes' ([bool](Wait-For { $app.Process.HasExited } 10))
  $closing = @(Select-String -Path $logFile -Pattern 'Fake invite: StopAsync\(AppClosing\)').Count
  Check "StopAsync(AppClosing) called once on exit (log count $closing)" ($closing -eq 1)
}
catch { $ok = $false; "ERROR: $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)" }
finally {
  if ($app -and -not $app.Process.HasExited) { Stop-Process -Id $app.Process.Id -Force -ErrorAction SilentlyContinue }
  Remove-Item Env:\CAPTURE_MANAGER_FAKE_INVITE -ErrorAction SilentlyContinue
  Remove-Item Env:\CAPTURE_MANAGER_DATA_DIR -ErrorAction SilentlyContinue
  Start-Sleep 1
  Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue
  if ($dir0) { Remove-Item $dir0 -Recurse -Force -ErrorAction SilentlyContinue }
  "cleanup done"
}
if ($ok) { "E2E INVITE: PASS"; exit 0 } else { "E2E INVITE: FAIL"; exit 1 }
