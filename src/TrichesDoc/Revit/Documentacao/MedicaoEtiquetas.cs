using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using TrichesDoc.Core.Documentacao;
using TrichesDoc.Core.Infra;
using RegenerationFailedException = Autodesk.Revit.Exceptions.RegenerationFailedException;

namespace TrichesDoc.Revit.Documentacao
{
    /// <summary>Mede a tinta de uma tag sobre uma cópia do hospedeiro, em um documento sem salvar.</summary>
    internal static class MedicaoEtiquetas
    {
        private const double MargemMarcas = 1.5;
        private const double ToleranciaPixel = 0.25;
        private static LoteMedicaoEtiquetas ultimaPrevia;
        private static WeakReference<Document> documentoUltimaPrevia;

        private static bool MesmoDocumento(Document doc)
        {
            if (ultimaPrevia == null || doc == null) return false;
            if (documentoUltimaPrevia == null || !documentoUltimaPrevia.TryGetTarget(out var anterior) || !anterior.IsValidObject)
            {
                ultimaPrevia = null;
                documentoUltimaPrevia = null;
                return false;
            }
            return anterior.Equals(doc);
        }

        // No Revit, VersionGuid não muda a cada transação. Por isso comparamos o documento aberto
        // via WeakReference + Equals e descartamos o lote em toda edição, inclusive desfazer e refazer.
        internal static void AoAlterar(object sender, DocumentChangedEventArgs args)
        {
            var alterado = args?.GetDocument();
            if (ultimaPrevia != null && (alterado == null || MesmoDocumento(alterado)))
            {
                ultimaPrevia = null;
                documentoUltimaPrevia = null;
            }
        }

        internal static void AoFechar(object sender, DocumentClosingEventArgs args)
        {
            var fechando = args?.Document;
            if (ultimaPrevia != null && (fechando == null || MesmoDocumento(fechando)))
            {
                ultimaPrevia = null;
                documentoUltimaPrevia = null;
            }
        }

        internal static void GuardarAposReversao(Document doc, LoteMedicaoEtiquetas lote)
        {
            ultimaPrevia = lote;
            documentoUltimaPrevia = doc == null ? null : new WeakReference<Document>(doc);
        }

