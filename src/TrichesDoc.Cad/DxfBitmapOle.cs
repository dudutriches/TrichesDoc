using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Forms = System.Windows.Forms;

namespace TrichesDoc.Cad
{
    internal static class DxfBitmapOle
    {
        internal static void GravarDesenho(string baseDxf, string dxf, IReadOnlyDictionary<string, InsercaoOle> insercoes)
        {
            string pasta = Path.GetDirectoryName(Path.GetFullPath(dxf));
            var arquivos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var hashes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                // A codificação de um byte preserva o texto sob qualquer code page do DXF ASCII.
                var codificacao = Encoding.GetEncoding(28591);
                using (var origem = new StreamReader(baseDxf, codificacao, false))
                using (var arquivo = new FileStream(dxf, FileMode.CreateNew, FileAccess.Write))
                using (var destino = new StreamWriter(arquivo, codificacao))
                {
                    string grupo = origem.ReadLine();
                    while (grupo != null)
                    {
                        string valor = LerValor(origem);
                        if (grupo.Trim() != "0" || valor != "POINT")
                        {
                            destino.WriteLine(grupo);
                            destino.WriteLine(valor);
                            grupo = origem.ReadLine();
                            continue;
                        }

                        var ponto = new List<KeyValuePair<string, string>>();
                        string id = null;
                        while ((grupo = origem.ReadLine()) != null && grupo.Trim() != "0")
                        {
                            valor = LerValor(origem);
                            if (grupo.Trim() == "5") id = valor.Trim();
                            ponto.Add(new KeyValuePair<string, string>(grupo, valor));
                        }
                        if (id == null || !insercoes.TryGetValue(id, out var insercao))
                        {
                            destino.WriteLine("0"); destino.WriteLine("POINT");
                            foreach (var par in ponto) { destino.WriteLine(par.Key); destino.WriteLine(par.Value); }
                            continue;
                        }
                        if (!usados.Add(id)) throw new InvalidDataException("Handle DXF duplicado: " + id);
                        string imagem = Path.GetFullPath(insercao.Imagem);
                        if (!arquivos.TryGetValue(imagem, out string storage))
                        {
                            storage = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".cfb");
                            arquivos.Add(imagem, storage);
                            hashes.Add(imagem, EmSta(() =>
                            {
                                CriarStorage(imagem, storage);
                                return HashArquivo(storage);
                            }));
                        }
                        int subclasse = ponto.FindIndex(p => p.Key.Trim() == "100" && p.Value == "AcDbPoint");
                        if (subclasse < 0) throw new InvalidDataException("Subclasse AcDbPoint ausente: " + id);
                        destino.WriteLine("0"); destino.WriteLine("OLE2FRAME");
                        for (int i = 0; i < subclasse; i++)
                        {
                            destino.WriteLine(ponto[i].Key);
                            destino.WriteLine(ponto[i].Value);
                        }
                        using (var conteudo = File.OpenRead(storage))
                            EscreverEntidade(destino, conteudo, insercao.Cantos, insercao.PaperSpace);
                        // XDATA, se presente, sucede os dados específicos do ponto.
                        int xdata = ponto.FindIndex(subclasse, p => p.Key.Trim() == "1001");
                        if (xdata >= 0)
                            for (int i = xdata; i < ponto.Count; i++)
                            {
                                destino.WriteLine(ponto[i].Key);
                                destino.WriteLine(ponto[i].Value);
                            }
                        insercao.Hash = hashes[imagem];
                    }
                    if (usados.Count != insercoes.Count)
                        throw new InvalidDataException("O DXF não contém todos os pontos de inserção das imagens.");
                }
            }
            finally
            {
                foreach (string caminho in arquivos.Values) LimpezaTemporaria.Arquivo(caminho);
            }
        }

        private static string LerValor(TextReader origem) =>
            origem.ReadLine() ?? throw new InvalidDataException("Par de dados truncado no DXF.");

        private static T EmSta<T>(Func<T> executar)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                return executar();
            T resultado = default;
            ExceptionDispatchInfo falha = null;
            var sta = new Thread(() =>
            {
                try { resultado = executar(); }
                catch (Exception ex) { falha = ExceptionDispatchInfo.Capture(ex); }
            });
            sta.SetApartmentState(ApartmentState.STA);
            sta.Start();
            sta.Join();
            falha?.Throw();
            return resultado;
        }

        private static void CriarStorage(string imagem, string caminho)
        {
            Marshal.ThrowExceptionForHR(OleInitialize(IntPtr.Zero));
            IntPtr storage = IntPtr.Zero;
            IntPtr persist = IntPtr.Zero;
            try
            {
                // STGM_READWRITE | STGM_SHARE_EXCLUSIVE, em arquivo novo.
                Marshal.ThrowExceptionForHR(StgCreateDocfile(caminho, 0x12, 0, out storage));
                using (var original = System.Drawing.Image.FromFile(imagem))
                using (var bitmap = new Bitmap(original.Width, original.Height, PixelFormat.Format24bppRgb))
                {
                    PixelsBitmapOle.CopiarSobrePapel(original, bitmap);
                    var dados = new Forms.DataObject();
                    dados.SetData(Forms.DataFormats.Bitmap, false, bitmap);
                    var formato = new FORMATETC
                    {
                        cfFormat = 2, // CF_BITMAP
                        dwAspect = DVASPECT.DVASPECT_CONTENT,
                        lindex = -1,
                        tymed = TYMED.TYMED_GDI
                    };
                    var iidPersistStorage = new Guid("0000010A-0000-0000-C000-000000000046");
                    const int renderizarFormato = 2; // OLERENDER_FORMAT
                    Marshal.ThrowExceptionForHR(OleCreateStaticFromData(dados, ref iidPersistStorage,
                        renderizarFormato, ref formato, IntPtr.Zero, storage, out persist));
                    Marshal.ThrowExceptionForHR(OleSave(persist, storage, true));
                }
            }
            finally
            {
                if (persist != IntPtr.Zero) Marshal.Release(persist);
                if (storage != IntPtr.Zero) Marshal.Release(storage);
                OleUninitialize();
            }
        }

        internal static byte[] HashPixels(Stream storage, string pastaTemporaria = null)
        {
            string arquivo = Path.Combine(pastaTemporaria ?? Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ole");
            try
            {
                using (var destino = new FileStream(arquivo, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    storage.CopyTo(destino);
                return EmSta(() => HashArquivo(arquivo));
            }
            finally { LimpezaTemporaria.Arquivo(arquivo); }
        }

        private static byte[] HashArquivo(string caminho)
        {
            Marshal.ThrowExceptionForHR(OleInitialize(IntPtr.Zero));
            IntPtr armazenamento = IntPtr.Zero;
            IDataObject dados = null;
            try
            {
                Marshal.ThrowExceptionForHR(StgOpenStorage(caminho, IntPtr.Zero, 0x10, IntPtr.Zero, 0, out armazenamento));
                Marshal.ThrowExceptionForHR(ReadClassStg(armazenamento, out Guid classe));
                if (classe != new Guid("00000316-0000-0000-C000-000000000046"))
                    throw new InvalidDataException("A apresentação OLE não é um DIB estático.");
                Guid iidDados = typeof(IDataObject).GUID;
                Marshal.ThrowExceptionForHR(OleLoad(armazenamento, ref iidDados, IntPtr.Zero, out dados));
                var formato = new FORMATETC
                {
                    cfFormat = 2, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_GDI
                };
                dados.GetData(ref formato, out STGMEDIUM medium);
                try
                {
                    using (var bitmap = System.Drawing.Image.FromHbitmap(medium.unionmember))
                    using (var sha = SHA256.Create())
                    {
                        byte[] dimensao = BitConverter.GetBytes(bitmap.Width);
                        sha.TransformBlock(dimensao, 0, 4, null, 0);
                        dimensao = BitConverter.GetBytes(bitmap.Height);
                        sha.TransformBlock(dimensao, 0, 4, null, 0);
                        var pixels = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                            ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                        try
                        {
                            var linha = new byte[checked(bitmap.Width * 3)];
                            for (int y = 0; y < bitmap.Height; y++)
                            {
                                Marshal.Copy(IntPtr.Add(pixels.Scan0, checked(y * pixels.Stride)), linha, 0, linha.Length);
                                sha.TransformBlock(linha, 0, linha.Length, null, 0);
                            }
                        }
                        finally { bitmap.UnlockBits(pixels); }
                        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                        return sha.Hash;
                    }
                }
                finally { ReleaseStgMedium(ref medium); }
            }
            finally
            {
                if (dados != null) Marshal.ReleaseComObject(dados);
                if (armazenamento != IntPtr.Zero) Marshal.Release(armazenamento);
                OleUninitialize();
            }
        }

        private static void EscreverEntidade(TextWriter texto, Stream storage,
            Rectangle3d cantos, bool paperSpace)
        {
            void Par(int grupo, string valor)
            {
                texto.WriteLine(grupo.ToString(CultureInfo.InvariantCulture));
                texto.WriteLine(valor);
            }

            Par(100, "AcDbOle2Frame"); Par(70, "2"); Par(3, "Bitmap");
            void Ponto(int codigoX, Point3d p)
            {
                Par(codigoX, p.X.ToString("R", CultureInfo.InvariantCulture));
                Par(codigoX + 10, p.Y.ToString("R", CultureInfo.InvariantCulture));
                Par(codigoX + 20, p.Z.ToString("R", CultureInfo.InvariantCulture));
            }
            Ponto(10, cantos.UpperLeft); Ponto(11, cantos.LowerRight);
            Par(71, "3"); Par(72, paperSpace ? "1" : "0");

            byte[] cabecalho = CabecalhoOle(checked((int)storage.Length), cantos, paperSpace);
            Par(90, checked(cabecalho.Length + (int)storage.Length).ToString(CultureInfo.InvariantCulture));
            var bloco = new byte[127]; // Limite DXF por grupo 310.
            var linhaHex = new char[bloco.Length * 2];
            void EscreverBlocos(Stream entrada)
            {
                const string hex = "0123456789ABCDEF";
                int lidos;
                while ((lidos = entrada.Read(bloco, 0, bloco.Length)) > 0)
                {
                    for (int i = 0; i < lidos; i++)
                    {
                        linhaHex[2 * i] = hex[bloco[i] >> 4];
                        linhaHex[2 * i + 1] = hex[bloco[i] & 15];
                    }
                    texto.WriteLine("310");
                    texto.Write(linhaHex, 0, 2 * lidos);
                    texto.WriteLine();
                }
            }
            using (var inicio = new MemoryStream(cabecalho)) EscreverBlocos(inicio);
            EscreverBlocos(storage);
            Par(1, "OLE");
        }

        private static byte[] CabecalhoOle(int tamanhoStorage, Rectangle3d cantos, bool paperSpace)
        {
            using (var memoria = new MemoryStream())
            using (var b = new BinaryWriter(memoria))
            {
                // Cabeçalho AcDbOle2Frame e os quatro cantos em WCS, no sentido horário.
                b.Write((ushort)(paperSpace ? 0x5581 : 0x5580));
                void Canto(Point3d p) { b.Write(p.X); b.Write(p.Y); b.Write(p.Z); }
                Canto(cantos.UpperLeft); Canto(cantos.UpperRight);
                Canto(cantos.LowerRight); Canto(cantos.LowerLeft);
                b.Write(0); // extents reservado
                b.Write(paperSpace ? 1 : 0);
                // Registro plano MFC que contém um structured storage autônomo.
                b.Write(256);        // OT_OLE2
                b.Write(1);          // identificador local do item
                b.Write(1);          // aspecto do cache: DVASPECT_CONTENT
                b.Write((ushort)0);  // sem moniker
                b.Write(1);          // aspecto de exibição
                b.Write(tamanhoStorage);
                return memoria.ToArray();
            }
        }

        [DllImport("ole32.dll")]
        private static extern int OleInitialize(IntPtr reservado);
        [DllImport("ole32.dll")]
        private static extern void OleUninitialize();
        [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
        private static extern int StgCreateDocfile(string nome, uint modo, uint reservado, out IntPtr storage);
        [DllImport("ole32.dll")]
        private static extern int OleCreateStaticFromData(IDataObject origem, ref Guid iid, uint render,
            ref FORMATETC formato, IntPtr site, IntPtr storage, out IntPtr objeto);
        [DllImport("ole32.dll")]
        private static extern int OleSave(IntPtr persist, IntPtr storage, [MarshalAs(UnmanagedType.Bool)] bool mesmoStorage);
        [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
        private static extern int StgOpenStorage(string caminho, IntPtr prioridade, uint modo, IntPtr exclusoes,
            uint reservado, out IntPtr storage);
        [DllImport("ole32.dll")]
        private static extern int ReadClassStg(IntPtr storage, out Guid classe);
        [DllImport("ole32.dll")]
        private static extern int OleLoad(IntPtr storage, ref Guid iid, IntPtr site,
            [MarshalAs(UnmanagedType.Interface)] out IDataObject dados);
        [DllImport("ole32.dll")]
        private static extern void ReleaseStgMedium(ref STGMEDIUM medium);
    }
}
