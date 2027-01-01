#Requires -Version 7.0
<#
.SYNOPSIS
    Writes the reference DNGs of the file tests with the feasibility prototype
    (TestConcept 5.4).

.DESCRIPTION
    Runs Prototype/MerrillProto for every X3F file under the test data folder
    (all sub-folders except Reference/) and for each option set R1, R2 and R3.
    The DNGs are written uncompressed to

        <TestData>/Reference/<option set>/<folder of the X3F file>/<name>.dng

    where <folder of the X3F file> is the path of its folder relative to the
    test data folder, for example DP2Merrill or Acceptance/DP2Merrill.

    The prototype is built in Release once. The script stops when the prototype
    reports a failure (exit code not 0); README.txt is then missing. The camera images (<name>.embedded.jpg)
    that the prototype writes beside each DNG are removed, so that the
    reference folders hold DNG files only. The option set folders are deleted
    and written anew on every run. Reference/README.txt records the commit of
    the prototype, the date and the option sets.

    The prototype must not have uncommitted changes: the reference DNGs are
    those of the committed state.

.PARAMETER TestData
    Test data folder. Default: TestData/ of the repository.

.PARAMETER ThrottleLimit
    Number of prototype processes run at the same time. Default 2.

.EXAMPLE
    pwsh tools/New-ReferenceDngs.ps1
#>
[CmdletBinding()]
param(
    [string] $TestData = (Join-Path $PSScriptRoot '..' 'TestData'),
    [ValidateRange(1, 16)]
    [int] $ThrottleLimit = 2
)

$ErrorActionPreference = 'Stop'

$repo = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$TestData = [System.IO.Path]::GetFullPath($TestData)
$referenceRoot = Join-Path $TestData 'Reference'
$project = Join-Path $repo 'Prototype' 'MerrillProto' 'MerrillProto.csproj'
$exe = Join-Path $repo 'Prototype' 'MerrillProto' 'bin' 'Release' 'net10.0' 'MerrillProto.dll'

$optionSets = [ordered]@{
    R1 = @('--compression', 'none', '--no-denoise')
    R2 = @('--compression', 'none', '--no-denoise', '--no-shadow-desaturation', '--highlight-desaturation', '--no-color-shading', '--color-mode')
    R3 = @('--compression', 'none')
}

function Fail([string] $message) {
    [Console]::Error.WriteLine($message)
    exit 1
}

