using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Newtonsoft.Json;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal static class ColetorDetalhamentoPadrao
    {
        internal const int MaximoTagsExistentes = 20000;
        private const int MaximoHospedeirosVisiveis = 18000;

        internal static ColetaDetalhamento Coletar(Document doc, View vista, DisciplinaDetalhamento disciplina,
            IEnumerable<ElementId> idsSelecionados = null, string modo = PapeisAlvo.Ambos)
        {
            try
            {
                var planta = vista as ViewPlan;
                DetalhamentoFrame.ValidateView(doc, planta);
                if (!PapeisAlvo.ModoValido(modo))
                    throw new DetalhamentoIndisponivelException("Modo de detalhamento desconhecido.");
                var quadro = new DetalhamentoFrame(planta);
                var faixa = quadro.ViewDepth(doc);
                var resultado = new ColetaDetalhamento();
                var duvidosas = new HashSet<long>();
                LerExistentes(doc, vista, resultado, duvidosas);
                var selecionados = idsSelecionados == null ? null : new HashSet<long>(idsSelecionados.Select(ElementIdCompat.Valor));
                var visitados = new HashSet<long>();
                var tubos = new List<Pipe>();
                var trechosCurtos = new Dictionary<long, (HashSet<long> Curtos, HashSet<long> Longos)>();

                bool hidro = disciplina == DisciplinaDetalhamento.Hidrossanitario;
                var categorias = hidro ? new[] { BuiltInCategory.OST_PipeCurves }
                    : new[] { BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_Conduit };
                using (var coletor = new FilteredElementCollector(doc, vista.Id))
                {
                    var hospedeiros = coletor.WhereElementIsNotElementType().WherePasses(new ElementMulticategoryFilter(categorias));
                    foreach (var elemento in Limitar(hospedeiros, MaximoHospedeirosVisiveis, "hospedeiros na vista"))
                    {
                        var id = ElementIdCompat.Valor(elemento.Id);
                        var categoria = Categoria(elemento);
                        if (categoria == null) continue;
                        var noEscopo = selecionados == null || selecionados.Contains(id);
                        if (noEscopo) visitados.Add(id);
                        else if (hidro || modo == PapeisAlvo.Prumada || categoria != CategoriasAlvo.Tubulacao) continue;

                        void Ignorar(string motivo)
                        {
                            if (noEscopo) resultado.Ignorados.Add(new PendenciaDetalhamento(id, motivo));
                        }

                        var tipoSistema = categoria == CategoriasAlvo.Tubulacao ? TipoDoSistema(doc, elemento) : null;
                        var rede = PadraoDaDisciplina(doc, elemento, categoria, tipoSistema, disciplina);
                        if (rede == null)
                        {
                            Ignorar(hidro ? "Tubulação sem rede hidrossanitária reconhecida."
                                : "Rede hidrossanitária fora do detalhamento PPCI.");
                            continue;
                        }

                        if (!VisivelNaVista(vista, elemento))
                        {
                            Ignorar("Hospedeiro oculto na vista.");
                            continue;
                        }
                        if (!(elemento.Location is LocationCurve local) || !(local.Curve is Line eixo) || !eixo.IsBound)
                        {
                            Ignorar("Hospedeiro sem eixo reto.");
                            continue;
                        }
                        var inicio = eixo.GetEndPoint(0);
                        var fim = eixo.GetEndPoint(1);
                        var papel = Papel(inicio, fim);
                        if (modo != PapeisAlvo.Ambos && modo != papel)
                        {
                            Ignorar("Função fora do modo ou da vista.");
                            continue;
                        }
                        var visivel = quadro.Clip(inicio, fim, faixa);
                        if (!visivel.HasValue)
                        {
                            Ignorar("Eixo fora do recorte ou da faixa visível.");
                            continue;
                        }
                        var delta = quadro.Paper(visivel.Value.Fim) - quadro.Paper(visivel.Value.Inicio);
                        var projetado = Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y);
                        if (papel == PapeisAlvo.Trecho && projetado <= 0.05)
                        {
                            Ignorar("Eixo sem comprimento projetado na vista.");
                            continue;
                        }
                        if (!hidro && papel == PapeisAlvo.Trecho && elemento is Pipe tubo) tubos.Add(tubo);
                        if (!noEscopo) continue;
                        if (resultado.Existentes.Contains(id))
                        {
                            Ignorar(duvidosas.Contains(id) ? "Anotação existente com função não verificada; não duplicada."
                                : "Já identificado na vista ativa/principal.");
                            continue;
                        }

                        var sistema = NomeDoSistema(doc, elemento, categoria, tipoSistema);
                        var perfil = PerfilDoHospedeiro(elemento, papel, rede, disciplina);
                        var padrao = rede;
                        var alvo = new AlvoDetalhamento
                        {
                            Id = id, IdElemento = elemento.Id, Categoria = categoria, Sistema = sistema, Papel = papel,
                            Perfil = perfil, Padrao = padrao, ChaveGrupo = ChaveGrupo(categoria, sistema, papel, perfil, padrao),
                            Inicio = visivel.Value.Inicio, Fim = visivel.Value.Fim, ProjetadoMm = projetado,
                            ComprimentoM = eixo.Length * 0.3048,
                            Direcao = papel == PapeisAlvo.Prumada ? ContinuidadesPrumada.Desconhecida : null
                        };

                        if (categoria == CategoriasAlvo.Eletroduto &&
                            papel == PapeisAlvo.Trecho && projetado < RamaisDetalhamentoPadrao.TrechoCurtoMm)
                        {
                            try { trechosCurtos.Add(id, RamaisDetalhamentoPadrao.TrechoCurto(elemento, quadro.PaperScale)); }
                            catch (Exception) { /* Sem conectividade legível o trecho continua candidato. */ }
                        }
                        if (papel == PapeisAlvo.Prumada)
                        {
                            alvo.Continuidade = ContinuidadesPrumada.Desconhecida;
                            try
                            {
                                var passagem = RamaisDetalhamentoPadrao.PassagemVertical(elemento);
                                alvo.Passagem = passagem.Ids;
                                alvo.Continuidade = Continuidade(passagem.Pontos, quadro, faixa);
                            }
                            catch (Exception) { /* Sem conectividade legível, a passagem continua independente. */ }
                            if (alvo.Continuidade == null)
                            {
                                Ignorar("Trecho vertical local, sem continuidade para outro pavimento.");
                                continue;
                            }
                        }
                        resultado.Alvos.Add(alvo);
                    }
                }

                if (selecionados != null)
                    foreach (var id in selecionados.Except(visitados).OrderBy(id => id))
                        resultado.Ignorados.Add(new PendenciaDetalhamento(id, hidro ? "Seleção fora das tubulações locais da vista."
                            : "Seleção fora dos tubos/eletrodutos locais da vista."));
                resultado.Alvos = ConsolidarTrechosCurtos(resultado, trechosCurtos);
                resultado.Alvos = ConsolidarPassagens(resultado);
                if (!hidro) resultado.Alvos = RamaisDetalhamentoPadrao.AplicarRamais(resultado, tubos);
                CriarGrupos(resultado);
                resultado.Alvos.Sort((a, b) => a.Id.CompareTo(b.Id));
                return resultado;
            }
            catch (Exception ex)
            {
                var falha = new ColetaDetalhamento();
                falha.Ignorados.Add(new PendenciaDetalhamento(null, ex.Message));
                return falha;
            }
        }

        internal static HashSet<long> IdsVistasProprietarias(View vista) => new HashSet<long>(
            DetalhamentoFrame.OwnerIds((ViewPlan)vista).Select(ElementIdCompat.Valor));

        private static string Continuidade(List<XYZ> pontos, DetalhamentoFrame quadro, (double Min, double Max) faixa)
        {
            if (pontos.Count == 0) return ContinuidadesPrumada.Desconhecida;
            var profundidades = pontos.Select(quadro.Depth).ToArray();
            var paraCima = profundidades.Max() >= faixa.Max - 0.005;
            var paraBaixo = profundidades.Min() <= faixa.Min + 0.005;
            if (!paraCima && !paraBaixo && (double.IsInfinity(faixa.Min) || double.IsInfinity(faixa.Max)))
                return ContinuidadesPrumada.Desconhecida;
            if (paraCima) return paraBaixo ? ContinuidadesPrumada.Ambas : ContinuidadesPrumada.Acima;
            return paraBaixo ? ContinuidadesPrumada.Abaixo : null;
        }

        internal static bool VisivelNaVista(View vista, Element elemento)
        {
            if (elemento.IsHidden(vista)) return false;
            const TemporaryViewMode modo = TemporaryViewMode.TemporaryHideIsolate;
            return !vista.IsInTemporaryViewMode(modo) || vista.IsElementVisibleInTemporaryViewMode(modo, elemento.Id);
        }

        private static void LerExistentes(Document doc, View vista, ColetaDetalhamento resultado, HashSet<long> duvidosas)
        {
            foreach (var owner in IdsVistasProprietarias(vista).OrderBy(id => id))
            {
                using (var coletor = new FilteredElementCollector(doc))
                {
                    var elementos = coletor.OfClass(typeof(IndependentTag)).OwnedByView(ElementIdCompat.DeValor(owner))
                        .WhereElementIsNotElementType().Cast<IndependentTag>();
                    foreach (var tag in Limitar(elementos, MaximoTagsExistentes, "tags existentes"))
                    {
                        string texto;
                        try { texto = tag.TagText; }
                        catch (Exception) { texto = null; }
                        if (texto != null && string.IsNullOrWhiteSpace(texto)) continue; // Seta sem texto não identifica.
                        var ids = tag.GetTaggedLocalElementIds().Select(ElementIdCompat.Valor).Where(id => id > 0).ToArray();
                        resultado.Existentes.UnionWith(ids);
                        if (texto == null) duvidosas.UnionWith(ids);
                        else if (TiposDetalhamentoPadrao.ExibeDiametro(texto))
                        {
                            resultado.CoberturaDiametro.UnionWith(ids);
                            var tipo = string.Empty;
                            try { tipo = NomeDoTipo(doc, tag); }
                            catch (Exception) { /* O texto ainda pode informar o material. */ }
                            if (TiposDetalhamentoPadrao.TemDescricao(texto, tipo)) resultado.CoberturaDescricao.UnionWith(ids);
                        }
                    }
                }
            }
        }

        private static List<AlvoDetalhamento> ConsolidarTrechosCurtos(ColetaDetalhamento resultado,
            Dictionary<long, (HashSet<long> Curtos, HashSet<long> Longos)> trechosCurtos)
        {
            var alvos = new List<AlvoDetalhamento>();
            var representantes = new Dictionary<long, long>();
            var idsAlvos = new HashSet<long>(resultado.Alvos.Select(alvo => alvo.Id));
            foreach (var alvo in resultado.Alvos.OrderByDescending(item => item.ComprimentoM).ThenBy(item => item.Id))
            {
                if (!trechosCurtos.TryGetValue(alvo.Id, out var run))
                {
                    alvos.Add(alvo);
                    continue;
                }
                var tag = PrimeiroId(run.Curtos.Concat(run.Longos).Where(resultado.Existentes.Contains));
                var longo = PrimeiroId(run.Longos.Where(idsAlvos.Contains));
                var representante = PrimeiroId(run.Curtos.Where(representantes.ContainsKey).Select(id => representantes[id]));
                if (tag.HasValue) resultado.Ignorados.Add(new PendenciaDetalhamento(alvo.Id, $"Trecho curto de ramal já identificado no trecho {tag.Value}.", alvo));
                else if (longo.HasValue) resultado.Ignorados.Add(new PendenciaDetalhamento(alvo.Id, $"Trecho curto; a identificação cabe ao trecho vizinho {longo.Value}.", alvo));
                else if (representante.HasValue) resultado.Ignorados.Add(new PendenciaDetalhamento(alvo.Id, $"Trecho curto do mesmo ramal do trecho {representante.Value}.", alvo));
                else
                {
                    foreach (var id in run.Curtos) representantes[id] = alvo.Id;
                    alvos.Add(alvo);
                }
            }
            return alvos;
        }

        private static List<AlvoDetalhamento> ConsolidarPassagens(ColetaDetalhamento resultado)
        {
            var alvos = new List<AlvoDetalhamento>();
            var representantes = new Dictionary<long, long>();
            foreach (var alvo in resultado.Alvos.OrderBy(item => item.Id))
            {
                var tag = PrimeiroId(alvo.Passagem.Where(resultado.Existentes.Contains));
                var representante = PrimeiroId(alvo.Passagem.Where(representantes.ContainsKey).Select(id => representantes[id]));
                if (tag.HasValue) resultado.Ignorados.Add(new PendenciaDetalhamento(alvo.Id, $"Passagem vertical já identificada no trecho {tag.Value}.", alvo));
                else if (representante.HasValue) resultado.Ignorados.Add(new PendenciaDetalhamento(alvo.Id, $"Mesma passagem vertical do trecho {representante.Value}.", alvo));
                else
                {
                    foreach (var id in alvo.Passagem) representantes[id] = alvo.Id;
                    alvos.Add(alvo);
                }
            }
            return alvos;
        }

        private static long? PrimeiroId(IEnumerable<long> ids) => ids.Select(id => (long?)id).Min();

        private static void CriarGrupos(ColetaDetalhamento resultado)
        {
            foreach (var alvo in resultado.Alvos)
            {
                AdicionarGrupo(resultado, alvo);
                if (alvo.ChaveGrupoDescricao != null) AdicionarGrupo(resultado, alvo.ComoDescricao());
            }
        }

        private static void AdicionarGrupo(ColetaDetalhamento resultado, AlvoDetalhamento alvo)
        {
            var gas = PadroesDetalhamento.VarianteGas(alvo.Padrao);
            if (!resultado.Grupos.TryGetValue(alvo.ChaveGrupo, out var grupo))
            {
                grupo = new GrupoDetalhamento
                {
                    Chave = alvo.ChaveGrupo, Categoria = alvo.Categoria, Sistema = gas ? "Sistema de Gás" : alvo.Sistema,
                    Papel = alvo.Papel, Perfil = alvo.Perfil, Direcao = alvo.Direcao,
                    Padrao = gas ? PadroesDetalhamento.Gas : alvo.Padrao,
                    RotuloComprimento = alvo.RamalId.HasValue ? (alvo.Perfil == PerfisEtiqueta.DescricaoDiametro ?
                        "Descrição no trecho representativo" : "DN dos demais trechos") : string.Empty,
                    RotuloUnidade = alvo.Categoria == CategoriasAlvo.Tubulacao && alvo.Papel == PapeisAlvo.Trecho
                        ? (gas ? "Multicamada em mm e aço em polegadas" :
                            alvo.Padrao == PadroesDetalhamento.Shp ? "DN em polegadas" : "DN em mm")
                        : string.Empty
                };
                resultado.Grupos.Add(alvo.ChaveGrupo, grupo);
            }
            grupo.Quantidade++;
            if (gas) grupo.Padroes.Add(alvo.Padrao);
        }

        internal static string ChaveGrupo(string categoria, string sistema, string papel, string perfil, string padrao)
        {
            if (padrao == PadroesDetalhamento.Gas || PadroesDetalhamento.VarianteGas(padrao))
            {
                sistema = "Sistema de Gás";
                padrao = PadroesDetalhamento.Gas;
            }
            return JsonConvert.SerializeObject(new[] { categoria, sistema, papel, perfil, padrao });
        }

        internal static string Categoria(Element elemento)
        {
            var id = ElementIdCompat.Valor(elemento?.Category?.Id);
            if (id == (long)BuiltInCategory.OST_PipeCurves) return CategoriasAlvo.Tubulacao;
            return id == (long)BuiltInCategory.OST_Conduit ? CategoriasAlvo.Eletroduto : null;
        }

        internal static string Papel(XYZ inicio, XYZ fim)
        {
            var dz = Math.Abs(fim.Z - inicio.Z);
            return dz > 1e-7 && RamaisDetalhamentoPadrao.DistanciaXY(inicio, fim) <= 0.0175 * dz
                ? PapeisAlvo.Prumada : PapeisAlvo.Trecho;
        }

        internal static string PadraoDaDisciplina(Document doc, Element elemento, string categoria,
            PipingSystemType sistema, DisciplinaDetalhamento disciplina)
        {
            var padraoAtual = TiposDetalhamentoPadrao.PadraoDoHospedeiro(categoria,
                NomeDoSistema(doc, elemento, categoria, sistema), NomeDoTipo(doc, elemento));
            var rede = padraoAtual == PadroesDetalhamento.GenericoMm
                ? PadraoHidrossanitario.Rede(sistema?.SystemClassification.ToString(), sistema?.Abbreviation, sistema?.Name)
                : null;
            return disciplina == DisciplinaDetalhamento.Hidrossanitario ? rede : (rede == null ? padraoAtual : null);
        }

        internal static string PerfilDoHospedeiro(Element elemento, string papel, string rede, DisciplinaDetalhamento disciplina)
        {
            if (papel == PapeisAlvo.Prumada) return PerfisEtiqueta.Prumada;
            if (disciplina == DisciplinaDetalhamento.Ppci) return PerfisEtiqueta.Diametro;
            var inclinacao = elemento.get_Parameter(BuiltInParameter.RBS_PIPE_SLOPE);
            return PadraoHidrossanitario.PerfilDoTrecho(rede,
                inclinacao?.StorageType == StorageType.Double ? inclinacao.AsDouble() : 0);
        }

        internal static PipingSystemType TipoDoSistema(Document doc, Element elemento)
        {
            var parametro = elemento.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM);
            var id = parametro != null && parametro.HasValue ? parametro.AsElementId() : null;
            return ElementIdCompat.Valor(id) > 0 ? doc.GetElement(id) as PipingSystemType : null;
        }

        internal static string NomeDoSistema(Document doc, Element elemento, string categoria, PipingSystemType sistema)
        {
            if (categoria == CategoriasAlvo.Tubulacao) return sistema?.Name ?? "Sem sistema atribuído";
            var tipo = NomeDoTipo(doc, elemento);
            return string.IsNullOrEmpty(tipo) ? "Sem tipo identificado" : $"Tipo: {tipo}";
        }

        internal static string NomeDoTipo(Document doc, Element elemento) => doc.GetElement(elemento.GetTypeId())?.Name ?? string.Empty;

        private static IEnumerable<T> Limitar<T>(IEnumerable<T> itens, int maximo, string descricao)
        {
            var quantidade = 0;
            foreach (var item in itens)
            {
                if (++quantidade > maximo) throw new DetalhamentoIndisponivelException($"Limite de {maximo} para {descricao} excedido.");
                yield return item;
            }
        }
    }
}
