// Ícones de traço próprios (grade 24 x 24, cor do texto). Cada valor é o atributo "d" de um <path>.

const NS_SVG = 'http://www.w3.org/2000/svg';

export const ICONES = {
  informacao: 'M22 12a10 10 0 1 1-20 0a10 10 0 1 1 20 0 M12 7.5v.2 M12 11v5.5',
  lua: 'M20 14.5A8 8 0 1 1 9.5 4a6.5 6.5 0 0 0 10.5 10.5z',
  sol: 'M12 8a4 4 0 1 0 0 8a4 4 0 1 0 0-8z M12 2v2 M12 20v2 M4.9 4.9l1.4 1.4 M17.7 17.7l1.4 1.4 M2 12h2 M20 12h2 M4.9 19.1l1.4-1.4 M17.7 6.3l1.4-1.4',
  fechar: 'M6 6l12 12 M18 6L6 18',
  confirmado: 'M20 12a8 8 0 1 1-4-6.9 M8 11l4 4 8-10',
  alerta: 'M12 3L2 21h20z M12 9v5 M12 17h.01',
  naoAvaliado: 'M20 12a8 8 0 1 1-16 0a8 8 0 1 1 16 0 M8 12h8',
  geral: 'M3 9h18v6H3z M12 10.4a1.6 1.6 0 1 0 0 3.2a1.6 1.6 0 1 0 0-3.2z',
  dimensoes: 'M4 17h16 M4 14v6 M20 14v6 M8 4h8v7H8z',
  filtros: 'M4 5h16l-6 7v6l-4 2v-8z',
  fusao: 'M6 4v5a6 6 0 0 0 6 6 M18 4v5a6 6 0 0 1-6 6 M12 15v5',
  cobrimento: 'M4 7h16v10H4z M7 10h10v4H7z',
  comportamentos: 'M12 3v18 M3 12h18 M9 6l3-3 3 3 M9 18l3 3 3-3 M6 9l-3 3 3 3 M18 9l3 3-3 3',
  workset: 'M12 3l9 5-9 5-9-5z M3 13l9 5 9-5',
  classificacao: 'M3 12V4h8l10 10-8 8z M7.5 7.5h.01',
  eletrico: 'M13 2L5 14h6l-1 8 8-12h-6z',
  cotas: 'M3 8v8 M21 8v8 M3 12h18 M6 9l-3 3 3 3 M18 9l3 3-3 3',
  tags: 'M4 5h16v10H9l-5 4z',
  posicionamento: 'M5 19V9h9 M14 6h6v6h-6z',
  seta: 'M4 20L20 4 M20 4h-7 M20 4v7',
  cores: 'M8 5a3 3 0 1 0 0 6a3 3 0 1 0 0-6z M16 5a3 3 0 1 0 0 6a3 3 0 1 0 0-6z M12 13a3 3 0 1 0 0 6a3 3 0 1 0 0-6z',
};

export function icone(nome, tamanho = 16) {
  const svg = document.createElementNS(NS_SVG, 'svg');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('width', String(tamanho));
  svg.setAttribute('height', String(tamanho));
  svg.setAttribute('fill', 'none');
  svg.setAttribute('stroke', 'currentColor');
  svg.setAttribute('stroke-width', '1.8');
  svg.setAttribute('stroke-linecap', 'round');
  svg.setAttribute('stroke-linejoin', 'round');
  svg.setAttribute('aria-hidden', 'true');
  svg.setAttribute('class', 'icone');
  const caminho = document.createElementNS(NS_SVG, 'path');
  caminho.setAttribute('d', ICONES[nome] ?? '');
  svg.appendChild(caminho);
  return svg;
}
