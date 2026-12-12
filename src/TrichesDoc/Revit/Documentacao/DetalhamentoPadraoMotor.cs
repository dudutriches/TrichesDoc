using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Documentacao;
using RegenerationFailedException = Autodesk.Revit.Exceptions.RegenerationFailedException;

namespace TrichesDoc.Revit.Documentacao
{
    internal sealed class OpcoesDetalhamentoPadrao
    {
        internal double Folga { get; set; } = 1;
        internal double Afastamento { get; set; } = 2;
        internal int Limite { get; set; } = 100;
        internal IReadOnlyDictionary<string, ElementId> Tipos { get; set; }

        internal IEnumerable<AlvoDetalhamento> Selecionados(IEnumerable<AlvoDetalhamento> alvos, bool descricao = false)
        {
            foreach (var alvo in alvos)
            {
                string chave = descricao ? alvo.ChaveGrupoDescricao : alvo.ChaveGrupo;
                if (chave != null && Tipos.ContainsKey(chave)) yield return alvo;
            }
        }
    }

    internal sealed class ResultadoDetalhamentoPadrao
    {
        internal List<EtiquetaPosicionada> Criadas { get; } = new List<EtiquetaPosicionada>();
        internal List<PendenciaDetalhamento> Pendencias { get; } = new List<PendenciaDetalhamento>();
        internal List<string> Avisos { get; } = new List<string>();
        internal bool RasterCalibrado { get; set; }
    }

    internal static class DetalhamentoPadraoMotor
    {
        private const int MaximoTentativas = 250;