        internal static LoteMedicaoEtiquetas Medir(UIApplication app, Document doc, ViewPlan vista,
            ColetaDetalhamento coleta, IReadOnlyDictionary<string, ElementId> tipos)
        {
            var pedidos = Pedidos(doc, vista, coleta.Alvos, tipos);
            bool mesmo = MesmoDocumento(doc);
            var docId = mesmo ? ultimaPrevia.Documento : Guid.NewGuid();
            var lote = new LoteMedicaoEtiquetas((docId, vista.UniqueId, vista.Scale),
                pedidos.Select(p => (ElementIdCompat.Valor(p.Host), ElementIdCompat.Valor(p.Tipo))).ToArray(),
                mesmo ? ultimaPrevia : null);
            if (lote.Pendentes.Count == 0) return lote;
            var abertos = app.Application.Documents.Cast<Document>().ToArray();
            var copia = app.Application.NewProjectDocument(UnitSystem.Metric);
            if (copia == null) return lote;
            if (abertos.Any(item => item.Equals(copia)))
                throw new InvalidOperationException("O Revit devolveu um documento já aberto para a medição.");

            string raiz = Path.GetFullPath(Path.GetTempPath());
            string pasta = Path.Combine(raiz, "TrichesDoc-ppci-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(pasta);
                // A cópia do hospedeiro traz tipos, segmento e sistema: é a parte cara e fica fora do grupo desfeito.
                var hospedeiros = new Dictionary<ElementId, MEPCurve>();
                var copiados = new List<ElementId>();
                foreach (var hostId in lote.Pendentes.Select(i => pedidos[i].Host).Distinct())
                {
                    try
                    {
                        var hostOrigem = doc.GetElement(hostId) as MEPCurve;
                        if (hostOrigem?.Category == null) continue;
                        // A busca fica dentro da transação: se falhar, a cópia é desfeita e não aparece nas outras amostras.
                        var (copiado, ids) = EmTransacao(copia, "Copiar hospedeiro para medição", () =>
                        {
                            var elementos = Copiar(doc, copia, hostId);
                            return (elementos.OfType<MEPCurve>().Single(elemento => elemento.Category.Id == hostOrigem.Category.Id),
                                elementos.Where(elemento => elemento != null && !(elemento is ElementType) && elemento.Category != null)
                                    .Select(elemento => elemento.Id).ToList());
                        });
                        hospedeiros[hostId] = copiado;
                        copiados.AddRange(ids);
                    }
                    catch (RegenerationFailedException) { throw; }
                    catch (Exception ex)
                    {
                        Log.Erro($"Detalhamento · falha ao copiar hospedeiro para medição · host={ElementIdCompat.Valor(hostId)}", ex);
                    }
                }
                foreach (int i in lote.Pendentes)
                {
                    var pedido = pedidos[i];
                    if (!hospedeiros.TryGetValue(pedido.Host, out var host)) continue;
                    var saida = Directory.CreateDirectory(Path.Combine(pasta, i.ToString())).FullName;
                    using (var grupo = new TransactionGroup(copia, "Medir amostra de identificador"))
                    {
                        if (grupo.Start() != TransactionStatus.Started)
                            throw new InvalidOperationException("O Revit recusou iniciar a medição em cópia temporária.");
                        try
                        {
                            var medida = MedirUma(doc, copia, vista.Scale, pedido.Host, host, copiados, pedido.Tipo, saida);
                            if (medida != null) lote.Registrar(i, medida);
                        }
                        catch (RegenerationFailedException) { throw; }
                        catch (Exception ex)
                        {
                            Log.Erro($"Detalhamento · falha ao medir etiqueta · host={ElementIdCompat.Valor(pedido.Host)} " +
                                $"tipo={ElementIdCompat.Valor(pedido.Tipo)}", ex);
                        }
                        finally
                        {
                            if (grupo.GetStatus() == TransactionStatus.Started &&
                                grupo.RollBack() != TransactionStatus.RolledBack)
                                throw new InvalidOperationException("O Revit não removeu a amostra da cópia temporária.");
                        }
                    }
                }
            }
            finally
            {
                try
                {
                    if (copia.IsValidObject && (copia.Equals(app.ActiveUIDocument?.Document) || !copia.Close(false)))
                        throw new InvalidOperationException("O Revit não fechou o documento temporário de medição.");
                }
                finally
                {
                    // Pasta presa (antivírus, indexador) fica no temporário; não derruba a medição.
                    try
                    {
                        if (Directory.Exists(pasta) && string.Equals(Path.GetDirectoryName(Path.GetFullPath(pasta)),
                                raiz.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) &&
                            (File.GetAttributes(pasta) & FileAttributes.ReparsePoint) == 0)
                            Directory.Delete(pasta, true);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            return lote;
        }

        private static List<(ElementId Host, ElementId Tipo)> Pedidos(Document doc, ViewPlan vista,
            IEnumerable<AlvoDetalhamento> alvos, IReadOnlyDictionary<string, ElementId> tipos)
        {
            var pedidos = new List<(ElementId Host, ElementId Tipo)>();
            var formatos = new HashSet<(long, long, string, double, double)>();
            var tiposResolvidos = new Dictionary<(string, string, string, string, long), (ElementId, string)>();
            foreach (var alvo in alvos.OrderByDescending(item => item.ComprimentoM).ThenBy(item => item.Id))
            {
                var host = doc.GetElement(alvo.IdElemento);
                if (host == null) continue;
                double angulo = alvo.Papel == PapeisAlvo.Trecho ? Math.Round((Math.Atan2(alvo.Fim.Y - alvo.Inicio.Y,
                    alvo.Fim.X - alvo.Inicio.X) * 180 / Math.PI + 180) % 180) : -1;
                var parametro = host.get_Parameter(alvo.Categoria == CategoriasAlvo.Tubulacao ? BuiltInParameter.RBS_PIPE_DIAMETER_PARAM
                    : BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM);
                double diametro = parametro?.HasValue == true ? Math.Round(parametro.AsDouble(), 6) : -1;
                foreach (string chave in new[] { alvo.ChaveGrupoDescricao, alvo.ChaveGrupo })
                {
                    if (chave == null || !tipos.TryGetValue(chave, out var tipo)) continue;
                    try { tipo = TiposDetalhamentoPadrao.Resolver(doc, alvo, tipo, tiposResolvidos); }
                    catch (DetalhamentoIndisponivelException) { continue; }
                    var formato = (ElementIdCompat.Valor(tipo), ElementIdCompat.Valor(host.GetTypeId()),
                        alvo.Sistema, angulo, diametro);
                    if (formatos.Add(formato)) pedidos.Add((host.Id, tipo));
                }
            }

            var vistos = new HashSet<(ElementId, ElementId)>(pedidos);
            var existentes = new List<IndependentTag>();
            foreach (var vistaId in DetalhamentoFrame.OwnerIds(vista))
            {
                using (var coletor = new FilteredElementCollector(doc).OfClass(typeof(IndependentTag)).OwnedByView(vistaId))
                    existentes.AddRange(coletor.Cast<IndependentTag>());
            }
            foreach (var tag in existentes.OrderBy(item => !item.HasLeader).ThenBy(item => ElementIdCompat.Valor(item.Id)).Take(48))
            {
                var ids = tag.GetTaggedLocalElementIds();
                if (ids.Count != 1 || !(doc.GetElement(ids.Single()) is MEPCurve)) continue;
                var pedido = (ids.Single(), tag.GetTypeId());
                if (vistos.Add(pedido)) pedidos.Add(pedido);
            }
            return pedidos;
        }

        private static MedidaTintaDetalhamento MedirUma(Document origem, Document copia, int escala,
            ElementId hostId, MEPCurve host, IReadOnlyList<ElementId> copiados, ElementId tipoId, string pasta)
        {
            var tipoOrigem = origem.GetElement(tipoId) as FamilySymbol;
            if (tipoOrigem?.Category == null) return null;
            FamilySymbol tipo = EmTransacao(copia, "Copiar tipo para medição", () =>
            {
                Copiar(origem, copia, tipoId);
                using (var coletor = new FilteredElementCollector(copia).OfClass(typeof(FamilySymbol)))
                {
                    var copiado = coletor.Cast<FamilySymbol>().Single(elemento => elemento.FamilyName == tipoOrigem.FamilyName &&
                        elemento.Name == tipoOrigem.Name && elemento.Category.Id == tipoOrigem.Category.Id);
                    if (!copiado.IsActive) copiado.Activate();
                    CopiarEstilo(tipoOrigem.Category, copiado.Category);
                    return copiado;
                }
            });

            (ViewPlan Vista, CaixaPapel Marcas, PontoPapel Cabeca, CaixaPapel Nativa, string Texto) dados =
                EmTransacao(copia, "Preparar calibração do identificador", () =>
                {
                    var linha = ((LocationCurve)host.Location).Curve as Line;
                    if (linha == null) throw new InvalidOperationException("A amostra não tem trecho reto.");
                    XYZ meio = linha.Evaluate(0.5, true);
                    var planta = CriarPlanta(copia, copiados, tipo, meio, escala);
                    var frame = new DetalhamentoFrame(planta);
                    var referencia = new Reference(host);
                    var tag = IndependentTag.Create(copia, tipo.Id, planta.Id, referencia, false, TagOrientation.Horizontal, meio);
                    copia.Regenerate();
                    var nativa = PosicionarEtiquetaRevit.MedirCorpo(copia, planta, frame, tag, referencia);
                    var cabeca = frame.Paper(tag.TagHeadPosition);
                    var marcas = nativa.Transladar(cabeca).Expandir(MargemMarcas);
                    double z = frame.Depth(meio);
                    Marcar(copia, planta, frame, new PontoPapel(marcas.MinX, marcas.MinY), z, 1);
                    Marcar(copia, planta, frame, new PontoPapel(marcas.MaxX, marcas.MaxY), z, -1);
                    AjustarRecorte(planta, frame, marcas, frame.Depth(tag.TagHeadPosition));
                    copia.Regenerate();
                    if (tag.IsOrphaned || tag.HasLeader || tag.IsHidden(planta) || tag.GetTypeId() != tipo.Id ||
                        !tag.GetTaggedLocalElementIds().SequenceEqual(new[] { host.Id }))
                        throw new InvalidOperationException("A amostra perdeu a associação nativa.");
                    return (planta, marcas, cabeca, nativa, tag.TagText);
                });

            using (var opcoes = new ImageExportOptions
            {
                FilePath = Path.Combine(pasta, "amostra"), ExportRange = ExportRange.SetOfViews,
                ZoomType = ZoomFitType.FitToPage, PixelSize = 768, ImageResolution = ImageResolution.DPI_150,
                HLRandWFViewsFileType = ImageFileType.PNG, ShadowViewsFileType = ImageFileType.PNG,
            })
            {
                opcoes.SetViewsAndSheets(new List<ElementId> { dados.Vista.Id });
                copia.ExportImage(opcoes);
            }
            string arquivo = Directory.EnumerateFiles(pasta, "*.png").Single();
            var tinta = LerContorno(arquivo, dados.Marcas, dados.Cabeca);
            return tinta.HasValue ? new MedidaTintaDetalhamento(ElementIdCompat.Valor(hostId),
                ElementIdCompat.Valor(tipoId), dados.Texto, dados.Nativa, tinta.Value) : null;
        }

        private static T EmTransacao<T>(Document doc, string nome, Func<T> executar)
        {
            using (var tx = new Transaction(doc, nome))
            {
                if (tx.Start() != TransactionStatus.Started) throw new InvalidOperationException(nome);
                var opcoes = tx.GetFailureHandlingOptions();
                opcoes.SetFailuresPreprocessor(new FalhasAmostra());
                opcoes.SetClearAfterRollback(true);
                tx.SetFailureHandlingOptions(opcoes);
                try
                {
                    T valor = executar();
                    if (tx.Commit() != TransactionStatus.Committed) throw new InvalidOperationException(nome);
                    return valor;
                }
                finally
                {
                    if (tx.GetStatus() == TransactionStatus.Started) tx.RollBack();
                }
            }
        }

        private static IReadOnlyList<Element> Copiar(Document origem, Document copia, ElementId id)
        {
            using (var opcoes = new CopyPasteOptions())
            {
                opcoes.SetDuplicateTypeNamesHandler(new TiposDaCopia());
                return ElementTransformUtils.CopyElements(origem, new List<ElementId> { id }, copia,
                    Autodesk.Revit.DB.Transform.Identity, opcoes)
                    .Select(copia.GetElement).ToArray();
            }
        }

        private static void CopiarEstilo(Category original, Category copia)
        {
            var originais = original.SubCategories.Cast<Category>();
            var pares = new[] { (Original: original, Copia: copia) }.Concat(
                copia.SubCategories.Cast<Category>().Join(originais, categoria => categoria.Name,
                    categoria => categoria.Name, (a, b) => (Original: b, Copia: a)));
            foreach (var par in pares)
            {
                var peso = par.Original.GetLineWeight(GraphicsStyleType.Projection);
                if (peso.HasValue && peso != par.Copia.GetLineWeight(GraphicsStyleType.Projection))
                    par.Copia.SetLineWeight(peso.Value, GraphicsStyleType.Projection);
                var cor = par.Original.LineColor;
                if (cor?.IsValid == true && (par.Copia.LineColor?.IsValid != true ||
                    cor.Red != par.Copia.LineColor.Red || cor.Green != par.Copia.LineColor.Green || cor.Blue != par.Copia.LineColor.Blue))
                    par.Copia.LineColor = new Autodesk.Revit.DB.Color(cor.Red, cor.Green, cor.Blue);
            }
        }

        private static ViewPlan CriarPlanta(Document doc, IEnumerable<ElementId> copiados, FamilySymbol tipo, XYZ ponto, int escala)
        {
            var nivel = Level.Create(doc, ponto.Z);
            using (var coletor = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)))
            {
                var familia = coletor.Cast<ViewFamilyType>().First(item => item.ViewFamily == ViewFamily.FloorPlan);
                var vista = ViewPlan.Create(doc, familia.Id, nivel.Id);
                vista.Scale = escala;
                vista.DetailLevel = ViewDetailLevel.Fine;
                vista.DisplayStyle = DisplayStyle.HLR;
                vista.AreAnnotationCategoriesHidden = false;
                if (vista.CanCategoryBeHidden(tipo.Category.Id)) vista.SetCategoryHidden(tipo.Category.Id, false);
                var niveis = new ElementId(BuiltInCategory.OST_Levels);
                if (vista.CanCategoryBeHidden(niveis)) vista.SetCategoryHidden(niveis, true);
                using (var faixa = vista.GetViewRange())
                {
                    foreach (var entrada in new[]
                    {
                        (PlanViewPlane.TopClipPlane, 10d), (PlanViewPlane.CutPlane, 0d),
                        (PlanViewPlane.BottomClipPlane, -10d), (PlanViewPlane.ViewDepthPlane, -10d),
                    })
                    {
                        faixa.SetLevelId(entrada.Item1, nivel.Id);
                        faixa.SetOffset(entrada.Item1, entrada.Item2);
                    }
                    vista.SetViewRange(faixa);
                }
                using (var estilo = new OverrideGraphicSettings())
                {
                    var branco = new Autodesk.Revit.DB.Color(255, 255, 255);
                    estilo.SetProjectionLineColor(branco);
                    estilo.SetCutLineColor(branco);
                    estilo.SetSurfaceTransparency(100);
                    estilo.SetSurfaceForegroundPatternVisible(false);
                    estilo.SetSurfaceBackgroundPatternVisible(false);
                    estilo.SetCutForegroundPatternVisible(false);
                    estilo.SetCutBackgroundPatternVisible(false);
                    // Vizinho copiado que caia no recorte não pode sujar a moldura das marcas.
                    foreach (var id in copiados)
                    {
                        try { vista.SetElementOverrides(id, estilo); }
                        catch (Autodesk.Revit.Exceptions.ArgumentException) { /* Elemento sem gráfico sobreponível não derruba a amostra. */ }
                    }
                }
                return vista;
            }
        }

        private static void Marcar(Document doc, ViewPlan vista, DetalhamentoFrame frame, PontoPapel ponto, double z, int sinal)
        {
            XYZ inicio = frame.World(ponto, z);
            doc.Create.NewDetailCurve(vista, Line.CreateBound(inicio, frame.World(ponto + new PontoPapel(sinal, 0), z)));
            doc.Create.NewDetailCurve(vista, Line.CreateBound(inicio, frame.World(ponto + new PontoPapel(0, sinal), z)));
        }

        private static void AjustarRecorte(ViewPlan vista, DetalhamentoFrame frame, CaixaPapel caixa, double z)
        {
            var recorte = vista.CropBox;
            var inversa = recorte.Transform.Inverse;
            var pontos = new[] { new PontoPapel(caixa.MinX, caixa.MinY), new PontoPapel(caixa.MaxX, caixa.MinY),
                new PontoPapel(caixa.MinX, caixa.MaxY), new PontoPapel(caixa.MaxX, caixa.MaxY) };
            var locais = pontos.Select(p => inversa.OfPoint(frame.World(p, z))).ToArray();
            double margem = 2 / frame.PaperScale;
            recorte.Min = new XYZ(locais.Min(p => p.X) - margem, locais.Min(p => p.Y) - margem, recorte.Min.Z);
            recorte.Max = new XYZ(locais.Max(p => p.X) + margem, locais.Max(p => p.Y) + margem, recorte.Max.Z);
            vista.CropBox = recorte;
            vista.CropBoxActive = true;
            vista.CropBoxVisible = false;
            var anotacao = vista.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE);
            if (anotacao != null && !anotacao.IsReadOnly) anotacao.Set(1);
        }

