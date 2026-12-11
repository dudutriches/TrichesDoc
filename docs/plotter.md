# Plotter do TrichesDoc 1.0.0

A Plotter usa os exportadores nativos do Revit 2023. Ao abrir, seleciona **Padrão UnMEP** quando esse perfil DWG existe no projeto. Nos demais projetos, seleciona **Padrão do Revit**. Em **Nomenclatura**, o modelo `POS-{Número} - {Nome}` aplica o mesmo padrão aos PDFs individuais e aos DWGs das pranchas. A tabela mostra os nomes antes da exportação.

## Referência funcional do UnMEP

A referência para o Revit 2023 foi o assembly `UnMEP-Plotter.dll`, versão `2027.0.0.0`. A inspeção estática com REA identificou o SHA-256 `73d57e7aade14bb6534981d60cbfc3b90b13f937208681f5791b06fcf55b4493`.

| Evidência na referência | Comportamento implementado no TrichesDoc |
| --- | --- |
| Controles WPF para seleção de formatos, folhas e vistas, edição da nomenclatura e destino | Uma janela permite marcar itens, revisar os nomes e escolher a pasta e os formatos. |
| Referências a `PDFExportOptions.Combine`, `FileName` e à sobrecarga PDF de `Document.Export` | O Revit recebe os IDs na ordem escolhida. O modo combinado usa uma chamada para o conjunto. O individual usa uma chamada por item com o nome escolhido na grade. |
| Referências a `BaseExportOptions.GetPredefinedSetupNames`, `DWGExportOptions.GetPredefinedOptions`, `MergedViews` e à sobrecarga DWG de `Document.Export` | O usuário pode escolher uma configuração do projeto e mesclar as vistas. Cada item gera um DWG principal com eventuais arquivos auxiliares. |

A área temporária de exportação, a preservação de destinos existentes e o relatório por saída são decisões da implementação do TrichesDoc.

## Incorporação de imagens no DWG

O Revit grava as imagens de prancha e selo como referências raster. O TrichesDoc lê essas referências na exportação temporária e prepara uma apresentação OLE estática com os pixels da imagem. Para selos em blocos, calcula a posição de cada inserção na folha. O AutoCAD tem restrições de exibição de OLE dentro de referências de blocos. [Objetos OLE no AutoCAD](https://help.autodesk.com/cloudhelp/2027/ENU/AutoCAD-Core/files/GUID-3C5E48B1-B494-4592-9FEB-B99CB57295B9.htm)

O Core Console prepara o desenho. A aplicação desktop salva o DWG na versão solicitada e o reabre para conferência. A validação verifica o tipo de OLE, a camada, o bloco proprietário, os quatro cantos e o conteúdo da imagem. Os PNGs temporários só são removidos depois da verificação de todos os desenhos da folha. [Formato OLE2FRAME](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-DXF/files/GUID-77747CE6-82C6-4452-97ED-4CEEB38BE960.htm)

O conversor aceita recortes retangulares. Um recorte poligonal ou um DWG que já misture OLE e imagens externas pode impedir a conversão. Quando um logo em um selo dinâmico ou com atributos fica entre um fundo opaco e gráficos sobrepostos, o resumo indica o conflito. Nesse caso, colocar o logo diretamente na folha preserva a ordem gráfica.
