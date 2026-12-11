// Componentes da interface. Cada função devolve um elemento DOM pronto para inserir.
// Os campos guardam o próprio estado de exibição; quem chama só recebe os valores válidos em aoMudar.

import { formatarNumero, validarNumero } from './numeros.mjs';

const mensagensDeErro = new WeakMap();
const NUMERO_INCOMPLETO = /^[+-]?\d*[.,]?$/;

export function el(tag, atributos = {}, ...filhos) {
  const elemento = document.createElement(tag);
  for (const [nome, valor] of Object.entries(atributos)) {
    if (valor === undefined || valor === null || valor === false) continue;
    if (nome === 'class') elemento.className = valor;
    else if (nome === 'texto') elemento.textContent = String(valor);
    else elemento.setAttribute(nome, valor === true ? '' : String(valor));
  }
  for (const filho of filhos) {
    if (filho !== undefined && filho !== null && filho !== false) elemento.append(filho);
  }
  return elemento;
}

let dicaSobPonteiro = null;

export function dica(texto) {
  const elemento = el('span', { class: 'dica', tabindex: '0', role: 'img', 'aria-label': texto, 'data-dica': texto, texto: 'ⓘ' });
  elemento.addEventListener('mouseenter', () => { dicaSobPonteiro = elemento; });
  elemento.addEventListener('mouseleave', () => {
    if (dicaSobPonteiro === elemento) dicaSobPonteiro = null;
    elemento.classList.remove('dispensada');
  });
  elemento.addEventListener('blur', () => elemento.classList.remove('dispensada'));
  return elemento;
}

// Esconde a dica com foco ou, se não houver, a que está sob o ponteiro. Devolve true se escondeu alguma.
export function dispensarDica() {
  const comFoco = document.activeElement;
  const alvo = [comFoco?.classList?.contains('dica') ? comFoco : null, dicaSobPonteiro]
    .find(d => d && !d.classList.contains('dispensada'));
  if (!alvo) return false;
  alvo.classList.add('dispensada');
  return true;
}

function cabecalho(rotulo, ajuda) {
  if (!rotulo) return null;
  return el('div', { class: 'campo-cabecalho' }, el('span', { class: 'rotulo', texto: rotulo }), ajuda ? dica(ajuda) : null);
}

export function marcarErro(campo, mensagem) {
  let mensagemEl = mensagensDeErro.get(campo);
  if (!mensagemEl) {
    mensagemEl = el('div', { class: 'erro-campo', role: 'alert' });
    mensagensDeErro.set(campo, mensagemEl);
    campo.append(mensagemEl);
  }
  mensagemEl.textContent = mensagem;
  campo.classList.add('com-erro');
}

export function limparErro(campo) {
  const mensagemEl = mensagensDeErro.get(campo);
  if (mensagemEl) {
    mensagemEl.remove();
    mensagensDeErro.delete(campo);
  }
  campo.classList.remove('com-erro');
}

export function interruptor({ rotulo, ajuda, valor, aoMudar, desabilitado = false }) {
  let ligado = Boolean(valor);
  const chave = el('button', {
    type: 'button',
    class: 'interruptor',
    role: 'switch',
    'aria-checked': String(ligado),
    'aria-label': rotulo ?? 'Ligar ou desligar',
  });
  chave.disabled = desabilitado;
  chave.addEventListener('click', () => {
    ligado = !ligado;
    chave.setAttribute('aria-checked', String(ligado));
    if (aoMudar) aoMudar(ligado);
  });
  return el('div', { class: 'campo campo-interruptor' }, cabecalho(rotulo, ajuda), chave);
}

