# Histórico do TrichesDoc

## [1.0.4](https://github.com/dudutriches/TrichesDoc/releases/tag/v1.0.4)

- **Popovers de ajuda** — Padroniza as 15 dicas da Plotter e do Detalhamento com título em negrito na cor principal do tema, divisor sutil e texto explicativo em peso regular (corrigindo a herança de negrito do botão e os títulos coloridos no WPF).

## [1.0.3](https://github.com/dudutriches/TrichesDoc/releases/tag/v1.0.3)

- **DWG sem `.pcp`** — Descarta automaticamente os arquivos `.pcp` legados gerados pelo Revit durante a publicação do DWG.
- **Subpastas `PDF` e `DWG`** — Quando a pasta de destino já contém subpastas `PDF` e/ou `DWG` (independentemente de maiúsculas/minúsculas), a etapa **Exportação** oferece direcionar automaticamente cada formato para sua subpasta.
- **Pasta inicial do `.rvt`** — Ao clicar em **Procurar…** com o campo de destino em branco, o seletor abre diretamente na pasta onde o projeto `.rvt` está salvo.

## [1.0.2](https://github.com/dudutriches/TrichesDoc/releases/tag/v1.0.2)

- **Detalhamento** — Respeita grupos marcados como **Não incluir** também na calibração do raster, ajusta a seleção de sentido e variante neutra das prumadas, considera os eixos de tubos e eletrodutos curtos, evita `OverflowException` em IDs de categoria de 64 bits e remove `Document.GetHashCode()` do cache de medição de etiquetas.
- **Plotter e IFC** — Preserva o backup `.bak` ao salvar configurações inválidas, distingue perfis como `PPCI` e `PPCI (Bloco B)`, limita o endereço IFC ao lote atual sem apagar o endereço do projeto quando apenas finalidade ou descrição são informadas, isola as opções de filtro ao exportar vínculos em vistas 3D e preserva a indicação de presets ausentes no projeto aberto.
- **Interface da Plotter** — Reverte nomes de vistas e tabelas ao sair de um perfil mesmo com padrão livre inválido e atualiza os botões **Subir** e **Descer** após arrastar ou ordenar a fila.
- **DWG / AutoCAD** — Detecta conflitos entre imagens homônimas (inclusive em caminhos relativos), isola todos os arquivos temporários da conversão e conferência OLE, amplia a recuperação para falhas RPC durante chamadas COM (`0x800706BE`/`0x800706BF`) e timeout ocioso do Core Console, e melhora a tolerância de relógio e o encerramento seguro da sessão COM.
- **WebView2 e Instalador** — Ignora navegações externas canceladas para não acionar o fallback WPF em janelas já carregadas, libera DevTools em builds `Debug`, evita sobras `.bak` e pastas órfãs em falhas do instalador e limpa a saída antes de empacotar.

## [1.0.1 estável](https://github.com/dudutriches/TrichesDoc/releases/tag/v1.0.1)

A versão 1.0.1 reúne as melhorias das prévias dos PRs #9 e #15. Para atualizar a versão 1.0.0, feche o Revit 2023 e execute o novo instalador com a mesma conta do Windows.

- **Plotter** — Exportação de IFC, imagem e Excel, perfis de nomenclatura, regras por formato, totais por tipo de arquivo e destaque dos itens concluídos.
- **DWG** — Opção manual de cores RGB para preservar os filtros da vista e nova tentativa de incorporação de imagens se o AutoCAD perder a conexão.
- **Detalhamento** — A prévia destaca pendências e permite expandir a lista de itens ignorados.
- **Ajuda** — As janelas da Plotter e do Detalhamento oferecem 15 dicas de uso pelo ícone **ⓘ**.

## [Prévia do PR #15](https://github.com/dudutriches/TrichesDoc/releases/tag/previa-pr-15)

- **Ajuda contextual** — Os ícones de informação da Plotter e do Detalhamento explicam as opções ao lado de cada campo. Com uma dica aberta, **Esc** fecha só a dica.
- **DWG** — A Plotter tenta novamente a incorporação das imagens em uma nova sessão quando perde a comunicação com o AutoCAD.
- **Cores do DWG** — A opção manual **Cores da vista (RGB)** preserva as sobreposições por entidade. A seleção automática continua preferindo o Padrão UnMEP.
- **Excel** — A exportação trata caracteres incompatíveis com XML em tabelas e preserva texto Unicode e códigos com zeros à esquerda.
- **Detalhamento** — A janela WebView2 processa os comandos em ordem e desativa as ferramentas de desenvolvedor nas compilações de distribuição.
- **Validação** — O GitHub Actions verifica cobertura do núcleo, recursos WPF e manutenção em perfil temporário. O ensaio local compara o instalador e o ZIP.

## [Prévia do PR #9](https://github.com/dudutriches/TrichesDoc/releases/tag/previa-pr-9)

- Exportação de IFC, imagem e Excel, regras por formato e perfis de nomenclatura reutilizáveis.
- Seleção com a cor de cada formato, totais por tipo de arquivo e lista de saídas previstas. Um PDF combinado conta como um arquivo.
- DWGs na pasta selecionada, fila com destaque de arquivos concluídos e opção de repetir falhas.
- Prévia do Detalhamento com pendências primeiro, itens ignorados em seção expansível e indicação dos campos inválidos.

## [1.0.0 estável](https://github.com/dudutriches/TrichesDoc/releases/tag/v1.0.0)

- Aba TrichesDoc e instalador para o usuário atual no Revit 2023.
- Detalhamento automático para PPCI e Hidrossanitário.
- Plotter com PDF individual ou combinado, DWG, padrão de nome das pranchas e incorporação de imagens no desenho.
