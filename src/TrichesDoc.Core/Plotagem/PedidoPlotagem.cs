using System;
using System.Collections.Generic;
using System.IO;

namespace TrichesDoc.Plotagem
{
    internal sealed class ItemPlotagem
    {
        public int Id { get; set; }
        public string Numero { get; set; }
        public string Nome { get; set; }
        public string Tipo { get; set; }
        public string Arquivo { get; set; }
        public bool Atual { get; set; }
    }

    internal sealed class PedidoPlotagem
    {
        public List<ItemPlotagem> Itens { get; set; }
        public bool Pdf { get; set; }
        public bool Dwg { get; set; }
        public bool CombinarPdf { get; set; }
        public bool MesclarDwg { get; set; }
        public string ConfiguracaoDwg { get; set; }
        public string Pasta { get; set; }
        public string NomePdf { get; set; }

        internal void Validar()
        {
            if (Itens == null || Itens.Count == 0)
                throw new ArgumentException("Marque ao menos uma folha ou vista.");
            if (!Pdf && !Dwg)
                throw new ArgumentException("Selecione PDF, DWG ou ambos.");
            if (!Directory.Exists(Pasta))
                throw new ArgumentException("Escolha uma pasta de destino existente.");
            if (Pdf && CombinarPdf)
                ValidarNome(NomePdf);
            if (Dwg || !CombinarPdf)
            {
                var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in Itens)
                {
                    ValidarNome(item.Arquivo);
                    if (!nomes.Add(item.Arquivo))
                        throw new ArgumentException("Dois itens usam o mesmo nome de arquivo: " + item.Arquivo);
                }
            }
        }

        private static void ValidarNome(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome) || ArquivosPlotagem.NomeSeguro(nome) != nome)
                throw new ArgumentException("Escolha um nome de arquivo válido para o Windows: " + nome);
        }
    }
}
