# Plotter do TrichesDoc 1.0.4

Na versão ampliada da janela, **Configurações** fica no cabeçalho ao lado do tema. **Salvar** grava as regras e os perfis do usuário para os próximos projetos. As opções da sessão ficam disponíveis nas quatro etapas até fechar a janela.

Clique no ícone **ⓘ** ao lado de uma opção para ver como ela afeta o lote. Você também pode chegar ao ícone com **Tab** e abrir a ajuda com **Enter** ou **Espaço**. Com a ajuda aberta, **Esc** fecha só a dica e mantém suas escolhas.

## Regras de exportação

| Formato | Regras disponíveis |
| --- | --- |
| PDF | Arquivos individuais, combinado ou ambos. Ajuste papel, orientação, posição, escala, cor, rasterização, resolução e visibilidade. O PDF combinado segue a ordem da fila e inclui os itens marcados para PDF. |
| DWG | Escolha uma configuração do projeto, **Padrão do Revit** ou **Cores da vista (RGB)**. No modo automático, a Plotter procura **Padrão UnMEP** e usa **Padrão do Revit** quando ele falta. A opção de incorporar imagens vem habilitada. |
| IFC | Exporte o projeto inteiro ou vistas 3D. Escolha o preset do Revit, versão e formato IFC/XML/ZIP, vínculos, conteúdo, propriedades, nível de detalhe, endereço, classificação e cabeçalho. A exportação usa o componente IFC da Autodesk para o Revit 2023. |
| Imagem | Ajuste por dimensão em pixels ou zoom, direção e resolução. Vistas sombreadas e vistas de linhas podem ter formatos diferentes, incluindo PNG, JPEG, TIFF, TARGA e BMP. |
| Excel | Exporte tabelas em XLSX. Escolha título, cabeçalhos e agrupamento de colunas com um delimitador. |

Nas regras IFC, o endereço pode ser atribuído à edificação, ao terreno ou a ambos. **O endereço informado e a autorização para atualizar o RVT valem só para o lote atual.** Confira o endereço na etapa **Exportação**. Se você marcar a atualização do endereço ou a gravação dos GUIDs nos elementos, a Plotter mostra o que vai mudar e só aplica a alteração depois de gravar o IFC na pasta de destino.

Se as configurações forem inválidas, a Plotter avisa e usa os padrões. Ao salvar, ela guarda uma cópia do original com extensão `.bak` e informa o caminho para recuperar os perfis. Se o arquivo estiver inacessível, restabeleça o acesso e reabra a Plotter antes de salvar.

## Cores dos filtros no DWG

Para uma prancha de PPCI, marque **DWG** na etapa **Formatos** e selecione **Cores da vista (RGB)** em **Configuração DWG**. Essa escolha vale para o lote e funciona mesmo sem configurações DWG salvas no projeto. Para reutilizá-la, selecione a mesma opção em **Configurações → Regras de exportação → DWG** e clique em **Salvar**.

