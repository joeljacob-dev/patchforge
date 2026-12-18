<#
.SYNOPSIS
  Launches the PATCHFORGE app, opens every navigation page through UI Automation,
  and fails if the process crashes or logs an unhandled error.
.EXAMPLE
  ./build/smoke-test.ps1 -Exe publish/win-x64/PatchForge.App.Wpf.exe
#>
param(
    [Parameter(Mandatory)] [string] $Exe,
    [int] $StartupTimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [Windows.Automation.AutomationElement]
$TreeScope = [Windows.Automation.TreeScope]
$ControlType = [Windows.Automation.ControlType]

$errorLog = Join-Path $env:LOCALAPPDATA 'PatchForge\logs\errors.log'
Remove-Item $errorLog -ErrorAction SilentlyContinue
$startTime = Get-Date

function Write-CrashDetails {
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = '.NET Runtime'; StartTime = $startTime } -MaxEvents 1 -ErrorAction SilentlyContinue |
        ForEach-Object { Write-Host $_.Message }
    if (Test-Path $errorLog) { Get-Content $errorLog | Write-Host }
}

function Fail([string] $message) {
    Write-Host "::error::$message"
    Write-CrashDetails
    if ($script:process -and -not $script:process.HasExited) { Stop-Process -Id $script:process.Id -Force }
    exit 1
}

$Exe = (Resolve-Path $Exe).Path
$script:process = Start-Process $Exe -WorkingDirectory ([IO.Path]::GetTempPath()) -PassThru
$byProcess = New-Object Windows.Automation.PropertyCondition($AE::ProcessIdProperty, [int]$process.Id)

$window = $null
$deadline = (Get-Date).AddSeconds($StartupTimeoutSeconds)
while (-not $window -and (Get-Date) -lt $deadline) {
    if ($process.HasExited) { Fail "App exited during startup (exit code $($process.ExitCode))." }
    Start-Sleep -Milliseconds 500
    $window = $AE::RootElement.FindFirst($TreeScope::Children, $byProcess)
}
if (-not $window) { Fail "App did not show a window within $StartupTimeoutSeconds seconds." }
Write-Host "Window opened: '$($window.Current.Name)'"

$listItems = $window.FindAll($TreeScope::Descendants,
    (New-Object Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $ControlType::ListItem)))
if ($listItems.Count -eq 0) { Fail 'No navigation items found.' }

foreach ($item in $listItems) {
    $name = $item.Current.Name
    $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Seconds 2
    if ($process.HasExited) { Fail "App crashed after opening '$name'." }
    Write-Host "OK: $name"
}

foreach ($buttonName in 'Settings', 'Theme', 'Theme') {
    $button = $window.FindFirst($TreeScope::Descendants,
        (New-Object Windows.Automation.PropertyCondition($AE::NameProperty, $buttonName)))
    if (-not $button) { Fail "Button '$buttonName' not found." }
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Seconds 2
    if ($process.HasExited) { Fail "App crashed after clicking '$buttonName'." }
    Write-Host "OK: $buttonName button"
}

if (Test-Path $errorLog) { Fail 'The app logged unhandled errors.' }

$process.CloseMainWindow() | Out-Null
if (-not $process.WaitForExit(10000)) { Stop-Process -Id $process.Id -Force }
Write-Host 'Smoke test passed.'
