# Windows PowerShell 5.1. O NSIS extrai os recursos ao lado deste script.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('\A20[0-9]{2}\z')][string]$RevitYear,
    [ValidateSet('Instalar','Desinstalar')][string]$Operacao = 'Instalar',
    [string]$PerfilTeste
)
$ErrorActionPreference = 'Stop'

function ConferirRedirecionamento([string]$Caminho) {
    for ($p = [IO.Path]::GetFullPath($Caminho); $p; $p = [IO.Path]::GetDirectoryName($p)) {
        if ((Test-Path -LiteralPath $p) -and ((Get-Item -Force -LiteralPath $p).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Caminho redirecionado: $p"
        }
    }
}

function LerManifesto([string]$Arquivo) {
    $xml = [xml][IO.File]::ReadAllText($Arquivo)
    $addin = $xml.RevitAddIns.AddIn
    if (@($addin).Count -ne 1 -or $addin.AddInId -ne $id -or $addin.Name -ne 'TrichesDoc' -or
        $addin.Type -ne 'Application' -or $addin.FullClassName -ne 'TrichesDoc.App') {
        throw "O manifesto existente pertence a outro suplemento: $Arquivo"
    }
    return $xml
}

function ConferirArquivos([string]$Pasta) {
    foreach ($item in $pacote.arquivos) {
        $alvo = Join-Path $Pasta $item.caminho
        ConferirRedirecionamento $alvo
        if ((Get-FileHash -LiteralPath $alvo).Hash -ne $item.sha256) { throw "Arquivo divergente: $alvo" }
    }
}

function TemWebView2 {
    $produto = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    foreach ($base in 'HKLM:\SOFTWARE\WOW6432Node', 'HKLM:\SOFTWARE', 'HKCU:\SOFTWARE') {
        $versao = (Get-ItemProperty -LiteralPath "$base\Microsoft\EdgeUpdate\Clients\$produto" -Name pv -ErrorAction SilentlyContinue).pv
        if ($versao -and $versao -ne '0.0.0.0') { return $true }
    }
    return $false
}

function PublicarRegistro {
    $chave = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($chaveRemocao)
    try {
        $chave.SetValue('DisplayName', "TrichesDoc (Revit $RevitYear)")
        $chave.SetValue('DisplayVersion', $pacote.versao)
        $chave.SetValue('Publisher', 'Triches Engenharia')
        $chave.SetValue('UninstallString', ('"' + $desinstalador + '"'))
        $chave.SetValue('NoModify', 1, 'DWord')
        $chave.SetValue('NoRepair', 1, 'DWord')
    } finally { $chave.Dispose() }
}

function SalvarRegistro {
    $chave = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($chaveRemocao)
    if (!$chave) { return $null }
    try {
        $dados = @{}
        foreach ($nome in $chave.GetValueNames()) {
            $dados[$nome] = @{ Valor = $chave.GetValue($nome, $null, 'DoNotExpandEnvironmentNames'); Tipo = $chave.GetValueKind($nome) }
        }
        return $dados
    } finally { $chave.Dispose() }
}

function RestaurarRegistro($Anterior) {
    if ($null -eq $Anterior) {
        [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($chaveRemocao, $false)
        return
    }
    $chave = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($chaveRemocao)
    try {
        foreach ($nome in 'DisplayName','DisplayVersion','Publisher','UninstallString','NoModify','NoRepair') {
            if ($Anterior.ContainsKey($nome)) { $chave.SetValue($nome, $Anterior[$nome].Valor, $Anterior[$nome].Tipo) }
            else { $chave.DeleteValue($nome, $false) }
        }
    } finally { $chave.Dispose() }
}

$id = '4D38CF44-3A9B-4276-A056-154BA8315F16'
$perfil = [Environment]::GetFolderPath('ApplicationData')
$manutencao = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) "TrichesDoc\Instalador-Revit$RevitYear"
$chaveRemocao = "Software\Microsoft\Windows\CurrentVersion\Uninstall\TrichesDoc-Revit$RevitYear"
$pastaAddins = "Autodesk\Revit\Addins\$RevitYear"
$comum = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) $pastaAddins
if ($PerfilTeste) {
    $perfil = [IO.Path]::GetFullPath($PerfilTeste)
    if ([IO.Path]::GetFileName($perfil) -notmatch '^trichesdoc-teste-[a-f0-9]{32}$' -or !(Test-Path -LiteralPath $perfil -PathType Container)) {
        throw 'O ensaio precisa de uma pasta existente trichesdoc-teste- seguida de um GUID.'
    }
    $comum = $null
    $manutencao = Join-Path $perfil "Instalador-Revit$RevitYear"
}
$desinstalador = Join-Path $manutencao 'Desinstalar.exe'
$addins = Join-Path $perfil $pastaAddins
$manifesto = Join-Path $addins 'TrichesDoc.addin'
$indice = Join-Path $PSScriptRoot 'pacote.json'
$pacote = Get-Content -LiteralPath $indice -Raw | ConvertFrom-Json
if ($pacote.versao -notmatch '^\d+\.\d+\.\d+$') { throw 'Versao de pacote invalida.' }
$pastaVersao = 'TrichesDoc-' + $pacote.versao + '-' + (Get-FileHash -LiteralPath $indice).Hash.Substring(0,12).ToLowerInvariant()
$destino = Join-Path $addins $pastaVersao
$assembly = $pastaVersao + '\TrichesDoc.dll'
$nomes = @{}
foreach ($item in $pacote.arquivos) {
    if ($item.caminho -notmatch '^[\w .-]+(\\[\w .-]+)*$' -or $item.caminho -match '(^|\\)(\.{1,2}|[^\\]*[ .])(\\|$)' -or
        $nomes.ContainsKey($item.caminho) -or $item.sha256 -notmatch '^[a-f0-9]{64}$') { throw 'Arquivo invalido no indice.' }
    $nomes[$item.caminho] = $true
}
if (!$nomes.ContainsKey('TrichesDoc.dll') -or !$nomes.ContainsKey('cad\TrichesDoc.Cad.dll')) {throw 'Pacote incompleto.'}

