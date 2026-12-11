# TrichesDoc

Add-in da Triches Engenharia para **Autodesk Revit 2023**, com aba própria para detalhamento de plantas e exportação em PDF e DWG.

## Detalhar uma planta

Em uma planta editável, abra **TrichesDoc → Detalhamento → Detalhar Automático**. Escolha PPCI ou Hidrossanitário, confira as famílias de etiquetas e calcule a prévia. Revise as pendências antes de aplicar ou descartar as tags. [Manual de detalhamento](docs/detalhamento.md)

## Gerar PDFs e DWGs

Abra **TrichesDoc → Exportação → Plotter**. A janela permite voltar a qualquer etapa e mantém as escolhas feitas.

1. **Formatos.** Escolha PDF, DWG ou ambos. Para PDF, escolha arquivos individuais ou um PDF combinado. Para DWG, escolha a configuração do projeto e se deseja mesclar as vistas no desenho.
2. **Conteúdo.** Busque pelo nome ou número e marque as folhas e vistas. O filtro **Itens marcados** reúne a seleção completa.
3. **Nomenclatura.** Revise os nomes dos arquivos selecionados. Se escolheu combinar o PDF, informe também o nome do arquivo combinado.
4. **Exportação.** Escolha a pasta, confira a fila e use as setas para ordenar as páginas. Clique em **Exportar**. O resumo lista as saídas e as falhas. Se o destino já existir, o Plotter preserva o arquivo existente e informa o conflito. Quando o Revit produz arquivos auxiliares para um DWG, o conjunto fica em uma subpasta com o nome escolhido.

### Imagens da prancha e do selo

Ao exportar uma prancha com imagens, o Plotter incorpora os pixels como objetos OLE no DWG. Imagens grandes são divididas em faixas contíguas que preservam a resolução e a posição na folha. O cliente pode abrir o desenho em outro computador sem receber os PNGs do selo ou da prancha. Para enviar um único desenho quando a folha também contém vistas, marque **Mesclar vistas no DWG**.

A incorporação usa o **AutoCAD completo 2023 para Windows** na máquina de quem exporta. O TrichesDoc abre uma instância em segundo plano para gravar o DWG, reabre o arquivo e confere os pixels e a posição de cada imagem. O cliente só recebe o desenho e pode abri-lo em um aplicativo que exiba objetos OLE. A transparência das imagens é composta sobre fundo branco.

Ao terminar, o Plotter mostra quantos PDFs e DWGs foram gravados na pasta escolhida. Se faltar uma imagem ou algum arquivo falhar, o resumo identifica o primeiro erro e indica o log do dia em `%APPDATA%\TrichesDoc\logs`, com o resultado de cada arquivo. PDFs e desenhos exportados sem imagens usam o exportador do Revit diretamente.

## Compilar e instalar

Para compilar, use Windows x64 com Revit 2023, AutoCAD 2023 e SDK .NET 8. As janelas de detalhamento usam o runtime Microsoft Edge WebView2. O projeto referencia as DLLs locais da Autodesk e compila para .NET Framework 4.8. Para instalações em outras pastas, defina `RevitDir` e `AutoCADDir` antes do build.

```powershell
dotnet build TrichesDoc.sln -c Release
dotnet test tests/TrichesDoc.Core.Tests -c Release
node --test tests/ui/*.test.mjs
.\tools\empacotar.ps1
```

Com o Revit fechado, extraia **o conteúdo** de `artifacts/TrichesDoc-Revit2023.zip` em `%APPDATA%\Autodesk\Revit\Addins\2023\`. A pasta deve conter `TrichesDoc.addin` e, ao lado dele, `TrichesDoc\TrichesDoc.dll`. Abra o Revit e procure a aba **TrichesDoc**.

O detalhamento veio da revisão `d78f3bc` do TrichesMEP, que inclui os modos PPCI e Hidrossanitário. A instalação do TrichesDoc é independente. Versões anteriores do TrichesMEP ainda exibem o botão original. [Origem do detalhamento](https://github.com/dudutriches/TrichesMEP/commit/d78f3bc0d1dd2fc7b8dd98a3678ed03eff4d8d07)
