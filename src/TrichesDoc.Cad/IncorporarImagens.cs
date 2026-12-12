using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(TrichesDoc.Cad.IncorporarImagens))]

namespace TrichesDoc.Cad
{
    public sealed class IncorporarImagens
    {
        [CommandMethod("TRICHESDOCINCORPORAR")]
        public void Executar()
        {
            string lote = Environment.GetEnvironmentVariable("TRICHESDOC_DWG_LOTE");
            if (!string.IsNullOrWhiteSpace(lote))
            {
                try
                {
                    using (var cad = new AutoCadOle(Path.Combine(lote, "sessao.cad")))
                        CanalLoteDwg.Atender(lote, Environment.GetEnvironmentVariable("TRICHESDOC_DWG_PAI"),
                            (entrada, saida, raiz) => Converter(entrada, saida, raiz, cad), () => cad.Reiniciar);
                }
                catch (System.Exception ex)
                {
                    // A perda do canal encerra o comando e deixa o script fechar o Core Console.
                    Console.Error.WriteLine("Falha na comunicação com a fila do Plotter. " + ex);
                }
                return;
            }

            // Continuar atendendo chamadas avulsas do script de incorporação.
            string recibo = Environment.GetEnvironmentVariable("TRICHESDOC_DWG_RECIBO");
            if (string.IsNullOrWhiteSpace(recibo)) return;
            var linhas = CanalLoteDwg.Executar(() =>
            {
                string entrada = Environment.GetEnvironmentVariable("TRICHESDOC_DWG_ENTRADA")
                    ?? Application.DocumentManager.MdiActiveDocument.Database.Filename;
                string saida = Environment.GetEnvironmentVariable("TRICHESDOC_DWG_SAIDA");
                using (var cad = new AutoCadOle(recibo + ".cad"))
                    return Converter(Path.GetFullPath(entrada), saida, Environment.GetEnvironmentVariable("TRICHESDOC_DWG_PASTA"), cad);
            });
            CanalLoteDwg.Publicar(recibo, linhas);
        }

        private static IReadOnlyCollection<string> Converter(string entrada, string saida, string raiz, AutoCadOle cad)
        {
            if (!Path.IsPathRooted(saida) || File.Exists(saida))
                throw new IOException("O DWG de saída deve ser um arquivo novo com caminho absoluto.");
            raiz = raiz ?? Path.GetDirectoryName(entrada);
            var imagens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var insercoes = new Dictionary<string, InsercaoOle>(StringComparer.OrdinalIgnoreCase);
            var faixas = new Dictionary<string, FaixaBitmap[]>(StringComparer.OrdinalIgnoreCase);
            string temporaria = Path.Combine(Path.GetDirectoryName(saida), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaria);
            try
            {
                string candidato = Path.Combine(temporaria, "convertido.dwg");
                string baseDxf = Path.Combine(temporaria, "base.dxf");
                string finalDxf = Path.Combine(temporaria, "incorporado.dxf");
                bool oleExistente = false;
                DwgVersion versao;
                using (var banco = Abrir(entrada))
                {
                    versao = banco.OriginalFileVersion;
                    using (var tr = banco.TransactionManager.StartTransaction())
                    {
                        var definicoes = new HashSet<ObjectId>();
                        var tabela = (BlockTable)tr.GetObject(banco.BlockTableId, OpenMode.ForRead);
                        var rasters = new List<ObjectId>();
                        foreach (ObjectId id in tabela)
                        {
                            var bloco = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                            if (bloco.IsFromExternalReference || bloco.IsFromOverlayReference || bloco.IsDependent) continue;
                            var entidades = bloco.Cast<ObjectId>().ToArray();
                            oleExistente |= entidades.Any(i => i.ObjectClass.DxfName == "OLE2FRAME");
                            if (!entidades.Any(EhImagem)) continue;
                            var ordem = (DrawOrderTable)tr.GetObject(bloco.DrawOrderTableId, OpenMode.ForRead);
                            rasters.AddRange(ordem.GetFullDrawOrder(0).Cast<ObjectId>().Where(EhImagem));
                        }
                        var visitados = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { entrada };
                        foreach (var externa in InsercoesXref.Coletar(tr, tabela, entrada, raiz, temporaria, visitados))
                        {
                            GravarImagem(tr, externa.Posicao, null, externa.Bitmap, temporaria, faixas, insercoes);
                            imagens.Add(externa.Arquivo);
                        }
                        foreach (ObjectId entidade in rasters)
                        {
                            var raster = (RasterImage)tr.GetObject(entidade, OpenMode.ForRead);
                            var def = (RasterImageDef)tr.GetObject(raster.ImageDefId, OpenMode.ForRead);
                            if (def.IsEmbedded) continue;
                            // A divisão de um selo pode ter transferido este raster para o bloco de fundo.
                            var bloco = (BlockTableRecord)tr.GetObject(raster.OwnerId, OpenMode.ForRead);
                            string arquivo = Resolver(entrada, def);
                            var cantos = PrepararImagem(raster, arquivo, temporaria, out string bitmap);
                            foreach (var destino in PosicaoInsercao.DaImagem(tr, bloco, raster, cantos))
                                GravarImagem(tr, destino, raster, bitmap, temporaria, faixas, insercoes);
                            ((RasterImage)tr.GetObject(entidade, OpenMode.ForWrite, false, true)).Erase();
                            definicoes.Add(def.ObjectId);
                            imagens.Add(arquivo);
                        }
                        foreach (ObjectId id in definicoes)
                        {
                            var def = (RasterImageDef)tr.GetObject(id, OpenMode.ForWrite);
                            if (def.GetEntityCount(out _) != 0)
                                throw new InvalidDataException("A definição de imagem ainda possui referências: " + def.SourceFileName);
                            def.Erase();
                        }
                        tr.Commit();
                    }
                    if (insercoes.Count > 0)
                    {
                        if (oleExistente) throw new InvalidDataException("O DWG já contém um OLE. A conversão pelo Core Console perderia o seu conteúdo.");
                        banco.DxfOut(baseDxf, 16, versao);
                    }
                }
                // Um XRef sem rasters acompanha o lote byte por byte.
                if (insercoes.Count == 0) File.Copy(entrada, candidato);
                else
                {
                    DxfBitmapOle.GravarDesenho(baseDxf, finalDxf, insercoes);
                    string conferencia = Path.Combine(temporaria, "conferencia.dxf");
                    cad.GravarEConferir(finalDxf, candidato, conferencia, versao, insercoes.Keys);
                    VerificadorOle.Conferir(conferencia, insercoes);
                }
                File.Move(candidato, saida);
                return imagens;
            }
            finally { LimpezaTemporaria.Pasta(temporaria); }
        }

