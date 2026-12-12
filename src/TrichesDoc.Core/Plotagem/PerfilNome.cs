using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace TrichesDoc.Core.Plotagem
{
    [JsonConverter(typeof(StringEnumConverter))]
    internal enum TipoCampoNome { Texto, Separador, Geral, Projeto, Folha, Vista }

    internal interface IParametrosNome
    {
        string Ler(ItemPlotagem item, CampoNome campo);
        List<CampoNome> Listar(TipoCampoNome origem, IReadOnlyList<ItemPlotagem> itens);
    }

    internal sealed class CampoNome
    {
        public TipoCampoNome Tipo { get; set; }
        public string Valor { get; set; }
        // Identifica o parâmetro incorporado ou compartilhado mesmo em outra língua.
        public string Chave { get; set; }

        public override string ToString() => Tipo + " · " + Valor;
    }

    internal sealed class PerfilNome : INotifyPropertyChanged
    {
        private string _nome;
        public Guid Id { get; set; }
        public string Nome
        {
            get => _nome;
            set
            {
                if (_nome == value) return;
                _nome = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Nome)));
            }
        }
        public event PropertyChangedEventHandler PropertyChanged;
        public List<CampoNome> Campos { get; set; } = new List<CampoNome>();

        internal static List<CampoNome> ParametrosGerais() =>
            new[] { "Nome", "Número", "Tipo", "ID", "Arquivo do projeto" }
                .Select(n => new CampoNome { Tipo = TipoCampoNome.Geral, Valor = n }).ToList();

        public static PerfilNome Novo(string nome) => new PerfilNome
        {
            Id = Guid.NewGuid(), Nome = nome,
            Campos = new List<CampoNome>
            {
                new CampoNome { Tipo = TipoCampoNome.Geral, Valor = "Número" },
                new CampoNome { Tipo = TipoCampoNome.Separador, Valor = " - " },
                new CampoNome { Tipo = TipoCampoNome.Geral, Valor = "Nome" }
            }
        };

        public string Formatar(ItemPlotagem item, IParametrosNome parametros = null)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            var nome = new StringBuilder();
            string separador = null;
            foreach (var campo in Campos)
            {
                if (campo.Tipo == TipoCampoNome.Separador)
                {
                    separador = campo.Valor;
                    continue;
                }
                string valor = Valor(item, campo, parametros);
                if (string.IsNullOrEmpty(valor)) continue;
                if (nome.Length > 0) nome.Append(separador);
                nome.Append(valor);
                separador = null;
            }
            return ArquivosPlotagem.NomeSeguro(nome.ToString());
        }

        private static string Valor(ItemPlotagem item, CampoNome campo, IParametrosNome parametros)
        {
            if (campo.Tipo == TipoCampoNome.Texto) return campo.Valor;
            if (campo.Tipo == TipoCampoNome.Geral)
            {
                switch (campo.Valor)
                {
                    case "Número": return item.Numero;
                    case "Nome": return item.Nome;
                    case "Tipo": return item.Tipo;
                    case "ID": return item.Id > 0 ? item.Id.ToString(CultureInfo.InvariantCulture) : null;
                }
            }
            return parametros?.Ler(item, campo);
        }

        internal void Validar()
        {
            if (Id == Guid.Empty || string.IsNullOrWhiteSpace(Nome))
                throw new ArgumentException("Cada perfil precisa de um identificador e de um nome.");
            if (Campos == null || Campos.Count == 0 || Campos.All(c => c?.Tipo == TipoCampoNome.Separador))
                throw new ArgumentException($"Inclua texto ou um parâmetro no perfil “{Nome}”.");
            foreach (var c in Campos)
            {
                if (c == null || !Enum.IsDefined(typeof(TipoCampoNome), c.Tipo) || string.IsNullOrEmpty(c.Valor))
                    throw new ArgumentException($"Há um componente inválido no perfil “{Nome}”.");
            }
        }

        public override string ToString() => Nome;
    }
}
