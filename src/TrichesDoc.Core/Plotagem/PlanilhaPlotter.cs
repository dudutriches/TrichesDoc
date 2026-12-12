using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Text;
using System.Xml;

namespace TrichesDoc.Core.Plotagem
{
    internal static class PlanilhaPlotter
    {
        private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Relacao = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string Conteudo = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

        internal static void Gravar(string arquivo, string titulo, string[] cabecalhos, IEnumerable<string[]> dados, RegrasExcel regras)
        {
            // A mesclagem do título usa a largura da tabela mesmo com cabeçalhos ocultos.
            if (regras.Titulo || regras.Cabecalhos) ValidarDimensoes(1, cabecalhos.Length);
            using (var pacote = Package.Open(arquivo, FileMode.CreateNew, FileAccess.ReadWrite))
            {
                var livro = pacote.CreatePart(new Uri("/xl/workbook.xml", UriKind.Relative), Conteudo + "sheet.main+xml", CompressionOption.Normal);
                var folha = pacote.CreatePart(new Uri("/xl/worksheets/sheet1.xml", UriKind.Relative), Conteudo + "worksheet+xml", CompressionOption.Normal);
                pacote.CreateRelationship(livro.Uri, TargetMode.Internal, Relacao + "/officeDocument");
                var rel = livro.CreateRelationship(new Uri("worksheets/sheet1.xml", UriKind.Relative), TargetMode.Internal, Relacao + "/worksheet");
                using (var xml = XmlWriter.Create(livro.GetStream()))
                {
                    xml.WriteStartElement("workbook", Spreadsheet);
                    xml.WriteStartElement("sheets", Spreadsheet);
                    xml.WriteStartElement("sheet", Spreadsheet);
                    xml.WriteAttributeString("name", "Tabela");
                    xml.WriteAttributeString("sheetId", "1");
                    xml.WriteAttributeString("r", "id", Relacao, rel.Id);
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }
                using (var xml = XmlWriter.Create(folha.GetStream(), new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize }))
                {
                    xml.WriteStartElement("worksheet", Spreadsheet);
                    xml.WriteStartElement("sheetData", Spreadsheet);
                    var mesclas = new List<string>();
                    int linha = 0;
                    if (regras.Titulo)
                    {
                        EscreverLinha(xml, ++linha, new[] { titulo }, false);
                        if (cabecalhos.Length > 1) mesclas.Add("A1:" + Coluna(cabecalhos.Length) + "1");
                    }
                    if (regras.Cabecalhos)
                    {
                        if (regras.AgruparColunas) cabecalhos = Grupos(xml, cabecalhos, regras.Delimitador, ref linha, mesclas);
                        EscreverLinha(xml, ++linha, cabecalhos, false);
                    }
                    foreach (var valores in dados) EscreverLinha(xml, ++linha, valores, true);
                    xml.WriteEndElement();
                    if (mesclas.Count > 0)
                    {
                        xml.WriteStartElement("mergeCells", Spreadsheet);
                        foreach (string intervalo in mesclas)
                        {
                            xml.WriteStartElement("mergeCell", Spreadsheet);
                            xml.WriteAttributeString("ref", intervalo);
                            xml.WriteEndElement();
                        }
                        xml.WriteEndElement();
                    }
                    xml.WriteEndElement();
                }
            }
        }

        private static string[] Grupos(XmlWriter xml, string[] titulos, string delimitador, ref int linha, List<string> mesclas)
        {
            string[] grupos = new string[titulos.Length];
            string[] filhos = (string[])titulos.Clone();
            for (int i = 0; i < titulos.Length; i++)
            {
                int pos = (titulos[i] ?? "").IndexOf(delimitador, StringComparison.Ordinal);
                if (pos <= 0 || pos + delimitador.Length >= titulos[i].Length) continue;
                grupos[i] = titulos[i].Substring(0, pos);
                filhos[i] = titulos[i].Substring(pos + delimitador.Length);
            }
            if (!grupos.Any(g => g != null)) return titulos;
            linha++;
            for (int i = 0; i < grupos.Length; i++)
            {
                if (grupos[i] == null) continue;
                int inicio = i;
                while (i + 1 < grupos.Length && grupos[i + 1] == grupos[inicio]) grupos[++i] = null;
                if (i != inicio) mesclas.Add(Coluna(inicio + 1) + linha + ":" + Coluna(i + 1) + linha);
            }
            EscreverLinha(xml, linha, grupos, false);
            return filhos;
        }

        internal static void ValidarDimensoes(int linha, int colunas)
        {
            if (linha > 1048576 || colunas > 16384)
                throw new InvalidDataException("A tabela excede os limites de linhas ou colunas do Excel.");
        }

        private static void EscreverLinha(XmlWriter xml, int linha, string[] campos, bool detectarNumeros)
        {
            ValidarDimensoes(linha, campos.Length);
            xml.WriteStartElement("row", Spreadsheet);
            xml.WriteAttributeString("r", linha.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < campos.Length; i++)
            {
                string texto = TextoXml(campos[i]);
                if (string.IsNullOrEmpty(texto)) continue;
                if (texto.Length > 32767) throw new InvalidDataException($"A célula {Coluna(i + 1)}{linha} excede os 32767 caracteres aceitos pelo Excel.");
                xml.WriteStartElement("c", Spreadsheet);
                xml.WriteAttributeString("r", Coluna(i + 1) + linha.ToString(CultureInfo.InvariantCulture));
                // O teste de ida e volta preserva códigos como 001, a precisão e as unidades exibidas pelo Revit.
                if (detectarNumeros && double.TryParse(texto, NumberStyles.Float, CultureInfo.CurrentCulture, out double numero) &&
                    !double.IsNaN(numero) && !double.IsInfinity(numero) && numero.ToString("G15", CultureInfo.CurrentCulture) == texto)
                    xml.WriteElementString("v", Spreadsheet, numero.ToString("G15", CultureInfo.InvariantCulture));
                else
                {
                    xml.WriteAttributeString("t", "inlineStr");
                    xml.WriteStartElement("is", Spreadsheet);
                    xml.WriteStartElement("t", Spreadsheet);
                    xml.WriteAttributeString("xml", "space", null, "preserve");
                    xml.WriteString(texto);
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }

        private static string TextoXml(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return texto;
            // Só aloca uma cópia se houver caracteres inválidos para XML 1.0.
            StringBuilder limpo = null;
            int inicio = 0;
            for (int i = 0; i < texto.Length; i++)
            {
                if (XmlConvert.IsXmlChar(texto[i])) continue;
                if (char.IsSurrogatePair(texto, i))
                {
                    i++;
                    continue;
                }
                if (limpo == null) limpo = new StringBuilder(texto.Length);
                limpo.Append(texto, inicio, i - inicio);
                inicio = i + 1;
            }
            return limpo == null ? texto : limpo.Append(texto, inicio, texto.Length - inicio).ToString();
        }

        private static string Coluna(int numero)
        {
            string nome = "";
            while (numero > 0)
            {
                numero--;
                nome = (char)('A' + numero % 26) + nome;
                numero /= 26;
            }
            return nome;
        }
    }
}
