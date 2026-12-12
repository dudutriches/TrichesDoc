# Compila o EXE NSIS a partir do ZIP gerado por tools/empacotar.ps1.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Pacote,
    [Parameter(Mandatory)][string]$WebView2,
    [string]$CompiladorNsis = 'makensis.exe',
    [string]$Saida
)
$ErrorActionPreference = 'Stop'
if (!$Saida) { $Saida = Join-Path $PSScriptRoot '../../artifacts/distribuicao' }
$runtime = (Get-Item -LiteralPath $WebView2).FullName
$assinatura = Get-AuthenticodeSignature -LiteralPath $runtime
if ($assinatura.Status -ne 'Valid' -or $assinatura.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
    throw 'O bootstrapper WebView2 precisa ter assinatura Microsoft valida.'
}
if ((Get-Item -LiteralPath $runtime).VersionInfo.OriginalFilename -notmatch '^(MicrosoftEdgeUpdateSetup|MicrosoftEdgeWebview2Setup)\.exe$') {
    throw 'Informe o Evergreen Bootstrapper do Microsoft Edge WebView2.'
}
$compilador = (Get-Command $CompiladorNsis -CommandType Application -ErrorAction Stop).Source
$zip = (Get-Item -LiteralPath $Pacote).FullName
$publicacao = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Saida)).FullName
$stage = Join-Path $publicacao ('stage-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $stage)
    $produto = Join-Path $stage 'TrichesDoc'
    $modelo = Join-Path $stage 'TrichesDoc.addin'
    if ((Get-FileHash -LiteralPath $modelo).Hash -ne (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot '../TrichesDoc.addin')).Hash) {
        throw 'O manifesto do ZIP difere do manifesto do repositorio.'
    }
    $versao = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $produto 'TrichesDoc.dll')).Version
    foreach ($rel in 'TrichesDoc.Core.dll','cad/TrichesDoc.Cad.dll') {
        if ([Reflection.AssemblyName]::GetAssemblyName((Join-Path $produto $rel)).Version -ne $versao) {
            throw "Versoes de assembly diferentes no pacote: $rel"
        }
    }
    $props = ([xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Directory.Build.props'))).Project.PropertyGroup
    $esperada = [string]$props.Version
    $ano = [string]$props.RevitYear
    if ($ano -notmatch '\A20[0-9]{2}\z') { throw 'RevitYear invalido em Directory.Build.props.' }
    if ($versao.Revision -ne 0 -or $versao.ToString(3) -ne $esperada) { throw "A versao $versao no ZIP difere de $esperada." }

    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'licencas') -Destination $produto -Recurse
    $arquivos = @(Get-ChildItem -LiteralPath $produto -File -Recurse | Sort-Object FullName | ForEach-Object {
        [ordered]@{ caminho = $_.FullName.Substring($produto.Length + 1); sha256 = (Get-FileHash -LiteralPath $_.FullName).Hash }
    })
    [ordered]@{ versao = $esperada; arquivos = $arquivos } | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath (Join-Path $stage 'pacote.json') -Encoding UTF8
    $nome = "TrichesDoc-$esperada-Revit$ano-x64.exe"
    $temporario = Join-Path $stage $nome
    $parametros = @('/V2', "/DPACOTE=$stage", "/DWEBVIEW2=$runtime", "/DSAIDA=$temporario",
        "/DVERSAO=$esperada", "/DVERSAO_PE=$versao", "/DREVIT_YEAR=$ano", (Join-Path $PSScriptRoot 'TrichesDoc.nsi'))
    & $compilador @parametros
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $temporario -PathType Leaf)) { throw "Falha no NSIS: $LASTEXITCODE" }
    $hash = (Get-FileHash -LiteralPath $temporario).Hash.ToLowerInvariant()
    $exe = Join-Path $publicacao $nome
    Copy-Item -LiteralPath $temporario -Destination $exe -Force
    [IO.File]::WriteAllText((Join-Path $publicacao 'SHA256SUMS.txt'), "$hash  $nome`r`n", [Text.Encoding]::ASCII)
    Get-Item -LiteralPath $exe
} finally {
    $conferida = [IO.Path]::GetFullPath($stage)
    if ([IO.Path]::GetDirectoryName($conferida) -eq $publicacao -and [IO.Path]::GetFileName($conferida) -match '^stage-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $conferida -Recurse -Force
    }
}
