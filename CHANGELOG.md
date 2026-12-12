# Histórico do TrichesDoc

O plugin e os instaladores mantêm a versão interna **1.0.0**. A tag do GitHub identifica o conteúdo de cada distribuição para Revit 2023.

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
