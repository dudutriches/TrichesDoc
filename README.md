# TrichesDoc

Add-in da Triches Engenharia para **Autodesk Revit 2023**, com aba própria para detalhamento de plantas e exportação em PDF e DWG.

## Detalhar uma planta

Em uma planta editável, abra **TrichesDoc → Detalhamento → Detalhar Automático**. Escolha PPCI ou Hidrossanitário, confira as famílias de etiquetas e calcule a prévia. Revise as pendências antes de aplicar ou descartar as tags. [Manual de detalhamento](docs/detalhamento.md)

## Gerar PDFs e DWGs

1. Abra **TrichesDoc → Exportação → Plotter**. Marque as folhas ou vistas imprimíveis pelo nome ou número. Use **Itens marcados** para conferir a seleção completa.
2. Edite os nomes de saída na grade. Para PDF, escolha arquivos individuais ou **Combinar em um PDF**. Use **Mover para cima** e **Mover para baixo** para definir a ordem das páginas.
3. Para DWG, escolha o padrão do Revit ou uma configuração de exportação do projeto. A opção **Mesclar vistas no DWG** controla a exportação das vistas da folha como referências externas.
4. Escolha a pasta e clique em **Exportar**. O resumo lista as saídas e as falhas. Se já existir um destino com o mesmo nome, o Plotter preserva o arquivo existente e informa o conflito. Quando o Revit produz arquivos auxiliares para um DWG, o conjunto fica em uma subpasta com o nome escolhido.

## Compilar e instalar

Use Windows x64 com Revit 2023 instalado e SDK .NET 8. As janelas de detalhamento usam o runtime Microsoft Edge WebView2. O projeto referencia as DLLs locais do Revit e compila para .NET Framework 4.8. Para uma instalação do Revit em outra pasta, defina a variável de ambiente `RevitDir` antes do build.

```powershell
dotnet build TrichesDoc.sln -c Release
dotnet test tests/TrichesDoc.Core.Tests -c Release
node --test tests/ui/*.test.mjs
.\tools\empacotar.ps1
```

Com o Revit fechado, extraia **o conteúdo** de `artifacts/TrichesDoc-Revit2023.zip` em `%APPDATA%\Autodesk\Revit\Addins\2023\`. A pasta deve conter `TrichesDoc.addin` e, ao lado dele, `TrichesDoc\TrichesDoc.dll`. Abra o Revit e procure a aba **TrichesDoc**.

O detalhamento veio da revisão `d78f3bc` do TrichesMEP, que inclui os modos PPCI e Hidrossanitário. A instalação do TrichesDoc é independente. Versões anteriores do TrichesMEP ainda exibem o botão original. [Origem do detalhamento](https://github.com/dudutriches/TrichesMEP/commit/d78f3bc0d1dd2fc7b8dd98a3678ed03eff4d8d07)
