Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"

Name "TrichesDoc ${VERSAO} para Revit ${REVIT_YEAR}"
OutFile "${SAIDA}"
RequestExecutionLevel user
SetCompressor zlib
BrandingText "Triches Engenharia"
VIProductVersion "${VERSAO_PE}"
VIAddVersionKey /LANG=1046 "ProductName" "TrichesDoc"
VIAddVersionKey /LANG=1046 "ProductVersion" "${VERSAO}"
VIAddVersionKey /LANG=1046 "FileVersion" "${VERSAO_PE}"
VIAddVersionKey /LANG=1046 "FileDescription" "Instalador TrichesDoc para Revit ${REVIT_YEAR}"
VIAddVersionKey /LANG=1046 "LegalCopyright" "Triches Engenharia"

!define MUI_WELCOMEPAGE_TITLE "Instalar TrichesDoc ${VERSAO}"
!define MUI_WELCOMEPAGE_TEXT "Detalhamento e exportação de pranchas para Revit ${REVIT_YEAR}.$\r$\n$\r$\nA instalação vale para a sua conta do Windows. Se o Microsoft WebView2 estiver ausente, será necessário acesso à Internet para instalá-lo."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TEXT "Na próxima abertura do Revit ${REVIT_YEAR}, procure a aba TrichesDoc."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "PortugueseBR"

Var Shell
Var PerfilTeste
Var ArgumentosTeste

!macro Iniciar
    SetShellVarContext current
    ${IfNot} ${RunningX64}
        MessageBox MB_ICONSTOP|MB_OK "Este suplemento requer Windows x64." /SD IDOK
        Abort
    ${EndIf}
    SetRegView 64
    System::Call 'kernel32::SetEnvironmentVariable(t "PSModulePath", p 0)i'
    StrCpy $Shell "$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
    ${GetParameters} $0
    ${GetOptions} $0 "/TESTE=" $PerfilTeste
    StrCpy $ArgumentosTeste ""
    ${If} $PerfilTeste != ""
        StrCpy $ArgumentosTeste ' -PerfilTeste "$PerfilTeste"'
    ${EndIf}
!macroend

Function .onInit
    !insertmacro Iniciar
FunctionEnd
Function un.onInit
    !insertmacro Iniciar
FunctionEnd

!macro Recursos
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File "Manutencao.ps1"
    File "${PACOTE}\pacote.json"
!macroend

!macro Executar Operacao
    nsExec::ExecToLog '"$Shell" -NoProfile -NoLogo -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Manutencao.ps1" -RevitYear ${REVIT_YEAR} -Operacao ${Operacao}$ArgumentosTeste'
    Pop $0
    ${If} $0 != "0"
        SetDetailsView show
        MessageBox MB_ICONSTOP|MB_OK "A operação falhou. Consulte os detalhes nesta janela." /SD IDOK
        SetErrorLevel 1
        Abort
    ${EndIf}
!macroend

Section "Instalar"
    ClearErrors
    !insertmacro Recursos
    File "${PACOTE}\TrichesDoc.addin"
    File /oname=WebView2Runtime.exe "${WEBVIEW2}"
    WriteUninstaller "$PLUGINSDIR\Desinstalar.exe"
    SetOutPath "$PLUGINSDIR\produto"
    File /r "${PACOTE}\TrichesDoc\*"
    IfErrors erro
    !insertmacro Executar Instalar
    SetErrorLevel 0
    Goto fim
erro:
    SetErrorLevel 1
    Abort
fim:
SectionEnd

Section "Uninstall"
    ClearErrors
    !insertmacro Recursos
    IfErrors erro_remover
    !insertmacro Executar Desinstalar
    SetErrorLevel 0
    Goto fim_remover
erro_remover:
    SetErrorLevel 1
    Abort
fim_remover:
SectionEnd
