using System;
using System.Linq;

namespace TrichesDoc.Core.Plotagem
{
    internal enum SaidaPdf { Individuais, Combinado, Ambos }
    internal enum CorPdf { Colorido, Cinza, PretoEBranco }
    internal enum OrientacaoPdf { Automatica, Retrato, Paisagem }
    internal enum QualidadeRasterPdf { Baixa = 72, Media = 150, Alta = 300, Apresentacao = 600 }

    internal sealed class RegrasPdf
    {
        internal static readonly int[] ResolucoesDisponiveis = { 72, 144, 300, 600, 1200, 2400, 3600, 4000 };
        public SaidaPdf Modo { get; set; }
        public string Papel { get; set; } = "Default";
        public OrientacaoPdf Orientacao { get; set; }
        public bool Centralizar { get; set; } = true;
        public double DeslocamentoXmm { get; set; }
        public double DeslocamentoYmm { get; set; }
        public bool AjustarAPagina { get; set; } = true;
        public int Zoom { get; set; } = 100;

        public bool UsarGraficosDoRevit { get; set; } = true;
        public bool Rasterizar { get; set; }
        public QualidadeRasterPdf QualidadeRaster { get; set; } = QualidadeRasterPdf.Alta;
        public int Resolucao { get; set; } = 600;
        public CorPdf Cor { get; set; } = CorPdf.Colorido;
        public bool LinksEmAzul { get; set; }
        public bool OcultarPlanosReferencia { get; set; } = true;
        public bool OcultarIdentificadores { get; set; } = true;
        public bool OcultarCaixasEscopo { get; set; } = true;
        public bool OcultarRecortes { get; set; } = true;
        public bool MeioTomLinhasFinas { get; set; }
        public bool MascararLinhas { get; set; }

        internal void Validar()
        {
            if (!Enum.IsDefined(typeof(SaidaPdf), Modo) || !Enum.IsDefined(typeof(OrientacaoPdf), Orientacao) ||
                !Enum.IsDefined(typeof(CorPdf), Cor) || !Enum.IsDefined(typeof(QualidadeRasterPdf), QualidadeRaster))
                throw new ArgumentException("Confira as opções de PDF.");
            if (!FormatosPapel.Contains(Papel))
                throw new ArgumentException("Escolha um tamanho de papel disponível para o PDF.");
            if (Papel != "Default" && !AjustarAPagina && (Zoom < 1 || Zoom > 1000))
                throw new ArgumentException("O zoom do PDF deve estar entre 1% e 1000%.");
            if (!ResolucoesDisponiveis.Contains(Resolucao)) throw new ArgumentException("Escolha uma resolução de saída válida para o PDF.");
            if (double.IsNaN(DeslocamentoXmm) || double.IsInfinity(DeslocamentoXmm) ||
                double.IsNaN(DeslocamentoYmm) || double.IsInfinity(DeslocamentoYmm))
                throw new ArgumentException("Informe deslocamentos válidos para o PDF.");
        }

        internal static readonly string[] FormatosPapel = {
            "Default", "ISO_A0", "ISO_A1", "ISO_A2", "ISO_A3", "ISO_A4",
            "ISO_B1", "ISO_B2", "ISO_B3", "ISO_B4", "ANSI_A", "ANSI_B", "ANSI_C", "ANSI_D", "ANSI_E",
            "ARCH_A", "ARCH_B", "ARCH_C", "ARCH_D", "ARCH_E", "ARCH_E1", "ARCH_E2", "ARCH_E3"
        };
    }
}
