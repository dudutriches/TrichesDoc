using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using TrichesDoc.Revit;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed class ParametrosNomeRevit : IParametrosNome
    {
        private readonly Document _doc;
        private readonly Dictionary<TipoCampoNome, List<CampoNome>> _listas = new Dictionary<TipoCampoNome, List<CampoNome>>();
        private readonly Dictionary<(int, TipoCampoNome, string, string), string> _valores =
            new Dictionary<(int, TipoCampoNome, string, string), string>();

        public ParametrosNomeRevit(Document doc) => _doc = doc ?? throw new ArgumentNullException(nameof(doc));

        public List<CampoNome> Listar(TipoCampoNome origem, IReadOnlyList<ItemPlotagem> itens)
        {
            if (_listas.TryGetValue(origem, out var lista)) return lista;
            if (origem == TipoCampoNome.Geral) return _listas[origem] = PerfilNome.ParametrosGerais();
            var campos = new Dictionary<string, CampoNome>(StringComparer.Ordinal);
            if (origem == TipoCampoNome.Projeto) Adicionar(_doc.ProjectInformation);
            else
            {
                foreach (var item in itens.Where(i => Aplicavel(origem, i)))
                    Adicionar(_doc.GetElement(ElementIdCompat.DeValor(item.Id)));
            }
            return _listas[origem] = campos.Values.OrderBy(c => c.Valor, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(c => c.Chave, StringComparer.Ordinal).ToList();

            void Adicionar(Element elemento)
            {
                if (elemento == null) return;
                foreach (Parameter parametro in elemento.GetOrderedParameters())
                {
                    string nome = parametro.Definition?.Name;
                    if (string.IsNullOrWhiteSpace(nome) || parametro.StorageType == StorageType.None) continue;
                    string chave = ChaveEstavel(parametro);
                    string id = chave ?? nome;
                    if (!campos.ContainsKey(id))
                        campos.Add(id, new CampoNome { Tipo = origem, Valor = nome, Chave = chave });
                }
            }
        }

        public string Ler(ItemPlotagem item, CampoNome campo)
        {
            if (campo.Tipo == TipoCampoNome.Geral)
                return campo.Valor == "Arquivo do projeto" ? _doc.Title : null;
            bool projeto = campo.Tipo == TipoCampoNome.Projeto;
            if (!projeto && !Aplicavel(campo.Tipo, item)) return null;
            var chave = (projeto ? -1 : item.Id, campo.Tipo, campo.Valor, campo.Chave);
            if (_valores.TryGetValue(chave, out string resultado)) return resultado;
            var elemento = projeto ? _doc.ProjectInformation : _doc.GetElement(ElementIdCompat.DeValor(item.Id));
            var parametro = Buscar(elemento, campo);
            return _valores[chave] = parametro?.HasValue == true ? Texto(parametro) : null;
        }

        private static bool Aplicavel(TipoCampoNome tipo, ItemPlotagem item) =>
            item.Id > 0 && (tipo == TipoCampoNome.Folha ? item.Tipo == "Folha" :
                tipo == TipoCampoNome.Vista && item.Tipo != "Folha");

        private static string ChaveEstavel(Parameter parametro)
        {
            if (parametro.IsShared) return parametro.GUID.ToString("D");
            long id = ElementIdCompat.Valor(parametro.Id);
            return id < 0 ? id.ToString(CultureInfo.InvariantCulture) : null;
        }

        private static Parameter Buscar(Element elemento, CampoNome campo)
        {
            if (elemento == null) return null;
            if (Guid.TryParse(campo.Chave, out Guid guid)) return elemento.get_Parameter(guid);
            if (int.TryParse(campo.Chave, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id < 0)
                return elemento.get_Parameter((BuiltInParameter)id);
            // Os IDs dos parâmetros de projeto locais mudam entre modelos.
            return elemento.GetParameters(campo.Valor).FirstOrDefault(p => ChaveEstavel(p) == null);
        }

        private string Texto(Parameter parametro)
        {
            if (parametro.StorageType == StorageType.String) return parametro.AsString();
            string formatado = parametro.AsValueString();
            if (!string.IsNullOrWhiteSpace(formatado)) return formatado;
            switch (parametro.StorageType)
            {
                case StorageType.ElementId:
                    var id = parametro.AsElementId();
                    return ElementIdCompat.Valor(id) > 0 ? _doc.GetElement(id)?.Name : null;
                case StorageType.Integer: return parametro.AsInteger().ToString(CultureInfo.CurrentCulture);
                case StorageType.Double: return parametro.AsDouble().ToString(CultureInfo.CurrentCulture);
                default: return null;
            }
        }
    }
}