$trava = [Threading.Mutex]::new($false,"Local\TrichesDoc.Instalador.Revit$RevitYear")
$obtida = $false
$stage = $null
$temporario = $null
try {
    try { $obtida = $trava.WaitOne(0) } catch [Threading.AbandonedMutexException] { $obtida = $true }
    if (!$obtida) { throw 'Outra operacao do instalador do TrichesDoc esta em andamento.' }
    ConferirRedirecionamento $manifesto
    ConferirRedirecionamento $destino
    ConferirRedirecionamento $desinstalador
    $atual = $null
    if (Test-Path -LiteralPath $manifesto) { $atual = (LerManifesto $manifesto).RevitAddIns.AddIn.Assembly }

    if ($Operacao -eq 'Desinstalar') {
        if ($atual -and $atual -ne $assembly) { throw 'Outra versao do TrichesDoc esta ativa. Use o desinstalador correspondente.' }
        if (!$PerfilTeste -and (Get-Process -Name Revit -ErrorAction SilentlyContinue)) { throw 'Feche o Revit para desinstalar o TrichesDoc.' }
        # Apaga somente o que este pacote instalou; arquivos do usuario permanecem na pasta.
        foreach ($item in $pacote.arquivos) {
            $alvo = Join-Path $destino $item.caminho
            ConferirRedirecionamento $alvo
            if ((Test-Path -LiteralPath $alvo) -and (Get-FileHash -LiteralPath $alvo).Hash -ne $item.sha256) {
                throw "Arquivo modificado, desinstalacao interrompida: $alvo"
            }
        }
        if ($atual) { [IO.File]::Delete($manifesto) }
        foreach ($item in $pacote.arquivos) {
            $alvo = Join-Path $destino $item.caminho
            if ([IO.File]::Exists($alvo)) { [IO.File]::Delete($alvo) }
        }
        $pastas = foreach ($item in $pacote.arquivos) {
            $p = [IO.Path]::GetDirectoryName((Join-Path $destino $item.caminho))
            while ($p.Length -ge $destino.Length) { $p; $p = [IO.Path]::GetDirectoryName($p) }
        }
        foreach ($p in ($pastas | Sort-Object -Unique -Descending)) {
            if ([IO.Directory]::Exists($p) -and ![IO.Directory]::GetFileSystemEntries($p).Length) { [IO.Directory]::Delete($p) }
        }
        if (!$PerfilTeste) {
            $registroAnterior = SalvarRegistro
            [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($chaveRemocao, $false)
        }
        try {
            if (Test-Path -LiteralPath $desinstalador) { [IO.File]::Delete($desinstalador) }
        } catch {
            if (!$PerfilTeste) { RestaurarRegistro $registroAnterior }
            throw
        }
        if ([IO.Directory]::Exists($manutencao) -and ![IO.Directory]::GetFileSystemEntries($manutencao).Length) { [IO.Directory]::Delete($manutencao) }
    } else {
        foreach ($dir in @($addins,$comum)) {
            if (!$dir -or !(Test-Path -LiteralPath $dir)) { continue }
            foreach ($outro in Get-ChildItem -LiteralPath $dir -Filter '*.addin' -File) {
                if ($outro.FullName -ne $manifesto -and [IO.File]::ReadAllText($outro.FullName) -match $id) {
                    throw "O TrichesDoc ja esta registrado por outro manifesto: $($outro.FullName)"
                }
            }
        }
        if (!$PerfilTeste -and !(TemWebView2)) {
            $web = Join-Path $PSScriptRoot 'WebView2Runtime.exe'
            $assinatura = Get-AuthenticodeSignature -LiteralPath $web
            if ($assinatura.Status -ne 'Valid' -or $assinatura.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
                throw 'Falha na verificacao do instalador Microsoft do WebView2.'
            }
            $resultado = Start-Process -FilePath $web -ArgumentList '/silent /install' -WindowStyle Hidden -Wait -PassThru
            if (!(TemWebView2)) { throw "Falha ao instalar o WebView2 (codigo $($resultado.ExitCode)). Verifique a conexao com a Internet." }
        }
        [void][IO.Directory]::CreateDirectory($addins)
        $criouDestino = $false
        if (!(Test-Path -LiteralPath $destino)) {
            $stage = Join-Path $addins ('.trichesdoc-' + [guid]::NewGuid().ToString('N'))
            [void][IO.Directory]::CreateDirectory($stage)
            foreach ($item in $pacote.arquivos) {
                $alvo = Join-Path $stage $item.caminho
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($alvo))
                [IO.File]::Copy((Join-Path (Join-Path $PSScriptRoot 'produto') $item.caminho), $alvo)
            }
            ConferirArquivos $stage
            [IO.Directory]::Move($stage, $destino)
            $stage = $null
            $criouDestino = $true
        } else { ConferirArquivos $destino }
        # O manifesto e a ultima troca: uma falha ao instalar o desinstalador ou
        # seu registro deixa a versao anterior ativa e a manutencao recuperavel.
        [void][IO.Directory]::CreateDirectory($manutencao)
        $novoExe = Join-Path $manutencao ([guid]::NewGuid().ToString('N') + '.tmp')
        $exeAnterior = Join-Path $manutencao ([guid]::NewGuid().ToString('N') + '.bak')
        $trocouExe = $false
        $tentouRegistro = $false
        $manifestoAnterior = $null
        try {
            [IO.File]::Copy((Join-Path $PSScriptRoot 'Desinstalar.exe'), $novoExe)
            if (Test-Path -LiteralPath $desinstalador) { [IO.File]::Replace($novoExe, $desinstalador, $exeAnterior) }
            else { [IO.File]::Move($novoExe, $desinstalador) }
            $trocouExe = $true
            if (!$PerfilTeste) {
                $registroAnterior = SalvarRegistro
                $tentouRegistro = $true
                PublicarRegistro
            }
            if ($atual -ne $assembly) {
                $xml = LerManifesto (Join-Path $PSScriptRoot 'TrichesDoc.addin')
                $xml.RevitAddIns.AddIn.Assembly = $assembly
                $temporario = Join-Path $addins ('.trichesdoc-' + [guid]::NewGuid().ToString('N') + '.tmp')
                $xml.Save($temporario)
                if ($atual) {
                    $manifestoAnterior = Join-Path $addins ('.trichesdoc-' + [guid]::NewGuid().ToString('N') + '.bak')
                    [IO.File]::Replace($temporario, $manifesto, $manifestoAnterior)
                }
                else { [IO.File]::Move($temporario, $manifesto) }
            }
        } catch {
            try {
                if ($trocouExe) {
                    if ([IO.File]::Exists($exeAnterior)) { [IO.File]::Replace($exeAnterior, $desinstalador, $novoExe) }
                    else { [IO.File]::Delete($desinstalador) }
                }
            } finally {
                try { if ($tentouRegistro) { RestaurarRegistro $registroAnterior } }
                finally {
                    if ($criouDestino -and [IO.Directory]::Exists($destino) -and
                        [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($destino)) -eq [IO.Path]::GetFullPath($addins)) {
                        Remove-Item -LiteralPath $destino -Recurse -Force
                    }
                }
            }
            throw
        } finally {
            if ([IO.File]::Exists($novoExe)) { [IO.File]::Delete($novoExe) }
            if ($manifestoAnterior -and [IO.File]::Exists($manifestoAnterior)) { [IO.File]::Delete($manifestoAnterior) }
        }
        if ([IO.File]::Exists($exeAnterior)) { [IO.File]::Delete($exeAnterior) }
    }
} finally {
    if ($stage -and [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($stage)) -eq $addins -and [IO.Path]::GetFileName($stage) -match '^\.trichesdoc-[a-f0-9]{32}$') { Remove-Item -LiteralPath $stage -Recurse -Force }
    if ($temporario -and [IO.File]::Exists($temporario)) { [IO.File]::Delete($temporario) }
    if ($obtida) { $trava.ReleaseMutex() }
    $trava.Dispose()
}
