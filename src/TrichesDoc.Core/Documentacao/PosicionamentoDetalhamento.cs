using System;
using System.Collections.Generic;
using System.Linq;
using static TrichesDoc.Core.Documentacao.GeometriaPapel;

namespace TrichesDoc.Core.Documentacao
{
    public enum PapelEtiquetaDetalhamento { Trecho, Prumada }

    public enum MotivoRejeicaoPosicao { Invalida, Recorte, Corpo, Chamada, Associacao, Envelope, Imagem }

    public sealed class PosicaoCandidata : IEquatable<PosicaoCandidata>
    {
        public PosicaoCandidata(PontoPapel cabeca, IReadOnlyList<PontoPapel> chamada = null, double? afastamento = null)
        {
            Cabeca = cabeca;
            Chamada = chamada == null ? null : Array.AsReadOnly(chamada.ToArray());
            Afastamento = afastamento;
        }

        public PontoPapel Cabeca { get; }
        public IReadOnlyList<PontoPapel> Chamada { get; }
        public double? Afastamento { get; }

        public bool Equals(PosicaoCandidata outra) => outra != null && Cabeca == outra.Cabeca
            && (Chamada == null ? outra.Chamada == null : outra.Chamada != null && Chamada.SequenceEqual(outra.Chamada));
        public override bool Equals(object obj) => obj is PosicaoCandidata outra && Equals(outra);
        public override int GetHashCode()
        {
            int hash = Cabeca.GetHashCode();
            if (Chamada != null)
                foreach (var ponto in Chamada) hash = unchecked(hash * 397 ^ ponto.GetHashCode());
            return hash;
        }
    }

    public sealed class PosicaoEtiqueta
    {
        internal PosicaoEtiqueta(PosicaoCandidata candidata, CaixaPapel caixa)
        {
            Candidata = candidata;
            Caixa = caixa;
        }

        public PosicaoCandidata Candidata { get; }
        public PontoPapel Cabeca => Candidata.Cabeca;
        public CaixaPapel Caixa { get; }
        public IReadOnlyList<PontoPapel> Chamada => Candidata.Chamada;
    }

    /// <summary>Busca e conferência geométrica para etiquetas de PPCI, em milímetros de papel.</summary>
    public static class PosicionamentoDetalhamento
    {
        private static readonly double[] PassosProximos = { 0, 2, 5 };
        private static readonly double[] PassosComChamada = { 8, 12, 19, 29 };

        public static IReadOnlyList<CaixaPapel> RetangulosRegiao(IReadOnlyList<IReadOnlyList<PontoPapel>> contornos) =>
            GeometriaPapel.RetangulosRegiao(contornos);

        public static IReadOnlyList<TrechoPapel> TrechosChamada(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada)
        {
            if (!caixa.Valida || !ChamadaValida(chamada))
                throw new ArgumentException("Caixa ou percurso inválido.");
            return TrechosVisiveis(caixa, chamada);
        }

        public static IReadOnlyList<long?> ObstaculosCaixa(CaixaPapel caixa, IndiceEspacialDetalhamento indice,
            double folga = 1, int limite = 3, long? chaveIgnorada = null)
        {
            if (!caixa.Valida || !NaoNegativo(folga)) return Array.Empty<long?>();
            return EncontrarObstaculos(caixa.Expandir(folga), indice, chaveIgnorada).Distinct().Take(Math.Max(1, limite)).ToArray();
        }

        public static int InterferenciasChamada(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada,
            IndiceEspacialDetalhamento indice, double folga = 1, long? chaveHospedeiro = null)
        {
            if (!NaoNegativo(folga)) throw new ArgumentOutOfRangeException(nameof(folga));
            return EncontrarInterferencias(TrechosChamada(caixa, chamada), indice, folga, chaveHospedeiro).Count();
        }

