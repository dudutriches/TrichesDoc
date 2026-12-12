# Detalhamento Automático do TrichesDoc 1.0.0

No Revit 2023, abra uma planta editável e acione **TrichesDoc → Detalhamento → Detalhar Automático**. Escolha **PPCI** ou **Hidrossanitário** para abrir a configuração da disciplina. Ao trocar o escopo ou o que identificar, a lista de tipos é atualizada. Escolha os tipos e clique em **Calcular prévia** para revisar o resultado. O afastamento inicial é de 2 mm do eixo e a folga é de 1 mm no papel.

Use o ícone **ⓘ** para consultar o escopo, as medidas no papel e o limite de tags. Se a coleta ignorar elementos, a prévia também oferece ajuda para consultar os motivos. Com a dica aberta, **Esc** fecha apenas a ajuda e mantém a prévia.

Escolha **Não incluir** para deixar um grupo fora das tentativas de identificação. Isso evita pendências por falta de tipo. Os elementos continuam contando como obstáculos. Em ramais, você pode escolher separadamente a descrição com DN e as etiquetas de DN por trecho.

## PPCI

O comando percorre os conectores dos tubos. Tenta colocar uma descrição com DN por ramal, começando pelos trechos mais longos. Se nenhum trecho comportar a descrição ao longo do tubo, tenta uma posição com chamada nos trechos recusados por esse motivo. Cada trecho com pelo menos 6 mm no papel recebe uma tentativa de DN. Os trechos mais curtos ficam como reserva quando a bitola ainda precisa de identificação.

Multicamada usa a variante em milímetros e gás metálico usa polegadas. As prumadas são consolidadas por passagem conectada e precisam alcançar a faixa do pavimento. Para gás, SHP e eletroduto, a continuidade indica a variante **SUBIDA**, **DESCIDA** ou **SUBIDA E DESCIDA** da família. Se faltar a seta correta, o comando procura uma única variante neutra compatível na mesma família, respeitando a unidade do gás. Sem escolha segura, a prumada aparece nas **Pendências**.

## Hidrossanitário

O comando separa tubulações por rede, sistema e função na vista. A configuração inclui prumadas, trechos e trechos inclinados. Identificadores compatíveis que já aparecem no mesmo sistema orientam a sugestão. Para trechos inclinados, a preferência é pelo tipo que exibe diâmetro e inclinação quando há uso desse formato. Caso contrário, a sugestão usa o diâmetro observado. Em caso de empate ou falta de exemplos, escolha entre os tipos de tubo carregados no projeto.

A validação do texto exige diâmetro no trecho e código de coluna reconhecido na prumada. A família escolhida controla os símbolos e o formato. O ensaio no Revit para o modo Hidrossanitário segue pendente.

## Prévia e aplicação

A prévia mostra a disciplina, a planta, a escala e o escopo. Confira primeiro as **Pendências**. Expanda **Ignorados na coleta** para consultar os demais motivos. Nas duas listas, **Localizar** seleciona e enquadra o elemento no Revit quando há um ID.

O botão de aplicação indica a quantidade de tags novas. **Descartar prévia** reverte as tags da execução. Quando nenhuma tag é criada, a janela permite revisar as ocorrências e fechar. O comando preserva anotações existentes e usa as famílias carregadas no projeto.

O motor confere caixa, associação ao hospedeiro, limites da vista e percurso das chamadas. Ele considera também os eixos de tubos e eletrodutos curtos para evitar que uma etiqueta sem chamada pareça pertencer ao vizinho. Quando a imagem da vista passa pela calibração, a área vazia da caixa aproximada de uma marca de vista local pode receber uma tag sem chamada se houver pelo menos 1 mm livre ao redor do texto. Para chamadas e sem imagem calibrada, continua valendo a reserva integral da marca. Posições vetadas ficam no relatório.

Sem recorte ativo, os obstáculos são procurados até 200 mm no papel em volta dos alvos. Nos vínculos, o comando reserva os contornos dos modelos e as anotações das plantas de origem, de todos os pavimentos, por projeção. A região de recorte visível da própria vista não conta como marca. O comando para sem criar tags acima de 18 000 elementos visíveis na vista, 10 000 elementos de modelo vinculados no recorte ou 45 000 trechos de obstáculo.

## Tempos de processamento

O TrichesDoc mede até 16 amostras de tinta por prévia. Ao descartar uma prévia e ajustar a folga ou o afastamento na mesma planta e escala, o comando reaproveita as medidas válidas do mesmo tipo de etiqueta e hospedeiro. Se todas estiverem disponíveis, a medição dispensa a criação do projeto temporário. Editar ou fechar o projeto invalida as medidas guardadas. O Revit continua conferindo o texto, a caixa e a posição real de cada nova etiqueta.

Na etapa de medição, o log distingue amostras reaproveitadas (`reutilizadas`), amostras sem medição válida (`tinta_indisponível`) e pedidos que excederam o limite da prévia (`fora_do_limite`).

No log diário em `%APPDATA%\TrichesDoc\logs\`, as linhas com o mesmo código de execução registram coleta, medição, captura, processamento do motor, confirmação da transação da prévia e atualização da vista. O total da prévia conta da medição até a atualização da vista. A coleta informa seu tempo acumulado separadamente. Após a decisão, o log registra as tags confirmadas ou descartadas.
