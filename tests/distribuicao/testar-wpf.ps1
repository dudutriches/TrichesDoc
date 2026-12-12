# Executar no Windows PowerShell 5.1 em STA, sem abrir janelas nem carregar o Revit.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$projeto = Join-Path $PSScriptRoot '../../src/TrichesDoc'
$pasta = Join-Path $projeto 'Plotagem'
$recursos = ([xml][IO.File]::ReadAllText((Join-Path $projeto 'TrichesDoc.csproj'))).Project.ItemGroup.EmbeddedResource

foreach ($nome in 'JanelaPlotter', 'EditorPerfisNome') {
    $identificador = "TrichesDoc.Plotagem.$nome.xaml"
    if (!($recursos | Where-Object { $_.LogicalName -ceq $identificador -and $_.Include -eq "Plotagem\$nome.xaml" })) {
        throw "Recurso ausente do projeto: $identificador"
    }
    $arquivo = [IO.File]::OpenRead((Join-Path $pasta "$nome.xaml"))
    try { $raiz = [Windows.Markup.XamlReader]::Load($arquivo) }
    finally { $arquivo.Dispose() }

    try {
        # As duas janelas procuram controles por nome em tempo de execucao.
        $fontes = Get-ChildItem -LiteralPath $pasta -Filter "$nome*.cs"
        $codigo = (Get-Content -LiteralPath $fontes.FullName -Raw -Encoding UTF8) -join [Environment]::NewLine
        $chamadas = [regex]::Matches($codigo, '(?:Controle|Obter)<(\w+)>\("(\w+)"\)')
        if (!$chamadas.Count -or !$codigo.Contains($identificador)) { throw "Confira o carregamento de $identificador" }
        foreach ($chamada in $chamadas) {
            $tipo = $chamada.Groups[1].Value
            $id = $chamada.Groups[2].Value
            $controle = $raiz.FindName($id)
            if (!$controle -or $controle.GetType().Name -cne $tipo) { throw "Esperado $tipo $id em $identificador" }
        }
        if ($nome -eq 'JanelaPlotter') {
            foreach ($tema in 'PaletaClara', 'PaletaEscura') {
                $paleta = $raiz.Resources[$tema]
                $raiz.Resources.MergedDictionaries.Add($paleta)
                $cores = foreach ($formato in 'Pdf', 'Dwg', 'Ifc', 'Imagem', 'Excel') {
                    $opcao = $raiz.FindName($formato)
                    if ($opcao -isnot [Windows.Controls.CheckBox]) { throw "Seletor ausente: $formato" }
                    [void]$opcao.ApplyTemplate()
                    $tom = $opcao.Template.FindName('Tom', $opcao)
                    $opcao.IsChecked = $false
                    if ($tom.Opacity -ne 0) { throw "Fundo ativo com $formato desmarcado em $tema" }
                    $opcao.IsChecked = $true
                    if ($tom.Opacity -le 0 -or !$tom.Background -or $tom.Background -ne $paleta["Cor$formato"]) {
                        throw "Fundo incorreto ao marcar $formato em $tema"
                    }
                    $tom.Background.Color.ToString()
                }
                if (@($cores | Sort-Object -Unique).Count -ne 5) { throw "Formatos com a mesma cor em $tema" }
                $raiz.Resources.MergedDictionaries.Clear()
            }
        }
        "$identificador carregado. $($chamadas.Count) referencias a controles conferidas."
    } finally {
        if ($raiz -is [Windows.Window]) { $raiz.Close() }
    }
}
