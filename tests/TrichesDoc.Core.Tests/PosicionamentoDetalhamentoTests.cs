using System;
using System.Collections.Generic;
using System.Linq;
using TrichesDoc.Core.Documentacao;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class PosicionamentoDetalhamentoTests
    {
        private static readonly CaixaPapel Contorno = new CaixaPapel(-1, -1, 1, 1);

        [Fact]
        public void Regiao_ConservaFuroIndependentementeDoSentidoDosContornos()
        {
            var externo = Caminho((0, 0), (10, 0), (10, 10), (0, 10));
            var interno = Caminho((2, 2), (8, 2), (8, 8), (2, 8));
            var retangulos = PosicionamentoDetalhamento.RetangulosRegiao(new IReadOnlyList<PontoPapel>[] { externo, interno });
            var invertidos = PosicionamentoDetalhamento.RetangulosRegiao(new IReadOnlyList<PontoPapel>[]
            {
                interno.Reverse().ToArray(), externo.Reverse().ToArray(),
            });
            Assert.Equal(retangulos.ToArray(), invertidos.ToArray());
            Assert.Equal(4, retangulos.Count);
            Assert.Contains(retangulos, caixa => caixa.Contem(Ponto(1, 4)));
            Assert.DoesNotContain(retangulos, caixa => caixa.Contem(Ponto(5, 5)));
            Assert.Throws<ArgumentException>(() => PosicionamentoDetalhamento.RetangulosRegiao(new IReadOnlyList<PontoPapel>[]
            {
                externo, Caminho((8, 8), (12, 8), (12, 12), (8, 12)),
            }));
        }

        [Fact]
        public void Busca_PreservaAReferenciaDaCaixaAssimetrica()
        {
            var indice = new IndiceEspacialDetalhamento();
            var cabeca = new PosicaoCandidata(Ponto(10, 6));
            var contorno = new CaixaPapel(0, -1, 10, 1);
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(new[] { cabeca }, contorno, indice);
            Assert.Equal(new CaixaPapel(10, 5, 20, 7), posicao.Caixa);
            indice.AdicionarCaixa(new CaixaPapel(18, 5, 22, 8));
            Assert.Null(PosicionamentoDetalhamento.EscolherPosicao(new[] { cabeca }, contorno, indice));
        }

        [Fact]
        public void RecorteConcavo_RejeitaCorpoQueInvadeReentranciaEChamadaQueAtravessaDeUmLadoAoOutro()
        {
            var recorte = Caminho((0, 0), (10, 0), (10, 10), (6, 10), (6, 4), (4, 4), (4, 10), (0, 10));
            var indice = new IndiceEspacialDetalhamento();
            Assert.Equal(MotivoRejeicaoPosicao.Recorte, PosicionamentoDetalhamento.ProblemaPosicao(
                new CaixaPapel(3, 7, 7, 8), null, indice, recorte, folga: 0));
            Assert.Equal(MotivoRejeicaoPosicao.Chamada, PosicionamentoDetalhamento.ProblemaPosicao(
                new CaixaPapel(7, 7, 8, 8), Caminho((3, 7.5), (7.5, 7.5)), indice, recorte, folga: 0));
            Assert.True(PosicionamentoDetalhamento.PosicaoLivre(new CaixaPapel(1, 7, 2, 8), null, indice, recorte, folga: 0));
        }

        [Fact]
        public void Chamada_OrdenaPeloMenorCruzamentoComFundoEProtegeAsAnotacoes()
        {
            var modelo = new IndiceEspacialDetalhamento();
            var anotacoes = new IndiceEspacialDetalhamento();
            modelo.AdicionarTrecho(Ponto(3, -2), Ponto(3, 2), 41);
            var curta = new PosicaoCandidata(Ponto(7, 0), Caminho((0, 0), (7, 0)));
            var longa = new PosicaoCandidata(Ponto(0, 12), Caminho((0, 0), (0, 12)));
            var candidatas = new[] { curta, longa };
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(candidatas, Contorno, modelo,
                folga: 0, indiceChamadas: anotacoes);
            Assert.Same(longa, posicao.Candidata);
            Assert.True(PosicionamentoDetalhamento.PosicaoLivre(Contorno.Transladar(curta.Cabeca), curta.Chamada, modelo,
                folga: 0, indiceChamadas: anotacoes));
            anotacoes.AdicionarTrecho(Ponto(3, -2), Ponto(3, 2), 41);
            Assert.False(PosicionamentoDetalhamento.PosicaoLivre(Contorno.Transladar(curta.Cabeca), curta.Chamada, modelo,
                folga: 0, indiceChamadas: anotacoes));
        }

        [Fact]
        public void Hospedeiro_RecebeAChamadaSemPermitirCobrirSeuCorpo()
        {
            var indice = new IndiceEspacialDetalhamento();
            indice.AdicionarTrecho(Ponto(-15, 0), Ponto(15, 0), 54, largura: 2);
            var caixa = new CaixaPapel(-1, 5, 1, 7);
            var chamada = Caminho((0, 0), (0, 6));
            Assert.True(PosicionamentoDetalhamento.PosicaoLivre(caixa, chamada, indice, chaveHospedeiro: 54));
            Assert.False(PosicionamentoDetalhamento.PosicaoLivre(caixa, chamada, indice));
            Assert.False(PosicionamentoDetalhamento.PosicaoLivre(new CaixaPapel(0, 0.5, 1, 2), null, indice,
                folga: 0, chaveHospedeiro: 54));
            var bloqueadores = new List<long?>();
            Assert.True(PosicionamentoDetalhamento.OrigemChamadaBloqueada(Ponto(0, 1.5), indice, folga: 0.5,
                obstaculos: bloqueadores));
            Assert.Equal(new long?[] { 54 }, bloqueadores.ToArray());
            Assert.False(PosicionamentoDetalhamento.OrigemChamadaBloqueada(Ponto(0, 1.5), indice, folga: 0.5,
                chaveHospedeiro: 54));
        }

        [Fact]
        public void Trecho_ProcuraAmostraIntermediariaAntesDeSeAfastar()
        {
            var eixo = new TrechoPapel(Ponto(0, 0), Ponto(100, 0));
            var indice = new IndiceEspacialDetalhamento();
            foreach (double x in new[] { 10, 20, 35, 50, 65, 80, 90 })
            {
                indice.AdicionarCaixa(new CaixaPapel(x - 0.25, 2.75, x + 0.25, 3.25));
                indice.AdicionarCaixa(new CaixaPapel(x - 0.25, -3.25, x + 0.25, -2.75));
            }
            var primaria = PosicionamentoDetalhamento.Candidatas(Ponto(50, 0), Contorno, PapelEtiquetaDetalhamento.Trecho, eixo);
            var complementar = PosicionamentoDetalhamento.CandidatasComplementares(Ponto(50, 0), Contorno,
                PapelEtiquetaDetalhamento.Trecho, eixo);
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(primaria.Concat(complementar), Contorno, indice,
                folga: 0, preferirProximidade: true);
            Assert.Equal(3, Math.Abs(posicao.Cabeca.Y));
            Assert.Null(posicao.Chamada);
        }

        [Fact]
        public void Trecho_ChamadaComplementarNaoCorreSobreOEixo()
        {
            // Sem imagem calibrada, nada recusa uma chamada desenhada em cima do próprio tubo.
            // O segundo contorno tem a cabeça na ponta esquerda do texto: a chamada não segue a direção radial.
            foreach (var contorno in new[] { new CaixaPapel(-3, -1, 3, 1), new CaixaPapel(0, -1, 20, 1) })
            foreach (var eixo in new[] { new TrechoPapel(Ponto(0, 0), Ponto(10, 0)), new TrechoPapel(Ponto(0, 0), Ponto(8, 8)) })
            {
                var unitario = (eixo.Fim - eixo.Inicio) * (1 / Math.Sqrt((eixo.Fim - eixo.Inicio).Produto(eixo.Fim - eixo.Inicio)));
                var chamadas = PosicionamentoDetalhamento.CandidatasComplementares(eixo.Em(0.5), contorno,
                    PapelEtiquetaDetalhamento.Trecho, eixo).Where(opcao => opcao.Chamada != null).ToArray();
                Assert.NotEmpty(chamadas);
                foreach (var opcao in chamadas)
                {
                    var direcao = opcao.Chamada[1] - opcao.Chamada[0];
                    double seno = Math.Abs(direcao.X * unitario.Y - direcao.Y * unitario.X) / Math.Sqrt(direcao.Produto(direcao));
                    Assert.True(seno > 0.3, $"Chamada na direção ({direcao.X:0.##}; {direcao.Y:0.##}) segue o eixo do trecho.");
                }
            }
        }

        [Fact]
        public void Prumada_UsaAnelComplementarDentroDoRecorte()
        {
            var recorte = Caminho((-9, -9), (9, -9), (9, 9), (-9, 9));
            var indice = new IndiceEspacialDetalhamento();
            var ancora = Ponto(0, 0);
            var primarias = PosicionamentoDetalhamento.Candidatas(ancora, Contorno, PapelEtiquetaDetalhamento.Prumada);
            Assert.Null(PosicionamentoDetalhamento.EscolherPosicao(primarias, Contorno, indice, recorte));
            var complementares = PosicionamentoDetalhamento.CandidatasComplementares(ancora, Contorno, PapelEtiquetaDetalhamento.Prumada);
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(complementares, Contorno, indice, recorte, margemEnvelope: 0.25);
            Assert.NotNull(posicao);
            Assert.Equal(ancora, posicao.Chamada[0]);
            Assert.True(PosicionamentoDetalhamento.PosicaoLivre(posicao.Caixa, posicao.Chamada, indice, recorte));
        }

        [Fact]
        public void Associacao_EscolheOutroLadoQuandoAEtiquetaConfundiriaDoisTrechos()
        {
            var eixo = new TrechoPapel(Ponto(0, 0), Ponto(40, 0));
            var contorno = new CaixaPapel(-3, -1.5, 3, 1.5);
            var vizinhos = new IndiceEspacialDetalhamento();
            vizinhos.AdicionarTrecho(eixo.Inicio, eixo.Fim, 51);
            vizinhos.AdicionarTrecho(Ponto(0, 6), Ponto(40, 6), 52);
            var candidatas = PosicionamentoDetalhamento.Candidatas(Ponto(20, 0), contorno, PapelEtiquetaDetalhamento.Trecho, eixo);
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(candidatas, contorno, new IndiceEspacialDetalhamento(),
                chaveHospedeiro: 51, indiceChamadas: new IndiceEspacialDetalhamento(), preferirProximidade: true, eixo: eixo, vizinhos: vizinhos);
            Assert.Equal(new CaixaPapel(17, -5, 23, -2), posicao.Caixa);
            Assert.Null(posicao.Chamada);
        }

        [Fact]
        public void Associacao_TrechoCurtoConservaACaixaEMudaOLadoDaEtiquetaVizinha()
        {
            var corpos = new IndiceEspacialDetalhamento();
            var eixos = new IndiceEspacialDetalhamento();
            var trecho = new TrechoPapel(Ponto(0, 0), Ponto(40, 0));
            eixos.AdicionarTrecho(trecho.Inicio, trecho.Fim, 51);
            var curta = new CaixaPapel(14.5, 7.5, 25.5, 8.5);
            corpos.AdicionarCaixaComEixo(curta, 52, eixos, Caminho((15, 8), (25, 8)));

            Assert.Equal(curta, Assert.Single(corpos.Consultar(curta)).Caixa);
            var contorno = new CaixaPapel(-3, -1, 3, 1);
            var candidatas = PosicionamentoDetalhamento.Candidatas(Ponto(20, 0), contorno,
                PapelEtiquetaDetalhamento.Trecho, trecho, afastamento: 4);
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(candidatas, contorno, corpos,
                chaveHospedeiro: 51, indiceChamadas: new IndiceEspacialDetalhamento(),
                preferirProximidade: true, eixo: trecho, vizinhos: eixos);
            Assert.Equal(new CaixaPapel(17, -6, 23, -4), posicao.Caixa);
            Assert.Null(posicao.Chamada);
        }

        [Fact]
        public void Associacao_ProjecaoVerticalConservaACaixaSemCriarEixoDeComprimentoZero()
        {
            var corpos = new IndiceEspacialDetalhamento();
            var eixos = new IndiceEspacialDetalhamento();
            corpos.AdicionarCaixaComEixo(Contorno, null, eixos, Caminho((0, 0), (0, 0)));
            Assert.Equal(1, corpos.Contagem);
            Assert.Equal(0, eixos.Contagem);
        }

        [Fact]
        public void Diagnostico_DistingueColisaoEnvelopeEImagemSemContarDuasVezes()
        {
            var anotacoes = new IndiceEspacialDetalhamento();
            anotacoes.AdicionarCaixa(new CaixaPapel(1, 5, 2, 6), 71);
            var indice = new IndiceEspacialDetalhamento();
            indice.AdicionarCaixa(new CaixaPapel(4, 4, 6, 6), 72);
            var opcoes = new[]
            {
                new PosicaoCandidata(Ponto(12, 8), Caminho((0, 0), (12, 8))),
                new PosicaoCandidata(Ponto(5, 5)),
                new PosicaoCandidata(Ponto(15, 5)),
                new PosicaoCandidata(Ponto(25, 5)),
            };
            var rejeicoes = new Dictionary<MotivoRejeicaoPosicao, HashSet<PosicaoCandidata>>();
            for (int repeticao = 0; repeticao < 2; repeticao++)
            {
                var posicao = PosicionamentoDetalhamento.EscolherPosicao(opcoes, Contorno, indice, folga: 0,
                    indiceChamadas: anotacoes, margemEnvelope: 0, aceitar: (caixa, chamada) => caixa.MinX >= 24,
                    rejeicoes: rejeicoes);
                Assert.Same(opcoes[3], posicao.Candidata);
            }
            Assert.Equal(3, rejeicoes.Count);
            Assert.Single(rejeicoes[MotivoRejeicaoPosicao.Envelope]);
            Assert.Single(rejeicoes[MotivoRejeicaoPosicao.Corpo]);
            Assert.Single(rejeicoes[MotivoRejeicaoPosicao.Imagem]);
        }

        [Fact]
        public void Imagem_ToleraLinhaIsoladaNoCotoveloERecusaFaixaPreenchida()
        {
            var caixa = new CaixaPapel(3.7, 4.2, 4.3, 4.8);
            var chamada = Caminho((0, 0), (2.5, 0), (4, 4.5));
            Assert.False(PosicionamentoDetalhamento.ChamadaCruzaDesenho(caixa, chamada,
                amostra => amostra.MinX <= 2.5 && amostra.MaxX >= 2.5));
            Assert.True(PosicionamentoDetalhamento.ChamadaCruzaDesenho(caixa, chamada,
                amostra => amostra.MinX <= 3.2 && amostra.MaxX >= 2));
        }

        [Fact]
        public void Indice_ConsultasAninhadasMantemOrdemSemRepetirCaixasEntreCelulas()
        {
            var indice = new IndiceEspacialDetalhamento();
            indice.AdicionarCaixa(new CaixaPapel(-500, -500, 500, 500), 1);
            indice.AdicionarCaixa(new CaixaPapel(-30, -10, 20, 35), 2);
            indice.AdicionarCaixa(new CaixaPapel(-5, -25, 10, 20), 3);
            indice.AdicionarTrecho(Ponto(10, 0), Ponto(20, 0), 4);
            var area = new CaixaPapel(-15, -10, 10, 10);
            var esperadas = new long?[] { 1, 2, 3, 4 };
            var externas = new List<long?>();
            foreach (var item in indice.Consultar(area))
            {
                externas.Add(item.Chave);
                Assert.Equal(esperadas, indice.Consultar(area).Select(o => o.Chave));
            }
            Assert.Equal(esperadas, externas);
        }

        [Fact]
        public void Indice_ConfereConsultasComVarreduraIncluindoBordasECoordenadasNegativas()
        {
            var indice = new IndiceEspacialDetalhamento(2.5);
            var gerador = new Random(871);
            CaixaPapel Gerar(int max)
            {
                int x = gerador.Next(-50, 50), y = gerador.Next(-50, 50);
                return new CaixaPapel(x, y, x + gerador.Next(max), y + gerador.Next(max));
            }
            var caixas = Enumerable.Range(0, 200).Select(_ => Gerar(55)).ToList();
            for (int i = 0; i < caixas.Count; i++) indice.AdicionarCaixa(caixas[i], i);
            for (int i = 0; i < 100; i++)
            {
                var area = Gerar(80);
                var esperado = Enumerable.Range(0, caixas.Count).Where(j => caixas[j].Sobrepoe(area));
                Assert.Equal(esperado, indice.Consultar(area).Select(o => (int)o.Chave.Value).OrderBy(j => j));
            }
        }

        [Fact]
        public void Busca_RevalidaSeFiltroDeImagemAdicionarObstaculo()
        {
            var indice = new IndiceEspacialDetalhamento();
            var candidatas = new[] { new PosicaoCandidata(Ponto(0, 0)), new PosicaoCandidata(Ponto(10, 0)) };
            var posicao = PosicionamentoDetalhamento.EscolherPosicao(candidatas, Contorno, indice,
                indiceChamadas: new IndiceEspacialDetalhamento(), aceitar: (caixa, chamada) =>
                {
                    if (caixa.MinX > 0) return true;
                    indice.AdicionarCaixa(new CaixaPapel(9, -1, 11, 1));
                    return false;
                });
            Assert.Null(posicao);
        }

        [Fact]
        public void Indice_ObstaculoComExtensaoGrandeApareceEmConsultaLocal()
        {
            var indice = new IndiceEspacialDetalhamento();
            indice.AdicionarTrecho(Ponto(-1e10, 0), Ponto(1e10, 0), 64);
            Assert.Equal(new long?[] { 64 }, PosicionamentoDetalhamento.ObstaculosCaixa(
                new CaixaPapel(1e7, -1, 1e7 + 1, 1), indice).ToArray());
            Assert.Empty(PosicionamentoDetalhamento.ObstaculosCaixa(new CaixaPapel(1e7, 3, 1e7 + 1, 4), indice));
        }

        private static PontoPapel Ponto(double x, double y) => new PontoPapel(x, y);
        private static PontoPapel[] Caminho(params (double X, double Y)[] pontos) => pontos.Select(p => Ponto(p.X, p.Y)).ToArray();
    }
}
