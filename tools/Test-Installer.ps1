#Requires -Version 7.0
<#
.SYNOPSIS
    Tests the MSI package of the Merrill Converter on the development computer,
    for the current user only.

.DESCRIPTION
    Installs the package of the version in Directory.Build.props and a package
    with a higher version number silently for the CURRENT USER only (msiexec
    /qn with the per-user properties of the package), never for all users, and
    never asks for administrator rights. It checks:

      * both packages: product, publisher, version, x64, not signed, no
        condition on Windows, the current user preselected, the desktop icon
        offered but not selected, the licence page with the terms of
        Microsoft, which the user has to accept;
      * the installation: files (application, .NET runtime, help pages,
        licence files), start menu entry with the icon, no desktop icon, one
        entry in the list of installed apps with publisher, version and icon;
      * the start of the installed application: the main window appears, and
        the application ends with exit code 0 when the window is closed;
      * the update by the newer package (the older version is replaced, one
        entry is left), the desktop icon added to it, the refusal of the older
        package over the newer one;
      * the uninstalling: files, shortcuts and the entry are gone;
      * a directory chosen at the installation is kept by the update: the
        older version is installed into a chosen directory, the newer one
        without a directory given, and is found in the chosen directory; the
        uninstalling removes it and the remembered directory;
      * the settings file %AppData%\Merrill Converter\settings.json stays
        unchanged through update and uninstalling. An existing settings file
        of the user is only read (its hash is compared); when there is none,
        the script creates one for the test and deletes it at the end.

    Before it installs anything, the script stops when a Merrill Converter is
    installed already or when one of its shortcuts, its per-user installation
    directory or the chosen directory of the test exists. At the end, also
    when a check fails, it uninstalls what it installed and stops the
    application it started.

    Build the two packages first (README.md):
      dotnet build installer/MerrillConverter.Installer.wixproj -c Release
      dotnet build installer/MerrillConverter.Installer.wixproj -c Release -p:Version=0.6.0

    Exit code: 0 when all checks pass, 1 when a check fails, 2 when the script
    stops before installing.

.PARAMETER ArtifactsPath
    The artifacts folder of the build. Default: artifacts/ of the repository.

.PARAMETER Version
    Version of the first package. Default: the version in Directory.Build.props.

.PARAMETER NewerVersion
    Version of the second package, higher than Version. Default: 0.6.0.

.EXAMPLE
    pwsh tools/Test-Installer.ps1
#>
[CmdletBinding()]
param(
    [string] $ArtifactsPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts'),
    [string] $Version = '',
    [string] $NewerVersion = '0.6.0'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $props = [xml](Get-Content -Raw -LiteralPath (Join-Path $repositoryRoot 'Directory.Build.props'))
    $Version = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
}

$name = 'Merrill Converter'
$publisher = 'Wolfgang Reinisch'
$upgradeCode = '{508FCB1A-7180-4924-813F-1A9FA5A7182D}'
$msiOld = Join-Path $ArtifactsPath "installer\MerrillConverter-$Version-x64.msi"
$msiNew = Join-Path $ArtifactsPath "installer\MerrillConverter-$NewerVersion-x64.msi"
$logDir = Join-Path $ArtifactsPath 'installer-test'
$iconFile = Join-Path $repositoryRoot 'assets\icon.ico'
$noticesFile = Join-Path $repositoryRoot 'THIRD-PARTY-NOTICES.txt'

$defaultDir = Join-Path $env:LOCALAPPDATA "Programs\$name"
# A directory other than the proposed one, chosen for the test of the update.
$chosenDir = Join-Path $env:LOCALAPPDATA 'MerrillConverterInstallerTest\Chosen Directory'
# The directory that the checks of an installation expect; set per step.
$installDir = $defaultDir
$exePath = Join-Path $installDir 'MerrillConverter.exe'
$productKey = "HKCU:\Software\$name"
$startMenuLink = Join-Path ([Environment]::GetFolderPath('Programs')) "$name.lnk"
$desktopLink = Join-Path ([Environment]::GetFolderPath('Desktop')) "$name.lnk"
$settingsDir = Join-Path ([Environment]::GetFolderPath('ApplicationData')) $name
$settingsFile = Join-Path $settingsDir 'settings.json'

