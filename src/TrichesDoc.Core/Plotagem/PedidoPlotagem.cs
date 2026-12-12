using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrichesDoc.Core.Plotagem
{
    [Flags]
    internal enum FormatoPlotagem { Nenhum = 0, Pdf = 1, Dwg = 2, Ifc = 4, Imagem = 8, Excel = 16 }

    internal sealed class ItemPlotagem
    {
        public int Id { get; set; }
        public string Numero { get; set; }
        public string Nome { get; set; }
        public string Tipo { get; set; }
        public string TipoVista { get; set; }
        public string Arquivo { get; set; }
        public bool Atual { get; set; }
        public bool Vista3D { get; set; }
        public bool Imprimivel { get; set; } = true;
        public FormatoPlotagem? Formatos { get; set; }

        internal FormatoPlotagem Disponiveis =>
            (Imprimivel ? FormatoPlotagem.Pdf | FormatoPlotagem.Dwg | FormatoPlotagem.Imagem : FormatoPlotagem.Nenhum)
            | (Vista3D ? FormatoPlotagem.Ifc : FormatoPlotagem.Nenhum)
            | (Tipo == "Tabela" ? FormatoPlotagem.Excel : FormatoPlotagem.Nenhum);
    }

    internal sealed class SaidaPlotagem
    {
        internal SaidaPlotagem(FormatoPlotagem formato, string nome, IList<ItemPlotagem> itens)
        {
            Formato = formato;
            Nome = nome;
            Itens = itens;
        }
        public FormatoPlotagem Formato { get; }
        public string Nome { get; }
        public IList<ItemPlotagem> Itens { get; }
        internal bool DwgRecuperado { get; set; }
    }

    internal sealed class PedidoPlotagem
    {
        public List<ItemPlotagem> Itens { get; set; } = new List<ItemPlotagem>();
        public bool Pdf { get; set; }
        public bool Dwg { get; set; }
        public bool Imagem { get; set; }
        public bool Excel { get; set; }
        public bool Ifc { get; set; }
        public bool IfcGlobal { get; set; }
        public string NomeIfc { get; set; }
        public bool CombinarPdf { get; set; }
        public bool PdfIndividualTambem { get; set; }
        public bool MesclarDwg { get; set; }
        public OpcaoDwg ConfiguracaoDwg { get; set; } = OpcaoDwg.Revit;
        public string Pasta { get; set; }
        public bool UsarSubpastas { get; set; }
        public string NomePdf { get; set; }
        public RegrasPlotter Regras { get; set; } = new RegrasPlotter();

        internal static string SubpastaFormato(string pastaMae, FormatoPlotagem formato)
        {
            string alvo = formato == FormatoPlotagem.Pdf ? "PDF" : formato == FormatoPlotagem.Dwg ? "DWG" : null;
            if (alvo == null || string.IsNullOrWhiteSpace(pastaMae) || !Directory.Exists(pastaMae)) return null;
            try
            {
                return new DirectoryInfo(pastaMae).EnumerateDirectories()
                    .Select(d => d.Name)
                    .Where(nome => string.Equals(nome, alvo, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(nome => nome == alvo)
                    .FirstOrDefault();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                return null;
            }
        }

        internal string SubpastaDestino(FormatoPlotagem formato) =>
            UsarSubpastas ? SubpastaFormato(Pasta, formato) : null;

        internal List<SaidaPlotagem> Planejar()
        {
            var saidas = new List<SaidaPlotagem>();
            var pdfs = new List<ItemPlotagem>();
            var formatos = (Pdf ? FormatoPlotagem.Pdf : 0) | (Dwg ? FormatoPlotagem.Dwg : 0)
                | (Ifc ? FormatoPlotagem.Ifc : 0) | (Imagem ? FormatoPlotagem.Imagem : 0) | (Excel ? FormatoPlotagem.Excel : 0);
            foreach (var item in Itens ?? Enumerable.Empty<ItemPlotagem>())
            {
                var ativos = formatos & item.Disponiveis & (item.Formatos ?? item.Disponiveis);
                if ((ativos & FormatoPlotagem.Pdf) != 0 && CombinarPdf) pdfs.Add(item);
                foreach (FormatoPlotagem formato in Enum.GetValues(typeof(FormatoPlotagem)))
                {
                    if ((ativos & formato) == 0 || (formato == FormatoPlotagem.Pdf && CombinarPdf && !PdfIndividualTambem)) continue;
                    saidas.Add(new SaidaPlotagem(formato, item.Arquivo, new[] { item }));
                }
            }
            if (pdfs.Count > 0) saidas.Insert(0, new SaidaPlotagem(FormatoPlotagem.Pdf, NomePdf, pdfs));
            if (Ifc && IfcGlobal) saidas.Add(new SaidaPlotagem(FormatoPlotagem.Ifc, NomeIfc, Array.Empty<ItemPlotagem>()));
            return saidas;
        }

        internal void Validar()
        {
            if (!Directory.Exists(Pasta)) throw new ArgumentException("Escolha uma pasta de destino existente.");
            var saidas = Planejar();
            if (saidas.Count == 0)
                throw new ArgumentException("Marque ao menos um item e um formato compatível, ou selecione o IFC do projeto inteiro.");
            var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var saida in saidas)
            {
                var nome = saida.Nome;
                if (string.IsNullOrWhiteSpace(nome) || ArquivosPlotagem.NomeSeguro(nome) != nome)
                    throw new ArgumentException("Escolha um nome de arquivo válido para o Windows: " + nome);
                if (!nomes.Add(saida.Formato + "/" + nome))
                    throw new ArgumentException("Duas saídas de " + saida.Formato + " usam o mesmo nome: " + nome);
            }
        }
    }
}
