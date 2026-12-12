using System;
using System.Collections.Generic;

namespace TrichesDoc.Core.Documentacao
{
    /// <summary>Grade de obstáculos em milímetros de papel; caixas e segmentos de largura opcional.</summary>
    public sealed class IndiceEspacialDetalhamento
    {
        private const int MaximoCelulas = 256;
        private const double MaiorCoordenadaCelula = 9e15;
        private readonly double tamanhoCelula;
        private readonly Dictionary<(long X, long Y), List<int>> grade = new Dictionary<(long X, long Y), List<int>>();
        private readonly List<int> largos = new List<int>();
        private readonly List<Obstaculo> itens = new List<Obstaculo>();

        public IndiceEspacialDetalhamento(double celula = 10)
        {
            if (!GeometriaPapel.Finito(celula) || celula <= 0)
                throw new ArgumentOutOfRangeException(nameof(celula), "A célula precisa ter tamanho positivo.");
            tamanhoCelula = celula;
        }

        public int Contagem => itens.Count;

        public void AdicionarCaixa(CaixaPapel caixa, long? chave = null)
        {
            if (!caixa.Valida) throw new ArgumentException("Caixa inválida.", nameof(caixa));
            Adicionar(new Obstaculo(caixa, chave, null, 0));
        }

        internal void AdicionarCaixaComEixo(CaixaPapel caixa, long? chave, IndiceEspacialDetalhamento eixos,
            IEnumerable<PontoPapel> pontos)
        {
            AdicionarCaixa(caixa, chave);
            PontoPapel? anterior = null;
            foreach (var ponto in pontos)
            {
                if (anterior.HasValue && anterior.Value != ponto)
                    eixos.AdicionarTrecho(anterior.Value, ponto, chave);
                anterior = ponto;
            }
        }

        public void AdicionarTrecho(PontoPapel inicio, PontoPapel fim, long? chave = null, double largura = 0)
        {
            var trecho = new TrechoPapel(inicio, fim);
            if (!trecho.Valido) throw new ArgumentException("Coordenadas inválidas.");
            if (!GeometriaPapel.NaoNegativo(largura)) throw new ArgumentOutOfRangeException(nameof(largura));
            double raio = largura / 2;
            Adicionar(new Obstaculo(trecho.Caixa.Expandir(raio), chave, trecho, raio));
        }

        private void Adicionar(Obstaculo obstaculo)
        {
            int posicao = itens.Count;
            itens.Add(obstaculo);
            if (!TentarLimites(obstaculo.Caixa, out var limites))
            {
                largos.Add(posicao);
                return;
            }
            foreach (var celula in Celulas(limites))
            {
                if (!grade.TryGetValue(celula, out var ocupantes))
                    grade.Add(celula, ocupantes = new List<int>());
                ocupantes.Add(posicao);
            }
        }

        internal IEnumerable<Obstaculo> Consultar(CaixaPapel caixa)
        {
            if (!TentarLimites(caixa, out var limites))
            {
                foreach (var item in itens)
                    if (item.Caixa.Sobrepoe(caixa)) yield return item;
                yield break;
            }

            foreach (int i in largos)
                if (itens[i].Caixa.Sobrepoe(caixa)) yield return itens[i];

            // Emita cada obstáculo só na primeira célula da interseção das duas caixas.
            // Assim consultas aninhadas são independentes, sem conjunto de candidatos por consulta.
            for (long x = limites.Esquerda; x <= limites.Direita; x++)
            for (long y = limites.Baixo; y <= limites.Alto; y++)
            {
                if (!grade.TryGetValue((x, y), out var ocupantes)) continue;
                foreach (int i in ocupantes)
                {
                    var item = itens[i];
                    if (!item.Caixa.Sobrepoe(caixa)) continue;
                    if (x != limites.Esquerda && x != Math.Floor(item.Caixa.MinX / tamanhoCelula)) continue;
                    if (y != limites.Baixo && y != Math.Floor(item.Caixa.MinY / tamanhoCelula)) continue;
                    yield return item;
                }
            }
        }

        private bool TentarLimites(CaixaPapel caixa, out (long Esquerda, long Baixo, long Direita, long Alto) limites)
        {
            limites = default;
            var esquerda = Math.Floor(caixa.MinX / tamanhoCelula);
            var baixo = Math.Floor(caixa.MinY / tamanhoCelula);
            var direita = Math.Floor(caixa.MaxX / tamanhoCelula);
            var alto = Math.Floor(caixa.MaxY / tamanhoCelula);
            if (esquerda < -MaiorCoordenadaCelula || baixo < -MaiorCoordenadaCelula
                || direita > MaiorCoordenadaCelula || alto > MaiorCoordenadaCelula
                || (direita - esquerda + 1) * (alto - baixo + 1) > MaximoCelulas)
                return false;
            limites = ((long)esquerda, (long)baixo, (long)direita, (long)alto);
            return true;
        }

        private static IEnumerable<(long X, long Y)> Celulas((long Esquerda, long Baixo, long Direita, long Alto) limites)
        {
            for (long x = limites.Esquerda; x <= limites.Direita; x++)
                for (long y = limites.Baixo; y <= limites.Alto; y++)
                    yield return (x, y);
        }

        internal sealed class Obstaculo
        {
            internal Obstaculo(CaixaPapel caixa, long? chave, TrechoPapel? trecho, double raio)
            {
                Caixa = caixa;
                Chave = chave;
                Trecho = trecho;
                Raio = raio;
            }

            internal CaixaPapel Caixa { get; }
            internal long? Chave { get; }
            internal TrechoPapel? Trecho { get; }
            internal double Raio { get; }
        }
    }
}