$installer = New-Object -ComObject WindowsInstaller.Installer
$shell = New-Object -ComObject WScript.Shell
$results = New-Object System.Collections.Generic.List[string]

function Check([string] $what, [bool] $ok, [string] $detail = '') {
    $line = '{0} {1}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $what
    if ($detail) { $line += " ($detail)" }
    $results.Add($line)
    Write-Output $line
}

function Get-FileHashValue([string] $path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }

function Get-MsiRows([string] $msi, [string] $sql, [int] $columns) {
    $database = $installer.OpenDatabase($msi, 0)
    $view = $database.OpenView($sql)
    $null = $view.Execute()
    $rows = @()
    while ($null -ne ($record = $view.Fetch())) {
        $rows += , @(for ($i = 1; $i -le $columns; $i++) { $record.StringData($i) })
    }
    $null = $view.Close()
    # Releases the package file at once, before msiexec opens it.
    $null = [Runtime.InteropServices.Marshal]::ReleaseComObject($view)
    $null = [Runtime.InteropServices.Marshal]::ReleaseComObject($database)
    return , $rows
}

function Get-MsiProperty([string] $msi, [string] $property) {
    $rows = Get-MsiRows $msi "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='$property'" 1
    if ($rows.Count -eq 0) { return $null }
    return $rows[0][0]
}

function Test-MsiHasTable([string] $msi, [string] $table) {
    (Get-MsiRows $msi "SELECT ``Name`` FROM ``_Tables`` WHERE ``Name``='$table'" 1).Count -gt 0
}

