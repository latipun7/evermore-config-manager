# Run in an interactive Windows session. Only the new test window is controlled.
param(
    [string]$Executable = "$PSScriptRoot\..\src\Desktop\bin\Debug\net10.0-windows10.0.22621.0\win-x64\Evermore.ConfigManager.exe",
    [switch]$KeepOpen
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

function Find-EvermoreControl([string]$Id) {
    $condition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
}

function Wait-EvermoreControl([string]$Id) {
    $timeout = [DateTime]::UtcNow.AddSeconds(30)
    do {
        if ($process.HasExited) { throw "App exited while waiting for $Id" }
        $element = Find-EvermoreControl $Id
        if ($element) { return $element }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $timeout)
    throw "Control missing: $Id"
}

function Test-EvermorePage([string]$Link, [string[]]$Expected, [string[]]$Absent) {
    $item = Wait-EvermoreControl $Link
    $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    foreach ($id in $Expected) { $null = Wait-EvermoreControl $id }
    foreach ($id in $Absent) {
        if (Find-EvermoreControl $id) { throw "$Link unexpectedly contains $id" }
    }
    Write-Output "$Link passed."
}

$process = Start-Process -FilePath (Resolve-Path -LiteralPath $Executable).Path -PassThru -WindowStyle Normal
try {
    $timeout = [DateTime]::UtcNow.AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 150
        $process.Refresh()
        if ($process.HasExited) { throw "Desktop startup failed." }
        if ([DateTime]::UtcNow -gt $timeout) { throw "Desktop startup timeout." }
    } until ($process.MainWindowHandle -ne [IntPtr]::Zero)
    $window = [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $null = Wait-EvermoreControl 'ScanButton'
    while (!(Find-EvermoreControl 'LocationTitle').Current.IsEnabled) {
        if ([DateTime]::UtcNow -gt $timeout) { throw "Initial scan timeout." }
        Start-Sleep -Milliseconds 150
    }
    Test-EvermorePage 'ConfigLink' @('SettingsEditorButton','EditButton','PreviewButton','ReviewButton') @('PairButton','ExportButton')
    Test-EvermorePage 'CompareLink' @('PairButton','CompareButton','ChangelogButton','StatusFilter','DiffTitle') @('EditButton','ReviewButton')
    $group = (Wait-EvermoreControl 'DistributionGroup').GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $group.Expand()
    $null = Wait-EvermoreControl 'ExportLink'
    if (!(Find-EvermoreControl 'PairButton')) { throw "Distribution replaced Compare." }
    Test-EvermorePage 'ExportLink' @('ExportButton','BundleSummary','Search','SelectZipButton') @('EditButton','PairButton','BackupButton','MembershipFilter','RequireReview','NextPending')
    Test-EvermorePage 'ArchiveLink' @('BackupButton','RestoreButton') @('ExportButton','Search')
    Test-EvermorePage 'PreferencesLink' @('ThemeChoice','SystemAccent','PrivateKeys','PrivateValues','ManageDecisionsButton') @('EditButton')
    $manage = Wait-EvermoreControl 'ManageDecisionsButton'
    $timeout = [DateTime]::UtcNow.AddSeconds(30)
    while (!$manage.Current.IsEnabled) {
        if ([DateTime]::UtcNow -gt $timeout) { throw "Manage review decisions remained disabled." }
        Start-Sleep -Milliseconds 150
    }
    $manage.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $close = Wait-EvermoreControl 'CloseButton'
    if ($close.Current.Name -ne 'Close') { throw "Unexpected review dialog." }
    $close.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 400
    Test-EvermorePage 'AboutLink' @('BuildVersion','DataPath') @('PrivateKeys')
    $version = (Get-Item -LiteralPath $Executable).VersionInfo.ProductVersion
    if ((Wait-EvermoreControl 'BuildVersion').Current.Name -notlike "Version $version *") { throw "Unexpected release version." }
    if ((Wait-EvermoreControl 'DataPath').Current.Name -notlike '*\Evermore') { throw "Unexpected data location." }
    Test-EvermorePage 'HomeLink' @('ScanButton','LocationTitle') @('PrivateKeys','Search')
    if ($KeepOpen) {
        if (!(Find-EvermoreControl 'ExportLink')) { $group.Expand() }
        Test-EvermorePage 'ExportLink' @('SelectZipButton','BundleSummary') @('RequireReview')
    }
}
finally {
    if (!$KeepOpen -and !$process.HasExited) { $null = $process.CloseMainWindow() }
}
