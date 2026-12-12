# TrichesDoc

<!-- impeccable:product-schema 1 -->

## Platform

web

O produto é um suplemento de desktop para o Autodesk Revit 2023 no Windows. O valor acima identifica as páginas HTML do Detalhamento hospedadas no WebView2 para as ferramentas do Impeccable. A Plotter usa WPF. O Detalhamento também tem janelas WPF de contingência.

## Users

Projetistas que detalham plantas e exportam lotes no Revit 2023. Precisam conferir o que será aplicado ao projeto e o que será entregue ao cliente, inclusive quando uma parte do lote falha.

## Product Purpose

Detalhar plantas de PPCI e Hidrossanitário e emitir documentos de projeto a partir da aba TrichesDoc. O projetista deve conseguir verificar pendências antes de aplicar as tags e identificar os arquivos que chegaram à pasta de destino.

## Operating Context

- Em uma planta editável, escolher a disciplina, definir o escopo e os identificadores, calcular a prévia e revisar as ocorrências. Aplicar ou descartar a prévia é uma decisão explícita.
- Na Plotter, escolher formatos e conteúdo, conferir a nomenclatura e a ordem, escolher a pasta e acompanhar cada saída. As regras e os perfis de nomenclatura permitem repetir padrões de entrega.
- As janelas dividem o espaço de trabalho com o Revit. O mesmo fluxo deve ser legível nos dois temas, inclusive em janelas compactas.

## Capabilities and Constraints

- A Plotter gera PDF, DWG, IFC, imagem e Excel. A escolha dos formatos pode variar entre os itens de um lote.
- PDFs e DWGs principais vão para a pasta selecionada. O DWG pode incluir imagens incorporadas via OLE com o AutoCAD completo 2023. Vistas externas podem exigir arquivos auxiliares.
- A fila preserva arquivos já existentes. O projetista pode interromper entre saídas, retomar e repetir as falhas.
- O Detalhamento preserva anotações existentes e usa as famílias carregadas no projeto. Uma ocorrência com ID permite localizar o elemento no Revit.

## Brand Commitments

Manter a identidade visual da Triches Engenharia, a fonte adotada pelo plugin, o ícone da Plotter na aba TrichesDoc, as cores por formato e o fundo verde das saídas concluídas. Usar português do Brasil e os termos do Revit.

## Product Principles

- Conferir antes de aplicar alterações ou emitir arquivos.
- Distinguir o andamento de cada arquivo do resultado do lote.
- Permitir corrigir uma pendência sem repetir o trabalho concluído.
- Mostrar estados e motivos também em texto, para que a cor seja um reforço.

## Evidence on Hand

Os fluxos e as dependências estão documentados no [README](README.md), no [manual da Plotter](docs/plotter.md) e no [manual de detalhamento](docs/detalhamento.md). Os testes em `tests/ui` exercitam a comunicação entre as telas do Detalhamento e o hospedeiro.