        internal static ResultadoDetalhamentoPadrao Executar(Document doc, ViewPlan vista, ColetaDetalhamento coleta,
            OpcoesDetalhamentoPadrao opcoes, DetalhamentoRaster raster, IReadOnlyList<MedidaTintaDetalhamento> medidas)
        {
            if (!doc.IsModifiable) throw new InvalidOperationException("Abra uma transação antes de posicionar os identificadores.");
            if (double.IsNaN(opcoes.Folga) || opcoes.Folga < 0.5 || opcoes.Folga > 5 ||
                double.IsNaN(opcoes.Afastamento) || opcoes.Afastamento < 0.5 || opcoes.Afastamento > 30 ||
                opcoes.Limite < 1 || opcoes.Limite > MaximoTentativas || opcoes.Tipos == null)
                throw new ArgumentException("Use folga de 0,5 a 5 mm, afastamento de 0,5 a 30 mm e limite de 1 a 250 tags.");

            var resultado = new ResultadoDetalhamentoPadrao();
            var frame = new DetalhamentoFrame(vista);
            var alvosRaster = coleta.Alvos
                .Where(alvo => (alvo.ChaveGrupo != null && opcoes.Tipos.ContainsKey(alvo.ChaveGrupo)) ||
                               (alvo.ChaveGrupoDescricao != null && opcoes.Tipos.ContainsKey(alvo.ChaveGrupoDescricao)))
                .Select(alvo => new AlvoRasterDetalhamento(alvo.Inicio, alvo.Fim, alvo.Papel == PapeisAlvo.Trecho))
                .ToArray();
            var obstaculos = DetalhamentoObstaculos.Collect(doc, vista, frame, alvosRaster, raster, medidas);
            resultado.RasterCalibrado = obstaculos.HasRaster;
            resultado.Avisos.AddRange(obstaculos.Notes.OrderBy(nota => nota));
            if (!resultado.RasterCalibrado && raster == null)
                resultado.Avisos.Add("Imagem da vista indisponível. Confira visualmente textos do CAD e dos vínculos.");

            var existentes = new HashSet<long>(coleta.Existentes);
            var diametros = new HashSet<long>(coleta.CoberturaDiametro);
            var descricoes = new HashSet<long>(coleta.CoberturaDescricao);
            var tiposResolvidos = new Dictionary<(string, string, string, string, long), (ElementId, string)>();
            int tentativas = 0;

            string Colocar(AlvoDetalhamento alvo, bool descricaoComChamada = false)
            {
                var escolhido = opcoes.Tipos[alvo.ChaveGrupo];
                if (escolhido == null || escolhido == ElementId.InvalidElementId)
                    return "Tipo de identificador indisponível.";
                if (existentes.Contains(alvo.Id)) return "Já identificado na vista ativa ou principal.";
                if (resultado.Criadas.Count >= opcoes.Limite) return "Limite de tags novas atingido.";
                if (tentativas >= MaximoTentativas) return "Limite de tentativas por execução atingido.";

                FamilySymbol tipo;
                try { tipo = doc.GetElement(TiposDetalhamentoPadrao.Resolver(doc, alvo, escolhido, tiposResolvidos)) as FamilySymbol; }
                catch (DetalhamentoIndisponivelException ex) { return ex.Message; }
                var categoria = alvo.Categoria == CategoriasAlvo.Tubulacao
                    ? BuiltInCategory.OST_PipeTags : BuiltInCategory.OST_ConduitTags;
                if (tipo?.Category == null || ElementIdCompat.Valor(tipo.Category.Id) != (long)categoria)
                    return "Tipo selecionado incompatível com o hospedeiro.";
                if (vista.AreAnnotationCategoriesHidden || vista.GetCategoryHidden(tipo.Category.Id))
                    return "Categoria de anotação desativada em Visibilidade/Gráficos.";

                if (alvo.Papel == PapeisAlvo.Prumada)
                {
                    var ancora = frame.Paper(alvo.Inicio.Add(alvo.Fim.Subtract(alvo.Inicio).Multiply(0.5)));
                    var bloqueios = new List<long?>();
                    if (PosicionamentoDetalhamento.OrigemChamadaBloqueada(ancora, obstaculos.Leader,
                            frame.Crop, opcoes.Folga, alvo.Id, bloqueios))
                        return bloqueios.Count == 0 ? "Origem da chamada fora do recorte da vista."
                            : "Origem da chamada ocupada por " + obstaculos.Describe(bloqueios) + ".";
                }

                tentativas++;
                EtiquetaPosicionada criacao;
                using (var parte = new SubTransaction(doc))
                {
                    if (parte.Start() != TransactionStatus.Started)
                        throw new InvalidOperationException("O Revit recusou a subtransação do identificador.");
                    bool falhaFatal = false;
                    try
                    {
                        criacao = PosicionarEtiquetaRevit.Criar(doc, vista, alvo, tipo, frame, obstaculos,
                            medidas, opcoes.Folga, opcoes.Afastamento, descricaoComChamada);
                        if (parte.Commit() != TransactionStatus.Committed)
                            throw new InvalidOperationException("O Revit não confirmou a subtransação do identificador.");
                    }
                    catch (RegenerationFailedException)
                    {
                        falhaFatal = true;
                        throw;
                    }
                    catch (Exception ex) { return ex.Message; }
                    finally
                    {
                        if (!falhaFatal && parte.GetStatus() == TransactionStatus.Started &&
                            parte.RollBack() != TransactionStatus.RolledBack)
                            throw new InvalidOperationException("O Revit não desfez a subtransação do identificador.");
                    }
                }
                resultado.Criadas.Add(criacao);
                existentes.Add(alvo.Id);
                existentes.UnionWith(alvo.Passagem);
                Reservar(obstaculos, criacao);
                return null;
            }

            foreach (var alvo in opcoes.Selecionados(coleta.Alvos).Where(item => !item.RamalId.HasValue)
                .OrderBy(item => item.Papel != PapeisAlvo.Prumada).ThenBy(item =>
                {
                    double comprimento = Math.Round(item.ProjetadoMm, 3);
                    bool trechoHidro = item.Papel == PapeisAlvo.Trecho &&
                        item.Padrao.StartsWith(RedesHidrossanitarias.Prefixo, StringComparison.Ordinal);
                    return trechoHidro ? -comprimento : comprimento;
                }).ThenBy(item => item.Id))
            {
                string falha = Colocar(alvo);
                if (falha != null) resultado.Pendencias.Add(new PendenciaDetalhamento(alvo.Id, falha, alvo));
            }

            var ramais = coleta.Alvos.Where(item => item.RamalId.HasValue)
                .GroupBy(item => item.RamalId.Value).OrderBy(ramal => ramal.Key)
                .Select(ramal => ramal.OrderByDescending(item => item.ComprimentoM).ThenBy(item => item.Id).ToArray()).ToArray();

            // As descrições de todos os ramais saem antes dos DN, que são muitos e gastam o limite de tags.
            foreach (var ramal in ramais)
            {
                if (descricoes.Overlaps(ramal[0].MembrosRamal)) continue;
                PendenciaDetalhamento primeira = null;
                var candidatos = opcoes.Selecionados(ramal, descricao: true).Where(item => !existentes.Contains(item.Id)).ToList();
                // A chamada só entra na segunda volta, com os trechos em que a descrição não coube ao longo do eixo.
                foreach (bool comChamada in new[] { false, true })
                {
                    var semEspaco = new List<AlvoDetalhamento>();
                    foreach (var alvo in candidatos)
                    {
                        string falha = Colocar(alvo.ComoDescricao(), comChamada);
                        if (falha == null)
                        {
                            descricoes.Add(alvo.Id);
                            diametros.Add(alvo.Id);
                            primeira = null;
                            semEspaco.Clear();
                            break;
                        }
                        if (falha == PosicionarEtiquetaRevit.DescricaoNaoCabe) semEspaco.Add(alvo);
                        if (primeira == null || primeira.Id == alvo.Id)
                        {
                            string motivo = comChamada && falha != PosicionarEtiquetaRevit.DescricaoNaoCabe
                                ? PosicionarEtiquetaRevit.DescricaoNaoCabe + " " + falha
                                : falha;
                            primeira = new PendenciaDetalhamento(alvo.Id, "Descrição + DN do ramal pendente. " + motivo, alvo);
                        }
                    }
                    candidatos = semEspaco;
                }
                if (primeira != null) resultado.Pendencias.Add(primeira);
            }

            foreach (var ramal in ramais)
            {
                foreach (var zona in opcoes.Selecionados(ramal).GroupBy(item => item.ZonaDiametroId).OrderBy(item => item.Key))
                {
                    var porId = zona.ToDictionary(item => item.Id);
                    var (proprios, reserva) = DiametroPorTrecho.Separar(
                        zona.Select(item => (item.Id, item.ProjetadoMm, item.ComprimentoM)), diametros,
                        RamaisDetalhamentoPadrao.TrechoCurtoMm);
                    foreach (long id in proprios)
                    {
                        string falha = Colocar(porId[id]);
                        if (falha == null) diametros.Add(id);
                        else resultado.Pendencias.Add(new PendenciaDetalhamento(id, "DN do trecho pendente. " + falha, porId[id]));
                    }
                    if (diametros.Overlaps(zona.First().MembrosDiametro)) continue;
                    PendenciaDetalhamento primeira = null;
                    foreach (var alvo in reserva.Select(id => porId[id]))
                    {
                        string falha = Colocar(alvo);
                        if (falha == null)
                        {
                            diametros.Add(alvo.Id);
                            primeira = null;
                            break;
                        }
                        if (primeira == null)
                            primeira = new PendenciaDetalhamento(alvo.Id, "DN do ramal pendente. " + falha, alvo);
                    }
                    if (primeira != null) resultado.Pendencias.Add(primeira);
                }
            }

            int semMedida = resultado.Criadas.Count(item => !item.MedidaVisual);
            if (semMedida > 0) resultado.Avisos.Add(semMedida + " tags sem amostra visual confirmada usaram a caixa nativa.");
            int interferencias = resultado.Criadas.Sum(item => item.InterferenciasModelo);
            if (interferencias > 0)
                resultado.Avisos.Add(interferencias + " interferências projetadas de chamadas com linhas de fundo.");
            return resultado;
        }

        private static void Reservar(DetalhamentoObstaculos obstaculos, EtiquetaPosicionada etiqueta)
        {
            foreach (var indice in new[] { obstaculos.Body, obstaculos.Leader })
            {
                indice.AdicionarCaixa(etiqueta.Caixa);
                if (etiqueta.Envelope.HasValue) indice.AdicionarCaixa(etiqueta.Envelope.Value);
                foreach (var trecho in PosicionamentoDetalhamento.TrechosChamada(etiqueta.Caixa, etiqueta.Chamada))
                    indice.AdicionarTrecho(trecho.Inicio, trecho.Fim, largura: PosicionarEtiquetaRevit.Espessura);
            }
        }
    }
}
