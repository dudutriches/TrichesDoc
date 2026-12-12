using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal sealed class EtiquetaPosicionada
    {
        internal ElementId Id { get; set; }
        internal long HostId { get; set; }
        internal string Texto { get; set; }
        internal CaixaPapel Caixa { get; set; }
        internal IReadOnlyList<PontoPapel> Chamada { get; set; }
        internal CaixaPapel? Envelope { get; set; }
        internal bool MedidaVisual { get; set; }
        internal int InterferenciasModelo { get; set; }
    }

    internal static class PosicionarEtiquetaRevit
    {
        internal const double Espessura = 0.5;
        internal const string DescricaoNaoCabe = "A descrição não cabe no comprimento visível do trecho.";
        private const int TentativasNativas = 8;

        internal static EtiquetaPosicionada Criar(Document doc, ViewPlan vista, AlvoDetalhamento alvo,
            FamilySymbol tipo, DetalhamentoFrame frame, DetalhamentoObstaculos obstaculos,
            IReadOnlyList<MedidaTintaDetalhamento> amostras, double folga, double afastamento,
            bool descricaoComChamada = false)
        {
            Element host = doc.GetElement(alvo.IdElemento);
            if (host == null || !Visivel(vista, host))
                throw new DetalhamentoIndisponivelException("Hospedeiro indisponível na vista.");

            var referencia = new Reference(host);
            XYZ meio = NoTrecho(alvo, 0.5);
            PontoPapel ancora = frame.Paper(meio);
            var eixo = new TrechoPapel(frame.Paper(alvo.Inicio), frame.Paper(alvo.Fim));
            var tag = IndependentTag.Create(doc, tipo.Id, vista.Id, referencia, false, TagOrientation.Horizontal, meio);
            if (tag == null) throw new DetalhamentoIndisponivelException("O Revit recusou a criação do identificador.");
            doc.Regenerate();
            string texto = tag.TagText;
            if (string.IsNullOrWhiteSpace(texto))
                throw new DetalhamentoIndisponivelException("Identificador sem conteúdo para este hospedeiro.");
            if (alvo.Padrao.StartsWith(RedesHidrossanitarias.Prefixo, StringComparison.Ordinal))
            {
                if (alvo.Papel == PapeisAlvo.Prumada && !PadraoHidrossanitario.ExibeCodigoDeColuna(texto))
                    throw new DetalhamentoIndisponivelException("O identificador não apresenta um código de coluna reconhecido.");
                if (alvo.Papel == PapeisAlvo.Trecho && !TiposDetalhamentoPadrao.ExibeDiametro(texto))
                    throw new DetalhamentoIndisponivelException("O identificador não apresenta o diâmetro do trecho.");
            }
            bool descricao = alvo.Perfil == PerfisEtiqueta.DescricaoDiametro;
            if (alvo.RamalId.HasValue && !(descricao
                    ? TiposDetalhamentoPadrao.TemDescricao(texto, tipo.Name)
                    : TiposDetalhamentoPadrao.ExibeDiametro(texto) && !TiposDetalhamentoPadrao.TemPalavrasDeMaterial(texto)))
                throw new DetalhamentoIndisponivelException("O texto do tipo selecionado não corresponde ao formato solicitado.");

            CaixaPapel nativa = MedirCorpo(doc, vista, frame, tag, referencia);
            var amostra = amostras.Where(item => item.TipoId == ElementIdCompat.Valor(tipo.Id)
                    && item.Texto == texto && CaixasEquivalentes(item.Nativa, nativa))
                .OrderByDescending(item => item.HostId == alvo.Id).FirstOrDefault();
            CaixaPapel contorno = amostra?.Tinta ?? nativa;
            Parameter largura = host.get_Parameter(alvo.Categoria == CategoriasAlvo.Tubulacao
                ? BuiltInParameter.RBS_PIPE_OUTER_DIAMETER : BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM);
            double raio = largura?.HasValue == true ? largura.AsDouble() * frame.PaperScale / 2 : 0;
            double margemRaster = Math.Max(0, Math.Min(folga, Math.Min(0.5, afastamento - raio - 0.3)));
            bool Aceitar(CaixaPapel caixa, IReadOnlyList<PontoPapel> chamada) =>
                obstaculos.RasterClear(caixa, folga, margemRaster, chamada, raio + 1);

            bool trecho = alvo.Papel == PapeisAlvo.Trecho;
            var papel = trecho ? PapelEtiquetaDetalhamento.Trecho : PapelEtiquetaDetalhamento.Prumada;
            var proximas = PosicionamentoDetalhamento.Candidatas(ancora, contorno, papel, eixo, afastamento).ToList();
            var complementares = PosicionamentoDetalhamento.CandidatasComplementares(ancora, contorno, papel, eixo, afastamento).ToList();
            if (descricao && !DescricaoCabe(eixo, contorno))
            {
                if (descricaoComChamada)
                {
                    proximas.RemoveAll(candidata => candidata.Chamada == null);
                    complementares.RemoveAll(candidata => candidata.Chamada == null);
                }
                if (!descricaoComChamada || proximas.Count + complementares.Count == 0)
                    throw new DetalhamentoIndisponivelException(DescricaoNaoCabe);
            }
            var rodadas = trecho ? new[] { proximas.Concat(complementares).ToList() } : new[] { proximas, complementares };
            var rejeicoes = new Dictionary<MotivoRejeicaoPosicao, HashSet<PosicaoCandidata>>();
            var rejeicoesRevit = new Dictionary<string, int>();
            CaixaPapel? preferida = null;
            bool limite = false;
            foreach (var candidatas in rodadas)
            {
                if (!preferida.HasValue && candidatas.Count > 0)
                    preferida = contorno.Transladar(candidatas[0].Cabeca);
                int tentativa;
                int maximo = TentativasNativas * (trecho ? 2 : 1);
                for (tentativa = 0; tentativa < maximo; tentativa++)
                {
                    var posicao = PosicionamentoDetalhamento.EscolherPosicao(candidatas, contorno,
                        obstaculos.Body, frame.Crop, folga, alvo.Id, obstaculos.Leader, Espessura / 2,
                        trecho, eixo, obstaculos.Axes, Aceitar, rejeicoes);
                    if (posicao == null) break;
                    candidatas.RemoveAll(candidata => candidata.Equals(posicao.Candidata));
                    var plano = posicao.Chamada;
                    double cota = CotaAncora(frame, alvo, eixo, plano == null ? ancora : plano[0]);
                    tag.HasLeader = false;
                    tag.TagHeadPosition = frame.World(posicao.Cabeca, cota);
                    doc.Regenerate();
                    var cabecaReal = frame.Paper(tag.TagHeadPosition);
                    var caixa = contorno.Transladar(cabecaReal);
                    IReadOnlyList<PontoPapel> chamada = null;
                    if (plano != null)
                    {
                        chamada = PosicionarChamada(doc, frame, tag, referencia, plano, cota);
                        if (chamada == null || Distancia(chamada[0], plano[0]) > 0.05
                            || Distancia(chamada[chamada.Count - 1], cabecaReal) > 0.05)
                        {
                            Contar(rejeicoesRevit, "chamada invisível ou deslocada");
                            continue;
                        }
                    }
                    var problema = PosicionamentoDetalhamento.ProblemaPosicao(caixa, chamada, obstaculos.Body,
                        frame.Crop, folga, alvo.Id, obstaculos.Leader);
                    if (problema.HasValue)
                    {
                        Contar(rejeicoesRevit, Rotulo(problema.Value));
                        continue;
                    }
                    if (chamada == null && !PosicionamentoDetalhamento.AssociacaoLivre(caixa, eixo, obstaculos.Axes, alvo.Id))
                    {
                        Contar(rejeicoesRevit, "associação ambígua com outro tubo");
                        continue;
                    }
                    if (!Aceitar(caixa, chamada))
                    {
                        Contar(rejeicoesRevit, "desenho na imagem da vista");
                        continue;
                    }
                    CaixaPapel? envelope = null;
                    if (chamada != null)
                    {
                        var caixaComChamada = CaixaNativa(tag, vista, frame);
                        envelope = CaixaPapel.Envolver(Extremos(caixa).Concat(Extremos(caixaComChamada))
                            .Concat(chamada)).Expandir(Espessura / 2);
                        if (!PosicionamentoDetalhamento.EnvelopeChamadaLivre(envelope.Value, obstaculos.Leader,
                                frame.Crop, folga, alvo.Id))
                        {
                            Contar(rejeicoesRevit, "área reservada para a chamada");
                            continue;
                        }
                    }
                    if (tag.IsOrphaned || !DetalhamentoFrame.OwnerIds(vista).Contains(tag.OwnerViewId) ||
                        tag.GetTypeId() != tipo.Id || tag.TagText != texto || !Visivel(vista, tag) ||
                        !tag.GetTaggedLocalElementIds().Select(ElementIdCompat.Valor).SequenceEqual(new[] { alvo.Id }))
                        throw new DetalhamentoIndisponivelException("Associação ou visibilidade nativa do identificador não confirmada.");

                    return new EtiquetaPosicionada
                    {
                        Id = tag.Id, HostId = alvo.Id, Texto = texto, Caixa = caixa,
                        Chamada = chamada, Envelope = envelope, MedidaVisual = amostra != null,
                        InterferenciasModelo = chamada == null ? 0 : PosicionamentoDetalhamento.InterferenciasChamada(
                            caixa, chamada, obstaculos.Body, folga, alvo.Id)
                    };
                }
                limite |= tentativa == maximo;
            }

            string motivo = "Sem posição livre validada para a caixa e a chamada reais.";
            if (rejeicoes.Count > 0)
                motivo += " Descartes na busca (" + Resumir(rejeicoes.ToDictionary(item => Rotulo(item.Key), item => item.Value.Count)) + ").";
            if (rejeicoesRevit.Count > 0)
                motivo += " Descartes após regenerar no Revit (" + Resumir(rejeicoesRevit) + ").";
            if (limite) motivo += " A busca atingiu o limite de tentativas no Revit.";
            if (preferida.HasValue)
            {
                var bloqueios = PosicionamentoDetalhamento.ObstaculosCaixa(preferida.Value, obstaculos.Body, folga,
                    3, alvo.Id);
                if (bloqueios.Count > 0) motivo += " Junto ao trecho: " + obstaculos.Describe(bloqueios) + ".";
                else if (!Aceitar(preferida.Value, null)) motivo += " Há desenho de fundo junto ao trecho.";
            }
            throw new DetalhamentoIndisponivelException(motivo);
        }

        internal static CaixaPapel MedirCorpo(Document doc, ViewPlan vista, DetalhamentoFrame frame,
            IndependentTag tag, Reference referencia)
        {
            if (tag.HasLeader) throw new DetalhamentoIndisponivelException("A medição do corpo exige uma tag nova sem líder.");
            XYZ original = tag.TagHeadPosition;
            var cabeca = frame.Paper(original);
            var ponta = cabeca - new PontoPapel(0.5, 0);
            var cotovelo = cabeca - new PontoPapel(0.25, 0);
            string texto = tag.TagText;
            var tipo = tag.GetTypeId();
            var hosts = new HashSet<long>(tag.GetTaggedLocalElementIds().Select(ElementIdCompat.Valor));
            tag.HasLeader = true;
            if (!tag.CanLeaderEndConditionBeAssigned(LeaderEndCondition.Free))
                throw new DetalhamentoIndisponivelException("O tipo não permite medir o corpo com líder retraído.");
            tag.LeaderEndCondition = LeaderEndCondition.Free;
            tag.SetLeaderEnd(referencia, frame.World(ponta, frame.Depth(original)));
            if (tag.HasLeaderElbow(referencia)) tag.SetLeaderElbow(referencia, frame.World(cotovelo, frame.Depth(original)));
            doc.Regenerate();
            if (!tag.HasLeader || !tag.IsLeaderVisible(referencia) || tag.TagText != texto ||
                Distancia(frame.Paper(tag.GetLeaderEnd(referencia)), ponta) > 0.05 ||
                Distancia(frame.Paper(tag.TagHeadPosition), cabeca) > 0.05 ||
                (tag.HasLeaderElbow(referencia) && Distancia(frame.Paper(tag.GetLeaderElbow(referencia)), cotovelo) > 0.05))
                throw new DetalhamentoIndisponivelException("Caixa do corpo indeterminada após retrair o líder.");
            var cabecaMedida = frame.Paper(tag.TagHeadPosition);
            var caixa = CaixaNativa(tag, vista, frame).Transladar(new PontoPapel(-cabecaMedida.X, -cabecaMedida.Y));
            if (Math.Min(caixa.MaxX - caixa.MinX, caixa.MaxY - caixa.MinY) <= 1e-7)
                throw new DetalhamentoIndisponivelException("Caixa do identificador sem área.");
            tag.HasLeader = false;
            doc.Regenerate();
            if (!tag.IsValidObject || tag.HasLeader || Distancia(frame.Paper(tag.TagHeadPosition), cabeca) > 0.001 ||
                tag.TagText != texto || tag.GetTypeId() != tipo || !hosts.SetEquals(tag.GetTaggedLocalElementIds().Select(ElementIdCompat.Valor)))
                throw new DetalhamentoIndisponivelException("O Revit não restaurou o identificador medido.");
            return caixa;
        }

        internal static CaixaPapel CaixaNativa(Element elemento, ViewPlan vista, DetalhamentoFrame frame)
        {
            var caixa = elemento.get_BoundingBox(vista);
            if (caixa == null) throw new DetalhamentoIndisponivelException("Caixa nativa indisponível na vista.");
            return CaixaPapel.Envolver(DetalhamentoFrame.Corners(caixa).Select(frame.Paper));
        }

        internal static bool Visivel(ViewPlan vista, Element elemento)
        {
            return !elemento.IsHidden(vista) && (!vista.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate) ||
                vista.IsElementVisibleInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate, elemento.Id));
        }

        private static IReadOnlyList<PontoPapel> PosicionarChamada(Document doc, DetalhamentoFrame frame,
            IndependentTag tag, Reference referencia, IReadOnlyList<PontoPapel> plano, double cota)
        {
            tag.HasLeader = true;
            if (!tag.CanLeaderEndConditionBeAssigned(LeaderEndCondition.Free))
                throw new DetalhamentoIndisponivelException("O tipo não aceita ponta de líder livre.");
            tag.LeaderEndCondition = LeaderEndCondition.Free;
            tag.SetLeaderEnd(referencia, frame.World(plano[0], cota));
            if (plano.Count == 3 || tag.HasLeaderElbow(referencia))
            {
                var cotovelo = plano.Count == 3 ? plano[1] : (plano[0] + plano[plano.Count - 1]) * 0.5;
                tag.SetLeaderElbow(referencia, frame.World(cotovelo, cota));
            }
            doc.Regenerate();
            if (!tag.HasLeader || !tag.IsLeaderVisible(referencia)) return null;
            var chamada = new List<PontoPapel> { frame.Paper(tag.GetLeaderEnd(referencia)) };
            if (tag.HasLeaderElbow(referencia)) chamada.Add(frame.Paper(tag.GetLeaderElbow(referencia)));
            chamada.Add(frame.Paper(tag.TagHeadPosition));
            return chamada;
        }

        private static bool DescricaoCabe(TrechoPapel eixo, CaixaPapel caixa)
        {
            var delta = eixo.Fim - eixo.Inicio;
            return eixo.Comprimento > 1e-7 && Math.Abs(delta.X) * (caixa.MaxX - caixa.MinX)
                + Math.Abs(delta.Y) * (caixa.MaxY - caixa.MinY) <= eixo.Comprimento * eixo.Comprimento + 1e-7;
        }

        private static bool CaixasEquivalentes(CaixaPapel a, CaixaPapel b) =>
            Math.Abs(a.MinX - b.MinX) <= 0.05 && Math.Abs(a.MinY - b.MinY) <= 0.05 &&
            Math.Abs(a.MaxX - b.MaxX) <= 0.05 && Math.Abs(a.MaxY - b.MaxY) <= 0.05;

        private static IEnumerable<PontoPapel> Extremos(CaixaPapel caixa)
        {
            yield return new PontoPapel(caixa.MinX, caixa.MinY);
            yield return new PontoPapel(caixa.MaxX, caixa.MaxY);
        }

        private static XYZ NoTrecho(AlvoDetalhamento alvo, double t) => alvo.Inicio.Add(alvo.Fim.Subtract(alvo.Inicio).Multiply(t));

        private static double CotaAncora(DetalhamentoFrame frame, AlvoDetalhamento alvo, TrechoPapel eixo, PontoPapel ancora)
        {
            var dir = eixo.Fim - eixo.Inicio;
            var relativo = ancora - eixo.Inicio;
            double norma = dir.X * dir.X + dir.Y * dir.Y;
            double t = norma <= 1e-7 ? 0.5 : Math.Max(0, Math.Min(1, (relativo.X * dir.X + relativo.Y * dir.Y) / norma));
            return frame.Depth(NoTrecho(alvo, t));
        }

        private static double Distancia(PontoPapel a, PontoPapel b)
        {
            var delta = a - b;
            return Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y);
        }

        private static void Contar(Dictionary<string, int> contagens, string motivo) =>
            contagens[motivo] = contagens.TryGetValue(motivo, out int valor) ? valor + 1 : 1;

        private static string Resumir(Dictionary<string, int> motivos) => string.Join(", ",
            motivos.OrderByDescending(item => item.Value).ThenBy(item => item.Key).Select(item => item.Value + " × " + item.Key));

        private static string Rotulo(MotivoRejeicaoPosicao motivo)
        {
            switch (motivo)
            {
                case MotivoRejeicaoPosicao.Recorte: return "limite do recorte";
                case MotivoRejeicaoPosicao.Corpo: return "colisão da caixa";
                case MotivoRejeicaoPosicao.Chamada: return "percurso da chamada ocupado";
                case MotivoRejeicaoPosicao.Associacao: return "associação ambígua com outro tubo";
                case MotivoRejeicaoPosicao.Envelope: return "área reservada para a chamada";
                case MotivoRejeicaoPosicao.Imagem: return "desenho na imagem da vista";
                default: return "geometria inválida";
            }
        }
    }
}
