using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Documentacao;
using TrichesDoc.Revit;
using TrichesDoc.Revit.Documentacao;

namespace TrichesDoc.Janelas
{
    internal sealed class ConfiguracaoDetalhamentoPadrao
    {
        internal sealed class Grupo
        {
            internal string Chave { get; set; }
            internal string Rotulo { get; set; }
            internal ElementId Escolhido { get; set; }
            internal IReadOnlyList<TipoTagDetalhamento> Tipos { get; set; }
        }

        private readonly Document doc;
        private readonly ViewPlan vista;
        private readonly IReadOnlyCollection<ElementId> selecao;
        private readonly Stopwatch relogioColeta = new Stopwatch();
        private Dictionary<string, ElementId> escolhas = new Dictionary<string, ElementId>();

        internal ConfiguracaoDetalhamentoPadrao(Document doc, ViewPlan vista, IReadOnlyCollection<ElementId> selecao,
            DisciplinaDetalhamento disciplina)
        {
            this.doc = doc;
            this.vista = vista;
            this.selecao = selecao;
            Disciplina = disciplina;
            Filtrar(selecao.Count > 0, PapeisAlvo.Ambos, escolhas);
        }

        internal string NomeVista => vista.Name;
        internal int Escala => vista.Scale;
        internal DisciplinaDetalhamento Disciplina { get; }
        internal int QuantidadeSelecao => selecao.Count;
        internal bool ApenasSelecao { get; private set; }
        internal string Modo { get; private set; }
        internal ColetaDetalhamento Coleta { get; private set; }
        internal IReadOnlyList<Grupo> Grupos { get; private set; }
        internal OpcoesDetalhamentoPadrao Opcoes { get; private set; }
        internal int QuantidadeColetas { get; private set; }
        internal long TempoColetaMs => relogioColeta.ElapsedMilliseconds;
        internal string Aviso => Coleta.Ignorados.FirstOrDefault(item => !item.Id.HasValue)?.Motivo ??
            (Grupos.Count == 0 ? "Nenhum trecho ou prumada disponível nesta disciplina e neste escopo. Confira a rede, a visibilidade e as etiquetas existentes." : "");

        internal void Filtrar(bool apenasSelecao, string modo, IReadOnlyDictionary<string, ElementId> escolhasAtuais)
        {
            var proximasEscolhas = new Dictionary<string, ElementId>(escolhas);
            foreach (var par in escolhasAtuais) proximasEscolhas[par.Key] = par.Value;

            ColetaDetalhamento coleta;
            relogioColeta.Start();
            try
            {
                coleta = ColetorDetalhamentoPadrao.Coletar(doc, vista, Disciplina, apenasSelecao ? selecao : null, modo);
                QuantidadeColetas++;
            }
            finally { relogioColeta.Stop(); }

            var grupos = new List<Grupo>();
            var uso = coleta.Grupos.Count == 0 ? null : TiposDetalhamentoPadrao.Uso(doc, vista, Disciplina);
            var cache = new Dictionary<(string, string), IReadOnlyList<TipoTagDetalhamento>>();
            foreach (var grupo in coleta.Grupos.Values.OrderBy(item => item.Sistema).ThenBy(item => item.Papel)
                .ThenBy(item => item.Perfil))
            {
                var chave = (grupo.Categoria, grupo.Papel);
                if (!cache.TryGetValue(chave, out var tipos))
                    cache[chave] = tipos = TiposDetalhamentoPadrao.Tipos(doc, grupo.Categoria, grupo.Papel).ToArray();
                ElementId escolhido = proximasEscolhas.TryGetValue(grupo.Chave, out var salvo)
                    ? salvo : TiposDetalhamentoPadrao.Padrao(grupo, tipos, uso, Disciplina);
                string formato;
                switch (grupo.Perfil)
                {
                    case PerfisEtiqueta.Prumada: formato = "Prumada"; break;
                    case PerfisEtiqueta.DescricaoDiametro: formato = "Descrição + DN"; break;
                    case PerfisEtiqueta.InclinacaoDiametro: formato = "Trecho inclinado"; break;
                    default: formato = "DN"; break;
                }
                string unidade = string.IsNullOrWhiteSpace(grupo.RotuloUnidade) ? "" : " · " + grupo.RotuloUnidade;
                grupos.Add(new Grupo
                {
                    Chave = grupo.Chave,
                    Rotulo = grupo.Sistema + " · " + formato + unidade,
                    Escolhido = tipos.Any(tipo => tipo.Id == escolhido) ? escolhido : null,
                    Tipos = tipos
                });
            }

            // O filtro anterior continua utilizável se a coleta ou a preparação dos tipos falhar.
            escolhas = proximasEscolhas;
            Coleta = coleta;
            Grupos = grupos;
            ApenasSelecao = apenasSelecao;
            Modo = modo;
        }