function Invoke-Msiexec([string] $step, [string[]] $arguments) {
    $log = Join-Path $logDir "$step.log"
    $all = $arguments + @('/qn', '/l*v', "`"$log`"")
    $process = Start-Process -FilePath 'msiexec.exe' -ArgumentList $all -Wait -PassThru
    Write-Host "  msiexec $($all -join ' ') -> exit code $($process.ExitCode)"
    return $process.ExitCode
}

# Products of the upgrade code of the Merrill Converter, in every context.
function Get-InstalledProducts {
    $list = @()
    foreach ($code in @($installer.RelatedProducts($upgradeCode))) {
        $list += [pscustomobject]@{
            Code       = $code
            Version    = $installer.ProductInfo($code, 'VersionString')
            # 0 = for the current user, 1 = for all users
            Assignment = $installer.ProductInfo($code, 'AssignmentType')
        }
    }
    return , $list
}

# Entries named "Merrill Converter" in the list of installed apps.
function Get-UninstallEntries {
    $entries = @()
    foreach ($path in 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall',
                      'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall',
                      'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall') {
        if (-not (Test-Path $path)) { continue }
        foreach ($key in Get-ChildItem $path) {
            $values = Get-ItemProperty $key.PSPath
            if ($values.DisplayName -eq $name) {
                $entries += [pscustomobject]@{
                    Key = $key.Name; Publisher = $values.Publisher; Version = $values.DisplayVersion; Icon = $values.DisplayIcon
                }
            }
        }
    }
    return , $entries
}

function Test-IconFile([string] $what, [string] $location) {
    $path = [Environment]::ExpandEnvironmentVariables(($location -replace ',\s*-?\d+$', ''))
    $ok = $path -and (Test-Path -LiteralPath $path) -and ((Get-FileHashValue $path) -eq (Get-FileHashValue $iconFile))
    Check "$what is the icon of the application (assets\icon.ico)" $ok $path
}

function Test-Shortcut([string] $what, [string] $path) {
    Check "$what present" (Test-Path -LiteralPath $path) $path
    if (Test-Path -LiteralPath $path) {
        $link = $shell.CreateShortcut($path)
        Check "$what points to the installed program file" ($link.TargetPath -eq $exePath) $link.TargetPath
        Test-IconFile "icon of the $what" $link.IconLocation
    }
}

function Test-Package([string] $msi, [string] $expectedVersion) {
    Write-Output "--- Package $msi"
    Check 'product name' ((Get-MsiProperty $msi 'ProductName') -eq $name)
    Check "publisher '$publisher'" ((Get-MsiProperty $msi 'Manufacturer') -eq $publisher)
    Check "version $expectedVersion" ((Get-MsiProperty $msi 'ProductVersion') -eq $expectedVersion) (Get-MsiProperty $msi 'ProductVersion')
    Check 'upgrade code' ((Get-MsiProperty $msi 'UpgradeCode') -eq $upgradeCode)
    $template = $installer.SummaryInformation($msi, 0).Property(7)
    Check 'platform x64' ($template -like 'x64;*') $template
    $signature = (Get-AuthenticodeSignature -LiteralPath $msi).Status
    Check 'not signed' (($signature -eq 'NotSigned') -and -not (Test-MsiHasTable $msi 'MsiDigitalSignature')) "$signature"
    Check 'installs for the current user by default (ALLUSERS=2, MSIINSTALLPERUSER=1)' (((Get-MsiProperty $msi 'ALLUSERS') -eq '2') -and ((Get-MsiProperty $msi 'MSIINSTALLPERUSER') -eq '1'))
    Check 'the dialog preselects the current user (WixAppFolder)' ((Get-MsiProperty $msi 'WixAppFolder') -eq 'WixPerUserFolder')
    $desktop = Get-MsiRows $msi "SELECT ``Level`` FROM ``Feature`` WHERE ``Feature``='DesktopShortcut'" 1
    Check 'desktop icon offered and not selected (feature level 2)' (($desktop.Count -eq 1) -and ($desktop[0][0] -eq '2'))
    # The licence page (SRS-INS-015): the only way from the first dialog, and
    # the only way on from it is to accept.
    $next = @((Get-MsiRows $msi "SELECT ``Dialog_``, ``Argument``, ``Condition`` FROM ``ControlEvent`` WHERE ``Control_``='Next' AND ``Event``='NewDialog'" 3) | ForEach-Object { $_ -join '|' })
    Check 'the licence page follows the first dialog of an installation' (($next -contains 'WelcomeDlg|LicenseAgreementDlg|NOT Installed') -and
        (@($next | Where-Object { $_ -like 'WelcomeDlg|*' -and $_ -notlike '*|LicenseAgreementDlg|*' -and $_ -notlike '*|Installed AND PATCH' }).Count -eq 0))
    $fromLicence = @($next | Where-Object { $_ -like 'LicenseAgreementDlg|*' })
    Check 'the licence page leads on only when the terms are accepted' (($fromLicence.Count -eq 1) -and ($fromLicence[0] -eq 'LicenseAgreementDlg|InstallScopeDlg|LicenseAccepted = "1"')) ($fromLicence -join '; ')
    Check 'the terms are not accepted beforehand' ($null -eq (Get-MsiProperty $msi 'LicenseAccepted'))
    $terms = (Get-MsiRows $msi "SELECT ``Text`` FROM ``Control`` WHERE ``Dialog_``='LicenseAgreementDlg' AND ``Type``='ScrollableText'" 1)
    $missingTerms = @('MICROSOFT .NET LIBRARY', 'MICROSOFT WINDOWS SOFTWARE DEVELOPMENT KIT (SDK) FOR WINDOWS 10', 'D3DCompiler_47_cor3.dll', 'vcruntime140_cor3.dll' | Where-Object { ($terms.Count -ne 1) -or -not $terms[0][0].Contains($_) })
    Check 'the licence page contains both licences of Microsoft and names their files' ($missingTerms.Count -eq 0) ("missing: " + ($missingTerms -join ', '))
    Check 'the licence page contains the notice on warranty and liability' (($terms.Count -eq 1) -and $terms[0][0].Contains('Part 2: Warranty and liability') -and $terms[0][0].Contains('These exclusions do not apply where liability is mandatory by law'))
    # Its own headings, in bold, are parts numbered from 1 on.
    $headings = @(if ($terms.Count -eq 1) { [regex]::Matches($terms[0][0], '\\b (Part [^\\]*)\\b0') | ForEach-Object { $_.Groups[1].Value } })
    Check 'the headings of the licence page are numbered from 1 on' ((($headings | ForEach-Object { $_ -replace ':.*' }) -join ',') -eq 'Part 1,Part 2,Part 3,Part 4,Part 5') ($headings -join '; ')
    $conditions = @(Get-MsiRows $msi 'SELECT `Condition` FROM `LaunchCondition`' 1 | ForEach-Object { $_[0] })
    Check 'no condition on the version or edition of Windows (only the downgrade condition)' (($conditions.Count -eq 1) -and ($conditions[0] -eq 'NOT WIX_DOWNGRADE_DETECTED')) ($conditions -join '; ')
}

function Test-Installed([string] $expectedVersion, [string] $msi, [bool] $desktopExpected) {
    $products = Get-InstalledProducts
    Check "one Merrill Converter installed, version $expectedVersion, for the current user" `
        (($products.Count -eq 1) -and ($products[0].Version -eq $expectedVersion) -and ($products[0].Assignment -eq 0)) `
        (($products | ForEach-Object { "$($_.Code) $($_.Version) assignment=$($_.Assignment)" }) -join '; ')

    Check "program file present in $installDir" (Test-Path -LiteralPath $exePath)
    if (Test-Path -LiteralPath $exePath) {
        $fileVersion = (Get-Item -LiteralPath $exePath).VersionInfo.FileVersion
        Check "program file of version $expectedVersion" ($fileVersion -eq "$expectedVersion.0") $fileVersion
    }
    $files = @('MerrillConverter.Core.dll', 'MerrillConverter.runtimeconfig.json', 'coreclr.dll', 'hostfxr.dll',
               'PresentationFramework.dll', 'wpfgfx_cor3.dll', 'help\help.css', 'help\de\index.html',
               'help\en\index.html', 'help\de\logo.svg', 'help\en\logo.svg', 'LICENSE', 'LICENSE-IMAGES.txt',
               'DISCLAIMER.txt', 'THIRD-PARTY-NOTICES.txt')
    $missing = @($files | Where-Object { -not (Test-Path -LiteralPath (Join-Path $installDir $_)) })
    Check 'application, .NET runtime, help pages and licence files installed' ($missing.Count -eq 0) ("missing: " + ($missing -join ', '))
    $installed = @(Get-ChildItem -LiteralPath $installDir -Recurse -File -ErrorAction SilentlyContinue)
    $packaged = (Get-MsiRows $msi 'SELECT `File` FROM `File`' 1).Count
    Check 'number of installed files equals the files of the package' ($installed.Count -eq $packaged) "$($installed.Count) installed, $packaged in the package"
    Check 'no debug symbols installed' (@($installed | Where-Object { $_.Extension -eq '.pdb' }).Count -eq 0)
    foreach ($file in 'LICENSE', 'LICENSE-IMAGES.txt', 'DISCLAIMER.txt', 'THIRD-PARTY-NOTICES.txt') {
        $path = Join-Path $installDir $file
        Check "$file equals the file of the repository" ((Test-Path -LiteralPath $path) -and ((Get-FileHashValue $path) -eq (Get-FileHashValue (Join-Path $repositoryRoot $file))))
    }
    $runtimeConfig = Join-Path $installDir 'MerrillConverter.runtimeconfig.json'
    if (Test-Path -LiteralPath $runtimeConfig) {
        $frameworks = @((Get-Content -Raw -LiteralPath $runtimeConfig | ConvertFrom-Json).runtimeOptions.includedFrameworks)
        $notices = Get-Content -Raw -LiteralPath $noticesFile
        $named = @($frameworks | Where-Object {
            ($_.name -eq 'Microsoft.NETCore.App' -and $notices.Contains(".NET Runtime $($_.version)")) -or
            ($_.name -eq 'Microsoft.WindowsDesktop.App' -and $notices.Contains(".NET Windows Desktop Runtime $($_.version)")) })
        Check 'the .NET runtime is included and its version is the one of the third-party notices' `
            (($frameworks.Count -eq 2) -and ($named.Count -eq 2)) (($frameworks | ForEach-Object { "$($_.name) $($_.version)" }) -join ', ')
    }

    $remembered = (Get-ItemProperty -LiteralPath $productKey -ErrorAction SilentlyContinue).InstallDirectory
    Check 'installation directory remembered in HKCU\Software\Merrill Converter' ($remembered -eq "$installDir\") "$remembered"

    Test-Shortcut 'start menu entry' $startMenuLink
    if ($desktopExpected) {
        Test-Shortcut 'desktop icon' $desktopLink
    } else {
        Check 'no desktop icon' (-not (Test-Path -LiteralPath $desktopLink))
    }

    # Windows Installer writes the uninstall key of a product for the current
    # user under HKLM (result of WP-0.11); all places are searched.
    $entries = Get-UninstallEntries
    Check 'exactly one entry in the list of installed apps' ($entries.Count -eq 1) (($entries | ForEach-Object { $_.Key }) -join '; ')
    if ($entries.Count -ge 1) {
        $entry = $entries[0]
        Check "entry shows publisher '$publisher' and version $expectedVersion" (($entry.Publisher -eq $publisher) -and ($entry.Version -eq $expectedVersion)) "publisher=$($entry.Publisher); version=$($entry.Version)"
        if ($entry.Icon) { Test-IconFile 'icon of the entry (DisplayIcon)' $entry.Icon }
    }
    # For a product of Windows Installer the list of installed apps takes the
    # icon from the registration of the product (ARPPRODUCTICON); the
    # uninstall key of a product for the current user has no DisplayIcon.
    if ($products.Count -eq 1) {
        Test-IconFile 'icon of the entry (ProductIcon of the registration)' $installer.ProductInfo($products[0].Code, 'ProductIcon')
    }
}

function Test-NoElevation([string] $step) {
    $line = Select-String -LiteralPath (Join-Path $logDir "$step.log") -SimpleMatch -Pattern 'being installed in Per-User mode. No elevation is required.' | Select-Object -First 1
    Check 'installed in per-user mode without elevation (log)' ($null -ne $line)
}

function Test-Settings([string] $when) {
    $ok = (Test-Path -LiteralPath $settingsFile) -and ((Get-FileHashValue $settingsFile) -eq $script:settingsHash)
    Check "settings file present and unchanged $when" $ok $settingsFile
}

# ---- Preconditions: nothing is installed or changed before they pass ----

Write-Output "Packages: $msiOld, $msiNew"
$identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
Write-Output "Process elevated: $($identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) (the script installs for the current user only in any case)"

$problems = @()
foreach ($msi in $msiOld, $msiNew) { if (-not (Test-Path -LiteralPath $msi)) { $problems += "package not found: $msi (build it first, see README.md)" } }
if ([version]$NewerVersion -le [version]$Version) { $problems += "NewerVersion $NewerVersion is not higher than Version $Version" }
$before = Get-InstalledProducts
if ($before.Count -gt 0) { $problems += "a Merrill Converter is installed already: " + (($before | ForEach-Object { "$($_.Code) $($_.Version)" }) -join ', ') }
if ((Get-UninstallEntries).Count -gt 0) { $problems += "the list of installed apps contains a '$name' entry already" }
foreach ($path in $defaultDir, (Split-Path -Parent $chosenDir), $startMenuLink, $desktopLink, $productKey) { if (Test-Path -LiteralPath $path) { $problems += "exists already: $path" } }
if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Output "STOP $_" }
    Write-Output 'Nothing was installed or changed.'
    exit 2
}

