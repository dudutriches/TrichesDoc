using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Geometry;

namespace TrichesDoc.Cad
{
    internal static class VerificadorOle
    {
        // O Core Console pode devolver Type=0 para um OLE válido. A prova é o conteúdo persistido:
        // depois de reabrir o DWG, cada handle precisa manter os quatro cantos e os pixels originais.
        internal static void Conferir(string dxf, Dictionary<string, InsercaoOle> esperados)
        {
            string pastaTemporaria = Path.GetDirectoryName(dxf);
            var faltantes = new HashSet<string>(esperados.Keys, StringComparer.OrdinalIgnoreCase);
            using (var texto = File.OpenText(dxf))
            {
                bool quadro = false;
                string handle = null, dono = null, camada = null, tipo = null;
                MemoryStream bytes = null;
                try
                {
                    string linha;
                    while ((linha = texto.ReadLine()) != null)
                    {
                        string grupo = linha.Trim();
                        string valor = texto.ReadLine() ?? throw new InvalidDataException("Par DXF incompleto.");
                        if (grupo == "0")
                        {
                            if (bytes != null)
                            {
                                var esperado = esperados[handle];
                                if (!string.Equals(esperado.Dono, dono, StringComparison.OrdinalIgnoreCase) ||
                                    !string.Equals(esperado.Camada, camada, StringComparison.OrdinalIgnoreCase) ||
                                    (tipo != "2" && tipo != "3"))
                                    throw new InvalidDataException("Bloco, camada ou tipo de vínculo do OLE mudou no DWG: " + handle);
                                Validar(bytes, esperado, handle, pastaTemporaria);
                                bytes.Dispose();
                                bytes = null;
                                faltantes.Remove(handle);
                            }
                            quadro = valor == "OLE2FRAME";
                            handle = dono = camada = tipo = null;
                        }
                        else if (quadro && grupo == "5")
                        {
                            handle = valor.Trim();
                            if (faltantes.Contains(handle)) bytes = new MemoryStream();
                        }
                        else if (bytes != null && grupo == "330" && dono == null) dono = valor.Trim();
                        else if (bytes != null && grupo == "8") camada = valor;
                        else if (bytes != null && grupo == "71") tipo = valor.Trim();
                        else if (bytes != null && grupo == "310")
                        {
                            string dados = valor.Trim();
                            for (int i = 0; i < dados.Length; i += 2)
                                bytes.WriteByte((byte)((Nibble(dados[i]) << 4) | Nibble(dados[i + 1])));
                        }
                    }
                }
                finally { bytes?.Dispose(); }
            }
            if (faltantes.Count > 0) throw new InvalidDataException("Quadros OLE ausentes no DWG: " + string.Join(", ", faltantes));
        }

        private static int Nibble(char digito)
        {
            if (digito >= '0' && digito <= '9') return digito - '0';
            int letra = char.ToUpperInvariant(digito) - 'A';
            if (letra < 0 || letra > 5) throw new InvalidDataException("Dados OLE inválidos no DXF de conferência.");
            return 10 + letra;
        }

        private static void Validar(MemoryStream bytes, InsercaoOle quadro, string handle, string pastaTemporaria)
        {
            var cantos = quadro.Cantos;
            double tol = Math.Max(1e-8, cantos.LowerLeft.DistanceTo(cantos.UpperRight) * 1e-8);
            bytes.Position = 0;
            using (var leitor = new BinaryReader(bytes, System.Text.Encoding.ASCII, true))
            {
                if (bytes.Length < 136 || (leitor.ReadUInt16() & 0xff00) != 0x5500)
                    throw new InvalidDataException("Cabeçalho OLE inválido no DWG: " + handle + " (" +
                        bytes.Length + " bytes, assinatura " + BitConverter.ToString(bytes.GetBuffer(), 0, (int)Math.Min(16, bytes.Length)) + ").");
                foreach (var previsto in new[] { cantos.UpperLeft, cantos.UpperRight, cantos.LowerRight, cantos.LowerLeft })
                {
                    var gravado = new Point3d(leitor.ReadDouble(), leitor.ReadDouble(), leitor.ReadDouble());
                    if (!(gravado.DistanceTo(previsto) <= tol))
                        throw new InvalidDataException("Posição do OLE alterada no DWG: " + handle);
                }
            }
            // A anotação de tipo do MFC pode mudar na regravação. O comprimento precede o CFB.
            byte[] dados = bytes.GetBuffer();
            byte[] marca = { 0xd0, 0xcf, 0x11, 0xe0, 0xa1, 0xb1, 0x1a, 0xe1 };
            for (int i = 100; i <= Math.Min(8192, bytes.Length - marca.Length); i++)
            {
                if (dados[i] != marca[0] || !marca.Select((v, n) => v == dados[i + n]).All(igual => igual)) continue;
                int tamanho = BitConverter.ToInt32(dados, i - 4);
                if (tamanho <= 0 || tamanho > bytes.Length - i) continue;
                using (var storage = new MemoryStream(dados, i, tamanho, false))
                    if (!DxfBitmapOle.HashPixels(storage, pastaTemporaria).SequenceEqual(quadro.Hash))
                        throw new InvalidDataException("Os pixels incorporados mudaram no DWG: " + handle);
                return;
            }
            throw new InvalidDataException("Conteúdo OLE ausente no DWG: " + handle);
        }
    }
}
