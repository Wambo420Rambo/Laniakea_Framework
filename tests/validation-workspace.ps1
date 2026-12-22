# Temporary validation workspaces on Windows PowerShell 5.1 and PowerShell 7.
# Do not depend on newer .NET APIs (Directory.CreateTempSubdirectory,
# Path.TrimEndingDirectorySeparator) in scripts launched by Windows PowerShell.
function New-ValidationWorkspace([string]$Prefix) {
    $name = $Prefix + [Guid]::NewGuid().ToString('N')
    $path = Join-Path ([IO.Path]::GetTempPath()) $name
    return [IO.Directory]::CreateDirectory($path).FullName
}

function Remove-ValidationWorkspace([string]$Path, [string]$Prefix) {
    if (!(Test-Path -LiteralPath $Path -PathType Container)) { return }
    $target = [IO.Path]::GetFullPath((Resolve-Path -LiteralPath $Path).Path)
    $temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([char[]]@('\', '/'))
    $parent = [IO.Path]::GetDirectoryName($target).TrimEnd([char[]]@('\', '/'))
    $namePattern = '^' + [regex]::Escape($Prefix) + '[0-9a-f]{32}$'
    if ($parent -eq $temp -and
        [IO.Path]::GetFileName($target) -cmatch $namePattern -and
        !((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