        public static MotivoRejeicaoPosicao? ProblemaPosicao(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada,
            IndiceEspacialDetalhamento indice, IReadOnlyList<PontoPapel> recorte = null, double folga = 1,
            long? chaveHospedeiro = null, IndiceEspacialDetalhamento indiceChamadas = null)
        {
            if (!caixa.Valida || !ChamadaValida(chamada) || !NaoNegativo(folga) || !TentarArestasRecorte(recorte, out var arestas))
                return MotivoRejeicaoPosicao.Invalida;
            return ProblemaPosicao(caixa, chamada != null, TrechosVisiveis(caixa, chamada), indice,
                arestas, folga, chaveHospedeiro, indiceChamadas ?? indice);
        }

        public static bool PosicaoLivre(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada, IndiceEspacialDetalhamento indice,
            IReadOnlyList<PontoPapel> recorte = null, double folga = 1, long? chaveHospedeiro = null,
            IndiceEspacialDetalhamento indiceChamadas = null) =>
            !ProblemaPosicao(caixa, chamada, indice, recorte, folga, chaveHospedeiro, indiceChamadas).HasValue;

        /// <summary>Prova o bloqueio de uma prumada antes de medir as opções que usam a mesma ponta.</summary>
        public static bool OrigemChamadaBloqueada(PontoPapel ancora, IndiceEspacialDetalhamento indice,
            IReadOnlyList<PontoPapel> recorte = null, double folga = 1, long? chaveHospedeiro = null,
            ICollection<long?> obstaculos = null)
        {
            if (!ancora.Valido || !NaoNegativo(folga) || !TentarArestasRecorte(recorte, out var arestas)) return false;
            if (arestas != null && (!Dentro(ancora, arestas) || arestas.Any(aresta => Distancia(ancora, aresta) <= folga)))
                return true;
            var area = new TrechoPapel(ancora, ancora).Caixa.Expandir(folga);
            foreach (var item in indice.Consultar(area))
            {
                if (chaveHospedeiro.HasValue && item.Chave == chaveHospedeiro) continue;
                bool contato = item.Trecho.HasValue ? Distancia(ancora, item.Trecho.Value) <= folga + item.Raio
                    : item.Caixa.Expandir(folga).Contem(ancora);
                if (!contato) continue;
                obstaculos?.Add(item.Chave);
                return true;
            }
            return false;
        }

        public static bool EnvelopeChamadaLivre(CaixaPapel caixa, IndiceEspacialDetalhamento indice,
            IReadOnlyList<PontoPapel> recorte = null, double folga = 1, long? chaveHospedeiro = null) =>
            caixa.Valida && NaoNegativo(folga) && TentarArestasRecorte(recorte, out var arestas)
            && EnvelopeLivre(caixa, indice, arestas, folga, chaveHospedeiro);

        /// <summary>Uma etiqueta sem chamada deve ficar inequivocamente mais perto do próprio eixo.</summary>
        public static bool AssociacaoLivre(CaixaPapel caixa, TrechoPapel eixo, IndiceEspacialDetalhamento vizinhos,
            long? chaveHospedeiro = null, double margem = 0.5)
        {
            if (!caixa.Valida || !eixo.Valido || !NaoNegativo(margem)) return false;
            double distancia = Distancia(caixa, eixo);
            double comprimento = eixo.Comprimento;
            double limite = Math.Max(distancia + margem, 1.5 * distancia);

            bool Colinear(PontoPapel ponto)
            {
                var relativo = ponto - eixo.Inicio;
                return Math.Abs(relativo.X * eixo.Direcao.Y - relativo.Y * eixo.Direcao.X) / comprimento <= 0.05;
            }

            foreach (var item in vizinhos.Consultar(caixa.Expandir(limite)))
            {
                if (!item.Trecho.HasValue || (chaveHospedeiro.HasValue && item.Chave == chaveHospedeiro)) continue;
                var trecho = item.Trecho.Value;
                if (comprimento > Epsilon && Colinear(trecho.Inicio) && Colinear(trecho.Fim)) continue;
                if (Distancia(caixa, trecho) <= limite) return false;
            }
            return true;
        }

