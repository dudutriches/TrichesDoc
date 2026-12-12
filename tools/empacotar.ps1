param(
    [string] $DotNet = 'dotnet',
    [string] $Destino
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
if (-not $Destino) {
    $ano = ([xml][IO.File]::ReadAllText((Join-Path $raiz 'Directory.Build.props'))).Project.PropertyGroup.RevitYear
    if ($ano -notmatch '\A20[0-9]{2}\z') { throw 'RevitYear invalido em Directory.Build.props.' }
    $Destino = Join-Path $raiz "artifacts/TrichesDoc-Revit$ano.zip"
}
$Destino = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destino)
$pastaDestino = [IO.Path]::GetDirectoryName($Destino)
[IO.Directory]::CreateDirectory($pastaDestino) | Out-Null

$saida = Join-Path $raiz 'src/TrichesDoc/bin/Release/net48'
if (Test-Path -LiteralPath $saida) { Remove-Item -LiteralPath $saida -Recurse -Force }

$projeto = Join-Path $raiz 'src/TrichesDoc/TrichesDoc.csproj'
& $DotNet build $projeto --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar TrichesDoc.' }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$temporario = Join-Path $pastaDestino ([guid]::NewGuid().ToString('N') + '.zip')
try {
    $zip = [IO.Compression.ZipFile]::Open($temporario, 'Create')
    try {
        $manifesto = Join-Path $PSScriptRoot 'TrichesDoc.addin'
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $manifesto, 'TrichesDoc.addin') | Out-Null
        foreach ($arquivo in Get-ChildItem -LiteralPath $saida -Recurse -File) {
            if ($arquivo.Extension -eq '.pdb') { continue }
            $relativo = $arquivo.FullName.Substring($saida.Length + 1).Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $arquivo.FullName, "TrichesDoc/$relativo") | Out-Null
        }
    }
    finally { $zip.Dispose() }
    if ([IO.File]::Exists($Destino)) {
        $backup = $temporario + '.bak'
        [IO.File]::Replace($temporario, $Destino, $backup)
        [IO.File]::Delete($backup)
    } else {
        [IO.File]::Move($temporario, $Destino)
    }
    Write-Output $Destino
}
finally {
    if ([IO.File]::Exists($temporario)) { [IO.File]::Delete($temporario) }
}
