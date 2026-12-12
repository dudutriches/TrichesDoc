using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace TrichesDoc.Core.Plotagem
{
    internal enum FormatoImagem { BMP, JPEGPequeno, JPEGMedio, JPEGAltaQualidade, PNG, TARGA, TIFF }
    internal enum FormatoIfc { Ifc, IfcXML, IfcZIP, IfcXMLZIP }

    internal sealed class RegrasImagem
    {
        public bool AjustarAosPixels { get; set; } = true;
        public bool Vertical { get; set; }
        public int Pixels { get; set; } = 2048;
        public int Zoom { get; set; } = 100;
        public int Dpi { get; set; } = 150;
        public FormatoImagem Linhas { get; set; } = FormatoImagem.PNG;
        public FormatoImagem Sombreadas { get; set; } = FormatoImagem.PNG;

        public void Validar()
        {
            if (!Enum.IsDefined(typeof(FormatoImagem), Linhas) || !Enum.IsDefined(typeof(FormatoImagem), Sombreadas))
                throw new ArgumentException("Escolha os tipos de arquivo de imagem.");
            if (Dpi != 72 && Dpi != 150 && Dpi != 300 && Dpi != 600)
                throw new ArgumentException("Escolha uma resolução de 72, 150, 300 ou 600 DPI.");
            if (AjustarAosPixels && Pixels < 1) throw new ArgumentException("Informe uma dimensão em pixels maior que zero.");
            if (!AjustarAosPixels && Zoom < 1) throw new ArgumentException("Informe um zoom de imagem maior que zero.");
        }

        public IEnumerable<string> Extensoes() => new[] { Extensao(Linhas), Extensao(Sombreadas) }.Distinct();
        private static string Extensao(FormatoImagem tipo)
        {
            switch (tipo)
            {
                case FormatoImagem.BMP: return ".bmp";
                case FormatoImagem.PNG: return ".png";
                case FormatoImagem.TARGA: return ".tga";
                case FormatoImagem.TIFF: return ".tif";
                default: return ".jpg";
            }
        }
    }

    internal sealed class RegrasExcel
    {
        public bool Titulo { get; set; } = true;
        public bool Cabecalhos { get; set; } = true;
        public bool AgruparColunas { get; set; }
        public string Delimitador { get; set; } = " - ";
        public void Validar()
        {
            if (Cabecalhos && AgruparColunas && string.IsNullOrEmpty(Delimitador))
                throw new ArgumentException("Informe o delimitador para agrupar os cabeçalhos do Excel.");
        }
    }

    internal sealed class RegrasIfc
    {
        public string NomeConfiguracao { get; set; }
        public string Versao { get; set; } = "IFC2x3CV2";
        public string RequisitoIntercambio { get; set; } = "NotDefined";
        public FormatoIfc Formato { get; set; }
        public int LimitesEspaco { get; set; }
        public double Detalhe { get; set; } = 0.5;
        public bool DividirPorNivel { get; set; }
        public bool IncluirAco { get; set; }
        public bool IncluirElementos2D { get; set; }
        public bool IncluirVinculos { get; set; }
        public bool IncluirAmbientesNaVista { get; set; }
        public bool PropriedadesRevit { get; set; }
        public bool PropriedadesIfc { get; set; } = true;
        public bool Quantidades { get; set; }
        public bool TabelasComoPropriedades { get; set; }
        public bool ApenasTabelasIfc { get; set; }
        public string ArquivoPropriedades { get; set; }
        public string ArquivoMapeamento { get; set; }
        public bool PartesComoElementos { get; set; }
        public bool SolidosMistos { get; set; }
        public bool UsarGeometriaDaVista { get; set; }
        public bool ElevacaoDoTerreno { get; set; }
        public bool CaixaDelimitadora { get; set; }
        public bool ApenasTriangulacao { get; set; }
        public bool NomeFamiliaETipo { get; set; }
        public bool Limites2DParaVolume { get; set; }
        public bool ApenasNomeTipoIfc { get; set; }
        public bool NomeVisivelComoEntidade { get; set; }
        public bool ArmazenarGuidsNoProjeto { get; set; }
        public string Autor { get; set; }
        public string Email { get; set; }
        public string Organizacao { get; set; }
        public string Autorizacao { get; set; }
        public string Descricao { get; set; }
        // O arquivo de preferências é comum a todas as obras, inclusive nas versões anteriores.
        [JsonIgnore] public string Endereco { get; set; }
        [JsonIgnore] public string Cidade { get; set; }
        [JsonIgnore] public string Estado { get; set; }
        [JsonIgnore] public string Pais { get; set; }
        [JsonIgnore] public string CodigoPostal { get; set; }
        [JsonIgnore] public string FinalidadeEndereco { get; set; }
        [JsonIgnore] public string FinalidadePersonalizada { get; set; }
        [JsonIgnore] public string DescricaoEndereco { get; set; }
        [JsonIgnore] public string SegundaLinhaEndereco { get; set; }
        [JsonIgnore] public string CaixaPostal { get; set; }
        [JsonIgnore] public string LocalInterno { get; set; }
        [JsonIgnore] public bool AtualizarEnderecoDoProjeto { get; set; }
        public bool EnderecoNoEdificio { get; set; } = true;
        public bool EnderecoNoTerreno { get; set; }
        public string Classificacao { get; set; }
        public string FonteClassificacao { get; set; }
        public string EdicaoClassificacao { get; set; }
        public string CampoClassificacao { get; set; }
        public string LocalClassificacao { get; set; }
        public DateTime? DataEdicaoClassificacao { get; set; }
        [JsonIgnore]
        public string Extensao => Formato == FormatoIfc.Ifc ? ".ifc" : Formato == FormatoIfc.IfcXML ? ".ifcxml" : ".ifczip";

        internal RegrasIfc Copiar() => (RegrasIfc)MemberwiseClone();

        internal string EnderecoDoLote => string.Join(Environment.NewLine,
            new[] { LocalInterno, Endereco, SegundaLinhaEndereco, CaixaPostal, Cidade, Estado, CodigoPostal, Pais }
                .Where(linha => !string.IsNullOrWhiteSpace(linha)));

        internal bool TemAlteracaoEndereco =>
            EnderecoDoLote.Length > 0 ||
            !string.IsNullOrWhiteSpace(FinalidadeEndereco) ||
            !string.IsNullOrWhiteSpace(FinalidadePersonalizada) ||
            !string.IsNullOrWhiteSpace(DescricaoEndereco);

        public void Validar(bool conferirArquivos = true)
        {
            if (!Enum.IsDefined(typeof(FormatoIfc), Formato) || LimitesEspaco < 0 || LimitesEspaco > 2 ||
                double.IsNaN(Detalhe) || Detalhe < 0 || Detalhe > 1)
                throw new ArgumentException("Confira o formato, os limites de espaço e o detalhe geométrico do IFC.");
            if (string.Equals(FinalidadeEndereco, "USERDEFINED", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(FinalidadePersonalizada))
                throw new ArgumentException("Informe a finalidade personalizada do endereço IFC.");
            if (AtualizarEnderecoDoProjeto && EnderecoDoLote.Length == 0)
                throw new ArgumentException("Preencha o endereço que deseja gravar nas informações do projeto.");
            if (string.IsNullOrWhiteSpace(Classificacao) && (DataEdicaoClassificacao.HasValue ||
                new[] { FonteClassificacao, EdicaoClassificacao, CampoClassificacao, LocalClassificacao }.Any(x => !string.IsNullOrWhiteSpace(x))))
                throw new ArgumentException("Informe o nome do sistema para aplicar os dados de classificação IFC.");
            if (!conferirArquivos) return;
            foreach (string arquivo in new[] { ArquivoPropriedades, ArquivoMapeamento })
                if (!string.IsNullOrWhiteSpace(arquivo) && !File.Exists(arquivo))
                    throw new ArgumentException("Arquivo de configuração IFC não encontrado: " + arquivo);
        }
    }
}