        /// <summary>Amostra com distância acumulada pela chamada; um cruzamento de linha isolada é tolerado.</summary>
        public static bool ChamadaCruzaDesenho(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada, Func<CaixaPapel, bool> desenhado,
            double ignorar = 1, double passo = 0.5, double janela = 3, int ocorrencias = 3)
        {
            if (!caixa.Valida || !ChamadaValida(chamada) || !Finito(ignorar) || !Finito(janela)
                || !Finito(passo) || passo <= 0 || desenhado == null) return true;
            double proximaAmostra = Math.Max(0, Math.Ceiling(ignorar / passo));
            double totalJanela = Math.Max(1, Math.Round(janela / passo) + 1);
            var amostras = new Queue<bool>();
            double percorrido = 0;
            int acertos = 0;
            foreach (var trecho in TrechosVisiveis(caixa, chamada))
            {
                double comprimento = trecho.Comprimento;
                double fim = percorrido + comprimento;
                double ultima = Math.Floor(fim / passo);
                if (ultima > 9e15) return true;
                for (; proximaAmostra <= ultima; proximaAmostra++)
                {
                    double fracao = (proximaAmostra * passo - percorrido) / comprimento;
                    var ponto = trecho.Em(fracao);
                    bool acerto = desenhado(new TrechoPapel(ponto, ponto).Caixa.Expandir(0.2));
                    amostras.Enqueue(acerto);
                    if (acerto) acertos++;
                    if (amostras.Count > totalJanela && amostras.Dequeue()) acertos--;
                    if (acertos >= ocorrencias) return true;
                }
                percorrido = fim;
            }
            return false;
        }

        public static IEnumerable<PosicaoCandidata> Candidatas(PontoPapel ancora, CaixaPapel contorno,
            PapelEtiquetaDetalhamento papel, TrechoPapel? eixo = null, double afastamento = 2)
        {
            if (!ancora.Valido || !contorno.Valida) yield break;
            if (papel == PapelEtiquetaDetalhamento.Prumada)
            {
                var direcoes = DirecoesRadiais(16);
                foreach (double espaco in new[] { 10.0, 15, 20, 25, 32, 40 })
                    foreach (var direcao in direcoes)
                        yield return CriarCandidata(ancora, direcao, espaco, contorno, comChamada: true, guardaAfastamento: false);
                yield break;
            }

            if (papel != PapelEtiquetaDetalhamento.Trecho || !TentarEixo(eixo, afastamento, out var trecho, out var unitario))
                yield break;
            var fracoes = new List<double> { Math.Max(0.1, Math.Min(0.9, Fracao(ancora, trecho, unitario))) };
            foreach (double fracao in new[] { 0.50, 0.35, 0.65, 0.20, 0.80, 0.10, 0.90 })
                if (fracoes.All(valor => Math.Abs(fracao - valor) > Epsilon)) fracoes.Add(fracao);
            var inicios = fracoes.Select(trecho.Em).ToArray();
            var normais = Normais(unitario);
            var passos = PassosProximos.Concat(PassosComChamada.Take(2)).ToArray();
            for (int passo = 0; passo < passos.Length; passo++)
                foreach (var inicio in inicios)
                    foreach (var normal in normais)
                        yield return CriarCandidata(inicio, normal, afastamento + passos[passo], contorno,
                            comChamada: passo >= PassosProximos.Length, guardaAfastamento: true);
        }

