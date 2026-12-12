import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { disparar, encontrarTodos, instalarDomFalso, montarIdsDoHtml, porTag } from './dom-falso.mjs';
import { despachar } from '../../src/TrichesDoc/ui/comum/ponte.mjs';
import { iniciar } from '../../src/TrichesDoc/ui/detalhamento/configuracao.mjs';

const html = readFileSync(new URL('../../src/TrichesDoc/ui/detalhamento/configuracao.html', import.meta.url), 'utf8');
const documento = instalarDomFalso();
montarIdsDoHtml(documento, html);
const mensagens = [];
globalThis.chrome = { webview: { postMessage: mensagem => mensagens.push(structuredClone(mensagem)), addEventListener() {} } };
const $ = id => documento.getElementById(id);
const clicar = id => disparar($(id), 'click');
const numerosPadrao = { afastamento: '2,0', folga: '1,0', limite: '100' };
for (const [id, valor] of Object.entries(numerosPadrao)) $(id).defaultValue = valor;
const tipos = [{ id: '9007199254740993', rotulo: 'SHP / Descrição + DN' }, { id: '34', rotulo: 'SHP / DN' }];
const tubo = { chave: 'SHP|pipe', rotulo: 'SHP · Tubulação', escolhido: tipos[0].id, tipos };
const prumada = {
  chave: 'SHP|riser',
  rotulo: 'SHP · Prumada',
  escolhido: '67',
  tipos: [{ id: '67', rotulo: 'SHP / Prumada' }],
};
const etapaInicial = { vista: 'PPCI - Pavimento 2', escala: 50, disciplina: null };
const coleta = {
  ...etapaInicial,
  disciplina: 'ppci',
  quantidadeSelecao: 3,
  apenasSelecao: true,
  modo: 'both',
  candidatos: 8,
  ignorados: 1,
  aviso: '',
  grupos: [tubo, prumada],
};

function carregar(alteracoes = {}) {
  despachar({ tipo: 'carregar', dados: { ...etapaInicial, preferencias: { IsDarkTheme: false }, versao: 'TrichesDoc 1.0.4', ...alteracoes } });
}

function responder(cmd, ok, extras = {}) {
  despachar({ tipo: 'resultado', cmd, ok, ...extras });
}

function alterar(no, valor) {
  no.value = valor;
  disparar(no, 'change');
}

const listas = () => encontrarTodos($('grupos'), porTag('select'));

test('a primeira etapa mostra apenas as disciplinas e permite cancelar antes da coleta', () => {
  assert.match(html, /<span class="numero-caixa">\s*<input id="limite"/);
  assert.match(html, /Qual detalhamento você quer fazer\?/);
  iniciar();
  assert.deepEqual(mensagens, [{ cmd: 'pronto' }]);
  clicar('btn-ppci');
  assert.equal(mensagens.length, 1, 'aguarda a carga inicial');
  carregar();
  assert.equal($('disciplina').textContent, '');
  assert.equal($('etapa-disciplina').hidden, false);
  assert.equal($('etapa-configuracao').hidden, true);
  assert.equal($('btn-voltar').hidden, true);
  assert.equal($('btn-calcular').hidden, true);
  assert.equal($('btn-ppci').disabled, false);
  assert.equal($('btn-hidrossanitario').disabled, false);
  assert.equal($('conteudo').getAttribute('aria-busy'), 'false');
  assert.equal(documento.documentElement.getAttribute('data-tema'), 'claro');
  assert.deepEqual(listas(), []);
  assert.deepEqual($('escopo').children, []);
  clicar('btn-calcular');
  disparar(documento, 'keydown', { key: 'Enter' });
  alterar($('modo'), 'pipe');
  assert.equal(mensagens.length, 1, 'não inicia coleta ou prévia sem uma disciplina explícita');
  clicar('btn-cancelar');
  assert.deepEqual(mensagens.at(-1), { cmd: 'cancelar' });
  responder('cancelar', false);
});

