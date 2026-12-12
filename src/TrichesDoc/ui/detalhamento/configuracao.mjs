import { aoReceber, enviar } from '../comum/ponte.mjs';
import { aviso, el, selecao } from '../comum/componentes.mjs';
import { icone } from '../comum/icones.mjs';
import { iniciarAjudas } from '../comum/ajuda.mjs';

const $ = id => document.getElementById(id);

function aplicarTema(escuro) {
  document.documentElement.setAttribute('data-tema', escuro ? 'escuro' : 'claro');
  const rotulo = escuro ? 'Usar tema claro' : 'Usar tema escuro';
  const tema = $('btn-tema');
  tema.replaceChildren(icone(escuro ? 'sol' : 'lua', 18));
  tema.setAttribute('aria-label', rotulo);
  tema.setAttribute('title', rotulo);
}

function quantidade(numero, singular, plural) {
  return `${numero} ${numero === 1 ? singular : plural}`;
}

export function iniciar() {
  const fecharAjuda = iniciarAjudas({
    escopo: ['Escopo', 'Para detalhar só parte da planta, selecione os elementos no Revit antes de abrir o comando. Sem seleção, a coleta usa toda a vista ativa.'],
    afastamento: ['Afastamento no papel', 'Nos trechos, define a distância inicial entre a tag e o eixo do tubo na impressão. Na escala 1:50, 2 mm no papel equivalem a 10 cm no modelo.'],
    folga: ['Folga no papel', 'Reserva espaço livre ao redor da tag. Aumente a folga para separar os textos. Em áreas densas, isso pode deixar mais tags pendentes.'],
    limite: ['Máximo de tags', 'Limita as tags novas desta execução. Use um valor baixo para testar os ajustes na prévia antes de detalhar a planta inteira.'],
  });
  const escopo = $('escopo');
  const modo = $('modo');
  const camposNumericos = ['afastamento', 'folga', 'limite'].map($);
  const botoesDisciplina = { ppci: $('btn-ppci'), hidrossanitario: $('btn-hidrossanitario') };
  let carregado = false;
  let coleta = null;
  let pendente = null;
  let controleComFoco = null;
  let campoInvalido = null;
  let escolhas = new Map();
  let escuro = true;
  let temaPendente = false;

  function definirErro(mensagem = '', idCampo) {
    campoInvalido?.removeAttribute('aria-invalid');
    campoInvalido?.removeAttribute('aria-errormessage');
    campoInvalido = camposNumericos.find(campo => campo.id === idCampo);
    if (campoInvalido) {
      campoInvalido.setAttribute('aria-invalid', 'true');
      campoInvalido.setAttribute('aria-errormessage', 'erro');
    }
    $('erro').textContent = mensagem;
    $('erro').hidden = mensagem === '';
  }

  function atualizarControles() {
    const indisponivel = !carregado || Boolean(pendente);
    const escolhendo = carregado && !coleta;
    $('conteudo').setAttribute('aria-busy', String(indisponivel));
    $('conteudo').classList.toggle('escolhendo-disciplina', escolhendo);
    $('etapa-disciplina').hidden = !escolhendo;
    $('etapa-configuracao').hidden = !coleta;
    $('btn-calcular').hidden = !coleta;
    $('btn-calcular').disabled = indisponivel || !coleta || coleta.grupos.length === 0;
    $('btn-voltar').hidden = !coleta;
    $('btn-voltar').disabled = indisponivel || !coleta;
    $('btn-tema').disabled = indisponivel || temaPendente;
    $('btn-cancelar').disabled = pendente === 'confirmar' || pendente === 'cancelar';
    $('btn-fechar').disabled = $('btn-cancelar').disabled;
    for (const controle of [...camposNumericos, ...document.querySelectorAll('.selecao'), ...document.querySelectorAll('.botao-ajuda')]) {
      controle.disabled = indisponivel || !coleta;
    }
    for (const botao of Object.values(botoesDisciplina)) botao.disabled = indisponivel || !escolhendo;
    const status = $('status');
    status.textContent = !carregado ? 'Carregando…' : {
      selecionarDisciplina: 'Preparando a configuração…',
      filtrar: 'Atualizando a coleta…',
      confirmar: 'Preparando a prévia…',
    }[pendente] ?? '';
    status.hidden = status.textContent === '';
  }

  function restaurarFiltros() {
    escopo.value = String(coleta.apenasSelecao);
    modo.value = coleta.modo;
  }

  function mostrarColeta(dados) {
    coleta = dados;
    $('disciplina').textContent = dados.disciplina === 'ppci' ? ' · PPCI' : ' · Hidrossanitário';
    $('vista').textContent = `${dados.vista} · 1:${dados.escala}`;
    const opcoesEscopo = [el('option', { value: 'false', texto: 'Toda a vista ativa' })];
    if (dados.quantidadeSelecao > 0) {
      opcoesEscopo.unshift(el('option', { value: 'true', texto: `Seleção atual (${dados.quantidadeSelecao})` }));
    }
    escopo.replaceChildren(...opcoesEscopo);
    restaurarFiltros();

    const resumo = $('resumo');
    resumo.textContent = [
      quantidade(dados.candidatos, 'elemento candidato', 'elementos candidatos'),
      quantidade(dados.ignorados, 'ignorado na coleta', 'ignorados na coleta'),
    ].join(' · ');
    resumo.hidden = false;
    const avisoColeta = $('aviso-coleta');
    avisoColeta.replaceChildren(...(dados.aviso ? [aviso({ tipo: 'atencao', texto: dados.aviso })] : []));
    avisoColeta.hidden = !dados.aviso;

    escolhas = new Map(dados.grupos.map(grupo => [grupo.chave, grupo.escolhido]));
    $('grupos').replaceChildren(...dados.grupos.map(grupo => selecao({
      rotulo: grupo.rotulo,
      opcoes: [{ valor: null, texto: 'Não incluir' },
        ...grupo.tipos.map(tipo => ({ valor: tipo.id, texto: tipo.rotulo }))],
      valor: grupo.escolhido,
      aoMudar: valor => {
        escolhas.set(grupo.chave, valor);
        if (!campoInvalido) definirErro();
      },
    })));
    $('bloco-grupos').hidden = dados.grupos.length === 0;
  }

  function mostrarEtapa(dados) {
    fecharAjuda();
    if (dados.disciplina !== null) {
      mostrarColeta(dados);
      return;
    }
    coleta = null;
    $('disciplina').textContent = '';
    escolhas.clear();
    escopo.replaceChildren();
    $('grupos').replaceChildren();
    $('bloco-grupos').hidden = true;
    for (const campo of camposNumericos) campo.value = campo.defaultValue;
  }

  function enviarAcao(cmd, extras = {}) {
    fecharAjuda();
    pendente = cmd;
    definirErro();
    atualizarControles();
    enviar(cmd, extras);
  }

  function filtrar({ currentTarget }) {
    if (!coleta || pendente) return;
    controleComFoco = document.activeElement === currentTarget ? currentTarget : null;
    enviarAcao('filtrar', {
      apenasSelecao: escopo.value === 'true',
      modo: modo.value,
      escolhas: Object.fromEntries(escolhas),
    });
  }

  function confirmar() {
    if ($('btn-calcular').disabled) return;
    enviarAcao('confirmar', {
      afastamento: $('afastamento').value,
      folga: $('folga').value,
      limite: $('limite').value,
      escolhas: Object.fromEntries(escolhas),
    });
  }

  function cancelar() {
    if ($('btn-cancelar').disabled) return;
    controleComFoco = null;
    enviarAcao('cancelar');
  }

  aoReceber('carregar', ({ dados }) => {
    if (pendente) return;
    carregado = true;
    mostrarEtapa(dados);
    $('versao').textContent = dados.versao;
    escuro = dados.preferencias.IsDarkTheme !== false;
    aplicarTema(escuro);
    atualizarControles();
  });

  aoReceber('resultado', ({ cmd, ok, mensagem, dados, erros }) => {
    if (cmd === 'tema' && temaPendente) {
      temaPendente = false;
      if (ok) {
        escuro = !escuro;
        aplicarTema(escuro);
      } else definirErro(mensagem || 'Não foi possível alterar o tema.');
      atualizarControles();
      return;
    }
    if (cmd !== pendente) return;
    const disciplinaAnterior = coleta?.disciplina;
    if (cmd === 'filtrar') {
      if (ok) mostrarColeta(dados);
      else restaurarFiltros();
    } else if (cmd === 'selecionarDisciplina' || cmd === 'voltarDisciplina') {
      if (ok) mostrarEtapa(dados);
    } else if (ok) return; // A confirmação ou o cancelamento bem-sucedido fecha a janela.
    if (!ok) definirErro(mensagem || 'Não foi possível concluir a operação.', erros?.[0]?.Campo);
    pendente = null;
    atualizarControles();
    if (campoInvalido) campoInvalido.focus();
    else if (controleComFoco) {
      if (ok && cmd === 'selecionarDisciplina') escopo.focus();
      else if (ok && cmd === 'voltarDisciplina') botoesDisciplina[disciplinaAnterior]?.focus();
      else controleComFoco.focus();
    }
    controleComFoco = null;
  });

  for (const [disciplina, botao] of Object.entries(botoesDisciplina)) {
    botao.addEventListener('click', () => {
      if (botao.disabled) return;
      controleComFoco = document.activeElement === botao ? botao : null;
      enviarAcao('selecionarDisciplina', { disciplina });
    });
  }
  $('btn-voltar').addEventListener('click', ({ currentTarget }) => {
    if (currentTarget.disabled) return;
    controleComFoco = document.activeElement === currentTarget ? currentTarget : null;
    enviarAcao('voltarDisciplina');
  });
  escopo.addEventListener('change', filtrar);
  modo.addEventListener('change', filtrar);
  document.addEventListener('focusin', ({ target }) => {
    if (target !== controleComFoco && target !== document.body) controleComFoco = null;
  });
  for (const campo of camposNumericos) campo.addEventListener('input', () => {
    if (!campoInvalido || campo === campoInvalido) definirErro();
  });
  $('btn-calcular').addEventListener('click', confirmar);
  $('btn-cancelar').addEventListener('click', cancelar);
  $('btn-fechar').replaceChildren(icone('fechar', 18));
  $('btn-fechar').addEventListener('click', cancelar);
  $('btn-tema').addEventListener('click', () => {
    if ($('btn-tema').disabled) return;
    temaPendente = true;
    definirErro();
    atualizarControles();
    enviar('tema', { escuro: !escuro });
  });
  document.addEventListener('keydown', evento => {
    if (evento.key === 'Escape') {
      evento.preventDefault();
      if (!evento.repeat && !fecharAjuda(true)) cancelar();
    } else if (evento.key === 'Enter' && !['BUTTON', 'SELECT'].includes(evento.target?.tagName)) {
      confirmar();
    }
  });
  aplicarTema(escuro);
  atualizarControles();
  enviar('pronto');
}