        public static IEnumerable<PosicaoCandidata> CandidatasComplementares(PontoPapel ancora, CaixaPapel contorno,
            PapelEtiquetaDetalhamento papel, TrechoPapel? eixo = null, double afastamento = 2)
        {
            if (!ancora.Valido || !contorno.Valida) yield break;
            var opcoes = new List<PosicaoCandidata>();
            PontoPapel[] inicios;
            PontoPapel? eixoUnitario = null;
            PontoPapel[] direcoes;
            double[] espacos;
            if (papel == PapelEtiquetaDetalhamento.Trecho)
            {
                if (!TentarEixo(eixo, afastamento, out var trecho, out var unitario)) yield break;
                int divisoes = (int)Math.Min(95, Math.Max(2, Math.Ceiling(trecho.Comprimento / 4.0)));
                double fracaoAncora = Fracao(ancora, trecho, unitario);
                var intermediarios = Enumerable.Range(0, divisoes + 1).Select(i => 0.05 + 0.90 * i / divisoes)
                    .OrderBy(fracao => Math.Abs(fracao - fracaoAncora)).Select(trecho.Em).ToArray();
                var normais = Normais(unitario);
                foreach (double passo in PassosProximos)
                    foreach (var inicio in intermediarios)
                        foreach (var normal in normais)
                            opcoes.Add(CriarCandidata(inicio, normal, afastamento + passo, contorno,
                                comChamada: false, guardaAfastamento: true));

                inicios = new[] { trecho.Em(0.5), trecho.Em(0.25), trecho.Em(0.75) };
                direcoes = DirecoesRadiais(16);
                eixoUnitario = unitario;
                espacos = PassosComChamada.Select(passo => afastamento + passo).ToArray();
            }
            else if (papel == PapelEtiquetaDetalhamento.Prumada)
            {
                inicios = new[] { ancora };
                direcoes = DirecoesRadiais(32);
                espacos = new[] { 3.0, 5, 7, 12, 18, 22, 28, 36, 48 };
            }
            else yield break;

            foreach (double espaco in espacos)
                foreach (var inicio in inicios)
                    foreach (var direcao in direcoes)
                    {
                        var opcao = CriarCandidata(inicio, direcao, espaco, contorno,
                            comChamada: true, guardaAfastamento: papel == PapelEtiquetaDetalhamento.Trecho);
                        // Sem imagem calibrada, nada recusa a chamada que corre sobre o próprio tubo.
                        if (eixoUnitario.HasValue && QuaseParalela(opcao.Chamada[1] - opcao.Chamada[0], eixoUnitario.Value)) continue;
                        opcoes.Add(opcao);
                    }

            // A chamada gerada tem somente ponta e cabeça. A cabeça já integra a chave.
            (PontoPapel Cabeca, PontoPapel? Ponta) Chave(PosicaoCandidata opcao) =>
                (Arredondar(opcao.Cabeca), opcao.Chamada == null ? (PontoPapel?)null : Arredondar(opcao.Chamada[0]));
            var vistos = new HashSet<(PontoPapel Cabeca, PontoPapel? Ponta)>(
                Candidatas(ancora, contorno, papel, eixo, afastamento).Select(Chave));
            foreach (var opcao in opcoes)
                if (vistos.Add(Chave(opcao))) yield return opcao;
        }