export function campoNumero({ rotulo, unidade, ajuda, valor, aoMudar, aoInvalido, minimo, positivo = false }) {
  const entrada = el('input', {
    type: 'text',
    inputmode: 'decimal',
    autocomplete: 'off',
    class: 'numero-entrada',
    'aria-label': rotulo ?? unidade ?? 'Valor',
  });
  entrada.value = formatarNumero(valor);
  const campo = el(
    'div',
    { class: 'campo campo-numero' },
    cabecalho(rotulo, ajuda),
    el('div', { class: 'numero-caixa' }, entrada, unidade ? el('span', { class: 'unidade', texto: unidade }) : null),
  );
  // Ao digitar, "7," ou o campo vazio ainda são digitação em andamento: só se avisa o erro ao confirmar (change).
  entrada.addEventListener('input', () => {
    const { valor: lido, erro } = validarNumero(entrada.value, { minimo, positivo });
    if (erro && Number.isNaN(lido) && NUMERO_INCOMPLETO.test(entrada.value.trim())) {
      limparErro(campo);
      return;
    }
    if (erro) {
      marcarErro(campo, erro);
      if (aoInvalido) aoInvalido(erro);
      return;
    }
    limparErro(campo);
    if (aoMudar) aoMudar(lido);
  });
  entrada.addEventListener('change', () => {
    const { valor: lido, erro } = validarNumero(entrada.value, { minimo, positivo });
    if (erro) {
      marcarErro(campo, erro);
      if (aoInvalido) aoInvalido(erro);
      return;
    }
    entrada.value = formatarNumero(lido);
  });
  return campo;
}

export function campoTexto({ rotulo, ajuda, valor, aoMudar, placeholder, maiusculas = false }) {
  const entrada = el('input', {
    type: 'text',
    autocomplete: 'off',
    class: maiusculas ? 'texto-entrada maiusculas' : 'texto-entrada',
    'aria-label': rotulo ?? placeholder ?? 'Texto',
    placeholder,
  });
  entrada.value = valor ?? '';
  entrada.addEventListener('input', () => {
    if (aoMudar) aoMudar(maiusculas ? entrada.value.toUpperCase() : entrada.value);
  });
  return el('div', { class: 'campo campo-texto' }, cabecalho(rotulo, ajuda), entrada);
}

export function selecao({ id, rotulo, ajuda, opcoes, valor, aoMudar, desabilitado = false }) {
  const caixa = el('select', { id, class: 'selecao', 'aria-label': rotulo ?? 'Opção' });
  opcoes.forEach((opcao, i) => caixa.append(el('option', { value: String(i), texto: opcao.texto })));
  const indice = opcoes.findIndex((opcao) => opcao.valor === valor);
  caixa.value = String(indice >= 0 ? indice : 0);
  caixa.disabled = desabilitado;
  caixa.addEventListener('change', () => {
    const escolhida = opcoes[Number(caixa.value)];
    if (escolhida && aoMudar) aoMudar(escolhida.valor);
  });
  return el('div', { class: 'campo campo-selecao' }, cabecalho(rotulo, ajuda), caixa);
}

// Desenhos SVG entram em linha (texto do arquivo em innerHTML), e não por <img>, para herdar
// a cor do texto do tema por currentColor. Guarda, por contêiner, o número do último pedido:
// uma resposta que chega depois de um pedido mais novo é descartada.
const ultimoPedidoDesenho = new WeakMap();

export function carregarDesenho(conteiner, url) {
  const pedido = (ultimoPedidoDesenho.get(conteiner) ?? 0) + 1;
  ultimoPedidoDesenho.set(conteiner, pedido);
  conteiner.hidden = !url;
  if (!url) {
    conteiner.innerHTML = '';
    conteiner.classList.remove('sem-desenho');
    return Promise.resolve(false);
  }
  const atual = () => ultimoPedidoDesenho.get(conteiner) === pedido;
  return Promise.resolve()
    .then(() => fetch(url))
    .then((resposta) => (resposta.ok ? resposta.text() : Promise.reject(new Error(`HTTP ${resposta.status}`))))
    .then((texto) => {
      if (!atual()) return false;
      conteiner.innerHTML = texto;
      conteiner.classList.remove('sem-desenho');
      return true;
    })
    .catch(() => {
      if (!atual()) return false;
      conteiner.innerHTML = '';
      conteiner.classList.add('sem-desenho');
      return false;
    });
}