A opção parte das configurações padrão do Revit para o DWG. Ela aplica [Especificado na vista (True Color – Valores RGB)](https://help.autodesk.com/cloudhelp/2023/PTB/Revit-DocumentPresent/files/GUID-8CBFB352-E353-4050-92B8-8CD82853248B.htm) e [propriedades da categoria BYLAYER com sobreposições BYENTITY](https://help.autodesk.com/cloudhelp/2023/PTB/Revit-DocumentPresent/files/GUID-3541F82B-9E25-47C5-BE52-3F6C6F40DA02.htm). Para manter o mapeamento de camadas de uma configuração personalizada, ajuste essas duas opções nela pelo Revit e selecione o nome da configuração na Plotter.

Para comparar, use o PDF **Colorido**. Quando a vista permitir, desative a rasterização para conferir as cores das linhas vetoriais. Imagens, transparências, meios-tons e estilos de impressão do CAD podem afetar a aparência final.

## Perfis e revisão dos nomes

Em **Padrões de nome**, crie ou edite um perfil e ordene os componentes. Um separador condicional aparece entre valores disponíveis. Os campos podem ser texto fixo ou parâmetros gerais, do projeto, das folhas e das vistas. A prévia permite conferir a composição antes de salvar. A importação e a exportação em JSON permitem compartilhar perfis.

Você pode importar `PPCI` mesmo se já existir `PPCI (Bloco B)`. Na reimportação, a Plotter reconhece cópias com os mesmos campos e sufixo numérico automático, como `PPCI (2)`.

Em **Nomenclatura**, escolha o perfil do lote ou **Modelo livre** para usar `POS-{Número} - {Nome}` nas pranchas. Clique duas vezes em uma célula de nome para ajustar uma saída. **Restaurar nome** reaplica a regra à linha. O PDF combinado e o IFC do projeto têm campos próprios.

## Conferência antes de exportar

Nas etapas **Formatos** e **Conteúdo**, a seleção usa vermelho para PDF, azul para DWG, roxo para IFC, laranja para imagem e verde para Excel. As mesmas cores identificam o formato ativo nas regras.

Em **Exportação**, o rodapé conta os arquivos principais por formato. Por exemplo, seis folhas em PDF combinado e DWG geram um PDF e seis DWGs. Clique em **Ver arquivos** para conferir os nomes e a origem de cada saída. **Ver ordem dos itens** volta à organização das folhas. Se houver apenas o IFC do projeto, a lista de arquivos aparece diretamente. Quando a extensão de uma imagem depende da vista, a lista indica as duas possibilidades.

## Acompanhamento

A fila exibe cada saída com seu formato, nome e resultado. A linha em andamento fica azul, as falhas ficam em vermelho e os arquivos publicados ficam em verde. O resumo informa quantos arquivos foram gerados, quantos tiveram aviso e quantas falhas e pendências restam. Selecione uma falha ou aviso para ler e copiar o motivo completo. **Ver log** abre o registro do dia.

**Interromper** pausa o lote entre chamadas ao Revit. **Retomar** continua as saídas pendentes. **Repetir falhas** tenta gerar somente as saídas que falharam, com os mesmos nomes e a mesma pasta. Para mudar o destino ou o nome, use **Nova exportação**. Clique duas vezes em uma saída concluída para abri-la.

Por padrão, os DWGs ficam ao lado dos PDFs na pasta escolhida, sem subpastas por prancha, e os arquivos `.pcp` gerados pelo Revit são descartados. Ao clicar em **Procurar…** com o campo de destino em branco, o seletor abre na pasta onde o projeto `.rvt` está salvo. Se a pasta escolhida já contiver subpastas `PDF` e/ou `DWG` (em maiúsculas ou minúsculas), a etapa **Exportação** oferece direcionar automaticamente cada formato para a subpasta correspondente. Mantenha os arquivos auxiliares e as referências externas junto aos desenhos. A Plotter reutiliza um auxiliar de mesmo nome e conteúdo. Se o conteúdo for diferente, ela informa o conflito e preserva os arquivos existentes. As pastas de exportações anteriores permanecem intactas.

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

Se a imagem do caminho absoluto e a cópia ao lado do DWG tiverem o mesmo nome e conteúdos diferentes, a conversão desse desenho para e informa o conflito. Confira os logotipos antes de repetir a exportação. Se a origem antiga estiver indisponível, a Plotter usa a cópia local. Os arquivos de conferência e os recortes temporários ficam fora da pasta de entrega.

O Core Console prepara o desenho. A aplicação desktop salva o DWG na versão solicitada e o reabre para conferência. A validação verifica o tipo de OLE, a camada, o bloco proprietário, os quatro cantos e o conteúdo da imagem. Os PNGs temporários só são removidos depois da verificação de todos os desenhos da folha. [Formato OLE2FRAME](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-DXF/files/GUID-77747CE6-82C6-4452-97ED-4CEEB38BE960.htm)

O conversor aceita recortes retangulares. Um recorte poligonal ou um DWG que já misture OLE e imagens externas pode impedir a conversão. Quando um logo em um selo dinâmico ou com atributos fica entre um fundo opaco e gráficos sobrepostos, o resumo indica o conflito. Nesse caso, colocar o logo diretamente na folha preserva a ordem gráfica.
