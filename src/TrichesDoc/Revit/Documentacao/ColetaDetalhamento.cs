using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal sealed class AlvoDetalhamento
    {
        internal long Id { get; set; }
        internal ElementId IdElemento { get; set; }
        internal string Categoria { get; set; }
        internal string Sistema { get; set; }
        internal string Papel { get; set; }
        internal string Perfil { get; set; }
        internal string Padrao { get; set; }
        internal string Direcao { get; set; }
        internal string Continuidade { get; set; }
        internal string ChaveGrupo { get; set; }
        internal string ChaveGrupoDescricao { get; set; }
        internal XYZ Inicio { get; set; }
        internal XYZ Fim { get; set; }
        internal double ComprimentoM { get; set; }
        internal double ProjetadoMm { get; set; }
        internal long? RamalId { get; set; }
        internal long? ZonaDiametroId { get; set; }
        internal IReadOnlyCollection<long> MembrosRamal { get; set; } = Array.Empty<long>();
        internal IReadOnlyCollection<long> MembrosDiametro { get; set; } = Array.Empty<long>();
        internal IReadOnlyCollection<long> Passagem { get; set; } = Array.Empty<long>();

        internal AlvoDetalhamento ComoDescricao()
        {
            var alvo = (AlvoDetalhamento)MemberwiseClone();
            alvo.ChaveGrupo = ChaveGrupoDescricao;
            alvo.Perfil = PerfisEtiqueta.DescricaoDiametro;
            return alvo;
        }
    }

    internal sealed class GrupoDetalhamento
    {
        internal string Chave { get; set; }
        internal string Categoria { get; set; }
        internal string Sistema { get; set; }
        internal string Papel { get; set; }
        internal string Perfil { get; set; }
        internal string Padrao { get; set; }
        internal string Direcao { get; set; }
        internal string RotuloComprimento { get; set; }
        internal string RotuloUnidade { get; set; }
        internal SortedSet<string> Padroes { get; } = new SortedSet<string>(StringComparer.Ordinal);
        internal int Quantidade { get; set; }
    }

    internal sealed class PendenciaDetalhamento
    {
        internal PendenciaDetalhamento(long? id, string motivo, AlvoDetalhamento alvo = null)
        {
            Id = id;
            Motivo = motivo;
            Alvo = alvo;
        }

        internal long? Id { get; }
        internal string Motivo { get; }
        internal AlvoDetalhamento Alvo { get; }
    }

    internal sealed class ColetaDetalhamento
    {
        internal List<AlvoDetalhamento> Alvos { get; set; } = new List<AlvoDetalhamento>();
        internal Dictionary<string, GrupoDetalhamento> Grupos { get; } = new Dictionary<string, GrupoDetalhamento>();
        internal List<PendenciaDetalhamento> Ignorados { get; } = new List<PendenciaDetalhamento>();
        internal HashSet<long> Existentes { get; } = new HashSet<long>();
        internal HashSet<long> CoberturaDiametro { get; } = new HashSet<long>();
        internal HashSet<long> CoberturaDescricao { get; } = new HashSet<long>();
    }

    internal sealed class TipoTagDetalhamento
    {
        internal ElementId Id { get; set; }
        internal string Familia { get; set; }
        internal string Nome { get; set; }
        internal bool? Subida { get; set; }
        internal bool? Descida { get; set; }
    }

    internal sealed class DetalhamentoIndisponivelException : InvalidOperationException
    {
        internal DetalhamentoIndisponivelException(string mensagem) : base(mensagem) { }
    }
}
