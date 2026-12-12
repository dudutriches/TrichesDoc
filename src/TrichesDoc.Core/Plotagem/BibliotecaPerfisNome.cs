using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Core.Plotagem
{
    internal sealed class BibliotecaPerfisNome
    {
        public List<PerfilNome> Perfis { get; set; } = new List<PerfilNome>();
        public Guid? AtivoId { get; set; }
        [JsonIgnore] public PerfilNome Ativo => Perfis?.FirstOrDefault(p => p.Id == AtivoId);

        internal void Validar()
        {
            if (Perfis == null) throw new ArgumentException("A lista de perfis está ausente.");
            var ids = new HashSet<Guid>();
            var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var perfil in Perfis)
            {
                if (perfil == null) throw new ArgumentException("A lista contém um perfil inválido.");
                perfil.Validar();
                if (!ids.Add(perfil.Id) || !nomes.Add(perfil.Nome.Trim()))
                    throw new ArgumentException("Dois perfis têm o mesmo nome ou identificador.");
            }
            if (AtivoId.HasValue && !ids.Contains(AtivoId.Value))
                throw new ArgumentException("O perfil ativo não está na biblioteca.");
        }

        internal string NomeDisponivel(string baseNome)
        {
            string nome = baseNome;
            for (int numero = 2; Perfis.Any(p => string.Equals(p.Nome, nome, StringComparison.OrdinalIgnoreCase)); numero++)
                nome = NomeNumerado(baseNome, numero);
            return nome;
        }

        private static string NomeNumerado(string baseNome, int numero) => baseNome + " (" + numero + ")";

        private static bool CopiaNumerada(string nome, string baseNome)
        {
            if (!nome.StartsWith(baseNome + " (", StringComparison.OrdinalIgnoreCase) ||
                !nome.EndsWith(")", StringComparison.Ordinal)) return false;
            string sufixo = nome.Substring(baseNome.Length + 2, nome.Length - baseNome.Length - 3);
            return int.TryParse(sufixo, out int numero) && numero >= 2 &&
                string.Equals(nome, NomeNumerado(baseNome, numero), StringComparison.OrdinalIgnoreCase);
        }

        internal static void Exportar(string caminho, IEnumerable<PerfilNome> selecao)
        {
            var biblioteca = new BibliotecaPerfisNome { Perfis = selecao.ToList() };
            biblioteca.Validar();
            if (biblioteca.Perfis.Count == 0) throw new ArgumentException("Escolha ao menos um perfil para exportar.");
            string destino = Path.GetFullPath(caminho);
            string temporario = Path.Combine(Path.GetDirectoryName(destino), ".perfis-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                var json = JsonConvert.SerializeObject(new { Formato = "TrichesDoc.PerfisNome", Versao = 1, biblioteca.Perfis }, Formatting.Indented);
                File.WriteAllText(temporario, json, new UTF8Encoding(false));
                if (File.Exists(destino)) File.Replace(temporario, destino, null);
                else File.Move(temporario, destino);
            }
            finally { if (File.Exists(temporario)) File.Delete(temporario); }
        }

        internal static List<PerfilNome> LerArquivo(string caminho)
        {
            var json = JsonArquivo.Analisar(File.ReadAllText(caminho)) as Newtonsoft.Json.Linq.JObject;
            if ((string)json?["Formato"] != "TrichesDoc.PerfisNome" || (int?)json["Versao"] != 1 ||
                !(json["Perfis"] is Newtonsoft.Json.Linq.JArray))
                throw new ArgumentException("Escolha um arquivo de perfis exportado pela Plotter do TrichesDoc.");
            var perfis = json["Perfis"].ToObject<List<PerfilNome>>();
            new BibliotecaPerfisNome { Perfis = perfis }.Validar();
            if (perfis.Count == 0) throw new ArgumentException("O arquivo não contém perfis.");
            return perfis;
        }

        internal int Importar(IEnumerable<PerfilNome> selecao)
        {
            var novos = selecao.ToList();
            new BibliotecaPerfisNome { Perfis = novos }.Validar();
            int quantidade = 0;
            foreach (var novo in novos)
            {
                string nome = novo.Nome.Trim();
                var iguais = Perfis.Where(p => p.Id == novo.Id ||
                    string.Equals(p.Nome, nome, StringComparison.OrdinalIgnoreCase) ||
                    CopiaNumerada(p.Nome, nome));
                if (iguais.Any(p => JsonConvert.SerializeObject(p.Campos) == JsonConvert.SerializeObject(novo.Campos))) continue;
                Perfis.Add(new PerfilNome
                {
                    Id = Perfis.Any(p => p.Id == novo.Id) ? Guid.NewGuid() : novo.Id,
                    Nome = NomeDisponivel(nome),
                    Campos = novo.Campos.Select(c => new CampoNome { Tipo = c.Tipo, Valor = c.Valor, Chave = c.Chave }).ToList()
                });
                quantidade++;
            }
            return quantidade;
        }
    }
}