New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$codeOld = Get-MsiProperty $msiOld 'ProductCode'
$codeNew = Get-MsiProperty $msiNew 'ProductCode'
$settingsCreated = $false
$settingsDirCreated = $false
$application = $null
$script:settingsHash = $null

# The settings file of the user is never changed by this script. When there
# is none, one is created for the test; the application ignores its entry.
$settingsOfUser = Test-Path -LiteralPath $settingsFile
if ($settingsOfUser) {
    $script:settingsHash = Get-FileHashValue $settingsFile
    Write-Output "Settings file of the user present: only its hash is compared ($settingsFile)"
}

try {
    Test-Package $msiOld $Version
    Test-Package $msiNew $NewerVersion

    if (-not $settingsOfUser) {
        if (-not (Test-Path -LiteralPath $settingsDir)) {
            New-Item -ItemType Directory -Path $settingsDir | Out-Null
            $settingsDirCreated = $true
        }
        [IO.File]::WriteAllText($settingsFile, '{ "createdBy": "tools/Test-Installer.ps1" }')
        $settingsCreated = $true
        $script:settingsHash = Get-FileHashValue $settingsFile
        Write-Output "Settings file created for the test: $settingsFile"
    }

    Write-Output "--- 1. Install $Version for the current user with the proposed values"
    $exitCode = Invoke-Msiexec "1-install-$Version" @('/i', "`"$msiOld`"", 'MSIINSTALLPERUSER=1')
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Test-NoElevation "1-install-$Version"
    Test-Installed $Version $msiOld $false

    Write-Output '--- 2. Start the installed application and close it'
    $application = Start-Process -FilePath $exePath -PassThru
    $null = $application.Handle   # keeps the exit code available
    $deadline = (Get-Date).AddSeconds(60)
    $title = ''
    while ((Get-Date) -lt $deadline -and -not $application.HasExited) {
        Start-Sleep -Milliseconds 500
        $application.Refresh()
        $title = $application.MainWindowTitle
        if ($title -eq $name) { break }
    }
    Check "main window '$name' appears" ($title -eq $name) "title='$title'"
    if (-not $application.HasExited) {
        $null = $application.CloseMainWindow()
        $exited = $application.WaitForExit(30000)
        Check 'application ends when its window is closed' $exited
    }
    if ($application.HasExited) {
        Check 'exit code of the application 0' ($application.ExitCode -eq 0) "exit code $($application.ExitCode)"
    }

    Write-Output "--- 3. Install $NewerVersion over $Version (update in the same scope)"
    $exitCode = Invoke-Msiexec "3-update-$NewerVersion" @('/i', "`"$msiNew`"", 'MSIINSTALLPERUSER=1')
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Test-NoElevation "3-update-$NewerVersion"
    Check "$Version no longer installed" (-not (@($installer.RelatedProducts($upgradeCode)) -contains $codeOld))
    Test-Installed $NewerVersion $msiNew $false
    Test-Settings 'after the update'

    Write-Output "--- 4. Add the desktop icon to the installed $NewerVersion"
    $exitCode = Invoke-Msiexec "4-add-desktop-icon" @('/i', "`"$msiNew`"", 'ADDLOCAL=DesktopShortcut')
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Test-Shortcut 'desktop icon' $desktopLink

    Write-Output "--- 5. Install the older $Version over $NewerVersion (must be refused)"
    $exitCode = Invoke-Msiexec "5-downgrade-$Version" @('/i', "`"$msiOld`"", 'MSIINSTALLPERUSER=1')
    Check 'refused with exit code 1603' ($exitCode -eq 1603) "exit code $exitCode"
    $message = Select-String -LiteralPath (Join-Path $logDir "5-downgrade-$Version.log") -SimpleMatch -Pattern "A newer version of $name is already installed." | Select-Object -First 1
    Check 'log contains the message about the newer version' ($null -ne $message)
    Test-Installed $NewerVersion $msiNew $true

    Write-Output "--- 6. Uninstall $NewerVersion"
    $exitCode = Invoke-Msiexec "6-uninstall-$NewerVersion" @('/x', $codeNew)
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Check 'no Merrill Converter installed' ((Get-InstalledProducts).Count -eq 0)
    Check 'installation directory removed' (-not (Test-Path -LiteralPath $installDir))
    Check 'start menu entry removed' (-not (Test-Path -LiteralPath $startMenuLink))
    Check 'desktop icon removed' (-not (Test-Path -LiteralPath $desktopLink))
    Check 'entry in the list of installed apps removed' ((Get-UninstallEntries).Count -eq 0)
    Check 'registry key HKCU\Software\Merrill Converter of the shortcuts removed' (-not (Test-Path "HKCU:\Software\$name"))
    Check 'cached icon of the product removed' (-not (Test-Path (Join-Path $env:APPDATA "Microsoft\Installer\$codeNew")))
    Test-Settings 'after uninstalling'

    Write-Output "--- 7. Install $Version into a chosen directory"
    $script:installDir = $chosenDir
    $script:exePath = Join-Path $chosenDir 'MerrillConverter.exe'
    $exitCode = Invoke-Msiexec "7-install-$Version-chosen-directory" @('/i', "`"$msiOld`"", 'MSIINSTALLPERUSER=1', "APPLICATIONFOLDER=`"$chosenDir\`"")
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Test-Installed $Version $msiOld $false
    Check 'nothing in the proposed directory' (-not (Test-Path -LiteralPath $defaultDir))

    Write-Output "--- 8. Install $NewerVersion over it without giving a directory (the chosen one is kept)"
    $exitCode = Invoke-Msiexec "8-update-$NewerVersion-no-directory" @('/i', "`"$msiNew`"", 'MSIINSTALLPERUSER=1')
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Check "$Version no longer installed" (-not (@($installer.RelatedProducts($upgradeCode)) -contains $codeOld))
    Test-Installed $NewerVersion $msiNew $false
    Check 'nothing in the proposed directory' (-not (Test-Path -LiteralPath $defaultDir))
    Test-Settings 'after the update'

    Write-Output "--- 9. Uninstall $NewerVersion from the chosen directory"
    $exitCode = Invoke-Msiexec "9-uninstall-$NewerVersion-chosen-directory" @('/x', $codeNew)
    Check 'exit code 0' ($exitCode -eq 0) "exit code $exitCode"
    Check 'no Merrill Converter installed' ((Get-InstalledProducts).Count -eq 0)
    Check 'chosen directory removed' (-not (Test-Path -LiteralPath $chosenDir))
    Check 'start menu entry removed' (-not (Test-Path -LiteralPath $startMenuLink))
    Check 'entry in the list of installed apps removed' ((Get-UninstallEntries).Count -eq 0)
    Check 'registry key HKCU\Software\Merrill Converter with the remembered directory removed' (-not (Test-Path -LiteralPath $productKey))
    Test-Settings 'after uninstalling'
}
catch {
    Check "the script ran without an error" $false "$($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)"
}
finally {
    Write-Output '--- Cleanup'
    if ($null -ne $application -and -not $application.HasExited) {
        Write-Output "  stopping the application started by this script (process $($application.Id))"
        $application.Kill()
        $null = $application.WaitForExit(10000)
    }
    foreach ($product in Get-InstalledProducts) {
        # Only what this script installed: one of its two packages, for the current user.
        if ((@($codeOld, $codeNew) -contains $product.Code) -and $product.Assignment -eq 0) {
            $null = Invoke-Msiexec "cleanup-uninstall-$($product.Version)" @('/x', $product.Code)
        }
    }
    if ($settingsCreated -and (Test-Path -LiteralPath $settingsFile)) {
        Remove-Item -LiteralPath $settingsFile
        Write-Output "  settings file of the test deleted"
    }
    if ($settingsDirCreated -and (Test-Path -LiteralPath $settingsDir) -and -not (Get-ChildItem -LiteralPath $settingsDir -Force)) {
        Remove-Item -LiteralPath $settingsDir
    }
    # The parent of the chosen directory did not exist before the test; it is
    # removed when the uninstalling has left it empty.
    $chosenParent = Split-Path -Parent $chosenDir
    if ((Test-Path -LiteralPath $chosenParent) -and -not (Get-ChildItem -LiteralPath $chosenParent -Force)) {
        Remove-Item -LiteralPath $chosenParent
    }
    Check 'final: no Merrill Converter installed' ((Get-InstalledProducts).Count -eq 0)
    Check 'final: no entry in the list of installed apps' ((Get-UninstallEntries).Count -eq 0)
    Check 'final: no installation directory, start menu entry or desktop icon' (-not (Test-Path -LiteralPath $defaultDir) -and -not (Test-Path -LiteralPath $chosenParent) -and -not (Test-Path -LiteralPath $startMenuLink) -and -not (Test-Path -LiteralPath $desktopLink))
    Check 'final: no registry key HKCU\Software\Merrill Converter' (-not (Test-Path -LiteralPath $productKey))
    Check 'final: no process of the installed application running' (@(Get-Process -Name 'MerrillConverter' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $defaultDir 'MerrillConverter.exe') -or $_.Path -eq (Join-Path $chosenDir 'MerrillConverter.exe') }).Count -eq 0)
    if ($settingsCreated) {
        Check 'final: settings file of the test removed' (-not (Test-Path -LiteralPath $settingsFile))
    } else {
        Test-Settings 'at the end'
    }
    $failed = @($results | Where-Object { $_ -like 'FAIL*' }).Count
    Write-Output "Summary: $($results.Count - $failed) passed, $failed failed. Logs of msiexec: $logDir"
}
if ($failed -gt 0) { exit 1 }
exit 0
