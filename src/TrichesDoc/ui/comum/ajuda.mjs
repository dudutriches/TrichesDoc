import { el } from './componentes.mjs';
import { icone } from './icones.mjs';

// O painel fica no corpo da página, fora dos cartões e das tabelas com rolagem.
function posicionar(botao, painel) {
  const alvo = botao.getBoundingClientRect();
  const { width, height } = painel.getBoundingClientRect();
  const margem = 8;
  const xMax = Math.max(margem, document.documentElement.clientWidth - width - 2 * margem);
  const yMax = document.documentElement.clientHeight - height - margem;
  const x = Math.max(margem, Math.min(alvo.left, xMax));
  const y = Math.max(margem, Math.min(alvo.top, yMax));
  const avisos = Array.from(document.querySelectorAll('.aviso'), no => no.getBoundingClientRect())
    .filter(r => r.height > 0);
  const opcoes = [
    [x, Math.max(margem, alvo.top - height - margem)], [x, alvo.bottom + margem],
    ...avisos.map(r => [x, r.bottom + margem]).filter(([, topo]) => topo > alvo.bottom),
    [alvo.right + margem, y], [alvo.left - width - margem, y],
  ].filter(([x, y]) => x >= margem && y >= margem && x <= xMax && y <= yMax &&
    (x + width < alvo.left || x > alvo.right || y + height < alvo.top || y > alvo.bottom));

  const livre = ([x, y]) => avisos.every(r =>
    r.left >= x + width || r.right <= x || r.top >= y + height || r.bottom <= y);
  const [esquerda, topo] = opcoes.find(livre) ?? opcoes[0] ?? [x, y];
  painel.style.left = esquerda + 'px';
  painel.style.top = topo + 'px';
}

export function iniciarAjudas(instrucoes) {
  const titulo = el('strong', { id: 'ajuda-titulo' });
  const texto = el('p', { id: 'ajuda-texto' });
  const painel = el('aside', {
    id: 'painel-ajuda', role: 'note', 'aria-labelledby': titulo.id,
  }, titulo, texto);
  painel.hidden = true;
  document.body.append(painel);
  let ativo = null;

  function fechar(devolverFoco = false) {
    if (!ativo) return false;
    ativo.setAttribute('aria-expanded', 'false');
    ativo.removeAttribute('aria-describedby');
    painel.hidden = true;
    if (devolverFoco) ativo.focus({ preventScroll: true });
    ativo = null;
    return true;
  }

  for (const [id, [nome, instrucao]] of Object.entries(instrucoes)) {
    const botao = document.getElementById('ajuda-' + id);
    botao.className = 'botao-icone botao-ajuda';
    botao.setAttribute('aria-label', 'Ajuda sobre ' + nome);
    botao.setAttribute('aria-controls', painel.id);
    botao.setAttribute('aria-expanded', 'false');
    botao.append(icone('informacao'));
    botao.addEventListener('click', () => {
      const repetido = ativo === botao;
      fechar();
      if (repetido) return;
      ativo = botao;
      titulo.textContent = nome;
      texto.textContent = instrucao;
      painel.hidden = false;
      ativo.setAttribute('aria-expanded', 'true');
      ativo.setAttribute('aria-describedby', texto.id);
      posicionar(ativo, painel);
    });
  }

  function fora({ target }) {
    if (ativo && !ativo.contains(target) && !painel.contains(target)) fechar();
  }
  document.addEventListener('pointerdown', fora, true);
  document.addEventListener('focusin', fora);
  document.addEventListener('scroll', fora, true);
  document.defaultView?.addEventListener('resize', () => { if (ativo) posicionar(ativo, painel); });
  return fechar;
}