test('selecionar aguarda a resposta antes de mostrar opções e permite tentar de novo após erro', () => {
  clicar('btn-hidrossanitario');
  assert.deepEqual(mensagens.at(-1), { cmd: 'selecionarDisciplina', disciplina: 'hidrossanitario' });
  assert.equal($('conteudo').getAttribute('aria-busy'), 'true');
  assert.equal($('etapa-configuracao').hidden, true);
  assert.equal($('btn-ppci').disabled, true);
  const quantidade = mensagens.length;
  clicar('btn-ppci');
  clicar('btn-voltar');
  clicar('btn-calcular');
  assert.equal(mensagens.length, quantidade);
  responder('selecionarDisciplina', false, { mensagem: 'Não foi possível preparar Hidrossanitário.' });
  assert.equal($('etapa-disciplina').hidden, false);
  assert.equal($('erro').textContent, 'Não foi possível preparar Hidrossanitário.');
  assert.equal($('btn-ppci').disabled, false);

  let focalizouEscopo = false;
  $('escopo').focus = () => { focalizouEscopo = true; };
  documento.activeElement = $('btn-ppci');
  clicar('btn-ppci');
  assert.deepEqual(mensagens.at(-1), { cmd: 'selecionarDisciplina', disciplina: 'ppci' });
  responder('selecionarDisciplina', true, { dados: { ...coleta, quantidadeSelecao: 0, apenasSelecao: false, grupos: [] } });
  assert.equal(focalizouEscopo, true);
  assert.equal($('etapa-disciplina').hidden, true);
  assert.equal($('etapa-configuracao').hidden, false);
  assert.deepEqual($('escopo').children.map(opcao => opcao.textContent), ['Toda a vista ativa']);
  assert.equal($('btn-calcular').disabled, true);
  assert.equal($('bloco-grupos').hidden, true);
  assert.equal($('erro').hidden, true);
});

test('PPCI exibe vista, escopo, grupos e rodapé após a escolha', () => {
  clicar('btn-voltar');
  responder('voltarDisciplina', true, { dados: etapaInicial });
  clicar('btn-ppci');
  responder('selecionarDisciplina', true, { dados: coleta });
  assert.equal($('disciplina').textContent, ' · PPCI');
  assert.equal($('vista').textContent, 'PPCI - Pavimento 2 · 1:50');
  assert.equal($('resumo').textContent, '8 elementos candidatos · 1 ignorado na coleta');
  assert.equal($('versao').textContent, 'TrichesDoc 1.0.4');
  assert.equal(documento.documentElement.getAttribute('data-tema'), 'claro');
  assert.deepEqual($('escopo').children.map(opcao => opcao.textContent), ['Seleção atual (3)', 'Toda a vista ativa']);
  assert.equal($('escopo').value, 'true');
  assert.deepEqual(listas()[0].children.map(opcao => opcao.textContent), ['Não incluir', 'SHP / Descrição + DN', 'SHP / DN']);
  assert.equal(listas()[0].value, '1');
  assert.equal($('btn-calcular').disabled, false);
});

test('filtrar preserva escolhas e valores digitados; recusa restaura o filtro sem substituir controles', () => {
  $('afastamento').value = '2,25';
  $('folga').value = '1,50';
  $('limite').value = '42';
  alterar(listas()[1], '0');
  alterar($('modo'), 'pipe');
  assert.deepEqual(mensagens.at(-1), {
    cmd: 'filtrar', modo: 'pipe', apenasSelecao: true, escolhas: { [tubo.chave]: tipos[0].id, [prumada.chave]: null },
  });
  assert.equal($('btn-calcular').disabled, true);
  const quantidade = mensagens.length;
  clicar('btn-calcular');
  disparar(documento, 'keydown', { key: 'Enter' });
  assert.equal(mensagens.length, quantidade);

  const listaAnterior = listas()[0];
  responder('filtrar', false, { mensagem: 'O Revit recusou atualizar a coleta.' });
  assert.equal($('erro').textContent, 'O Revit recusou atualizar a coleta.');
  assert.equal($('erro').hidden, false);
  assert.equal($('modo').value, 'both');
  assert.equal(listas()[0], listaAnterior);
  assert.equal(listas()[1].value, '0');

  alterar($('modo'), 'pipe');
  responder('filtrar', true, { dados: { ...coleta, modo: 'pipe', candidatos: 1, ignorados: 0,
    aviso: 'Confira a faixa da vista.', grupos: [tubo] } });
  assert.equal($('modo').value, 'pipe');
  assert.equal($('resumo').textContent, '1 elemento candidato · 0 ignorados na coleta');
  assert.equal($('aviso-coleta').hidden, false);
  assert.equal(listas().length, 1);
  assert.deepEqual(['afastamento', 'folga', 'limite'].map(id => $(id).value), ['2,25', '1,50', '42']);
  assert.equal($('erro').hidden, true);
  assert.equal($('btn-calcular').disabled, false);
});

