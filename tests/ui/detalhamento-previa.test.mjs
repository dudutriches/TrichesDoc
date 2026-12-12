import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { disparar, encontrarTodos, instalarDomFalso, montarIdsDoHtml, porTag } from './dom-falso.mjs';
import { despachar } from '../../src/TrichesDoc/ui/comum/ponte.mjs';
import { iniciar } from '../../src/TrichesDoc/ui/detalhamento/previa.mjs';

const html = readFileSync(new URL('../../src/TrichesDoc/ui/detalhamento/previa.html', import.meta.url), 'utf8');
const documento = instalarDomFalso();
montarIdsDoHtml(documento, html);
const enviados = [];
globalThis.chrome = { webview: { postMessage: m => enviados.push(m), addEventListener: () => {} } };
const $ = id => documento.getElementById(id);
const clicar = id => disparar($(id), 'click');
const idLongo = '9007199254740993';

function carregar(alteracoes = {}) {
  despachar({
    tipo: 'carregar',
    dados: {
      criadas: 1, pendencias: 1, ignorados: 1, avisos: ['Calibração indisponível.'],
      contexto: 'PPCI · Pavimento térreo · 1:50 · Toda a vista ativa',
      linhas: [{ id: idLongo, motivo: 'A chamada cruzaria a tubulação.' }],
      linhasIgnoradas: [{ id: null, motivo: 'Veja a faixa da vista.' }],
      preferencias: { IsDarkTheme: false }, versao: 'TrichesDoc 1.0.0',
      ...alteracoes,
    },
  });
}

test('prévia mostra as ações certas e envia decisões distintas ao Revit', () => {
  iniciar();
  assert.deepEqual(enviados, [{ cmd: 'pronto' }]);
  carregar();

  assert.equal($('resumo').textContent, '1 tag nova · 1 pendência · 1 ignorado na coleta');
  assert.equal($('contexto').textContent, 'PPCI · Pavimento térreo · 1:50 · Toda a vista ativa');
  assert.equal($('btn-aplicar').textContent, 'Aplicar 1 tag');
  assert.equal($('btn-fechar').getAttribute('aria-label'), 'Descartar prévia');
  assert.equal($('bloco-ignorados').open, false);
  assert.equal($('bloco-ignorados').hidden, false);
  assert.equal($('linhas-ignoradas').children.length, 0);
  $('bloco-ignorados').open = true;
  disparar($('bloco-ignorados'), 'toggle');
  assert.equal($('linhas-ignoradas').children.length, 1);
  assert.equal(encontrarTodos($('linhas-ignoradas'), porTag('button')).length, 0);
  assert.equal($('versao').textContent, 'TrichesDoc 1.0.0');
  assert.equal(documento.documentElement.getAttribute('data-tema'), 'claro');
  assert.equal($('bloco-avisos').hidden, false);
  assert.equal($('btn-descartar').textContent, 'Descartar prévia');

  const linhas = encontrarTodos($('linhas'), porTag('tr'));
  assert.equal(linhas[0].children[0].textContent, idLongo);
  const botoes = encontrarTodos($('linhas'), porTag('button'));
  assert.equal(botoes.length, 1, 'uma ocorrência sem elemento não tem alvo para localizar');
  assert.equal(botoes[0].textContent, 'Localizar');
  disparar(botoes[0], 'click');
  assert.deepEqual(enviados.at(-1), { cmd: 'localizar', id: idLongo });
  despachar({ tipo: 'resultado', cmd: 'localizar', ok: false, mensagem: 'Elemento indisponível.' });
  assert.equal($('erro').textContent, 'Elemento indisponível.');
  assert.equal($('erro').hidden, false);

  clicar('btn-aplicar');
  clicar('btn-descartar');
  assert.deepEqual(enviados.slice(1), [{ cmd: 'localizar', id: idLongo }, { cmd: 'aplicar' }]);
  despachar({ tipo: 'resultado', cmd: 'aplicar', ok: false, mensagem: 'Prévia vazia.' });
  clicar('btn-descartar');
  assert.deepEqual(enviados.at(-1), { cmd: 'descartar' });
  despachar({ tipo: 'resultado', cmd: 'descartar', ok: false, mensagem: 'Não foi possível fechar.' });

  carregar({ criadas: 0, pendencias: 0, ignorados: 0, avisos: [], linhas: [], linhasIgnoradas: [] });
  assert.equal($('bloco-ignorados').hidden, true);
  assert.equal($('sem-tags').hidden, false);
  assert.equal($('btn-fechar').getAttribute('aria-label'), 'Fechar');
  assert.equal($('erro').hidden, true);
  assert.equal($('btn-aplicar').hidden, true);
  assert.equal($('btn-descartar').textContent, 'Fechar');
  assert.equal($('bloco-linhas').hidden, true);
  assert.equal($('bloco-avisos').hidden, true);
  const antes = enviados.length;
  clicar('btn-aplicar');
  disparar(documento, 'keydown', { key: 'Enter' });
  assert.equal(enviados.length, antes, 'Enter fora de um controle não confirma');
  disparar(documento, 'keydown', { key: 'Escape' });
  assert.deepEqual(enviados.at(-1), { cmd: 'descartar' });
});

test('itens ignorados com ID mantêm a ação Localizar, mesmo sem pendências', () => {
  carregar({ criadas: 12, pendencias: 0, linhas: [], linhasIgnoradas: [{ id: idLongo, motivo: 'Já identificado.' }] });
  assert.equal($('btn-aplicar').textContent, 'Aplicar 12 tags');
  assert.equal($('bloco-linhas').hidden, true);
  assert.equal($('titulo-ignorados').textContent, 'Ignorados na coleta (1)');
  const bloco = $('bloco-ignorados');
  for (const aberto of [true, false, true]) {
    bloco.open = aberto;
    disparar(bloco, 'toggle');
  }
  const botoes = encontrarTodos($('linhas-ignoradas'), porTag('button'));
  assert.equal(botoes.length, 1);
  disparar(botoes[0], 'click');
  assert.deepEqual(enviados.at(-1), { cmd: 'localizar', id: idLongo });
});
