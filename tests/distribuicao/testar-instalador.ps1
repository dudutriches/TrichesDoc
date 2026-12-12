# Executa o instalador e o desinstalador sem tocar no perfil de suplementos ou no registro do usuario.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$PastaEnsaio = [IO.Path]::GetTempPath(),
    [string]$Pacote
)
$ErrorActionPreference = 'Stop'
$exe = (Get-Item -LiteralPath $Exe).FullName
if ($Pacote) {
    $Pacote = (Get-Item -LiteralPath $Pacote).FullName
    $somas = Join-Path (Split-Path -Parent $exe) 'SHA256SUMS.txt'
    $esperada = (Get-FileHash -LiteralPath $exe).Hash + '  ' + [IO.Path]::GetFileName($exe)
    if ([IO.File]::ReadAllText($somas).Trim() -ne $esperada) { throw 'SHA256SUMS.txt difere do instalador.' }
}
$perfil = [IO.Directory]::CreateDirectory((Join-Path $PastaEnsaio ('trichesdoc-teste-' + [guid]::NewGuid().ToString('N')))).FullName
$ano = ([xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Directory.Build.props'))).Project.PropertyGroup.RevitYear
if ($ano -notmatch '\A20[0-9]{2}\z') { throw 'RevitYear invalido em Directory.Build.props.' }
$addins = [IO.Directory]::CreateDirectory((Join-Path $perfil "Autodesk\Revit\Addins\$ano")).FullName
$manifesto = Join-Path $addins 'TrichesDoc.addin'
$desinstalador = Join-Path $perfil "Instalador-Revit$ano\Desinstalar.exe"
$outro = Join-Path $addins 'Vizinho.addin'
[IO.File]::WriteAllText($outro, '<RevitAddIns/>')

function Rodar([string]$Programa) {
    $processo = Start-Process -FilePath $Programa -ArgumentList ('/S /TESTE="' + $perfil + '"') -Wait -PassThru -WindowStyle Hidden
    return $processo.ExitCode
}
function Desinstalar([string]$Programa) {
    $copiaLocal = Join-Path $perfil ('desinstalar-' + [guid]::NewGuid().ToString('N') + '.exe')
    [IO.File]::Copy($Programa, $copiaLocal)
    try {
        $p = Start-Process -FilePath $copiaLocal -ArgumentList ('/S /TESTE="' + $perfil + '" _?=' + $perfil) -Wait -PassThru -WindowStyle Hidden
        return $p.ExitCode
    } finally {
        if ([IO.File]::Exists($copiaLocal)) { [IO.File]::Delete($copiaLocal) }
    }
}
function Validar([bool]$Condicao, [string]$Erro) { if (!$Condicao) { throw "$Erro ($perfil)" } }

function Testar-PacoteInstalado([string]$Pasta) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $raiz = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../src/TrichesDoc')).Path
    $obrigatorios = @('TrichesDoc.dll', 'TrichesDoc.Core.dll', 'cad\TrichesDoc.Cad.dll', 'cad\incorporar.scr',
        'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.Wpf.dll', 'Newtonsoft.Json.dll',
        'runtimes\win-x64\native\WebView2Loader.dll')
    $obrigatorios += Get-ChildItem -LiteralPath (Join-Path $raiz 'ui') -Recurse -File |
        ForEach-Object { $_.FullName.Substring($raiz.Length + 1) }
    $obrigatorios += Get-ChildItem -LiteralPath (Join-Path $raiz 'Icons') -File -Filter '*.png' |
        ForEach-Object { 'Icons\' + $_.Name }
    foreach ($item in $obrigatorios) {
        Validar (Test-Path -LiteralPath (Join-Path $Pasta $item) -PathType Leaf) "Arquivo obrigatorio ausente: $item"
    }

    $zip = [IO.Compression.ZipFile]::OpenRead($Pacote)
    try {
        # O manifesto instalado inclui a pasta versionada. As licencas entram no NSIS depois do ZIP.
        $quantidade = 0
        foreach ($arquivo in Get-ChildItem -LiteralPath $Pasta -Recurse -File) {
            $nome = $arquivo.FullName.Substring($Pasta.Length + 1).Replace('\', '/')
            if ($nome.StartsWith('licencas/')) { continue }
            $item = $zip.GetEntry("TrichesDoc/$nome")
            Validar ($null -ne $item) "Arquivo fora do ZIP: $nome"
            $stream = $item.Open()
            try { $sha = (Get-FileHash -InputStream $stream).Hash }
            finally { $stream.Dispose() }
            Validar ((Get-FileHash -LiteralPath $arquivo.FullName).Hash -eq $sha) "Conteudo diferente do ZIP: $nome"
            $quantidade++
        }
        Validar ($quantidade -eq $zip.Entries.Count - 1 -and $null -ne $zip.GetEntry('TrichesDoc.addin')) 'ZIP incompleto ou com arquivos extras'
        "SHA-256 do instalador e $quantidade arquivos do ZIP conferidos."
    } finally { $zip.Dispose() }
}

Validar ((Rodar $exe) -eq 0) 'Falha na primeira instalacao'
$registro = [xml][IO.File]::ReadAllText($manifesto)
$dll = Join-Path $addins $registro.RevitAddIns.AddIn.Assembly
$hash = (Get-FileHash -LiteralPath $dll).Hash
Validar ([Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString() -eq (Get-Item $exe).VersionInfo.FileVersion) 'Versao incorreta'
if ($Pacote) { Testar-PacoteInstalado (Split-Path -Parent $dll) }
Validar ((Rodar $exe) -eq 0) 'Reinstalacao falhou'
Validar ((Get-FileHash -LiteralPath $dll).Hash -eq $hash) 'A reinstalacao alterou o binario'
Validar ((Desinstalar $desinstalador) -eq 0 -and !(Test-Path -LiteralPath $manifesto) -and !(Test-Path -LiteralPath $dll)) 'Desinstalacao falhou'
Validar ([IO.File]::ReadAllText($outro) -ceq '<RevitAddIns/>') 'O suplemento vizinho foi alterado'

# A numeracao oficial comecou em 1.0.0 depois da distribuicao de teste 1.2.2.
$legado = [IO.Directory]::CreateDirectory((Join-Path $addins 'TrichesDoc-1.2.2-anterior')).FullName
$antiga = Join-Path $legado 'TrichesDoc.dll'
[IO.File]::WriteAllText($antiga, 'versao anterior')
$registro.RevitAddIns.AddIn.Assembly = 'TrichesDoc-1.2.2-anterior\TrichesDoc.dll'
$registro.Save($manifesto)
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($desinstalador))
[IO.File]::WriteAllText($desinstalador,'desinstalador anterior')
$antes = (Get-FileHash -LiteralPath $manifesto).Hash
# File.Replace precisa de Delete sharing. O bloqueio simula falha na ativacao
# depois que o novo desinstalador ja foi preparado.
$trava = [IO.File]::Open($manifesto, 'Open', 'Read', 'Read')
try { Validar ((Rodar $exe) -ne 0) 'Falha ao ativar manifesto nao foi reportada' }
finally { $trava.Dispose() }
Validar ((Get-FileHash -LiteralPath $manifesto).Hash -eq $antes) 'Falha alterou o manifesto anterior'
Validar ([IO.File]::ReadAllText($desinstalador) -ceq 'desinstalador anterior') 'Desinstalador anterior nao foi recuperado'
Validar ((Rodar $exe) -eq 0) 'Migracao do manifesto anterior falhou'
Validar (([xml][IO.File]::ReadAllText($manifesto)).RevitAddIns.AddIn.Assembly -ne $registro.RevitAddIns.AddIn.Assembly) 'Manifesto nao atualizado'
Validar ([IO.File]::ReadAllText($antiga) -ceq 'versao anterior') 'Dados da versao anterior alterados'
$extra = Join-Path ([IO.Path]::GetDirectoryName($dll)) 'arquivo-do-usuario.txt'
[IO.File]::WriteAllText($extra, 'conservar')
$copia = Join-Path $perfil 'desinstalador-de-ensaio.exe'
[IO.File]::Copy($desinstalador, $copia)
$trava = [IO.File]::Open($desinstalador, 'Open', 'Read', 'Read')
try {
    # Executa a copia diretamente, para receber o codigo do desinstalador NSIS.
    $argsRemocao = '/S /TESTE="' + $perfil + '" _?=' + $perfil
    $p = Start-Process -FilePath $copia -ArgumentList $argsRemocao -Wait -PassThru -WindowStyle Hidden
    Validar ($p.ExitCode -ne 0 -and (Test-Path -LiteralPath $desinstalador)) 'Erro de exclusao do desinstalador ignorado'
} finally {
    $trava.Dispose()
    if ([IO.File]::Exists($copia)) { [IO.File]::Delete($copia) }
}
Validar ((Desinstalar $desinstalador) -eq 0 -and !(Test-Path -LiteralPath $dll)) 'Remocao apos migracao falhou'
Validar (!(Test-Path -LiteralPath $desinstalador)) 'Desinstalador nao foi removido na repeticao'
Validar ([IO.File]::ReadAllText($extra) -ceq 'conservar') 'Arquivo extra removido'

[IO.File]::WriteAllText($manifesto, '<RevitAddIns><AddIn Type="Application"><Name>Outro</Name></AddIn></RevitAddIns>')
$anterior = (Get-FileHash -LiteralPath $manifesto).Hash
Validar ((Rodar $exe) -ne 0) 'Conflito de identidade aceito'
Validar ((Get-FileHash -LiteralPath $manifesto).Hash -eq $anterior) 'Manifesto de terceiro alterado'
"Instalacao, reinstalacao, rollback, migracao, conflito e desinstalacao verificados em $perfil."