        internal static Database Abrir(string arquivo)
        {
            var banco = new Database(false, true);
            try
            {
                banco.ReadDwgFile(arquivo, FileOpenMode.OpenForReadAndAllShare, false, null);
                banco.CloseInput(true);
                return banco;
            }
            catch
            {
                banco.Dispose();
                throw;
            }
        }

        // WIPEOUT também deriva de RasterImage, mas sua máscara é uma entidade do próprio DWG.
        internal static bool EhImagem(ObjectId id) => !id.IsErased && id.ObjectClass.DxfName == "IMAGE";

        internal static string Resolver(string desenho, RasterImageDef definicao)
        {
            string origem = definicao.SourceFileName;
            if (!string.IsNullOrWhiteSpace(origem))
            {
                if (Path.IsPathRooted(origem))
                {
                    var local = Path.Combine(Path.GetDirectoryName(desenho), Path.GetFileName(origem));
                    if (File.Exists(local)) return Path.GetFullPath(local);
                }
                var caminho = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(desenho), origem));
                if (File.Exists(caminho)) return caminho;
            }
            string ativo = definicao.LocateActivePath();
            if (!string.IsNullOrWhiteSpace(ativo) && Path.IsPathRooted(ativo) && File.Exists(ativo))
                return Path.GetFullPath(ativo);
            throw new FileNotFoundException("Imagem vinculada indisponível: " + origem);
        }

        internal static Rectangle3d PrepararImagem(RasterImage raster, string arquivo, string pasta, out string bitmap)
        {
            var s = raster.Orientation;
            double x0 = 0, x1 = 1, y0 = 0, y1 = 1;
            if (raster.IsClipped)
            {
                using (var vertices = raster.GetVertices())
                {
                    // Coordenadas relativas às bordas da imagem original, mesmo quando a inserção é girada.
                    var limites = vertices.Cast<Point3d>().Select(v => new Point2d(
                        (v - s.Origin).DotProduct(s.Xaxis) / s.Xaxis.LengthSqrd,
                        (v - s.Origin).DotProduct(s.Yaxis) / s.Yaxis.LengthSqrd)).ToArray();
                    if (limites.Length < 4) throw new InvalidDataException("Recorte de imagem inválido: " + arquivo);
                    x0 = limites.Min(p => p.X); x1 = limites.Max(p => p.X);
                    y0 = limites.Min(p => p.Y); y1 = limites.Max(p => p.Y);
                    var bordas = new[] { new Point2d(x0, y0), new Point2d(x0, y1),
                        new Point2d(x1, y0), new Point2d(x1, y1) };
                    const double tol = 1e-7;
                    if (bordas.Any(c => !limites.Any(v => c.GetDistanceTo(v) <= tol)) ||
                        limites.Any(v => !bordas.Any(c => c.GetDistanceTo(v) <= tol)) ||
                        x0 < -tol || y0 < -tol || x1 > 1 + tol || y1 > 1 + tol)
                        throw new InvalidDataException("O recorte poligonal da imagem não cabe em um OLE retangular: " + arquivo);
                    if (x0 > tol || y0 > tol || x1 < 1 - tol || y1 < 1 - tol)
                        arquivo = Recortar(arquivo, pasta, x0, x1, y0, y1);
                }
            }
            Point3d NoPlano(double x, double y) => s.Origin + s.Xaxis * x + s.Yaxis * y;
            bitmap = arquivo;
            return new Rectangle3d(NoPlano(x0, y1), NoPlano(x1, y1), NoPlano(x0, y0), NoPlano(x1, y0));
        }

        private sealed class FaixaBitmap
        {
            internal string Arquivo;
            internal System.Drawing.Rectangle Pixels;
            internal System.Drawing.Size Tamanho;

            internal Rectangle3d Posicionar(Rectangle3d cantos)
            {
                if (Pixels.Size == Tamanho) return cantos;
                var horizontal = cantos.UpperRight - cantos.UpperLeft;
                var vertical = cantos.LowerLeft - cantos.UpperLeft;
                Point3d Ponto(int x, int y) => cantos.UpperLeft +
                    horizontal * ((double)x / Tamanho.Width) + vertical * ((double)y / Tamanho.Height);
                return new Rectangle3d(Ponto(Pixels.Left, Pixels.Top), Ponto(Pixels.Right, Pixels.Top),
                    Ponto(Pixels.Left, Pixels.Bottom), Ponto(Pixels.Right, Pixels.Bottom));
            }

            internal static FaixaBitmap[] Criar(string arquivo, string pasta)
            {
                using (var origem = new System.Drawing.Bitmap(arquivo))
                    return PixelsBitmapOle.Faixas(origem.Size).Select(pixels =>
                    {
                        var faixa = new FaixaBitmap { Arquivo = arquivo, Pixels = pixels, Tamanho = origem.Size };
                        if (pixels.Size != origem.Size)
                        {
                            faixa.Arquivo = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".png");
                            using (var imagem = origem.Clone(pixels, origem.PixelFormat))
                                imagem.Save(faixa.Arquivo, ImageFormat.Png);
                        }
                        return faixa;
                    }).ToArray();
            }
        }

        private static void GravarImagem(Transaction tr, PosicaoInsercao destino, RasterImage raster, string bitmap,
            string pasta, Dictionary<string, FaixaBitmap[]> imagens, Dictionary<string, InsercaoOle> insercoes)
        {
            if (!imagens.TryGetValue(bitmap, out var faixas))
                imagens.Add(bitmap, faixas = FaixaBitmap.Criar(bitmap, pasta));
            var bloco = (BlockTableRecord)tr.GetObject(destino.Bloco, OpenMode.ForWrite);
            var pontos = new ObjectIdCollection();
            foreach (var faixa in faixas)
            {
                var cantos = faixa.Posicionar(destino.Cantos);
                var ponto = new DBPoint(cantos.LowerLeft);
                if (raster != null) ponto.SetPropertiesFrom(raster);
                ponto.LayerId = destino.Camada;
                ponto.Visible = destino.Visivel;
                bloco.AppendEntity(ponto);
                tr.AddNewlyCreatedDBObject(ponto, true);
                pontos.Add(ponto.ObjectId);
                insercoes.Add(ponto.Handle.ToString(), new InsercaoOle
                {
                    Imagem = faixa.Arquivo, Cantos = cantos,
                    PaperSpace = bloco.IsLayout && !string.Equals(bloco.Name, BlockTableRecord.ModelSpace, StringComparison.OrdinalIgnoreCase),
                    Camada = ponto.Layer, Dono = bloco.Handle.ToString()
                });
            }
            var ordem = (DrawOrderTable)tr.GetObject(bloco.DrawOrderTableId, OpenMode.ForWrite);
            // As faixas ficam contíguas na ordem de desenho, junto à imagem que será removida.
            if (destino.Abaixo || (raster != null && destino.Referencia == raster.ObjectId))
                ordem.MoveBelow(pontos, destino.Referencia);
            else ordem.MoveAbove(pontos, destino.Referencia);
        }

        private static string Recortar(string arquivo, string pasta, double x0, double x1, double y0, double y1)
        {
            string recorte = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".png");
            using (var imagem = System.Drawing.Image.FromFile(arquivo))
            {
                float largura = (float)((x1 - x0) * imagem.Width);
                float altura = (float)((y1 - y0) * imagem.Height);
                if (largura <= 0 || altura <= 0) throw new InvalidDataException("O recorte da imagem está vazio.");
                using (var bitmap = new System.Drawing.Bitmap((int)Math.Ceiling(largura), (int)Math.Ceiling(altura)))
                using (var desenho = System.Drawing.Graphics.FromImage(bitmap))
                {
                    desenho.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    desenho.DrawImage(imagem, new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
                        (float)(x0 * imagem.Width), (float)((1 - y1) * imagem.Height), largura, altura,
                        System.Drawing.GraphicsUnit.Pixel);
                    bitmap.Save(recorte, ImageFormat.Png);
                }
            }
            return recorte;
        }

    }
}
