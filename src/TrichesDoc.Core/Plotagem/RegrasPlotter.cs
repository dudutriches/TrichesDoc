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
                if (!File.Exists(arquivo)) return new RegrasPlotter { _arquivo = arquivo };
                conteudo = File.ReadAllText(arquivo);
                var regras = JsonConvert.DeserializeObject<RegrasPlotter>(conteudo, Json);
                if (regras == null) throw new JsonSerializationException("Configuração vazia.");
                regras.Validar();
                regras._conteudoLido = conteudo;
                regras._arquivo = arquivo;
                return regras;
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException ||
                ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidDataException)
            {
                Log.Erro("Não foi possível ler as configurações da Plotter.", ex);
                return new RegrasPlotter { _conteudoLido = conteudo, _arquivo = arquivo };
            }
        }

        internal RegrasPlotter Copiar()
        {
            var copia = JsonConvert.DeserializeObject<RegrasPlotter>(JsonConvert.SerializeObject(this, Json), Json);
            copia._conteudoLido = _conteudoLido;
            copia._arquivo = _arquivo;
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

        internal void Salvar() => Salvar(_arquivo);

        internal void Salvar(string arquivo)
        {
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

                    File.WriteAllText(temporario, conteudo, new UTF8Encoding(false));
                    if (existia) File.Replace(temporario, arquivo, null);
                    else File.Move(temporario, arquivo);
                    _conteudoLido = conteudo;
                }
                finally
                {
                    try { File.Delete(temporario); }
                    finally { trava.ReleaseMutex(); }
                }
            }
        }
    }

    internal sealed class RegrasDwg
    {
        // null segue a escolha automática, "" representa a escolha explícita do Padrão do Revit.
        [JsonProperty(NullValueHandling = NullValueHandling.Include)]
        public string Preset { get; set; }
        public bool MesclarVistas { get; set; } = true;
        public bool IncorporarImagens { get; set; } = true;

        internal string EscolherPreset(IEnumerable<string> disponiveis)
        {
            if (Preset == "") return null;
            var opcoes = disponiveis ?? Enumerable.Empty<string>();
            return opcoes.FirstOrDefault(p => string.Equals(Preset, p, StringComparison.OrdinalIgnoreCase))
                ?? opcoes.FirstOrDefault(p => string.Equals("Padrão UnMEP", p, StringComparison.OrdinalIgnoreCase));
        }
    }
}
