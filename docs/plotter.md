# Plotter do TrichesDoc 1.0.0

Na versão ampliada da janela, **Configurações** fica no cabeçalho ao lado do tema. **Salvar** grava as regras e os perfis do usuário para os próximos projetos. As opções da sessão ficam disponíveis nas quatro etapas até fechar a janela.

## Regras de exportação

| Formato | Regras disponíveis |
| --- | --- |
| PDF | Arquivos individuais, combinado ou ambos. Ajuste papel, orientação, posição, escala, cor, rasterização, resolução e visibilidade. O PDF combinado segue a ordem da fila e inclui os itens marcados para PDF. |
| DWG | Escolha uma configuração do projeto, mesclagem de vistas e incorporação de imagens. No modo automático, a Plotter procura **Padrão UnMEP** e usa **Padrão do Revit** quando ele falta. A opção de incorporar imagens vem habilitada. |
| IFC | Exporte o projeto inteiro ou vistas 3D. Escolha o preset do Revit, versão e formato IFC/XML/ZIP, vínculos, conteúdo, propriedades, nível de detalhe, endereço, classificação e cabeçalho. A exportação usa o componente IFC da Autodesk para o Revit 2023. |
| Imagem | Ajuste por dimensão em pixels ou zoom, direção e resolução. Vistas sombreadas e vistas de linhas podem ter formatos diferentes, incluindo PNG, JPEG, TIFF, TARGA e BMP. |
| Excel | Exporte tabelas em XLSX. Escolha título, cabeçalhos e agrupamento de colunas com um delimitador. |

Nas regras IFC, o endereço pode ser atribuído à edificação, ao terreno ou a ambos. Para gravar os GUIDs nos elementos do RVT ou atualizar o endereço nas informações do projeto, marque a opção correspondente. Essas duas opções começam desmarcadas. Quando ativas, aparecem na etapa **Exportação** e só são aplicadas depois que a Plotter grava o IFC na pasta de destino.

## Perfis e revisão dos nomes

Em **Padrões de nome**, crie ou edite um perfil e ordene os componentes. Um separador condicional aparece entre valores disponíveis. Os campos podem ser texto fixo ou parâmetros gerais, do projeto, das folhas e das vistas. A prévia permite conferir a composição antes de salvar. A importação e a exportação em JSON permitem compartilhar perfis.

Em **Nomenclatura**, escolha o perfil do lote ou **Modelo livre** para usar `POS-{Número} - {Nome}` nas pranchas. Clique duas vezes em uma célula de nome para ajustar uma saída. **Restaurar nome** reaplica a regra à linha. O PDF combinado e o IFC do projeto têm campos próprios.

## Acompanhamento

A fila exibe cada saída com seu formato, nome e resultado. As linhas ficam verdes assim que o arquivo é publicado. Ao selecionar uma linha concluída, o verde fica mais intenso. A coluna **Estado** mantém o texto de cada resultado, inclusive quando há aviso.

**Interromper** pausa o lote entre chamadas ao Revit. **Retomar** continua as saídas pendentes. **Tentar falhas novamente** repete as saídas que falharam e conserva as já concluídas. Clique duas vezes em uma saída concluída para abri-la. Os DWGs ficam ao lado dos PDFs na pasta escolhida, sem subpastas por prancha. Mantenha os arquivos auxiliares e as referências externas junto aos desenhos. A Plotter reutiliza um auxiliar de mesmo nome e conteúdo. Se o conteúdo for diferente, ela informa o conflito e preserva os arquivos existentes. As pastas de exportações anteriores permanecem intactas.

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

Nos lotes com imagens, a Plotter reutiliza uma sessão exclusiva do AutoCAD enquanto a fila avança. Uma pausa ou o fim da fila libera a sessão. A próxima conversão abre outra, se necessário. Cada desenho é verificado separadamente.

O Core Console prepara o desenho. A aplicação desktop salva o DWG na versão solicitada e o reabre para conferência. A validação verifica o tipo de OLE, a camada, o bloco proprietário, os quatro cantos e o conteúdo da imagem. Os PNGs temporários só são removidos depois da verificação de todos os desenhos da folha. [Formato OLE2FRAME](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-DXF/files/GUID-77747CE6-82C6-4452-97ED-4CEEB38BE960.htm)

O conversor aceita recortes retangulares. Um recorte poligonal ou um DWG que já misture OLE e imagens externas pode impedir a conversão. Quando um logo em um selo dinâmico ou com atributos fica entre um fundo opaco e gráficos sobrepostos, o resumo indica o conflito. Nesse caso, colocar o logo diretamente na folha preserva a ordem gráfica.
