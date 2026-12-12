using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;

namespace TrichesDoc.Core.Plotagem
{
    internal enum FiltroPlotagem { Folhas, Vistas, Todos, Marcados, Tabelas, Vistas3D }

    internal sealed class LinhaPlotagem : INotifyPropertyChanged
    {
        private bool _marcado;
        private string _arquivoAntesDoPadrao;
        public LinhaPlotagem(ItemPlotagem item, bool marcado)
        {
            Item = item;
            _marcado = marcado;
            _nomeOriginal = item.Arquivo;
        }

        public ItemPlotagem Item { get; }
        public void AplicarPadrao(string nome)
        {
            if (nome != null)
            {
                if (_arquivoAntesDoPadrao == null) _arquivoAntesDoPadrao = Arquivo ?? "";
                Arquivo = nome;
            }
            else if (_arquivoAntesDoPadrao != null)
            {
                Arquivo = _arquivoAntesDoPadrao;
                _arquivoAntesDoPadrao = null;
            }
        }

        public string Arquivo
        {
            get => Item.Arquivo;
            set
            {
                if (Item.Arquivo == value) return;
                Item.Arquivo = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Arquivo)));
            }
        }
        public bool Marcado
        {
            get => _marcado && FormatosAtivos != FormatoPlotagem.Nenhum;
            set
            {
                if (Marcado == value || !PodeIncluir) return;
                if (value && FormatosAtivos == FormatoPlotagem.Nenhum) Item.Formatos = null;
                _marcado = value;
                NotificarSelecao();
            }
        }
        private void NotificarSelecao() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        public event PropertyChangedEventHandler PropertyChanged;

        private readonly string _nomeOriginal;
        internal string NomeOriginal => _nomeOriginal;
        internal string ChavePerfil { get; set; }
        private FormatoPlotagem _ativos;
        private FormatoPlotagem FormatosAtivos => _ativos & Item.Disponiveis & (Item.Formatos ?? Item.Disponiveis);
        public bool PodeIncluir => (_ativos & Item.Disponiveis) != 0;
        public string ResumoFormatos => string.Join(" · ", Enum.GetValues(typeof(FormatoPlotagem)).Cast<FormatoPlotagem>()
            .Where(Usa).Select(RotuloFormato));
        internal void ExibirFormatos(FormatoPlotagem ativos)
        {
            if (_ativos == ativos) return;
            _ativos = ativos;
            NotificarSelecao();
        }
        internal string ModeloAplicado { get; set; }
        private bool Pode(FormatoPlotagem formato) => (Item.Disponiveis & formato) != 0;
        private bool Usa(FormatoPlotagem formato) => _marcado && (FormatosAtivos & formato) != 0;
        private void Usar(FormatoPlotagem formato, bool usar)
        {
            if (!Pode(formato) || Usa(formato) == usar) return;
            var formatos = Marcado ? Item.Formatos ?? Item.Disponiveis : FormatoPlotagem.Nenhum;
            Item.Formatos = usar ? formatos | formato : formatos & ~formato;
            _marcado = FormatosAtivos != FormatoPlotagem.Nenhum;
            NotificarSelecao();
        }
        public bool PodePdf => Pode(FormatoPlotagem.Pdf);
        public bool PodeDwg => Pode(FormatoPlotagem.Dwg);
        public bool PodeIfc => Pode(FormatoPlotagem.Ifc);
        public bool PodeImagem => Pode(FormatoPlotagem.Imagem);
        public bool PodeExcel => Pode(FormatoPlotagem.Excel);
        public bool UsaPdf { get => Usa(FormatoPlotagem.Pdf); set => Usar(FormatoPlotagem.Pdf, value); }
        public bool UsaDwg { get => Usa(FormatoPlotagem.Dwg); set => Usar(FormatoPlotagem.Dwg, value); }
        public bool UsaIfc { get => Usa(FormatoPlotagem.Ifc); set => Usar(FormatoPlotagem.Ifc, value); }
        public bool UsaImagem { get => Usa(FormatoPlotagem.Imagem); set => Usar(FormatoPlotagem.Imagem, value); }
        public bool UsaExcel { get => Usa(FormatoPlotagem.Excel); set => Usar(FormatoPlotagem.Excel, value); }

        internal static string RotuloFormato(FormatoPlotagem formato) =>
            formato == FormatoPlotagem.Imagem || formato == FormatoPlotagem.Excel ? formato.ToString() : formato.ToString().ToUpperInvariant();

        internal bool Visivel(FiltroPlotagem filtro, string busca, ISet<string> ocultos)
        {
            if (ocultos.Contains(Item.TipoVista ?? Item.Tipo ?? "")) return false;
            switch (filtro)
            {
                case FiltroPlotagem.Folhas when Item.Tipo != "Folha":
                case FiltroPlotagem.Vistas when Item.Tipo != "Vista":
                case FiltroPlotagem.Marcados when !Marcado:
                case FiltroPlotagem.Tabelas when Item.Tipo != "Tabela":
                case FiltroPlotagem.Vistas3D when !Item.Vista3D:
                    return false;
            }
            busca = busca?.Trim();
            return string.IsNullOrEmpty(busca) ||
                (Item.Numero ?? "").IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                (Item.Nome ?? "").IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StrCmpLogicalW(string a, string b);

        internal static List<LinhaPlotagem> Ordenar(List<LinhaPlotagem> original, int ordem)
        {
            if (ordem == 0) return original;
            var comparar = Comparer<string>.Create((a, b) => StrCmpLogicalW(a ?? "", b ?? ""));
            var ordenadas = original.OrderBy(l => l.Item.Numero, comparar).ThenBy(l => l.Item.Nome, comparar);
            return ordem == 1 ? ordenadas.ToList() : ordenadas.Reverse().ToList();
        }
    }
}
