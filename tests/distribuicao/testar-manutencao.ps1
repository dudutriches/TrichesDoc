# Mesmo script usado pelo instalador NSIS. Todos os arquivos do produto sao textos de ensaio.
$ErrorActionPreference = 'Stop'
$tools = Join-Path $PSScriptRoot '../../tools'
$temporaria = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$pasta = Join-Path $temporaria ('trichesdoc-ci-' + [guid]::NewGuid().ToString('N'))
$perfil = Join-Path $pasta ('trichesdoc-teste-' + [guid]::NewGuid().ToString('N'))
$scriptManutencao = Join-Path $pasta 'Manutencao.ps1'
$props = ([xml][IO.File]::ReadAllText((Join-Path $tools '../Directory.Build.props'))).Project.PropertyGroup
$ano = $props.RevitYear
$manifesto = Join-Path $perfil "Autodesk\Revit\Addins\$ano\TrichesDoc.addin"

try {
    [void][IO.Directory]::CreateDirectory($perfil)
    Copy-Item -LiteralPath (Join-Path $tools 'distribuicao/Manutencao.ps1'), (Join-Path $tools 'TrichesDoc.addin') -Destination $pasta
    [IO.File]::WriteAllText((Join-Path $pasta 'Desinstalar.exe'), 'desinstalador simulado')
    $arquivos = foreach ($nome in 'TrichesDoc.dll', 'TrichesDoc.Core.dll', 'cad\TrichesDoc.Cad.dll') {
        $arquivo = Join-Path $pasta "produto\$nome"
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($arquivo))
        [IO.File]::WriteAllText($arquivo, $nome)
        @{ caminho = $nome; sha256 = (Get-FileHash -LiteralPath $arquivo).Hash }
    }
    @{ versao = $props.Version; arquivos = $arquivos } | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath (Join-Path $pasta 'pacote.json') -Encoding UTF8

    & $scriptManutencao -RevitYear $ano -Operacao Instalar -PerfilTeste $perfil
    $relativo = ([xml][IO.File]::ReadAllText($manifesto)).RevitAddIns.AddIn.Assembly
    $dll = Join-Path (Split-Path -Parent $manifesto) $relativo
    if ([IO.File]::ReadAllText($dll) -cne 'TrichesDoc.dll') { throw 'Manifesto aponta para a DLL errada.' }

    $dllArquivo = Join-Path $pasta 'produto\TrichesDoc.dll'
    [IO.File]::WriteAllText($dllArquivo, 'TrichesDoc.dll v2-falha')
    $arquivosFalha = foreach ($nome in 'TrichesDoc.dll', 'TrichesDoc.Core.dll', 'cad\TrichesDoc.Cad.dll') {
        @{ caminho = $nome; sha256 = (Get-FileHash -LiteralPath (Join-Path $pasta "produto\$nome")).Hash }
    }
    @{ versao = $props.Version; arquivos = $arquivosFalha } | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath (Join-Path $pasta 'pacote.json') -Encoding UTF8
    $trava = [IO.File]::Open($manifesto, 'Open', 'Read', 'Read')
    try {
        try {
            & $scriptManutencao -RevitYear $ano -Operacao Instalar -PerfilTeste $perfil
            throw 'Atualizacao aceitou manifesto travado.'
        } catch {
            if ($_.Exception.Message -eq 'Atualizacao aceitou manifesto travado.') { throw }
        }
    } finally { $trava.Dispose() }
    if (([xml][IO.File]::ReadAllText($manifesto)).RevitAddIns.AddIn.Assembly -ne $relativo) { throw 'Rollback nao preservou o manifesto anterior.' }
    $pastasAddins = @(Get-ChildItem -LiteralPath (Split-Path -Parent $manifesto) -Directory -Force | Select-Object -ExpandProperty Name)
    if ($pastasAddins.Count -ne 1 -or $pastasAddins[0] -ne (Split-Path -Parent $relativo)) {
        throw "Rollback deixou pastas residuais em Addins: $($pastasAddins -join ', ')"
    }

    [IO.File]::WriteAllText($dllArquivo, 'TrichesDoc.dll v2')
    $arquivosV2 = foreach ($nome in 'TrichesDoc.dll', 'TrichesDoc.Core.dll', 'cad\TrichesDoc.Cad.dll') {
        @{ caminho = $nome; sha256 = (Get-FileHash -LiteralPath (Join-Path $pasta "produto\$nome")).Hash }
    }
    @{ versao = $props.Version; arquivos = $arquivosV2 } | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath (Join-Path $pasta 'pacote.json') -Encoding UTF8
    & $scriptManutencao -RevitYear $ano -Operacao Instalar -PerfilTeste $perfil
    $relativoV2 = ([xml][IO.File]::ReadAllText($manifesto)).RevitAddIns.AddIn.Assembly
    if ($relativoV2 -eq $relativo) { throw 'Atualizacao nao trocou a pasta ativa.' }
    $dllV2 = Join-Path (Split-Path -Parent $manifesto) $relativoV2
    if ([IO.File]::ReadAllText($dllV2) -cne 'TrichesDoc.dll v2') { throw 'Atualizacao gravou conteudo incorreto.' }
    $residuosBak = @(Get-ChildItem -LiteralPath (Split-Path -Parent $manifesto) -Filter '*.bak' -File -Force)
    if ($residuosBak.Count -gt 0) { throw "Atualizacao deixou arquivos .bak: $($residuosBak.Name -join ', ')" }

    [IO.File]::WriteAllText($dllV2, 'conteudo alterado')
    try {
        & $scriptManutencao -RevitYear $ano -Operacao Desinstalar -PerfilTeste $perfil
        throw 'Desinstalacao aceitou uma DLL modificada.'
    } catch {
        if ($_.Exception.Message -notlike 'Arquivo modificado,*') { throw }
    }
    if (!(Test-Path -LiteralPath $manifesto) -or [IO.File]::ReadAllText($dllV2) -cne 'conteudo alterado') {
        throw 'A recusa em desinstalar alterou a instalacao.'
    }
    [IO.File]::WriteAllText($dllV2, 'TrichesDoc.dll v2')
    & $scriptManutencao -RevitYear $ano -Operacao Desinstalar -PerfilTeste $perfil
    if ((Test-Path -LiteralPath $manifesto) -or (Test-Path -LiteralPath $dllV2)) { throw 'Desinstalacao incompleta.' }
    'Instalacao, protecao de arquivos alterados e desinstalacao verificadas em perfil temporario.'
} finally {
    $alvo = [IO.Path]::GetFullPath($pasta)
    if ([IO.Path]::GetDirectoryName($alvo) -eq $temporaria -and [IO.Path]::GetFileName($alvo) -match '^trichesdoc-ci-[a-f0-9]{32}$' -and [IO.Directory]::Exists($alvo)) {
        Remove-Item -LiteralPath $alvo -Recurse -Force
    }
}