export function carrossel({ rotulo, ajuda, opcoes, valor, aoMudar }) {
  let indice = Math.max(0, opcoes.findIndex((opcao) => opcao.valor === valor));
  const desenho = el('div', { class: 'carrossel-desenho' });
  const texto = el('div', { class: 'carrossel-texto' });
  const legenda = el('div', { class: 'carrossel-legenda' });
  const sublegenda = el('div', { class: 'carrossel-sublegenda' });
  const contador = el('div', { class: 'carrossel-contador' });
  const anterior = el('button', { type: 'button', class: 'carrossel-seta', 'aria-label': 'Opção anterior', texto: '‹' });
  const proxima = el('button', { type: 'button', class: 'carrossel-seta', 'aria-label': 'Próxima opção', texto: '›' });

  function mostrar() {
    const opcao = opcoes[indice];
    carregarDesenho(desenho, opcao.desenho);
    texto.textContent = opcao.texto;
    legenda.textContent = opcao.legenda ?? '';
    legenda.hidden = !opcao.legenda;
    sublegenda.textContent = opcao.sublegenda ?? '';
    sublegenda.hidden = !opcao.sublegenda;
    contador.textContent = `${indice + 1} / ${opcoes.length}`;
  }

  function mover(passo) {
    indice = (indice + passo + opcoes.length) % opcoes.length;
    mostrar();
    if (aoMudar) aoMudar(opcoes[indice].valor);
  }

  anterior.addEventListener('click', () => mover(-1));
  proxima.addEventListener('click', () => mover(1));
  mostrar();

  return el(
    'div',
    { class: 'campo campo-carrossel' },
    cabecalho(rotulo, ajuda),
    el(
      'div',
      { class: 'carrossel' },
      anterior,
      el('figure', { class: 'carrossel-figura' }, desenho, el('figcaption', {}, texto, legenda, sublegenda)),
      proxima,
    ),
    contador,
  );
}

const SIMBOLOS_AVISO = { info: 'ⓘ', atencao: '⚠', erro: '✕' };

export function aviso({ tipo = 'info', texto }) {
  const conhecido = SIMBOLOS_AVISO[tipo] ? tipo : 'info';
  return el(
    'div',
    { class: `aviso aviso-${conhecido}`, role: conhecido === 'info' ? 'note' : 'alert' },
    el('span', { class: 'aviso-simbolo', 'aria-hidden': 'true', texto: SIMBOLOS_AVISO[conhecido] }),
    el('span', { class: 'aviso-texto', texto }),
  );
}

export function botao({ texto, classe = 'botao-secundario', aoClicar, titulo, desabilitado = false }) {
  const elemento = el('button', { type: 'button', class: `botao ${classe}`, title: titulo, 'aria-label': titulo, texto });
  elemento.disabled = desabilitado;
  if (aoClicar) elemento.addEventListener('click', aoClicar);
  return elemento;
}

export function cartao({ titulo, filhos = [] }) {
  return el('section', { class: 'cartao' }, titulo ? el('h3', { class: 'cartao-titulo', texto: titulo }) : null, ...filhos);
}

export function lista({ titulo, ajuda, itens, renderizarItem, aoRemover, rodape = null, vazio = 'Nenhum item.', desabilitado = false }) {
  const linhas = itens.map((item, i) => {
    const linha = el('li', { class: 'lista-linha' }, el('div', { class: 'lista-conteudo' }, renderizarItem(item, i)));
    if (aoRemover) {
      const remover = el('button', { type: 'button', class: 'lista-remover', title: 'Remover', 'aria-label': 'Remover', texto: '×' });
      remover.disabled = desabilitado;
      remover.addEventListener('click', () => aoRemover(i));
      linha.append(remover);
    }
    return linha;
  });
  return el(
    'div',
    { class: 'campo campo-lista' },
    titulo
      ? el(
          'div',
          { class: 'lista-titulo' },
          el('span', { texto: titulo }),
          ajuda ? dica(ajuda) : null,
          el('span', { class: 'contador', texto: String(itens.length) }),
        )
      : null,
    linhas.length ? el('ul', { class: 'lista-itens' }, ...linhas) : el('div', { class: 'lista-vazia', texto: vazio }),
    rodape,
  );
}
