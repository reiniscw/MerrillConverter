<#
.SYNOPSIS
    Writes the text of the licence page of the installer (SRS-INS-015).

.DESCRIPTION
    The page shows the licence terms of the Microsoft files of the .NET
    runtime, to which the user has to agree (OP-151), and before them the
    notice on warranty and liability (OP-189). The terms are taken from
    section 5 of THIRD-PARTY-NOTICES.txt and the notice from DISCLAIMER.txt,
    so that they are kept in one place only. The page has headings of its own, numbered as parts from 1 on,
    because a page that starts with number 5 looks incomplete and the terms of
    Microsoft have numbers of their own, which stay as they are. The lines of a paragraph are joined, because the dialog wraps the
    text itself; lines that start with a space stay lines of their own. The
    lines of hyphens are left out. The wording of the terms is not changed.

    The build of the installer calls this script with Windows PowerShell, which
    every Windows has. Keep it free of characters outside ASCII and of syntax
    that Windows PowerShell 5.1 does not know.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $NoticesFile,
    [Parameter(Mandatory)] [string] $DisclaimerFile,
    [Parameter(Mandatory)] [string] $OutputFile
)

$ErrorActionPreference = 'Stop'

$licences = 'The Merrill Converter is licensed under the Apache License 2.0 (file LICENSE), its images under licence terms of their own (file LICENSE-IMAGES.txt). Part 2 is the notice on warranty and liability (file DISCLAIMER.txt). The components of third parties and their licences are listed in the file THIRD-PARTY-NOTICES.txt. The installer copies these files into the installation directory.'
$agreement = 'Some files of the .NET runtime, which the application needs, are provided by Microsoft under the licence terms below. By accepting you agree to these terms for these files.'

function ConvertTo-Rtf([string] $text) {
    $builder = New-Object System.Text.StringBuilder
    foreach ($char in $text.ToCharArray()) {
        $code = [int] $char
        if ($char -eq '\' -or $char -eq '{' -or $char -eq '}') { $null = $builder.Append('\').Append($char) }
        elseif ($code -lt 128) { $null = $builder.Append($char) }
        else {
            if ($code -gt 32767) { $code -= 65536 }
            $null = $builder.Append('\u').Append($code).Append('?')
        }
    }
    return $builder.ToString()
}

$notices = [IO.File]::ReadAllText($NoticesFile, [Text.Encoding]::UTF8).Replace("`r`n", "`n")
# From the heading of section 5 to the heading of a following section, if any.
$section = [regex]::Match($notices, '(?ms)^5\. Microsoft files [^\n]*\n-+\n.*?(?=^\d+\. [^\n]*\n-{5,}\n|\z)')
if (-not $section.Success) { throw "Section 5 with the licence terms of Microsoft was not found in $NoticesFile." }

# The headings of the page instead of those of the file, and the references to
# them. Each text must occur exactly once, otherwise the file has changed.
$terms = $section.Value.Trim()
foreach ($change in @(
        @('5. Microsoft files of the .NET runtime under other licences', "Part 3: Microsoft files of the .NET runtime under other licences`n`n$agreement`n"),
        @('5.1 .NET Library License', 'Part 4: .NET Library License'),
        @('5.2 Windows SDK License', 'Part 5: Windows SDK License'),
        @('The NuGet packages of sections 2 and 3 state', 'The NuGet packages of the .NET runtime (sections 2 and 3 of the file THIRD-PARTY-NOTICES.txt) state'),
        @('(text in section 5.1)', '(text in part 4)'),
        @('(text in section 5.2)', '(text in part 5)'))) {
    if ([regex]::Matches($terms, [regex]::Escape($change[0])).Count -ne 1) { throw "'$($change[0])' was not found exactly once in $NoticesFile." }
    $terms = $terms.Replace($change[0], $change[1])
}
# The notice without its title, which the heading of part 2 replaces.
$disclaimer = [regex]::Match([IO.File]::ReadAllText($DisclaimerFile, [Text.Encoding]::UTF8).Replace("`r`n", "`n"), '(?s)\A[^\n]+\n=+\n\s*(\S.*\S)\s*\z')
if (-not $disclaimer.Success) { throw "The notice on warranty and liability was not found in $DisclaimerFile." }
$page = "Part 1: Licences of the Merrill Converter`n`n$licences`n`nPart 2: Warranty and liability`n`n$($disclaimer.Groups[1].Value)`n`n$terms"

$rtf = New-Object System.Text.StringBuilder
$null = $rtf.Append('{\rtf1\ansi\ansicpg1252\deff0\uc1{\fonttbl{\f0\fswiss\fcharset0 Tahoma;}}\f0\fs16' + "`r`n")
$null = $rtf.Append('\pard\sa100\b\fs20 Merrill Converter - licence terms\b0\fs16\par' + "`r`n")

foreach ($block in [regex]::Split($page, '\n\s*\n')) {
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($line in $block.Split("`n")) {
        if ($line -match '^-{5,}\s*$' -or $line.Trim() -eq '') { continue }
        if ($lines.Count -gt 0 -and $line -notmatch '^\s') { $lines[$lines.Count - 1] += ' ' + $line.TrimEnd() }
        else { $lines.Add($line.TrimEnd()) }
    }
    if ($lines.Count -eq 0) { continue }
    $text = (@($lines | ForEach-Object { ConvertTo-Rtf $_ }) -join ('\line' + "`r`n"))
    if ($block -match '^Part \d+: ') { $text = '\b ' + $text + '\b0' }
    $null = $rtf.Append($text + '\par' + "`r`n")
}
$null = $rtf.Append('}')

$null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($OutputFile))
[IO.File]::WriteAllText($OutputFile, $rtf.ToString(), [Text.Encoding]::ASCII)