        internal bool TentarLerEscolhas(JToken token, out Dictionary<string, ElementId> atuais)
        {
            atuais = new Dictionary<string, ElementId>();
            if (!(token is JObject valores)) return false;
            var grupos = Grupos.ToDictionary(grupo => grupo.Chave);
            foreach (JProperty escolha in valores.Properties())
            {
                if (!grupos.TryGetValue(escolha.Name, out var grupo)) return false;
                if (escolha.Value.Type == JTokenType.Null)
                {
                    atuais.Add(escolha.Name, null);
                    continue;
                }
                if (escolha.Value.Type != JTokenType.String) return false;
                string id = (string)escolha.Value;
                var tipo = grupo.Tipos.FirstOrDefault(item => TextoId(item.Id) == id);
                if (tipo == null) return false;
                atuais.Add(escolha.Name, tipo.Id);
            }
            return true;
        }

        internal ResultadoOperacao Confirmar(string afastamento, string folga, string limite,
            IReadOnlyDictionary<string, ElementId> escolhasAtuais)
        {
            if (!LerNumero(afastamento, out double distancia) || distancia < 0.5 || distancia > 30)
                return AjusteInvalido(nameof(afastamento), "Informe um afastamento de 0,5 a 30 mm.");
            if (!LerNumero(folga, out double margem) || margem < 0.5 || margem > 5)
                return AjusteInvalido(nameof(folga), "Informe uma folga de 0,5 a 5 mm.");
            if (!int.TryParse(limite, out int maximo) || maximo < 1 || maximo > 250)
                return AjusteInvalido(nameof(limite), "Em Máximo de tags, informe um número inteiro de 1 a 250.");

            var tipos = Grupos.Select(grupo => (grupo.Chave,
                Id: escolhasAtuais.TryGetValue(grupo.Chave, out var id) ? id : grupo.Escolhido))
                .Where(par => par.Id != null).ToDictionary(par => par.Chave, par => par.Id);
            if (tipos.Count == 0) return ResultadoOperacao.Falha("Escolha um tipo de identificador para calcular a prévia.");
            Opcoes = new OpcoesDetalhamentoPadrao { Folga = margem, Afastamento = distancia, Limite = maximo, Tipos = tipos };
            return ResultadoOperacao.Sucesso();
        }

        private static ResultadoOperacao AjusteInvalido(string campo, string mensagem) =>
            ResultadoOperacao.Falha(mensagem, new[] { new ErroCampo { Arquivo = "detalhamento", Campo = campo, Mensagem = mensagem } });

        internal JObject DadosDaJanela() => new JObject
        {
            ["vista"] = NomeVista,
            ["escala"] = Escala,
            ["disciplina"] = Disciplina == DisciplinaDetalhamento.Ppci ? "ppci" : "hidrossanitario",
            ["quantidadeSelecao"] = QuantidadeSelecao,
            ["apenasSelecao"] = ApenasSelecao,
            ["modo"] = Modo,
            ["candidatos"] = Coleta.Alvos.Count,
            ["ignorados"] = Coleta.Ignorados.Count,
            ["aviso"] = Aviso,
            ["grupos"] = new JArray(Grupos.Select(grupo => new JObject
            {
                ["chave"] = grupo.Chave,
                ["rotulo"] = grupo.Rotulo,
                ["escolhido"] = TextoId(grupo.Escolhido),
                ["tipos"] = new JArray(grupo.Tipos.Select(tipo => new JObject
                {
                    ["id"] = TextoId(tipo.Id),
                    ["rotulo"] = tipo.Familia + " / " + tipo.Nome
                }))
            }))
        };

        private static string TextoId(ElementId id) => id == null ? null : ElementIdCompat.Valor(id).ToString(CultureInfo.InvariantCulture);

        private static bool LerNumero(string texto, out double valor) =>
            double.TryParse(texto?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
    }
}
