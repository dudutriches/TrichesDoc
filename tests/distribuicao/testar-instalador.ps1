# Executa o instalador e o desinstalador sem tocar no perfil de suplementos ou no registro do usuario.
param([Parameter(Mandatory)][string]$Exe, [string]$PastaEnsaio = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
$exe = (Get-Item -LiteralPath $Exe).FullName
$perfil = [IO.Directory]::CreateDirectory((Join-Path $PastaEnsaio ('trichesdoc-teste-' + [guid]::NewGuid().ToString('N')))).FullName
$addins = [IO.Directory]::CreateDirectory((Join-Path $perfil 'Autodesk\Revit\Addins\2023')).FullName
$manifesto = Join-Path $addins 'TrichesDoc.addin'
$desinstalador = Join-Path $perfil 'Instalador-Revit2023\Desinstalar.exe'
$outro = Join-Path $addins 'Vizinho.addin'
[IO.File]::WriteAllText($outro, '<RevitAddIns/>')

function Rodar([string]$Programa) {
    $processo = Start-Process -FilePath $Programa -ArgumentList ('/S /TESTE="' + $perfil + '"') -Wait -PassThru -WindowStyle Hidden
    return $processo.ExitCode
}
function Validar([bool]$Condicao, [string]$Erro) { if (!$Condicao) { throw "$Erro ($perfil)" } }

Validar ((Rodar $exe) -eq 0) 'Falha na primeira instalacao'
$registro = [xml][IO.File]::ReadAllText($manifesto)
$dll = Join-Path $addins $registro.RevitAddIns.AddIn.Assembly
$hash = (Get-FileHash -LiteralPath $dll).Hash
Validar ([Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString() -eq (Get-Item $exe).VersionInfo.FileVersion) 'Versao incorreta'
Validar ((Rodar $exe) -eq 0) 'Reinstalacao falhou'
Validar ((Get-FileHash -LiteralPath $dll).Hash -eq $hash) 'A reinstalacao alterou o binario'
Validar ((Rodar $desinstalador) -eq 0 -and !(Test-Path -LiteralPath $manifesto) -and !(Test-Path -LiteralPath $dll)) 'Desinstalacao falhou'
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
} finally { $trava.Dispose() }
Validar ((Rodar $desinstalador) -eq 0 -and !(Test-Path -LiteralPath $dll)) 'Remocao apos migracao falhou'
Validar (!(Test-Path -LiteralPath $desinstalador)) 'Desinstalador nao foi removido na repeticao'
Validar ([IO.File]::ReadAllText($extra) -ceq 'conservar') 'Arquivo extra removido'

[IO.File]::WriteAllText($manifesto, '<RevitAddIns><AddIn Type="Application"><Name>Outro</Name></AddIn></RevitAddIns>')
$anterior = (Get-FileHash -LiteralPath $manifesto).Hash
Validar ((Rodar $exe) -ne 0) 'Conflito de identidade aceito'
Validar ((Get-FileHash -LiteralPath $manifesto).Hash -eq $anterior) 'Manifesto de terceiro alterado'
"Instalacao, reinstalacao, rollback, migracao, conflito e desinstalacao verificados em $perfil."
