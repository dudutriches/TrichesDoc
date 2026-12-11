import { aoReceber, enviar } from '../comum/ponte.mjs';
import { aviso } from '../comum/componentes.mjs';
import { icone } from '../comum/icones.mjs';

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
  const aplicar = $('btn-aplicar');
  const descartar = $('btn-descartar');
  const tema = $('btn-tema');
  const erro = $('erro');
  let encerrando = false;
  let escuro = true;

  function encerrar(cmd) {
    if (encerrando) return;
    encerrando = true;
    aplicar.disabled = true;
    descartar.disabled = true;
    enviar(cmd);
  }

  aoReceber('carregar', ({ dados }) => {
    const { criadas, pendencias, ignorados, avisos, linhas, preferencias, versao } = dados;
    $('resumo').textContent = [
      quantidade(criadas, 'tag nova', 'tags novas'),
      quantidade(pendencias, 'pendência', 'pendências'),
      quantidade(ignorados, 'ignorado na coleta', 'ignorados na coleta'),
    ].join(' · ');
    $('resumo').hidden = false;
    $('linhas').replaceChildren(...linhas.map(linhaDeOcorrencia));
    $('bloco-linhas').hidden = linhas.length === 0;
    $('avisos').replaceChildren(...avisos.map(texto => aviso({ tipo: 'atencao', texto })));
    $('bloco-avisos').hidden = avisos.length === 0;
    $('versao').textContent = versao;
    aplicar.hidden = criadas === 0;
    descartar.textContent = criadas > 0 ? 'Descartar prévia' : 'Fechar';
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
    erro.textContent = mensagem;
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
    if (evento.key === 'Escape') { evento.preventDefault(); fechar(); }
  }, true);
  enviar('pronto');
}
