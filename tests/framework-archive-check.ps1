# Build equivalent staged payloads from distinct roots, in different creation order.
$ErrorActionPreference = 'Stop'
$root = [IO.Directory]::CreateTempSubdirectory('Laniakea-Archive-').FullName
$script = Join-Path (Split-Path $PSScriptRoot -Parent) 'packaging/New-FrameworkArchive.ps1'
try {
    foreach ($side in 'first','second') {
        $stage = Join-Path $root $side
        $null = New-Item -ItemType Directory -Path "$stage/packages" -Force
        $entries = if ($side -eq 'first') { 'packages/A.nupkg','README.md' } else { 'README.md','packages/A.nupkg' }
        $stamp = if ($side -eq 'first') { [DateTime]::new(2010, 1, 1) } else { [DateTime]::new(2019, 2, 1) }
        foreach ($entry in $entries) {
            $path = Join-Path $stage $entry
            [IO.File]::WriteAllText($path, "payload: $entry")
            [IO.File]::SetLastWriteTimeUtc($path, $stamp)
        }
        & $script -SourceDirectory $stage -OutputZip "$root/$side.zip"
    }
    if ((Get-FileHash "$root/first.zip").Hash -ne (Get-FileHash "$root/second.zip").Hash) {
        throw 'Equivalent staged payloads produced different outer ZIPs.'
    }
    $zip = [IO.Compression.ZipFile]::OpenRead("$root/first.zip")
    try {
        if (($zip.Entries.FullName -join ',') -cne 'README.md,packages/A.nupkg') {
            throw 'Unexpected archive contents or entry order.'
        }
        $reader = [IO.StreamReader]::new($zip.GetEntry('packages/A.nupkg').Open())
        try {
            if ($reader.ReadToEnd() -cne 'payload: packages/A.nupkg') { throw 'Archive changed file contents.' }
        } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }
    Write-Output 'Framework archive reproducibility check passed.'
} finally { Remove-Item -LiteralPath $root -Recurse -Force }
