import { aoReceber, enviar } from '../comum/ponte.mjs';
import { aviso } from '../comum/componentes.mjs';
import { icone } from '../comum/icones.mjs';
import { iniciarAjudas } from '../comum/ajuda.mjs';

const $ = id => document.getElementById(id);

function aplicarTema(escuro) {
  document.documentElement.setAttribute('data-tema', escuro ? 'escuro' : 'claro');
  const rotulo = escuro ? 'Usar tema claro' : 'Usar tema escuro';
  $('btn-tema').replaceChildren(icone(escuro ? 'sol' : 'lua', 18));
  $('btn-tema').setAttribute('aria-label', rotulo);
  $('btn-tema').setAttribute('title', rotulo);
}

function linhaDeOcorrencia({ id, motivo }) {
  const linha = document.createElement('tr');
  const elemento = document.createElement('td');
  const detalhe = document.createElement('td');
  const acao = document.createElement('td');
  elemento.textContent = id ?? '—';
  detalhe.textContent = motivo;
  if (id != null) {
    const localizar = document.createElement('button');
    localizar.type = 'button';
    localizar.className = 'botao botao-secundario';
    localizar.textContent = 'Localizar';
    localizar.setAttribute('aria-label', `Localizar elemento ${id}`);
    localizar.addEventListener('click', () => enviar('localizar', { id }));
    acao.append(localizar);
  }
  linha.append(elemento, detalhe, acao);
  return linha;
}

function quantidade(numero, singular, plural) {
  return `${numero} ${numero === 1 ? singular : plural}`;
}

export function iniciar() {
  const fecharAjuda = iniciarAjudas({
    ignorados: ['Ignorados na coleta', 'Estes itens ficaram fora da geração de tags. Expanda a lista para consultar o motivo e use Localizar quando o elemento tiver um ID.'],
  });
  const aplicar = $('btn-aplicar');
  const descartar = $('btn-descartar');
  const tema = $('btn-tema');
  const erro = $('erro');
  const blocoIgnorados = $('bloco-ignorados');
  let ignoradosPorExibir = [];
  let encerrando = false;
  let escuro = true;

  function encerrar(cmd) {
    if (encerrando) return;
    fecharAjuda();
    encerrando = true;
    aplicar.disabled = true;
    descartar.disabled = true;
    enviar(cmd);
  }

  blocoIgnorados.addEventListener('toggle', () => {
    if (!blocoIgnorados.open || !ignoradosPorExibir.length) return;
    const corpo = $('linhas-ignoradas');
    for (const item of ignoradosPorExibir) corpo.append(linhaDeOcorrencia(item));
    ignoradosPorExibir = [];
  });

  aoReceber('carregar', ({ dados }) => {
    fecharAjuda();
    const { contexto, criadas, pendencias, ignorados, avisos, linhas, linhasIgnoradas = [], preferencias, versao } = dados;
    $('contexto').textContent = contexto ?? '';
    $('contexto').hidden = !contexto;
    erro.hidden = true;
    $('resumo').textContent = [
      quantidade(criadas, 'tag nova', 'tags novas'),
      quantidade(pendencias, 'pendência', 'pendências'),
      quantidade(ignorados, 'ignorado na coleta', 'ignorados na coleta'),
    ].join(' · ');
    $('resumo').hidden = false;
    $('sem-tags').hidden = criadas > 0;
    $('linhas').replaceChildren(...linhas.map(linhaDeOcorrencia));
    $('bloco-linhas').hidden = linhas.length === 0;
    ignoradosPorExibir = linhasIgnoradas;
    blocoIgnorados.open = false;
    blocoIgnorados.hidden = linhasIgnoradas.length === 0;
    $('ajuda-ignorados').hidden = blocoIgnorados.hidden;
    $('titulo-ignorados').textContent = `Ignorados na coleta (${linhasIgnoradas.length})`;
    $('linhas-ignoradas').replaceChildren();
    $('avisos').replaceChildren(...avisos.map(texto => aviso({ tipo: 'atencao', texto })));
    $('bloco-avisos').hidden = avisos.length === 0;
    $('versao').textContent = versao;
    aplicar.hidden = criadas === 0;
    aplicar.textContent = `Aplicar ${quantidade(criadas, 'tag', 'tags')}`;
    descartar.textContent = criadas > 0 ? 'Descartar prévia' : 'Fechar';
    $('btn-fechar').setAttribute('aria-label', descartar.textContent);
    $('btn-fechar').setAttribute('title', descartar.textContent);
    escuro = preferencias.IsDarkTheme;
    aplicarTema(escuro);
    tema.disabled = false;
  });
  aoReceber('resultado', ({ cmd, ok, mensagem }) => {
    if (cmd === 'tema') {
      if (ok) {
        escuro = !escuro;
        aplicarTema(escuro);
      }
      tema.disabled = false;
    }
    if (ok) {
      erro.hidden = true;
      return;
    }
    if (cmd === 'aplicar' || cmd === 'descartar') {
      encerrando = false;
      aplicar.disabled = false;
      descartar.disabled = false;
    }
    erro.textContent = mensagem || 'Não foi possível concluir a operação.';
    erro.hidden = false;
  });

  const fechar = () => encerrar('descartar');
  aplicar.addEventListener('click', () => { if (!aplicar.hidden) encerrar('aplicar'); });
  descartar.addEventListener('click', fechar);
  $('btn-fechar').replaceChildren(icone('fechar', 18));
  $('btn-fechar').addEventListener('click', fechar);
  tema.addEventListener('click', () => {
    tema.disabled = true;
    enviar('tema', { escuro: !escuro });
  });
  document.addEventListener('keydown', evento => {
    if (evento.key === 'Escape') {
      evento.preventDefault();
      if (!evento.repeat && !fecharAjuda(true)) fechar();
    }
  }, true);
  enviar('pronto');
}