        /// <summary>Seleciona uma opção segura, com desempate pela ordem em que as opções foram geradas.</summary>
        public static PosicaoEtiqueta EscolherPosicao(IEnumerable<PosicaoCandidata> candidatas, CaixaPapel contorno,
            IndiceEspacialDetalhamento indice, IReadOnlyList<PontoPapel> recorte = null, double folga = 1,
            long? chaveHospedeiro = null, IndiceEspacialDetalhamento indiceChamadas = null, double? margemEnvelope = null,
            bool preferirProximidade = false, TrechoPapel? eixo = null, IndiceEspacialDetalhamento vizinhos = null,
            Func<CaixaPapel, IReadOnlyList<PontoPapel>, bool> aceitar = null,
            IDictionary<MotivoRejeicaoPosicao, HashSet<PosicaoCandidata>> rejeicoes = null)
        {
            if (!contorno.Valida || !NaoNegativo(folga) || !TentarArestasRecorte(recorte, out var arestas)
                || (margemEnvelope.HasValue && !NaoNegativo(margemEnvelope.Value))) return null;

            void Rejeitar(MotivoRejeicaoPosicao motivo, PosicaoCandidata candidata)
            {
                if (rejeicoes == null) return;
                if (!rejeicoes.TryGetValue(motivo, out var itens))
                    rejeicoes.Add(motivo, itens = new HashSet<PosicaoCandidata>());
                itens.Add(candidata);
            }

            var ordenaveis = new List<(PosicaoEtiqueta Posicao, IReadOnlyList<TrechoPapel> Segmentos,
                double Afastamento, bool TemChamada, int Interferencias, double Comprimento)>();
            var indiceRigido = indiceChamadas ?? indice;
            int? totalCorpos = indice?.Contagem;
            int? totalChamadas = indiceChamadas?.Contagem;
            foreach (var candidata in candidatas)
            {
                if (candidata == null || !candidata.Cabeca.Valido || !ChamadaValida(candidata.Chamada)) continue;
                var caixa = contorno.Transladar(candidata.Cabeca);
                if (!caixa.Valida) continue;
                double distancia = 0;
                if (preferirProximidade)
                {
                    if (candidata.Afastamento.HasValue && !NaoNegativo(candidata.Afastamento.Value)) continue;
                    distancia = candidata.Afastamento ?? double.PositiveInfinity;
                }
                bool temChamada = candidata.Chamada != null;
                if (!temChamada && vizinhos != null && eixo.HasValue && !AssociacaoLivre(caixa, eixo.Value, vizinhos, chaveHospedeiro))
                {
                    Rejeitar(MotivoRejeicaoPosicao.Associacao, candidata);
                    continue;
                }
                if (temChamada && margemEnvelope.HasValue)
                {
                    var envelope = caixa;
                    foreach (var ponto in candidata.Chamada) envelope = envelope.Incluir(ponto);
                    envelope = envelope.Expandir(margemEnvelope.Value);
                    if (!envelope.Valida || !EnvelopeLivre(envelope, indiceRigido, arestas, folga, chaveHospedeiro))
                    {
                        Rejeitar(MotivoRejeicaoPosicao.Envelope, candidata);
                        continue;
                    }
                }
                var segmentos = TrechosVisiveis(caixa, candidata.Chamada);
                int interferencias = 0;
                if (indiceChamadas != null)
                {
                    var problema = ProblemaPosicao(caixa, temChamada, segmentos, indice, arestas, folga, chaveHospedeiro, indiceRigido);
                    if (problema.HasValue)
                    {
                        Rejeitar(problema.Value, candidata);
                        continue;
                    }
                    interferencias = EncontrarInterferencias(segmentos, indice, folga, chaveHospedeiro).Count();
                }
                ordenaveis.Add((new PosicaoEtiqueta(candidata, caixa), segmentos, distancia,
                    indiceChamadas != null && temChamada, interferencias, Math.Round(segmentos.Sum(trecho => trecho.Comprimento), 8)));
            }

            var ordenadas = ordenaveis.OrderBy(item => item.Afastamento).ThenBy(item => item.TemChamada)
                .ThenBy(item => item.Interferencias).ThenBy(item => item.Comprimento);
            foreach (var item in ordenadas)
            {
                var posicao = item.Posicao;
                // Com índice de chamadas, a coleta já validou a geometria. Revalide se houve inclusão
                // de obstáculos durante a enumeração das candidatas ou no filtro de imagem.
                if (indiceChamadas == null || totalCorpos != indice.Contagem || totalChamadas != indiceChamadas.Contagem)
                {
                    var problema = ProblemaPosicao(posicao.Caixa, posicao.Chamada != null, item.Segmentos,
                        indice, arestas, folga, chaveHospedeiro, indiceRigido);
                    if (problema.HasValue)
                    {
                        Rejeitar(problema.Value, posicao.Candidata);
                        continue;
                    }
                }
                if (aceitar != null && !aceitar(posicao.Caixa, posicao.Chamada))
                {
                    Rejeitar(MotivoRejeicaoPosicao.Imagem, posicao.Candidata);
                    continue;
                }
                return posicao;
            }
            return null;
        }

