using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal static class RamaisDetalhamentoPadrao
    {
        internal const double TrechoCurtoMm = 6;
        private const int MaximoConectados = 64;

        internal static List<AlvoDetalhamento> AplicarRamais(ColetaDetalhamento resultado, IEnumerable<Pipe> elementos)
        {
            var grupos = Ramais(elementos);
            var ramos = grupos.GroupBy(item => item.Value.Ramal).ToDictionary(grupo => grupo.Key, grupo => grupo.Select(item => item.Key).OrderBy(id => id).ToArray());
            var zonas = grupos.GroupBy(item => item.Value.Zona).ToDictionary(grupo => grupo.Key, grupo => grupo.Select(item => item.Key).OrderBy(id => id).ToArray());
            var alvos = new List<AlvoDetalhamento>();
            foreach (var alvo in resultado.Alvos)
            {
                if (grupos.TryGetValue(alvo.Id, out var grupo))
                {
                    alvo.RamalId = grupo.Ramal;
                    alvo.ZonaDiametroId = grupo.Zona;
                    alvo.MembrosRamal = ramos[grupo.Ramal];
                    alvo.MembrosDiametro = zonas[grupo.Zona];
                    if (!resultado.CoberturaDescricao.Overlaps(alvo.MembrosRamal))
                        alvo.ChaveGrupoDescricao = ColetorDetalhamentoPadrao.ChaveGrupo(alvo.Categoria,
                            alvo.Sistema, alvo.Papel, PerfisEtiqueta.DescricaoDiametro, alvo.Padrao);
                }
                alvos.Add(alvo);
            }
            return alvos;
        }

        private static Dictionary<long, (long Ramal, long Zona)> Ramais(IEnumerable<Pipe> elementos)
        {
            var tubos = elementos.ToDictionary(item => ElementIdCompat.Valor(item.Id));
            var assinaturas = tubos.ToDictionary(item => item.Key, item => AssinaturaTubo(item.Value));
            var nos = tubos.ToDictionary(item => item.Key, item => (Element)item.Value);
            var ligacoes = new Dictionary<long, HashSet<long>>();
            var ramais = tubos.Keys.ToDictionary(id => id, _ => new HashSet<long>());
            var diametros = tubos.Keys.ToDictionary(id => id, _ => new HashSet<long>());

            HashSet<long> Vizinhos(long id)
            {
                if (ligacoes.TryGetValue(id, out var vizinhos)) return vizinhos;
                var conectados = ConexoesFisicas(nos[id]);
                vizinhos = new HashSet<long>();
                foreach (var item in conectados)
                {
                    var vizinhoId = ElementIdCompat.Valor(item.Id);
                    vizinhos.Add(vizinhoId);
                    if (!nos.ContainsKey(vizinhoId) && AcessorioDeTubo(item)) nos.Add(vizinhoId, item);
                }
                ligacoes.Add(id, vizinhos);
                return vizinhos;
            }

            foreach (var entrada in assinaturas)
            {
                var id = entrada.Key;
                var assinatura = entrada.Value;
                if (!assinatura.HasValue) continue;
                foreach (var proximo in Vizinhos(id))
                {
                    var anterior = id;
                    var atual = proximo;
                    var visitados = new HashSet<long> { id };
                    while (nos.ContainsKey(atual) && visitados.Add(atual))
                    {
                        var conexoes = Vizinhos(atual);
                        if (!conexoes.Contains(anterior)) break;
                        if (assinaturas.TryGetValue(atual, out var outra))
                        {
                            if (outra.HasValue && assinatura.Value.Identidade.Equals(outra.Value.Identidade))
                            {
                                ramais[id].Add(atual);
                                ramais[atual].Add(id);
                                if (assinatura.Value.Dn == outra.Value.Dn)
                                {
                                    diametros[id].Add(atual);
                                    diametros[atual].Add(id);
                                }
                            }
                            break;
                        }
                        if (conexoes.Count != 2) break;
                        var seguinte = conexoes.First(vizinho => vizinho != anterior);
                        anterior = atual;
                        atual = seguinte;
                    }
                }
            }

            var idsRamais = Componentes(ramais);
            var idsZonas = Componentes(diametros);
            return tubos.Keys.ToDictionary(id => id, id => (idsRamais[id], idsZonas[id]));
        }

        private static Dictionary<long, long> Componentes(Dictionary<long, HashSet<long>> vizinhos)
        {
            var componentes = new Dictionary<long, long>();
            foreach (var primeiro in vizinhos.Keys.OrderBy(id => id))
            {
                if (componentes.ContainsKey(primeiro)) continue;
                componentes.Add(primeiro, primeiro);
                var pilha = new Stack<long>();
                pilha.Push(primeiro);
                while (pilha.Count > 0)
                {
                    foreach (var id in vizinhos[pilha.Pop()])
                    {
                        if (componentes.ContainsKey(id)) continue;
                        componentes.Add(id, primeiro);
                        pilha.Push(id);
                    }
                }
            }
            return componentes;
        }

        private static ((long Tipo, long Segmento, long? TipoSistema, long? Sistema) Identidade, double Dn)? AssinaturaTubo(Pipe tubo)
        {
            try
            {
                var segmento = tubo.PipeSegment;
                if (segmento == null || tubo.Diameter <= 0) return null;
                var parametro = tubo.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM);
                var sistema = tubo.MEPSystem;
                return ((ElementIdCompat.Valor(tubo.GetTypeId()), ElementIdCompat.Valor(segmento.Id),
                    parametro != null && parametro.HasValue ? (long?)ElementIdCompat.Valor(parametro.AsElementId()) : null,
                    sistema != null ? (long?)ElementIdCompat.Valor(sistema.Id) : null), Math.Round(tubo.Diameter, 6));
            }
            catch (Exception)
            {
                return null; // Dados incompletos não autorizam unir dois tubos.
            }
        }

        private static IReadOnlyList<Element> ConexoesFisicas(Element elemento)
        {
            try
            {
                var conectores = Conectores(elemento).Where(FisicoDeTubulacao).ToList();
                var pontas = conectores.Where(c => c.ConnectorType == ConnectorType.End).ToList();
                if (pontas.Count != 2 || conectores.Any(c => c.ConnectorType != ConnectorType.End && c.IsConnected))
                    return Array.Empty<Element>(); // Derivações delimitam ramais.

                var vizinhos = new List<Element>();
                var id = ElementIdCompat.Valor(elemento.Id);
                foreach (var ponta in pontas.Where(c => c.IsConnected))
                {
                    var referencias = new Dictionary<(long, int), (Element Elemento, ConnectorType Tipo)>();
                    foreach (Connector referencia in ponta.AllRefs)
                    {
                        if (!FisicoDeTubulacao(referencia) || !ponta.IsConnectedTo(referencia)) continue;
                        var owner = referencia.Owner;
                        if (owner == null || !owner.Document.Equals(elemento.Document) || ElementIdCompat.Valor(owner.Id) == id)
                            continue;
                        referencias[(ElementIdCompat.Valor(owner.Id), referencia.Id)] = (owner, referencia.ConnectorType);
                    }
                    if (referencias.Count > 1) return Array.Empty<Element>();
                    vizinhos.AddRange(referencias.Values.Where(item => item.Tipo == ConnectorType.End).Select(item => item.Elemento));
                }
                return vizinhos;
            }
            catch (Exception)
            {
                return Array.Empty<Element>();
            }
        }

        private static bool FisicoDeTubulacao(Connector conector) => conector.Domain == Domain.DomainPiping &&
            (conector.ConnectorType == ConnectorType.End || conector.ConnectorType == ConnectorType.Curve ||
             conector.ConnectorType == ConnectorType.Surface);

        private static bool AcessorioDeTubo(Element item)
        {
            var id = ElementIdCompat.Valor(item.Category?.Id);
            return id == (long)BuiltInCategory.OST_PipeFitting || id == (long)BuiltInCategory.OST_PipeAccessory;
        }

        private static ConnectorManager GerenciadorDeFamilia(Element elemento) => (elemento as FamilyInstance)?.MEPModel?.ConnectorManager;

        private static IEnumerable<Connector> Conectores(Element elemento)
        {
            var gerenciador = (elemento as MEPCurve)?.ConnectorManager ?? GerenciadorDeFamilia(elemento);
            return gerenciador == null ? Enumerable.Empty<Connector>() : gerenciador.Connectors.Cast<Connector>();
        }

        private static IEnumerable<Element> Referencias(Element elemento) => Conectores(elemento)
            .SelectMany(conector => conector.AllRefs.Cast<Connector>()).Select(conector => conector.Owner).Where(owner => owner != null);

        private static ((long Categoria, long Tipo, long? Sistema, double? DnTubo, double? DnEletroduto) Identidade, XYZ Inicio, XYZ Fim)?
            Equivalencia(Element elemento)
        {
            if (ColetorDetalhamentoPadrao.Categoria(elemento) == null || !(elemento.Location is LocationCurve local) || local.Curve == null)
                return null;
            var sistema = elemento.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM);
            var idSistema = sistema != null && sistema.HasValue ? (long?)ElementIdCompat.Valor(sistema.AsElementId()) : null;
            return ((ElementIdCompat.Valor(elemento.Category.Id), ElementIdCompat.Valor(elemento.GetTypeId()),
                    idSistema, Diametro(elemento, BuiltInParameter.RBS_PIPE_DIAMETER_PARAM),
                    Diametro(elemento, BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM)), local.Curve.GetEndPoint(0), local.Curve.GetEndPoint(1));
        }

        private static double? Diametro(Element elemento, BuiltInParameter id)
        {
            var parametro = elemento.get_Parameter(id);
            return parametro != null && parametro.HasValue ? (double?)Math.Round(parametro.AsDouble(), 6) : null;
        }

        internal static (HashSet<long> Curtos, HashSet<long> Longos) TrechoCurto(Element elemento, double escala)
        {
            var entrada = Equivalencia(elemento);
            var id = ElementIdCompat.Valor(elemento.Id);
            var curtos = new HashSet<long> { id };
            var longos = new HashSet<long>();
            if (!entrada.HasValue) return (curtos, longos);
            var fila = new Queue<Element>();
            var visitados = new HashSet<long> { id };
            fila.Enqueue(elemento);
            while (fila.Count > 0 && visitados.Count < MaximoConectados)
            {
                foreach (var owner in Referencias(fila.Dequeue()))
                {
                    var vizinho = ElementIdCompat.Valor(owner.Id);
                    if (visitados.Contains(vizinho)) continue;
                    var assinatura = Equivalencia(owner);
                    if (assinatura.HasValue)
                    {
                        visitados.Add(vizinho);
                        if (!assinatura.Value.Identidade.Equals(entrada.Value.Identidade)) continue;
                        if (DistanciaXY(assinatura.Value.Inicio, assinatura.Value.Fim) * escala < TrechoCurtoMm)
                        {
                            curtos.Add(vizinho);
                            fila.Enqueue(owner);
                        }
                        else longos.Add(vizinho);
                    }
                    else if (GerenciadorDeFamilia(owner) != null)
                    {
                        visitados.Add(vizinho);
                        fila.Enqueue(owner);
                    }
                }
            }
            return (curtos, longos);
        }

        internal static (HashSet<long> Ids, List<XYZ> Pontos) PassagemVertical(Element elemento)
        {
            var entrada = Equivalencia(elemento);
            var id = ElementIdCompat.Valor(elemento.Id);
            var ids = new HashSet<long> { id };
            var pontos = new List<XYZ>();
            if (!entrada.HasValue || ColetorDetalhamentoPadrao.Papel(entrada.Value.Inicio, entrada.Value.Fim) != PapeisAlvo.Prumada)
                return (ids, pontos);

            pontos.Add(entrada.Value.Inicio);
            pontos.Add(entrada.Value.Fim);
            var fila = new Queue<Element>();
            var visitados = new HashSet<long> { id };
            fila.Enqueue(elemento);
            while (fila.Count > 0 && visitados.Count < MaximoConectados)
            {
                foreach (var owner in Referencias(fila.Dequeue()))
                {
                    var vizinho = ElementIdCompat.Valor(owner.Id);
                    if (visitados.Contains(vizinho)) continue;
                    var assinatura = Equivalencia(owner);
                    if (assinatura.HasValue &&
                        ColetorDetalhamentoPadrao.Papel(assinatura.Value.Inicio, assinatura.Value.Fim) == PapeisAlvo.Prumada)
                    {
                        visitados.Add(vizinho);
                        var candidatos = new[] { assinatura.Value.Inicio, assinatura.Value.Fim };
                        if (!assinatura.Value.Identidade.Equals(entrada.Value.Identidade) ||
                            !candidatos.Any(extremo => pontos.Any(ponto => DistanciaXY(extremo, ponto) <= 0.02)))
                            continue;
                        ids.Add(vizinho);
                        pontos.AddRange(candidatos);
                        fila.Enqueue(owner);
                    }
                    else if (GerenciadorDeFamilia(owner) != null)
                    {
                        visitados.Add(vizinho);
                        fila.Enqueue(owner);
                    }
                }
            }
            return (ids, pontos);
        }

        internal static double DistanciaXY(XYZ a, XYZ b) => Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
    }
}