# State of the prototype: committed, without local changes.
$dirty = git -C $repo status --porcelain -- Prototype
if ($LASTEXITCODE -ne 0) { Fail 'git status failed.' }
if ($dirty) { Fail "Prototype/ has uncommitted changes; the reference DNGs must come from a committed state:`n$($dirty -join "`n")" }
$commit = git -C $repo log -1 --format=%H -- Prototype
if ($LASTEXITCODE -ne 0 -or -not $commit) { Fail 'No commit of Prototype/ found.' }
$commitLine = git -C $repo log -1 --format='%h %ci %s' -- Prototype

# Test files and their reference paths.
$files = Get-ChildItem -LiteralPath $TestData -Recurse -File -Filter '*.x3f' |
    Where-Object { -not $_.FullName.StartsWith($referenceRoot + [System.IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) } |
    Sort-Object FullName
if (-not $files) { Fail "No X3F files found under $TestData." }

$jobs = foreach ($file in $files) {
    $relativeFolder = [System.IO.Path]::GetRelativePath($TestData, $file.DirectoryName)
    [pscustomobject]@{
        Source         = $file.FullName
        RelativeFolder = $relativeFolder
        Reference      = Join-Path $relativeFolder ($file.BaseName + '.dng')
    }
}
$duplicates = $jobs | Group-Object { $_.Reference.ToLowerInvariant() } | Where-Object Count -gt 1
if ($duplicates) {
    Fail ("Test files that map to the same reference DNG:`n" + (($duplicates | ForEach-Object { $_.Group.Source -join ' <-> ' }) -join "`n"))
}

# Build the prototype once.
Write-Host "Building the prototype (Release) ..."
dotnet build $project -c Release -nologo -v quiet | Out-Host
if ($LASTEXITCODE -ne 0) { Fail 'Build of the prototype failed.' }

# Fresh option set folders; the record is written only after a complete run.
Remove-Item -LiteralPath (Join-Path $referenceRoot 'README.txt') -Force -ErrorAction SilentlyContinue
foreach ($set in $optionSets.Keys) {
    $folder = Join-Path $referenceRoot $set
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
New-Item -ItemType Directory -Force -Path $referenceRoot | Out-Null

$work = foreach ($set in $optionSets.Keys) {
    foreach ($job in $jobs) {
        [pscustomobject]@{
            Set       = $set
            Arguments = $optionSets[$set]
            Source    = $job.Source
            Output    = Join-Path $referenceRoot $set $job.RelativeFolder
            Reference = Join-Path $set $job.Reference
        }
    }
}

Write-Host "Writing $($work.Count) reference DNGs ($($jobs.Count) test files x $($optionSets.Count) option sets), $ThrottleLimit at a time ..."
$watch = [System.Diagnostics.Stopwatch]::StartNew()
$failure = [System.Collections.Concurrent.ConcurrentQueue[string]]::new()

$work | ForEach-Object -ThrottleLimit $ThrottleLimit -Parallel {
    $item = $_
    $failure = $using:failure
    if (-not $failure.IsEmpty) { return }   # stop after the first failure

    New-Item -ItemType Directory -Force -Path $item.Output | Out-Null
    $output = & dotnet $using:exe $item.Source -o $item.Output @($item.Arguments) 2>&1
    $code = $LASTEXITCODE

    # The camera image is written beside the DNG; it does not belong to the references.
    $base = [System.IO.Path]::GetFileNameWithoutExtension($item.Source)
    Remove-Item -LiteralPath (Join-Path $item.Output "$base.embedded.jpg") -Force -ErrorAction SilentlyContinue

    if ($code -ne 0) {
        $failure.Enqueue("$($item.Reference): prototype exit code $code`n$($output -join "`n")")
        Write-Host "FAILED  $($item.Reference) (exit code $code)"
    }
    else {
        Write-Host "written $($item.Reference)"
    }
}

if (-not $failure.IsEmpty) {
    $first = $null
    [void] $failure.TryPeek([ref] $first)
    Fail "The prototype reported a failure; the reference DNGs are incomplete.`n$first"
}

# Only DNG files in the option set folders, one per test file and option set.
$setFolders = $optionSets.Keys | ForEach-Object { Join-Path $referenceRoot $_ }
$foreign = Get-ChildItem -LiteralPath $setFolders -Recurse -File | Where-Object Extension -ne '.dng'
if ($foreign) { Fail ("Unexpected files in the reference folders:`n" + ($foreign.FullName -join "`n")) }
foreach ($item in $work) {
    if (-not (Test-Path -LiteralPath (Join-Path $referenceRoot $item.Reference))) { Fail "Missing reference DNG $($item.Reference)." }
}

$readme = @(
    'Reference DNGs of the file tests (Documentation/TestConcept.md, section 5.4).'
    'Written by tools/New-ReferenceDngs.ps1 with the feasibility prototype Prototype/MerrillProto.'
    ''
    "Date: $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz'))"
    "Prototype commit (last commit that touched Prototype/): $commit"
    "  $commitLine"
    ''
    'Layout: Reference/<option set>/<folder of the X3F file relative to TestData>/<name>.dng'
    ''
    'Option sets (prototype arguments):'
)
foreach ($set in $optionSets.Keys) {
    $readme += "  ${set}: $($optionSets[$set] -join ' ')"
}
$readme += ''
$readme += "Test files: $($jobs.Count); reference DNGs: $($work.Count)"
$readme += 'Source files (relative to TestData):'
$readme += $jobs | ForEach-Object { '  ' + [System.IO.Path]::GetRelativePath($TestData, $_.Source).Replace('\', '/') }
Set-Content -LiteralPath (Join-Path $referenceRoot 'README.txt') -Value $readme -Encoding utf8

Write-Host "Done: $($work.Count) reference DNGs in $referenceRoot, $([int]$watch.Elapsed.TotalMinutes) min."
