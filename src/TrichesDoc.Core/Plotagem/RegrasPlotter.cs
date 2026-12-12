using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Core.Plotagem
{
    internal sealed class RegrasPlotter
    {
        private static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            Converters = { new StringEnumConverter() }
        };
        private static string Destino => Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData), "TrichesDoc", "plotter", "configuracoes.json");
        private string _conteudoLido;
        private string _arquivo = Destino;
        internal string AvisoLeitura { get; private set; }

        public RegrasPdf Pdf { get; set; } = new RegrasPdf();
        public RegrasDwg Dwg { get; set; } = new RegrasDwg();
        public RegrasIfc Ifc { get; set; } = new RegrasIfc();
        public RegrasImagem Imagem { get; set; } = new RegrasImagem();
        public RegrasExcel Excel { get; set; } = new RegrasExcel();
        public BibliotecaPerfisNome PerfisNome { get; set; } = new BibliotecaPerfisNome();

        internal static RegrasPlotter Carregar() => Carregar(Destino);

        internal static RegrasPlotter Carregar(string arquivo)
        {
            string conteudo = null;
            try
            {
                conteudo = File.ReadAllText(arquivo);
                var regras = JsonConvert.DeserializeObject<RegrasPlotter>(conteudo, Json);
                if (regras == null) throw new JsonSerializationException("Configuração vazia.");
                regras.Validar();
                regras._conteudoLido = conteudo;
                regras._arquivo = arquivo;
                return regras;
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return new RegrasPlotter { _arquivo = arquivo };
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException ||
                ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidDataException)
            {
                Log.Erro("Não foi possível ler as configurações da Plotter.", ex);
                string aviso = conteudo == null
                    ? "A Plotter não conseguiu ler as configurações e usará os padrões. Verifique o acesso ao arquivo e reabra a Plotter para salvar."
                    : "O arquivo de configurações é inválido. A Plotter usará os padrões. Ao salvar, você terá uma cópia de segurança do arquivo original.";
                return new RegrasPlotter { _conteudoLido = conteudo, _arquivo = arquivo, AvisoLeitura = aviso + "\n\n" + arquivo };
            }
        }

        internal RegrasPlotter Copiar()
        {
            var copia = JsonConvert.DeserializeObject<RegrasPlotter>(JsonConvert.SerializeObject(this, Json), Json);
            copia.Ifc = Ifc.Copiar(); // A edição do lote mantém os campos que não vão para o arquivo.
            copia._conteudoLido = _conteudoLido;
            copia._arquivo = _arquivo;
            copia.AvisoLeitura = AvisoLeitura;
            return copia;
        }

        internal void Validar()
        {
            Pdf.Validar();
            Ifc.Validar(false);
            Imagem.Validar();
            Excel.Validar();
            PerfisNome.Validar();
        }

        internal string Salvar() => Salvar(_arquivo);

        internal string Salvar(string arquivo)
        {
            if (AvisoLeitura != null && _conteudoLido == null) throw new InvalidOperationException(AvisoLeitura);
            Validar();
            string conteudo = JsonConvert.SerializeObject(this, Json);
            var pasta = Path.GetDirectoryName(Path.GetFullPath(arquivo));
            Directory.CreateDirectory(pasta);
            string temporario = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".tmp");
            using (var trava = new Mutex(false, @"Local\TrichesDoc.ConfiguracoesPlotter"))
            {
                try { trava.WaitOne(); }
                catch (AbandonedMutexException) { /* A troca atômica mantém íntegro o último arquivo. */ }
                try
                {
                    bool existia = File.Exists(arquivo);
                    string atual = existia ? File.ReadAllText(arquivo) : null;
                    if (!string.Equals(atual, _conteudoLido, StringComparison.Ordinal))
                        throw new InvalidOperationException("As configurações mudaram em outra sessão. Reabra a Plotter para carregar essas alterações.");

                    string backup = AvisoLeitura == null ? null : arquivo + "." + Guid.NewGuid().ToString("N") + ".bak";
                    File.WriteAllText(temporario, conteudo, new UTF8Encoding(false));
                    if (existia) File.Replace(temporario, arquivo, backup);
                    else File.Move(temporario, arquivo);
                    _conteudoLido = conteudo;
                    _arquivo = arquivo;
                    AvisoLeitura = null;
                    return backup;
                }
                finally
                {
                    try { File.Delete(temporario); }
                    finally { trava.ReleaseMutex(); }
                }
            }
        }
    }

    // A opção interna de cor não usa um nome reservado no projeto do Revit.
    internal readonly struct OpcaoDwg
    {
        internal const string Preferido = "Padrão UnMEP";
        internal const string RotuloRgb = "Cores da vista (RGB)";
        internal static readonly OpcaoDwg Automatica = new OpcaoDwg(null);
        internal static readonly OpcaoDwg Revit = new OpcaoDwg("");
        internal static readonly OpcaoDwg Rgb = new OpcaoDwg(null, true);

        internal OpcaoDwg(string preset, bool coresDaVista = false)
        {
            Preset = coresDaVista ? null : preset;
            CoresDaVista = coresDaVista;
        }

        internal string Preset { get; }
        internal bool CoresDaVista { get; }

        internal static OpcaoDwg[] Listar(IEnumerable<string> nomes) =>
            new[] { Revit, Rgb }.Concat(nomes.Where(n => !string.IsNullOrEmpty(n))
                .Distinct(StringComparer.OrdinalIgnoreCase).Select(n => new OpcaoDwg(n))).ToArray();

        public override string ToString()
        {
            if (CoresDaVista) return RotuloRgb;
            if (Preset == null) return "Automática · preferir " + Preferido;
            if (Preset == "") return "Padrão do Revit";
            return Preset == RotuloRgb || Preset == "Padrão do Revit" ? Preset + " (projeto)" : Preset;
        }
    }

    internal sealed class RegrasDwg
    {
        // null segue a escolha automática, "" representa a escolha explícita do Padrão do Revit.
        [JsonProperty(NullValueHandling = NullValueHandling.Include)]
        public string Preset { get; set; }
        public bool CoresDaVista { get; set; }
        public bool MesclarVistas { get; set; } = true;
        public bool IncorporarImagens { get; set; } = true;

        internal OpcaoDwg Selecao
        {
            get => new OpcaoDwg(Preset, CoresDaVista);
            set { Preset = value.Preset; CoresDaVista = value.CoresDaVista; }
        }

        internal OpcaoDwg Resolver(IEnumerable<string> disponiveis)
        {
            if (CoresDaVista) return OpcaoDwg.Rgb;
            if (Preset == "") return OpcaoDwg.Revit;
            var opcoes = disponiveis ?? Enumerable.Empty<string>();
            var nome = opcoes.FirstOrDefault(p => string.Equals(Preset, p, StringComparison.OrdinalIgnoreCase))
                ?? opcoes.FirstOrDefault(p => string.Equals(OpcaoDwg.Preferido, p, StringComparison.OrdinalIgnoreCase));
            return nome == null ? OpcaoDwg.Revit : new OpcaoDwg(nome);
        }
    }
}