        private static bool TentarEixo(TrechoPapel? eixo, double afastamento, out TrechoPapel trecho, out PontoPapel unitario)
        {
            trecho = eixo.GetValueOrDefault();
            unitario = default;
            if (!eixo.HasValue || !trecho.Valido || !(afastamento >= 0.5 && afastamento <= 30)) return false;
            double comprimento = trecho.Comprimento;
            if (comprimento <= Epsilon) return false;
            unitario = trecho.Direcao * (1 / comprimento);
            return true;
        }

        private static double Fracao(PontoPapel ponto, TrechoPapel trecho, PontoPapel unitario) =>
            (ponto - trecho.Inicio).Produto(unitario) / trecho.Comprimento;

        private static PontoPapel[] Normais(PontoPapel direcao) => new[]
        {
            new PontoPapel(-direcao.Y, direcao.X), new PontoPapel(direcao.Y, -direcao.X),
        };

        private static bool QuaseParalela(PontoPapel vetor, PontoPapel unitario)
        {
            double comprimento = Math.Sqrt(vetor.Produto(vetor));
            return comprimento > Epsilon && Math.Abs(vetor.X * unitario.Y - vetor.Y * unitario.X) <= 0.3 * comprimento;
        }

        private static PontoPapel[] DirecoesRadiais(int total)
        {
            var direcoes = new PontoPapel[total];
            for (int i = 0; i < total; i++)
            {
                double angulo = i * 2 * Math.PI / total;
                direcoes[i] = new PontoPapel(Math.Cos(angulo), Math.Sin(angulo));
            }
            return direcoes;
        }

        private static PontoPapel Arredondar(PontoPapel ponto) => new PontoPapel(Math.Round(ponto.X, 8), Math.Round(ponto.Y, 8));

        private static PosicaoCandidata CriarCandidata(PontoPapel inicio, PontoPapel direcao, double afastamento,
            CaixaPapel contorno, bool comChamada, bool guardaAfastamento)
        {
            var centro = new PontoPapel((contorno.MinX + contorno.MaxX) / 2, (contorno.MinY + contorno.MaxY) / 2);
            double apoio = ((contorno.MaxX - contorno.MinX) * Math.Abs(direcao.X)
                + (contorno.MaxY - contorno.MinY) * Math.Abs(direcao.Y)) / 2;
            if (comChamada) apoio = Math.Max(apoio, centro.Produto(direcao));
            var cabeca = inicio + direcao * (afastamento + apoio) - centro;
            return new PosicaoCandidata(cabeca, comChamada ? new[] { inicio, cabeca } : null,
                guardaAfastamento ? (double?)afastamento : null);
        }

        private static bool ChamadaValida(IReadOnlyList<PontoPapel> chamada) =>
            chamada == null || (chamada.Count >= 2 && chamada.All(ponto => ponto.Valido));

        private static IReadOnlyList<TrechoPapel> TrechosVisiveis(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada)
        {
            if (chamada == null) return Array.Empty<TrechoPapel>();
            var segmentos = new List<TrechoPapel>();
            for (int i = 1; i < chamada.Count; i++)
                if (chamada[i - 1] != chamada[i]) segmentos.Add(new TrechoPapel(chamada[i - 1], chamada[i]));
            while (segmentos.Count > 0)
            {
                int ultimo = segmentos.Count - 1;
                var trecho = segmentos[ultimo];
                if (!Atravessa(trecho, caixa, out double inicio, out double fim) || fim < 1) break;
                if (inicio > 0)
                {
                    segmentos[ultimo] = new TrechoPapel(trecho.Inicio, trecho.Em(inicio));
                    break;
                }
                segmentos.RemoveAt(ultimo);
            }
            return segmentos;
        }

