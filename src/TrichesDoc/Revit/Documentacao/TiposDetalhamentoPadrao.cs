using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal static class TiposDetalhamentoPadrao
    {
        private static readonly string[] Subida = { "Mostrar subida", "Sobe", "Subida", "Mostrar Sobe" };
        private static readonly string[] Descida = { "Mostrar descida", "Desce", "Descida", "Mostrar Desce" };
        private static readonly string[] PadroesGas = { PadroesDetalhamento.GasMm, PadroesDetalhamento.GasPol };
        private static readonly Regex Unidades = new Regex(@"\((MM|POL|POLEGADAS)\)");
        private static readonly Regex Diametro = new Regex(@"(?:[Øø⌀Φφ]|\bDN)\s*\d|\d\s*(?:mm\b|[""″”])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Palavras = new Regex("[A-Z]{2,}");
        private static readonly Regex Termos = new Regex("[A-Z0-9]+");

        internal static IReadOnlyList<TipoTagDetalhamento> Tipos(Document doc, string categoria, string papel)
        {
            if ((categoria != CategoriasAlvo.Tubulacao && categoria != CategoriasAlvo.Eletroduto) ||
                (papel != PapeisAlvo.Trecho && papel != PapeisAlvo.Prumada))
                return Array.Empty<TipoTagDetalhamento>();

            using (var coletor = new FilteredElementCollector(doc))
                return coletor.OfClass(typeof(FamilySymbol)).OfCategory(CategoriaTag(categoria))
                    .WhereElementIsElementType().Cast<FamilySymbol>().Select(symbol => new TipoTagDetalhamento
                    {
                        Id = symbol.Id,
                        Familia = symbol.FamilyName,
                        Nome = symbol.Name,
                        Subida = Direcao(symbol, Subida),
                        Descida = Direcao(symbol, Descida)
                    }).OrderBy(tipo => tipo.Familia, StringComparer.Ordinal)
                    .ThenBy(tipo => tipo.Nome, StringComparer.Ordinal)
                    .ThenBy(tipo => ElementIdCompat.Valor(tipo.Id)).ToList();
        }

        internal static BuiltInCategory CategoriaTag(string categoria) => categoria == CategoriasAlvo.Eletroduto
            ? BuiltInCategory.OST_ConduitTags : BuiltInCategory.OST_PipeTags;

        internal static Dictionary<(string Padrao, string Sistema, string Papel, string Perfil, long Id), (int Local, int Total)>
            Uso(Document doc, View vista, DisciplinaDetalhamento disciplina)
        {
            var contagem = new Dictionary<(string, string, string, string, long), (int Local, int Total)>();
            bool hidro = disciplina == DisciplinaDetalhamento.Hidrossanitario;
            var vistasEmPlanta = new Dictionary<long, bool>();
            var locais = ColetorDetalhamentoPadrao.IdsVistasProprietarias(vista);
            using (var coletor = new FilteredElementCollector(doc))
            {
                var tags = coletor.OfClass(typeof(IndependentTag)).WhereElementIsNotElementType().Cast<IndependentTag>();
                var observadas = 0;
                foreach (var tag in tags)
                {
                    if (++observadas > ColetorDetalhamentoPadrao.MaximoTagsExistentes)
                    {
                        contagem.Clear();
                        return contagem;
                    }
                    try
                    {
                        if (tag.IsOrphaned) continue;
                        var ownerId = ElementIdCompat.Valor(tag.OwnerViewId);
                        if (!vistasEmPlanta.TryGetValue(ownerId, out var emPlanta))
                        {
                            var proprietaria = doc.GetElement(tag.OwnerViewId) as View;
                            emPlanta = proprietaria != null && !proprietaria.IsTemplate && proprietaria.ViewType == ViewType.FloorPlan;
                            vistasEmPlanta.Add(ownerId, emPlanta);
                        }
                        if (!emPlanta) continue;
                        var ids = tag.GetTaggedLocalElementIds();
                        if (ids.Count != 1) continue;
                        var hospedeiro = doc.GetElement(ids.First());
                        var categoria = ColetorDetalhamentoPadrao.Categoria(hospedeiro);
                        if (categoria == null || !(hospedeiro.Location is LocationCurve local) || !(local.Curve is Line eixo))
                            continue;
                        var papel = ColetorDetalhamentoPadrao.Papel(eixo.GetEndPoint(0), eixo.GetEndPoint(1));
                        var tipoSistema = categoria == CategoriasAlvo.Tubulacao
                            ? ColetorDetalhamentoPadrao.TipoDoSistema(doc, hospedeiro) : null;
                        var padrao = ColetorDetalhamentoPadrao.PadraoDaDisciplina(doc, hospedeiro, categoria, tipoSistema, disciplina);
                        if (padrao == null) continue;
                        string sistema = "";
                        string perfil = "";
                        if (hidro)
                        {
                            var texto = tag.TagText;
                            sistema = ColetorDetalhamentoPadrao.NomeDoSistema(doc, hospedeiro, categoria, tipoSistema);
                            if (papel == PapeisAlvo.Prumada)
                            {
                                if (!PadraoHidrossanitario.ExibeCodigoDeColuna(texto)) continue;
                                perfil = PerfisEtiqueta.Prumada;
                            }
                            else
                            {
                                if (!ExibeDiametro(texto)) continue;
                                perfil = PadraoHidrossanitario.ExibeInclinacao(texto)
                                    ? PerfisEtiqueta.InclinacaoDiametro : PerfisEtiqueta.Diametro;
                            }
                        }
                        var chave = (padrao, sistema, papel, perfil, ElementIdCompat.Valor(tag.GetTypeId()));
                        contagem.TryGetValue(chave, out var anterior);
                        contagem[chave] = (anterior.Local + (locais.Contains(ownerId) ? 1 : 0), anterior.Total + 1);
                    }
                    catch (Exception)
                    {
                        // Uma amostra ilegível não invalida os tipos conferidos por nome.
                    }
                }
            }
            return contagem;
        }

        internal static ElementId Padrao(GrupoDetalhamento grupo, IEnumerable<TipoTagDetalhamento> tipos,
            IReadOnlyDictionary<(string Padrao, string Sistema, string Papel, string Perfil, long Id), (int Local, int Total)> uso,
            DisciplinaDetalhamento disciplina)
        {
            if (disciplina == DisciplinaDetalhamento.Hidrossanitario)
            {
                var frequencias = tipos.Select(tipo =>
                {
                    long id = ElementIdCompat.Valor(tipo.Id);
                    var exato = uso.TryGetValue((grupo.Padrao, grupo.Sistema, grupo.Papel, grupo.Perfil, id), out var contagem);
                    if (!exato && grupo.Perfil == PerfisEtiqueta.InclinacaoDiametro)
                        uso.TryGetValue((grupo.Padrao, grupo.Sistema, grupo.Papel, PerfisEtiqueta.Diametro, id), out contagem);
                    return (tipo.Id, Exato: exato, Contagem: contagem);
                }).Where(item => item.Contagem.Total > 0)
                    .OrderByDescending(item => item.Exato)
                    .ThenByDescending(item => item.Contagem.Local).ThenByDescending(item => item.Contagem.Total)
                    .Take(2).ToArray();
                return frequencias.Length == 0 || (frequencias.Length == 2 &&
                    frequencias[0].Exato == frequencias[1].Exato && frequencias[0].Contagem == frequencias[1].Contagem)
                    ? null : frequencias[0].Id;
            }
            var pares = Pares(grupo.Padrao, grupo.Perfil, grupo.Padroes)
                .Select(par => (SemEspacos(par.Familia), SemEspacos(par.Nome))).Distinct().ToList();
            var padroes = grupo.Padrao == PadroesDetalhamento.Gas ? PadroesGas : new[] { grupo.Padrao };
            return tipos.Where(tipo => grupo.Papel != PapeisAlvo.Prumada ||
                    VariantePrumada.Sentido(tipo.Nome, tipo.Subida, tipo.Descida) == VariantePrumada.Neutra)
                .Select(tipo => (Tipo: tipo, Ordem: pares.IndexOf((SemEspacos(tipo.Familia), SemEspacos(tipo.Nome)))))
                .Where(item => item.Ordem >= 0)
                .Select(item => (item.Tipo, item.Ordem, Contagem: padroes.Select(padrao =>
                {
                    uso.TryGetValue((padrao, "", grupo.Papel, "", ElementIdCompat.Valor(item.Tipo.Id)), out var valor);
                    return valor;
                }).ToArray()))
                .OrderByDescending(item => item.Contagem.Sum(contagem => contagem.Local))
                .ThenByDescending(item => item.Contagem.Sum(contagem => contagem.Total))
                .ThenBy(item => item.Ordem).ThenBy(item => ElementIdCompat.Valor(item.Tipo.Id))
                .Select(item => item.Tipo.Id).FirstOrDefault();
        }

        private static IEnumerable<(string Familia, string Nome)> Pares(string padrao, string perfil,
            IReadOnlyCollection<string> padroes)
        {
            if (padrao == PadroesDetalhamento.Gas)
                return (padroes.Count > 0 ? (IEnumerable<string>)padroes : PadroesGas)
                    .SelectMany(item => Pares(item, perfil, Array.Empty<string>()));

            var eletroduto = padrao.StartsWith(PadroesDetalhamento.PrefixoEletroduto, StringComparison.Ordinal);
            var gas = padrao.StartsWith(PadroesDetalhamento.PrefixoGas, StringComparison.Ordinal);
            if (perfil == PerfisEtiqueta.Prumada)
            {
                if (eletroduto) return new[] { ("Colunas - Conduítes", "Circular (Polegadas)"), ("Colunas - Conduítes", "Circular") };
                var familias = padrao == PadroesDetalhamento.Shp
                    ? new[] { "ID_TUBO-SHP" } : gas ? new[] { "ID_TUBO-GÁS", "ID_TUBO" } : new[] { "ID_TUBO" };
                var nomes = padrao == PadroesDetalhamento.GasMm
                    ? new[] { "ID_PRUMADA (mm)" } : new[] { "ID_PRUMADA (Pol)", "ID_PRUMADA" };
                return familias.SelectMany(familia => nomes.Select(nome => (familia, nome)));
            }

            var descricao = perfil == PerfisEtiqueta.DescricaoDiametro;
            if (padrao == PadroesDetalhamento.Shp) return new[]
            {
                ("Anotações - Tubos Rígidos", descricao ? "Descrição + Diâmetro (Polegadas)" : "Diâmetro (Polegadas)"),
                ("ID_TUBO-SHP", descricao ? "ID_NOME/DN (Pol)" : "ID_DN (pol)")
            };
            if (eletroduto)
            {
                var nomes = padrao == PadroesDetalhamento.EletrodutoMm ? new[] { "Diâmetro do Tubo (mm)", "Sistema + Diâmetro (mm)" }
                    : new[] { "Diâmetro (Polegadas)", "Diâmetro do Tubo", "Sistema + Diâmetro (Polegadas)" };
                return nomes.Select(nome => ("Anotações - Conduite", nome));
            }
            var nomeDN = $"{(descricao ? "ID_NOME/DN" : "ID_DN")} ({(padrao == PadroesDetalhamento.GasPol ? "Pol" : "mm")})";
            return gas ? new[] { ("ID_TUBO", nomeDN), ("ID_TUBO-GÁS", nomeDN) } : new[] { ("ID_TUBO", nomeDN) };
        }

        internal static ElementId Resolver(Document doc, AlvoDetalhamento alvo, ElementId tipo,
            IDictionary<(string Categoria, string Padrao, string Papel, string Continuidade, long Id), (ElementId Id, string Erro)> cache = null)
        {
            if (alvo.Padrao.StartsWith(RedesHidrossanitarias.Prefixo, StringComparison.Ordinal)) return tipo;
            var direcional = alvo.Papel == PapeisAlvo.Prumada &&
                ContinuidadesPrumada.Direcional(alvo.Continuidade);
            var gas = alvo.Categoria == CategoriasAlvo.Tubulacao && PadroesDetalhamento.VarianteGas(alvo.Padrao);
            if (!direcional && !gas) return tipo;
            var chave = (alvo.Categoria, alvo.Padrao, alvo.Papel, direcional ? alvo.Continuidade : null, ElementIdCompat.Valor(tipo));
            if (cache != null && cache.TryGetValue(chave, out var anterior))
            {
                if (anterior.Erro != null) throw new DetalhamentoIndisponivelException(anterior.Erro);
                return anterior.Id;
            }

            try
            {
                var symbol = doc.GetElement(tipo) as FamilySymbol;
                if (symbol?.Category == null || !symbol.Category.Id.Equals(new ElementId(CategoriaTag(alvo.Categoria))))
                    throw new DetalhamentoIndisponivelException("Tipo selecionado incompatível com o hospedeiro.");
                var resolvido = symbol;
                if (direcional)
                {
                    var familia = symbol.Family.GetFamilySymbolIds().Select(id => doc.GetElement(id) as FamilySymbol)
                        .Where(item => item != null).ToList();
                    var indice = VariantePrumada.Escolher(familia.Select(item =>
                        (item.Name, Direcao(item, Subida), Direcao(item, Descida))).ToList(),
                        familia.FindIndex(item => item.Id.Equals(symbol.Id)), alvo.Continuidade,
                        gasEmMilimetros: gas ? (bool?)(alvo.Padrao == PadroesDetalhamento.GasMm) : null);
                    if (indice < 0)
                    {
                        var sentido = alvo.Continuidade == ContinuidadesPrumada.Acima ? "subida"
                            : alvo.Continuidade == ContinuidadesPrumada.Abaixo ? "descida" : "subida e descida";
                        var unidade = !gas ? "" : alvo.Padrao == PadroesDetalhamento.GasMm ? " em mm" : " em polegadas";
                        throw new DetalhamentoIndisponivelException(
                            $"Confira a família “{symbol.FamilyName}”. Use uma variante única de {sentido}{unidade} ou uma neutra compatível.");
                    }
                    resolvido = familia[indice];
                }
                if (gas)
                    resolvido = VarianteGas(doc, resolvido, alvo.Papel, alvo.Padrao);
                if (cache != null) cache[chave] = (resolvido.Id, null);
                return resolvido.Id;
            }
            catch (DetalhamentoIndisponivelException ex)
            {
                if (cache != null) cache[chave] = (null, ex.Message);
                throw;
            }
        }

        private static FamilySymbol VarianteGas(Document doc, FamilySymbol symbol, string papel, string padrao)
        {
            var nome = SemEspacos(symbol.Name);
            var unidades = Unidades.Matches(nome).Cast<Match>().Select(match => match.Groups[1].Value).ToArray();
            var esperadas = padrao == PadroesDetalhamento.GasMm ? new[] { "MM" } : new[] { "POL", "POLEGADAS" };
            if (unidades.Length == 1 && esperadas.Contains(unidades[0])) return symbol;

            var requisito = padrao == PadroesDetalhamento.GasMm
                ? "Multicamada exige variante explícita em mm" : "Gás metálico exige variante explícita em polegadas";
            var motivo = $"{requisito} de \"{symbol.FamilyName} : {symbol.Name}\", na mesma família e com a mesma indicação de prumada.";
            if (unidades.Length != 1) throw new DetalhamentoIndisponivelException(motivo);
            var candidatos = esperadas.Select(unidade => nome.Replace($"({unidades[0]})", $"({unidade})")).ToArray();
            var proximo = papel == PapeisAlvo.Prumada;
            var sobe = proximo ? Direcao(symbol, Subida) : null;
            var desce = proximo ? Direcao(symbol, Descida) : null;
            if (proximo && (!sobe.HasValue || !desce.HasValue)) throw new DetalhamentoIndisponivelException(motivo);

            var compativeis = symbol.Family.GetFamilySymbolIds().Select(id => doc.GetElement(id) as FamilySymbol)
                .Where(item => item != null && candidatos.Contains(SemEspacos(item.Name)) &&
                    (!proximo || (Direcao(item, Subida) == sobe && Direcao(item, Descida) == desce))).Take(2).ToArray();
            if (compativeis.Length != 1) throw new DetalhamentoIndisponivelException(motivo);
            return compativeis[0];
        }

        private static bool? Direcao(FamilySymbol symbol, IEnumerable<string> aliases)
        {
            var valores = new HashSet<bool>();
            foreach (var nome in aliases)
                foreach (var parametro in symbol.GetParameters(nome))
                    if (parametro.StorageType == StorageType.Integer && parametro.HasValue)
                        valores.Add(parametro.AsInteger() != 0);
            return valores.Count == 1 ? (bool?)valores.First() : null;
        }

        internal static string PadraoDoHospedeiro(string categoria, string sistema, string tipo)
        {
            var bruto = SemAcentos(sistema + " " + tipo);
            var nome = SemEspacos(bruto);
            if (categoria == CategoriasAlvo.Eletroduto) return nome.Contains("FLEX") || nome.Contains("CORRUGADO")
                ? PadroesDetalhamento.EletrodutoMm : PadroesDetalhamento.EletrodutoPol;
            var termos = new HashSet<string>(Termos.Matches(bruto).Cast<Match>().Select(match => match.Value));
            if (new[] { "SHP", "HIDRAULICOPREVENTIVO", "HIDRANTE", "PROTECAOCONTRAINCENDIO" }.Any(nome.Contains))
                return PadroesDetalhamento.Shp;
            if (termos.Contains("GASPEX")) return PadroesDetalhamento.GasMm;
            if (termos.Overlaps(new[] { "GAS", "GLP", "GN" })) return nome.Contains("PEX") || nome.Contains("MULTICAMADA")
                ? PadroesDetalhamento.GasMm : PadroesDetalhamento.GasPol;
            return PadroesDetalhamento.GenericoMm;
        }

        internal static bool ExibeDiametro(string texto) => Diametro.IsMatch(texto ?? string.Empty);

        internal static bool TemPalavrasDeMaterial(string texto) => PalavrasTubulacao(texto).Count > 0;

        internal static HashSet<string> PalavrasTubulacao(string texto)
        {
            var palavras = new HashSet<string>(Palavras.Matches(SemAcentos(texto)).Cast<Match>().Select(match => match.Value));
            palavras.ExceptWith(new[] { "DN", "MM", "POL", "POLEGADAS" });
            return palavras;
        }

        internal static bool TemDescricao(string texto, string nomeTipo)
        {
            if (!ExibeDiametro(texto)) return false;
            var palavras = PalavrasTubulacao(texto);
            palavras.ExceptWith(new[] { "SHP", "GLP", "GAS", "GN", "CV", "VENTILACAO" });
            if (palavras.Count == 0) return false;
            var nome = SemEspacos(nomeTipo);
            return palavras.Overlaps(new[] { "ACO", "COBRE", "CPVC", "FERRO", "GALVANIZADO", "GROOVED", "MULTICAMADA",
                "PEAD", "PEX", "POLIETILENO", "POLIPROPILENO", "PPR", "PVC", "RANHURADO" }) ||
                nome.StartsWith("ID_NOME/DN", StringComparison.Ordinal) || nome.StartsWith("DESCRICAO+DIAMETRO", StringComparison.Ordinal);
        }

        private static string SemAcentos(string valor) => new string((valor ?? string.Empty)
            .Normalize(NormalizationForm.FormKD).Where(caractere => caractere <= '\u007f').ToArray()).ToUpperInvariant();

        private static string SemEspacos(string valor) => new string(SemAcentos(valor).Where(caractere => !char.IsWhiteSpace(caractere)).ToArray());
    }
}
