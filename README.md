# TrichesDoc

Add-in da Triches Engenharia para **Autodesk Revit 2023**, com aba própria para detalhamento de plantas e exportação de documentos do projeto.

## Instalar no Revit 2023

**[Baixar TrichesDoc 1.0.4 para Revit 2023 · Windows x64](https://github.com/dudutriches/TrichesDoc/releases/download/v1.0.4/TrichesDoc-1.0.4-Revit2023-x64.exe)**

Feche o Revit, execute **TrichesDoc-1.0.4-Revit2023-x64.exe** e abra o Revit 2023 novamente. Se você já usa a versão 1.0.0, 1.0.1, 1.0.2 ou 1.0.3, pode instalar por cima com a mesma conta do Windows. A aba **TrichesDoc** carrega na próxima abertura. Se faltar o Microsoft Edge WebView2, o instalador precisa de internet para obtê-lo.

A versão 1.0.4 padroniza os popovers de ajuda, descarta os arquivos `.pcp` nos DWGs, direciona para subpastas `PDF`/`DWG` existentes e inicia o seletor de destino na pasta do `.rvt` salvo, além das correções de estabilidade e das dicas **ⓘ** da Plotter e do Detalhamento. Na Plotter, use **Configuração DWG → Cores da vista (RGB)** para preservar as cores dos filtros em projetos de PPCI. A seleção automática continua preferindo o Padrão UnMEP.

Consulte a [publicação no GitHub](https://github.com/dudutriches/TrichesDoc/releases/tag/v1.0.4) para conferir o arquivo `SHA256SUMS.txt` ou veja o [histórico de mudanças](CHANGELOG.md) para comparar as versões.

## Detalhar uma planta

Em uma planta editável, abra **TrichesDoc → Detalhamento → Detalhar Automático**. Escolha PPCI ou Hidrossanitário, confira as famílias de etiquetas e calcule a prévia. Revise as pendências antes de aplicar ou descartar as tags. [Manual de detalhamento](docs/detalhamento.md)

## Exportar com a Plotter

Abra **TrichesDoc → Exportação → Plotter** e siga as quatro etapas.

1. **Formatos.** Selecione PDF, DWG, IFC, imagem ou Excel. O fundo e o ícone assumem a cor do formato escolhido. Em **Configurações → Regras de exportação**, defina as opções que quer reutilizar e clique em **Salvar**. As escolhas rápidas de PDF e DWG na tela de formatos valem para o lote.
2. **Conteúdo.** Marque as folhas, vistas e tabelas. Use a busca e **Filtrar tipos** para reduzir a lista. As colunas de formato permitem escolher saídas diferentes por item. Para exportar o modelo completo em IFC, marque **IFC do projeto**.
3. **Nomenclatura.** No modelo livre das pranchas, `POS-{Número} - {Nome}` produz, por exemplo, `POS-H01 - Térreo.pdf`. Em **Configurações → Padrões de nome**, crie um perfil com texto, separadores e parâmetros do Revit. Os perfis podem ser importados e exportados em JSON. Confira a prévia, edite uma linha ou use **Restaurar nome**.
4. **Exportação.** Escolha a pasta e a ordem das páginas. Use as setas, arraste uma linha ou ordene por número. Confira os totais por formato no rodapé e clique em **Ver arquivos** para revisar os nomes previstos. Clique em **Exportar** para acompanhar cada saída. A fila permite interromper entre arquivos, retomar, repetir falhas e abrir a pasta. Se um destino já existir, a Plotter preserva o arquivo e identifica o conflito. [Regras por formato](docs/plotter.md)

### Imagens da prancha e do selo

Ao exportar uma prancha com imagens, o Plotter incorpora os pixels como objetos OLE no DWG. Imagens grandes são divididas em faixas contíguas que preservam a resolução e a posição na folha. O cliente pode abrir o desenho em outro computador sem receber os PNGs do selo ou da prancha. Para enviar um único desenho quando a folha também contém vistas, marque **Mesclar vistas no DWG**.

A incorporação usa o **AutoCAD completo 2023 para Windows** na máquina de quem exporta. O TrichesDoc abre uma instância em segundo plano para gravar o DWG, reabre o arquivo e confere os pixels e a posição de cada imagem. O cliente só recebe o desenho e pode abri-lo em um aplicativo que exiba objetos OLE. A transparência das imagens é composta sobre fundo branco.

O registro diário em `%APPDATA%\TrichesDoc\logs` informa o resultado e o caminho de cada saída. PDFs e desenhos sem imagens usam o exportador do Revit diretamente.

Por padrão, o TrichesDoc remove os logs diários com mais de 30 dias dessa pasta. Para ajustar o prazo em dias, defina a variável de ambiente `TRICHESDOC_LOG_DIAS` antes de abrir o Revit. Use `0` para desativar a limpeza.

## Compilar e gerar o instalador

O plugin e o instalador usam a versão definida em `Directory.Build.props`. Para compilar, use Windows x64 com Revit 2023, AutoCAD 2023 e SDK .NET 8. As janelas de detalhamento usam o runtime Microsoft Edge WebView2. O projeto referencia as DLLs locais da Autodesk e compila para .NET Framework 4.8. Para instalações em outras pastas, defina `RevitDir` e `AutoCADDir` antes do build.

```powershell
dotnet build TrichesDoc.sln -c Release
dotnet test tests/TrichesDoc.Core.Tests -c Release
node --test tests/ui/*.test.mjs
.\tools\empacotar.ps1
```

Para gerar o executável de distribuição, use o NSIS 3 e o Evergreen Bootstrapper oficial do Microsoft Edge WebView2. Com `makensis.exe` no PATH, execute os comandos abaixo na raiz do repositório. A saída fica em `artifacts/distribuicao`.

```powershell
.\tools\distribuicao\gerar-instalador.ps1 -Pacote .\artifacts\TrichesDoc-Revit2023.zip -WebView2 .\MicrosoftEdgeWebview2Setup.exe
.\tests\distribuicao\testar-instalador.ps1 -Exe .\artifacts\distribuicao\TrichesDoc-1.0.4-Revit2023-x64.exe -Pacote .\artifacts\TrichesDoc-Revit2023.zip
```

O segundo comando confere o SHA-256, compara os arquivos instalados com o ZIP e testa instalação, reinstalação, migração, reversão de falhas e remoção em um perfil temporário. O ensaio preserva o perfil real de suplementos.

Em cada PR, o GitHub Actions executa os testes do núcleo com cobertura, os da interface WebView2, o carregamento dos recursos WPF nos dois temas e o ensaio de manutenção com arquivos simulados. Também verifica a sintaxe dos scripts no Windows PowerShell 5.1 e usa o PSScriptAnalyzer quando disponível. A compilação com as DLLs da Autodesk e o ensaio do instalador real são locais.

O detalhamento veio da revisão `d78f3bc` do TrichesMEP, que inclui os modos PPCI e Hidrossanitário. A instalação do TrichesDoc é independente. Versões anteriores do TrichesMEP ainda exibem o botão original. [Origem do detalhamento](https://github.com/dudutriches/TrichesMEP/commit/d78f3bc0d1dd2fc7b8dd98a3678ed03eff4d8d07)