        private static IEnumerable<long?> EncontrarObstaculos(CaixaPapel caixa, IndiceEspacialDetalhamento indice, long? ignorar)
        {
            TrechoPapel[] arestas = null;
            foreach (var item in indice.Consultar(caixa))
            {
                if (ignorar.HasValue && item.Chave == ignorar) continue;
                if (!item.Trecho.HasValue || Atravessa(item.Trecho.Value, caixa))
                {
                    yield return item.Chave;
                    continue;
                }
                if (item.Raio == 0) continue;
                if (arestas == null) arestas = Fechar(caixa.Cantos(), 4);
                if (arestas.Any(aresta => EstaoProximos(item.Trecho.Value, aresta, item.Raio))) yield return item.Chave;
            }
        }

        private static IEnumerable<IndiceEspacialDetalhamento.Obstaculo> EncontrarInterferencias(
            IReadOnlyList<TrechoPapel> segmentos, IndiceEspacialDetalhamento indice, double folga, long? ignorar)
        {
            var vistos = new HashSet<IndiceEspacialDetalhamento.Obstaculo>();
            foreach (var trecho in segmentos)
            {
                foreach (var item in indice.Consultar(trecho.Caixa.Expandir(folga)))
                {
                    if ((ignorar.HasValue && item.Chave == ignorar) || vistos.Contains(item)) continue;
                    bool contato = item.Trecho.HasValue ? EstaoProximos(trecho, item.Trecho.Value, folga + item.Raio)
                        : Atravessa(trecho, item.Caixa.Expandir(folga));
                    if (contato && vistos.Add(item)) yield return item;
                }
            }
        }

        private static bool EnvelopeLivre(CaixaPapel caixa, IndiceEspacialDetalhamento indice, TrechoPapel[] recorte,
            double folga, long? chaveHospedeiro)
        {
            var margem = caixa.Expandir(folga);
            return Dentro(margem, recorte) && !EncontrarObstaculos(margem, indice, chaveHospedeiro).Any();
        }

        private static MotivoRejeicaoPosicao? ProblemaPosicao(CaixaPapel caixa, bool temChamada, IReadOnlyList<TrechoPapel> segmentos,
            IndiceEspacialDetalhamento indice, TrechoPapel[] recorte, double folga, long? chaveHospedeiro,
            IndiceEspacialDetalhamento indiceChamadas)
        {
            var ampliada = caixa.Expandir(folga);
            if (!Dentro(ampliada, recorte)) return MotivoRejeicaoPosicao.Recorte;
            if (temChamada && segmentos.Count == 0) return MotivoRejeicaoPosicao.Chamada;
            // Para uma etiqueta sem chamada, ao próprio eixo se aplica o afastamento escolhido, e não a folga geral.
            bool colisao = !temChamada && chaveHospedeiro.HasValue
                ? EncontrarObstaculos(ampliada, indice, chaveHospedeiro).Any() || EncontrarObstaculos(caixa, indice, null).Any()
                : EncontrarObstaculos(ampliada, indice, null).Any();
            if (colisao) return MotivoRejeicaoPosicao.Corpo;

            for (int i = 0; i < segmentos.Count; i++)
            {
                var trecho = segmentos[i];
                if (Atravessa(trecho, caixa, out double inicio, out _) && (i < segmentos.Count - 1 || inicio < 1 - Epsilon))
                    return MotivoRejeicaoPosicao.Chamada;
                if (recorte != null && (!Dentro(trecho.Inicio, recorte) || !Dentro(trecho.Fim, recorte)
                    || recorte.Any(aresta => EstaoProximos(trecho, aresta, folga))))
                    return MotivoRejeicaoPosicao.Chamada;
            }
            if (EncontrarInterferencias(segmentos, indiceChamadas, folga, chaveHospedeiro).Any())
                return MotivoRejeicaoPosicao.Chamada;
            return null;
        }
    }
}