test('ao concluir a coleta, o foco volta ao seletor se o usuário não focou outro controle', () => {
  const modo = $('modo');
  const escopo = $('escopo');
  let focosRestaurados = 0;
  modo.focus = escopo.focus = () => { focosRestaurados++; };

  documento.activeElement = modo;
  alterar(modo, 'riser');
  documento.activeElement = documento.body;
  responder('filtrar', false);
  assert.equal(focosRestaurados, 1);
  assert.equal(modo.value, 'pipe');

  documento.activeElement = escopo;
  alterar(escopo, 'false');
  documento.activeElement = $('btn-cancelar');
  disparar(documento, 'focusin', { target: $('btn-cancelar') });
  responder('filtrar', true, { dados: { ...coleta, modo: 'pipe', apenasSelecao: false, grupos: [tubo] } });
  assert.equal(focosRestaurados, 1);
  assert.equal(escopo.value, 'false');
});

test('confirmar envia os textos atuais e o ID sem arredondar; recusa permite corrigir', () => {
  $('limite').value = '';
  clicar('btn-calcular');
  const mensagem = {
    cmd: 'confirmar', afastamento: '2,25', folga: '1,50', limite: '', escolhas: { [tubo.chave]: tipos[0].id },
  };
  assert.deepEqual(mensagens.at(-1), mensagem);
  const quantidade = mensagens.length;
  clicar('btn-calcular');
  assert.equal(mensagens.length, quantidade);
  responder('confirmar', false, { mensagem: 'Informe um máximo de tags entre 1 e 250.' });
  assert.equal($('erro').textContent, 'Informe um máximo de tags entre 1 e 250.');
  assert.equal($('btn-calcular').disabled, false);
  $('limite').value = '42';
  disparar($('limite'), 'input');
  assert.equal($('erro').hidden, true);
  disparar(documento, 'keydown', { key: 'Enter', target: $('limite') });
  assert.deepEqual(mensagens.at(-1), { ...mensagem, limite: '42' });
  responder('confirmar', false, { mensagem: 'Confirmação recusada durante este teste.' });
});

test('ajudas abrem sob demanda, trocam sem empilhar e fecham sem confirmar ou cancelar', () => {
  const antes = mensagens.length;
  const painel = $('painel-ajuda');
  assert.equal(painel.hidden, true);
  assert.equal(painel.parentElement, documento.body);
  documento.documentElement.clientWidth = 577;
  documento.documentElement.clientHeight = 375;
  painel.getBoundingClientRect = () => ({ width: 316, height: 125 });
  const instrucoes = { escopo: /selecion/i, afastamento: /2 mm/, folga: /espaço livre/, limite: /tags novas/ };
  for (const [id, instrucao] of Object.entries(instrucoes)) {
    const botao = $('ajuda-' + id);
    botao.getBoundingClientRect = () => ({ left: 500, top: 268, right: 524, bottom: 292 });
    assert.equal(botao.tagName, 'BUTTON');
    assert.equal(botao.getAttribute('aria-expanded'), 'false');
    assert.equal(botao.getAttribute('aria-controls'), painel.id);
    assert.equal(botao.children[0].getAttribute('width'), '16');
    disparar(documento, 'keydown', { key: 'Enter', target: botao });
    disparar(botao, 'click');
    assert.equal(painel.hidden, false);
    assert.equal(botao.getAttribute('aria-expanded'), 'true');
    assert.match($(botao.getAttribute('aria-describedby')).textContent, instrucao);
    assert.equal(documento.querySelectorAll('.botao-ajuda').filter(b => b.getAttribute('aria-expanded') === 'true').length, 1);
    assert.ok(parseFloat(painel.style.top) + 125 < 268);
    assert.ok(parseFloat(painel.style.left) + 316 < 577);
  }
  disparar(documento, 'pointerdown', { target: $('ajuda-texto') });
  assert.equal(painel.hidden, false);
  const evento = disparar(documento, 'keydown', { key: 'Escape' });
  assert.equal(evento.defaultPrevented, true);
  assert.equal(painel.hidden, true);
  assert.equal($('ajuda-limite').getAttribute('aria-expanded'), 'false');
  disparar(documento, 'keydown', { key: 'Escape', repeat: true });
  for (const acao of ['pointerdown', 'focusin', 'scroll']) {
    clicar('ajuda-escopo');
    disparar(documento, acao, { target: $('conteudo') });
    assert.equal(painel.hidden, true);
  }
  clicar('ajuda-folga');
  clicar('ajuda-folga');
  assert.equal(painel.hidden, true);
  assert.equal(mensagens.length, antes);
});