        private static CaixaPapel? LerContorno(string arquivo, CaixaPapel marcas, PontoPapel cabeca)
        {
            BitmapSource bitmap;
            using (var stream = File.OpenRead(arquivo))
                bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var bgr = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0);
            int passo = bgr.PixelWidth * 3;
            var pixels = new byte[passo * bgr.PixelHeight];
            bgr.CopyPixels(pixels, passo, 0);

            (int Esquerda, int Topo, int Direita, int Base) Limites(int x0, int y0, int x1, int y1)
            {
                int esquerda = x1, topo = y1, direita = -1, baseY = -1;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = y * passo + x * 3;
                        if (pixels[i] >= 200 && pixels[i + 1] >= 200 && pixels[i + 2] >= 200) continue;
                        esquerda = Math.Min(esquerda, x);
                        direita = Math.Max(direita, x);
                        topo = Math.Min(topo, y);
                        baseY = Math.Max(baseY, y);
                    }
                return (esquerda, topo, direita, baseY);
            }

            var moldura = Limites(0, 0, bgr.PixelWidth, bgr.PixelHeight);
            double sx = (moldura.Direita - moldura.Esquerda) / (marcas.MaxX - marcas.MinX);
            double sy = (moldura.Base - moldura.Topo) / (marcas.MaxY - marcas.MinY);
            if (sx <= 0 || Math.Abs(sx - sy) > 0.02 * sx) return null;
            int faixa = (int)Math.Ceiling(MargemMarcas / 2 * sx);
            int l = moldura.Esquerda + faixa, t = moldura.Topo + faixa;
            int r = moldura.Direita - faixa + 1, b = moldura.Base - faixa + 1;
            if (l >= r || t >= b) return null;
            var tinta = Limites(l, t, r, b);
            if (tinta.Direita < tinta.Esquerda || tinta.Base < tinta.Topo || tinta.Esquerda == l ||
                tinta.Direita == r - 1 || tinta.Topo == t || tinta.Base == b - 1) return null;
            return new CaixaPapel(
                marcas.MinX + (tinta.Esquerda - moldura.Esquerda) / sx - ToleranciaPixel - cabeca.X,
                marcas.MaxY - (tinta.Base + 1 - moldura.Topo) / sy - ToleranciaPixel - cabeca.Y,
                marcas.MinX + (tinta.Direita + 1 - moldura.Esquerda) / sx + ToleranciaPixel - cabeca.X,
                marcas.MaxY - (tinta.Topo - moldura.Topo) / sy + ToleranciaPixel - cabeca.Y);
        }

        private sealed class TiposDaCopia : IDuplicateTypeNamesHandler
        {
            public DuplicateTypeAction OnDuplicateTypeNamesFound(DuplicateTypeNamesHandlerArgs args) =>
                DuplicateTypeAction.UseDestinationTypes;
        }

        private sealed class FalhasAmostra : IFailuresPreprocessor
        {
            public FailureProcessingResult PreprocessFailures(FailuresAccessor accessor)
            {
                bool erro = false;
                foreach (var falha in accessor.GetFailureMessages())
                {
                    if (falha.GetSeverity() == FailureSeverity.Warning) accessor.DeleteWarning(falha);
                    else erro = true;
                }
                return erro ? FailureProcessingResult.ProceedWithRollBack : FailureProcessingResult.Continue;
            }
        }
    }
}