test('a recusa de um ajuste indica o campo, devolve o foco e limpa o erro ao editar o valor', () => {
  const faixas = { afastamento: '0,5 a 30', folga: '0,5 a 5', limite: '1 a 250' };
  for (const [id, faixa] of Object.entries(faixas)) {
    const campo = $(id);
    assert.ok(html.includes(`aria-describedby="faixa-${id}"`));
    assert.ok(html.includes(`<span class="intervalo" id="faixa-${id}">${faixa}</span>`));
    const anterior = campo.value;
    campo.value = '300';
    let foco;
    campo.focus = () => { foco = id; };
    clicar('btn-calcular');
    const mensagem = `Informe um valor de ${faixa}.`;
    responder('confirmar', false, { mensagem, erros: [{ Arquivo: 'detalhamento', Campo: id, Mensagem: mensagem }] });
    assert.equal(foco, id);
    assert.equal(campo.getAttribute('aria-invalid'), 'true');
    assert.equal(campo.getAttribute('aria-errormessage'), 'erro');
    assert.equal($('erro').textContent, mensagem);
    disparar($(id === 'limite' ? 'folga' : 'limite'), 'input');
    assert.equal($('erro').hidden, false, 'editar outro ajuste não corrige o valor inválido');
    campo.value = anterior;
    disparar(campo, 'input');
    assert.equal(campo.hasAttribute('aria-invalid'), false);
    assert.equal(campo.hasAttribute('aria-errormessage'), false);
    assert.equal($('erro').hidden, true);
  }
});

test('Voltar mantém o formulário até a resposta, preserva edições na recusa e limpa ao trocar de disciplina', () => {
  const listaAnterior = listas()[0];
  alterar(listaAnterior, '2');
  clicar('btn-voltar');
  assert.deepEqual(mensagens.at(-1), { cmd: 'voltarDisciplina' });
  assert.equal($('etapa-configuracao').hidden, false);
  assert.equal($('btn-calcular').disabled, true);
  responder('voltarDisciplina', false, { mensagem: 'Não foi possível voltar.' });
  assert.equal($('etapa-configuracao').hidden, false);
  assert.equal($('erro').textContent, 'Não foi possível voltar.');
  assert.equal(listas()[0], listaAnterior);
  assert.equal(listas()[0].value, '2');
  assert.equal($('limite').value, '42');
  assert.equal($('btn-calcular').disabled, false);

  let focalizouPpci = false;
  $('btn-ppci').focus = () => { focalizouPpci = true; };
  documento.activeElement = $('btn-voltar');
  clicar('btn-voltar');
  responder('voltarDisciplina', true, { dados: etapaInicial });
  assert.equal(focalizouPpci, true);
  assert.equal($('disciplina').textContent, '');
  assert.equal($('etapa-disciplina').hidden, false);
  assert.equal($('etapa-configuracao').hidden, true);
  assert.equal($('erro').hidden, true);
  assert.equal(listas().length, 0);
  assert.deepEqual(Object.keys(numerosPadrao).map(id => $(id).value), Object.values(numerosPadrao));

  clicar('btn-hidrossanitario');
  const grupoHidro = { chave: 'AF|pipe', rotulo: 'Água fria · DN', escolhido: '73', tipos: [{ id: '73', rotulo: 'Hidro / DN' }] };
  responder('selecionarDisciplina', true, { dados: { ...coleta, vista: 'Pavimento 2', disciplina: 'hidrossanitario', grupos: [grupoHidro] } });
  assert.equal($('disciplina').textContent, ' · Hidrossanitário');
  assert.equal($('etapa-configuracao').hidden, false);
  assert.deepEqual(listas()[0].children.map(opcao => opcao.textContent), ['Não incluir', 'Hidro / DN']);
  clicar('btn-calcular');
  assert.deepEqual(mensagens.at(-1), { cmd: 'confirmar', ...numerosPadrao, escolhas: { 'AF|pipe': '73' } });
  responder('confirmar', false);
});

test('alternar tema usa a ponte e cancelar pelo X ou Esc descarta as opções do formulário', () => {
  clicar('btn-tema');
  assert.deepEqual(mensagens.at(-1), { cmd: 'tema', escuro: true });
  responder('tema', true);
  assert.equal(documento.documentElement.getAttribute('data-tema'), 'escuro');
  clicar('btn-fechar');
  assert.deepEqual(mensagens.at(-1), { cmd: 'cancelar' });
  responder('cancelar', false, { mensagem: 'Cancelamento recusado durante este teste.' });
  const evento = disparar(documento, 'keydown', { key: 'Escape' });
  assert.equal(evento.defaultPrevented, true);
  assert.deepEqual(mensagens.at(-1), { cmd: 'cancelar' });
});
