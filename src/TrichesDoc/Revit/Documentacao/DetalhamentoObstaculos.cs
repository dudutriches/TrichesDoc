using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal sealed class DetalhamentoObstaculos
    {
        internal const double InkMm = 0.5;
        private const int MaxVisible = 18000;
        private const int MaxLinked = 10000;
        private const int MaxSegments = 45000;
        private const double MarginWithoutCropMm = 200;
        private static readonly BuiltInCategory[] ModelCategories =
        {
            BuiltInCategory.OST_Walls, BuiltInCategory.OST_Floors, BuiltInCategory.OST_Roofs,
            BuiltInCategory.OST_Ceilings, BuiltInCategory.OST_Columns, BuiltInCategory.OST_StructuralColumns,
            BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_StructuralFoundation, BuiltInCategory.OST_Doors,
            BuiltInCategory.OST_Windows, BuiltInCategory.OST_CurtainWallPanels, BuiltInCategory.OST_CurtainWallMullions,
            BuiltInCategory.OST_Stairs, BuiltInCategory.OST_StairsRailing, BuiltInCategory.OST_Ramps,
            BuiltInCategory.OST_GenericModel, BuiltInCategory.OST_Parts, BuiltInCategory.OST_PipeCurves,
            BuiltInCategory.OST_FlexPipeCurves, BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_PipeAccessory,
            BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_FlexDuctCurves, BuiltInCategory.OST_DuctFitting,
            BuiltInCategory.OST_DuctAccessory, BuiltInCategory.OST_DuctTerminal, BuiltInCategory.OST_Conduit,
            BuiltInCategory.OST_ConduitFitting, BuiltInCategory.OST_CableTray, BuiltInCategory.OST_CableTrayFitting,
            BuiltInCategory.OST_MechanicalEquipment, BuiltInCategory.OST_PlumbingFixtures,
            BuiltInCategory.OST_ElectricalEquipment, BuiltInCategory.OST_ElectricalFixtures, BuiltInCategory.OST_LightingFixtures,
            BuiltInCategory.OST_LightingDevices, BuiltInCategory.OST_FireAlarmDevices, BuiltInCategory.OST_Sprinklers,
            BuiltInCategory.OST_Furniture, BuiltInCategory.OST_Casework, BuiltInCategory.OST_SpecialityEquipment
        };
        private static readonly HashSet<BuiltInCategory> PhysicalCategories = new HashSet<BuiltInCategory>(ModelCategories);
        private static readonly BuiltInCategory[] LinkedAnnotations =
        {
            BuiltInCategory.OST_TextNotes, BuiltInCategory.OST_Dimensions, BuiltInCategory.OST_GenericAnnotation,
            BuiltInCategory.OST_DetailComponents, BuiltInCategory.OST_FilledRegion, BuiltInCategory.OST_Lines,
            BuiltInCategory.OST_Viewers, BuiltInCategory.OST_SpotElevations, BuiltInCategory.OST_SpotCoordinates,
            BuiltInCategory.OST_RoomTags, BuiltInCategory.OST_AreaTags, BuiltInCategory.OST_MEPSpaceTags
        };
        private static readonly HashSet<string> CadAnnotationTokens = new HashSet<string>(StringComparer.Ordinal)
        {
            "TXT", "TEXT", "TEXTO", "TEXTOS", "ANOTA", "ANOTACAO", "ANOTACOES", "COTA", "COTAS", "DIM",
            "DIMS", "DIMENSION", "DIMENSOES"
        };

        private readonly CaixaPapel? _bounds;
        private readonly DetalhamentoRaster _raster;
        private readonly IReadOnlyList<MedidaTintaDetalhamento> _ink;
        private readonly IndiceEspacialDetalhamento _markers = new IndiceEspacialDetalhamento();
        private readonly SortedSet<string> _notes = new SortedSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<long, string> _labels = new Dictionary<long, string>();
        private int _count;
        private int _linkedCount;

        private DetalhamentoObstaculos(DetalhamentoFrame frame, DetalhamentoRaster raster, IReadOnlyList<MedidaTintaDetalhamento> ink,
            IReadOnlyList<AlvoRasterDetalhamento> targets)
        {
            Frame = frame;
            Crop = frame.Crop;
            // Sem recorte, as tags ficam perto dos alvos: chamada de até 59 mm mais a etiqueta cabem na margem.
            _bounds = Crop != null ? CaixaPapel.Envolver(Crop).Expandir(2)
                : targets?.Count > 0 ? CaixaPapel.Envolver(targets.SelectMany(target =>
                    new[] { frame.Paper(target.Inicio), frame.Paper(target.Fim) })).Expandir(MarginWithoutCropMm)
                : (CaixaPapel?)null;
            _raster = raster;
            _ink = ink ?? Array.Empty<MedidaTintaDetalhamento>();
        }

        internal DetalhamentoFrame Frame { get; }
        internal IReadOnlyList<PontoPapel> Crop { get; }
        internal IndiceEspacialDetalhamento Body { get; } = new IndiceEspacialDetalhamento();
        internal IndiceEspacialDetalhamento Leader { get; } = new IndiceEspacialDetalhamento();
        internal IndiceEspacialDetalhamento Axes { get; } = new IndiceEspacialDetalhamento();
        internal IReadOnlyCollection<string> Notes => _notes;
        internal IReadOnlyDictionary<long, string> Labels => _labels;
        internal bool HasRaster => _raster != null;
        internal int VisualTags { get; private set; }

        internal static DetalhamentoObstaculos Collect(Document doc, ViewPlan view, DetalhamentoFrame frame,
            IReadOnlyList<AlvoRasterDetalhamento> targets, DetalhamentoRaster raster,
            IReadOnlyList<MedidaTintaDetalhamento> ink = null)
        {
            DetalhamentoFrame.ValidateView(doc, view);
            string rasterProblem = raster?.CalibrationProblem(frame, targets);
            var result = new DetalhamentoObstaculos(frame, rasterProblem == null ? raster : null, ink, targets);
            if (rasterProblem != null)
                result._notes.Add(rasterProblem);
            try
            {
                using (var elements = new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType())
                {
                    int count = 0;
                    foreach (Element element in elements)
                    {
                        if (++count > MaxVisible)
                            throw new InvalidOperationException($"Limite de {MaxVisible} para elementos visíveis excedido.");
                        if (!Visible(view, element))
                            continue;
                        Category category = element.Category;
                        BuiltInCategory nativeCategory = CategoryId(element);
                        if (nativeCategory == BuiltInCategory.OST_Viewers && OwnCropRegion(element, view))
                            continue;
                        if (element is RevitLinkInstance link)
                            result.Linked(link, Transform.Identity, 0);
                        else if (element is DetailCurve || element is IndependentTag || element is SpatialElementTag ||
                                 element is TextNote || element is Dimension || element is FilledRegion ||
                                 nativeCategory == BuiltInCategory.OST_Viewers ||
                                 (category?.CategoryType == CategoryType.Annotation && element.ViewSpecific))
                            result.Annotation(element, view, null, nativeCategory == BuiltInCategory.OST_Viewers);
                        else if (PhysicalCategories.Contains(nativeCategory) || element is DirectShape ||
                                 element is ImportInstance || element is ModelCurve)
                            result.Physical(element, view, null, result.Label(element));
                    }
                }
            }
            catch (Autodesk.Revit.Exceptions.RegenerationFailedException) { throw; }
            catch (Exception error)
            {
                throw new InvalidOperationException($"Coleta incompleta dos obstáculos: {error.Message}", error);
            }
            return result;
        }

        // A região de recorte visível da própria vista chega como Vistas; não é marca de vista.
        // Uma marca de corte ou de chamada aponta pelo ID_PARAM para a vista dela; o nome só decide sem ID_PARAM.
        private static bool OwnCropRegion(Element element, View view)
        {
            ElementId target = element.get_Parameter(BuiltInParameter.ID_PARAM)?.AsElementId();
            return target == view.Id ||
                   ((target == null || target == ElementId.InvalidElementId) && element.Name == view.Name);
        }

        internal static bool Visible(View view, Element element)
        {
            if (element.IsHidden(view))
                return false;
            const TemporaryViewMode mode = TemporaryViewMode.TemporaryHideIsolate;
            return !view.IsInTemporaryViewMode(mode) || view.IsElementVisibleInTemporaryViewMode(mode, element.Id);
        }

        internal static CaixaPapel NativeBox(Element element, View view, DetalhamentoFrame frame, Transform transform = null)
        {
            using (BoundingBoxXYZ box = element.get_BoundingBox(view))
            {
                if (box == null)
                    throw new InvalidOperationException($"Elemento {ElementIdCompat.Valor(element.Id)} sem caixa geométrica consultável.");
                IEnumerable<XYZ> points = DetalhamentoFrame.Corners(box);
                if (transform != null)
                    points = points.Select(transform.OfPoint);
                return CaixaPapel.Envolver(points.Select(frame.Paper));
            }
        }

        internal bool RasterClear(CaixaPapel box, double gap, double pad, IReadOnlyList<PontoPapel> leader = null, double skip = 0)
        {
            if (_raster == null)
                return true;
            double clearance = Math.Max(1, gap);
            bool withLeader = leader != null && leader.Count != 0;
            if (!withLeader && PosicionamentoDetalhamento.ObstaculosCaixa(box, _markers, clearance, limite: 1).Count != 0)
                pad = clearance;
            return !_raster.Drawn(box.Expandir(pad)) && (!withLeader ||
                !PosicionamentoDetalhamento.ChamadaCruzaDesenho(box, leader, _raster.Drawn, ignorar: skip));
        }

        internal string Describe(IEnumerable<long?> keys)
        {
            string[] names = keys.Where(key => key.HasValue).Select(key =>
                $"{(_labels.TryGetValue(key.Value, out string name) ? name : "elemento")} {key.Value}").ToArray();
            return names.Length == 0 ? "obstáculo sem identificação local (vínculo, CAD ou tag desta execução)"
                : string.Join(", ", names);
        }

        private long Label(Element element)
        {
            long key = ElementIdCompat.Valor(element.Id);
            _labels[key] = element.Category?.Name ?? element.GetType().Name;
            return key;
        }

        private bool InBounds(CaixaPapel box) => !_bounds.HasValue || _bounds.Value.Sobrepoe(box);

        private void Increment()
        {
            if (++_count > MaxSegments)
                throw new InvalidOperationException($"Limite de {MaxSegments} obstáculos excedido.");
        }

        private void AddBox(CaixaPapel box, long? key, bool annotation = false, bool marker = false)
        {
            if (!InBounds(box))
                return;
            Increment();
            // Com raster calibrado, um texto sem chamada pode provar folga dentro da caixa nativa da marca.
            // Chamadas e execuções sem raster conservam a caixa inteira como obstáculo.
            IndiceEspacialDetalhamento body = marker && HasRaster ? _markers : Body;
            body.AdicionarCaixa(box, key);
            if (annotation)
                Leader.AdicionarCaixa(box, key);
        }

        private void AddPolyline(IEnumerable<XYZ> source, long? key, double width = InkMm, bool annotation = false, bool axes = false)
        {
            using (var points = source.GetEnumerator())
            {
                if (!points.MoveNext())
                    return;
                PontoPapel a = Frame.Paper(points.Current);
                while (points.MoveNext())
                {
                    PontoPapel b = Frame.Paper(points.Current);
                    CaixaPapel segment = new CaixaPapel(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
                        Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
                    if (InBounds(segment.Expandir(width / 2)))
                    {
                        Increment();
                        Body.AdicionarTrecho(a, b, key, width);
                        if (annotation)
                            Leader.AdicionarTrecho(a, b, key, width);
                        if (axes)
                            Axes.AdicionarTrecho(a, b, key);
                    }
                    a = b;
                }
            }
        }

        private void Annotation(Element element, View view, Transform transform, bool marker = false)
        {
            Transform world = transform ?? Transform.Identity;
            long? key = transform == null ? Label(element) : (long?)null;
            if (element is DetailCurve detail)
            {
                AddPolyline(detail.GeometryCurve.Tessellate().Select(world.OfPoint), key, annotation: true);
                return;
            }

            if (element is FilledRegion region)
            {
                var loops = new List<IReadOnlyList<PontoPapel>>();
                foreach (CurveLoop loop in region.GetBoundaries())
                {
                    Curve[] curves = loop.ToArray();
                    if (curves.Length == 0 || curves.Any(curve => !(curve is Line)))
                    {
                        loops.Clear();
                        break;
                    }
                    loops.Add(curves.Select(curve => Frame.Paper(world.OfPoint(curve.GetEndPoint(0)))).ToArray());
                }
                if (loops.Count > 0)
                {
                    IReadOnlyList<CaixaPapel> boxes = null;
                    try { boxes = PosicionamentoDetalhamento.RetangulosRegiao(loops); }
                    catch (ArgumentException) { }
                    if (boxes?.Count > 0)
                    {
                        foreach (CaixaPapel box in boxes)
                            AddBox(box.Expandir(InkMm / 2), key, annotation: true);
                        return;
                    }
                }
                _notes.Add("Regiões preenchidas com contorno não verificável reservam toda a caixa nativa.");
            }

            CaixaPapel native = NativeBox(element, view, Frame, transform);
            if (element is IndependentTag tag && transform == null && TryMeasuredAnnotation(tag, native, key))
                return;

            AddBox(native.Expandir(InkMm / 2), key, annotation: true, marker: marker);
            if (element is IndependentTag unmeasured && unmeasured.HasLeader &&
                unmeasured.LeaderEndCondition == LeaderEndCondition.Free)
            {
                foreach (Reference reference in unmeasured.GetTaggedReferences())
                    if (unmeasured.IsLeaderVisible(reference))
                        AddPolyline(LeaderPoints(unmeasured, reference, unmeasured.GetLeaderEnd(reference)).Select(world.OfPoint),
                            key, annotation: true);
            }
            if (element is TextNote note)
            {
                foreach (var leader in note.GetLeaders())
                {
                    var points = new[] { leader.End, leader.Elbow, leader.Anchor };
                    CaixaPapel envelope = CaixaPapel.Envolver(points.Select(p => Frame.Paper(world.OfPoint(p))));
                    AddBox(envelope.Expandir(InkMm / 2), key, annotation: true);
                }
            }
        }

        private bool TryMeasuredAnnotation(IndependentTag tag, CaixaPapel native, long? key)
        {
            if (_ink.Count == 0 || tag.TagOrientation != TagOrientation.Horizontal)
                return false;
            CaixaPapel inkBox;
            XYZ[] points = Array.Empty<XYZ>();
            try
            {
                var hosts = tag.GetTaggedLocalElementIds();
                if (hosts.Count != 1)
                    return false;
                ElementId host = hosts.First();
                long hostId = ElementIdCompat.Valor(host);
                long type = ElementIdCompat.Valor(tag.GetTypeId());
                string text = tag.TagText;
                MedidaTintaDetalhamento sample = _ink.FirstOrDefault(item =>
                    item.HostId == hostId && item.TipoId == type && item.Texto == text);
                if (sample == null)
                    return false;
                PontoPapel head = Frame.Paper(tag.TagHeadPosition);
                if (tag.HasLeader)
                {
                    IList<Reference> refs = tag.GetTaggedReferences();
                    if (refs.Count != 1 || !tag.IsLeaderVisible(refs[0]))
                        return false;
                    XYZ end;
                    if (tag.LeaderEndCondition == LeaderEndCondition.Attached)
                    {
                        Curve curve = (tag.Document.GetElement(host)?.Location as LocationCurve)?.Curve;
                        if (curve == null || !IsRiser(curve))
                            return false;
                        end = Frame.World(Frame.Paper(curve.GetEndPoint(0)), Frame.Depth(tag.TagHeadPosition));
                    }
                    else
                        end = tag.GetLeaderEnd(refs[0]);
                    points = LeaderPoints(tag, refs[0], end).ToArray();
                }
                CaixaPapel envelope = native.Expandir(0.6);
                CaixaPapel body = Translate(sample.Nativa, head);
                if (!envelope.Contem(new PontoPapel(body.MinX, body.MinY)) ||
                    !envelope.Contem(new PontoPapel(body.MaxX, body.MaxY)) ||
                    points.Any(point => !envelope.Contem(Frame.Paper(point))))
                    return false;
                inkBox = Translate(sample.Tinta, head).Expandir(InkMm / 2);
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException) { return false; }
            catch (Autodesk.Revit.Exceptions.ArgumentException) { return false; }

            AddBox(inkBox, key, annotation: true);
            if (points.Length > 0)
                AddPolyline(points, key, annotation: true);
            VisualTags++;
            return true;
        }

        private static CaixaPapel Translate(CaixaPapel box, PontoPapel head) => new CaixaPapel(
            box.MinX + head.X, box.MinY + head.Y, box.MaxX + head.X, box.MaxY + head.Y);

        private static IEnumerable<XYZ> LeaderPoints(IndependentTag tag, Reference reference, XYZ end)
        {
            yield return end;
            if (tag.HasLeaderElbow(reference))
                yield return tag.GetLeaderElbow(reference);
            yield return tag.TagHeadPosition;
        }

        private static bool IsRiser(Curve curve)
        {
            XYZ d = curve.GetEndPoint(1).Subtract(curve.GetEndPoint(0));
            return Math.Abs(d.Z) > 1e-7 && Math.Sqrt(d.X * d.X + d.Y * d.Y) <= 0.0175 * Math.Abs(d.Z);
        }

        private static BuiltInCategory CategoryId(Element element)
        {
            if (!(element.Category?.Id is ElementId id)) return BuiltInCategory.INVALID;
            long valor = ElementIdCompat.Valor(id);
            return valor < 0 && valor >= int.MinValue ? (BuiltInCategory)(int)valor : BuiltInCategory.INVALID;
        }

        private void Physical(Element element, View view, Transform transform, long? key = null)
        {
            CaixaPapel box = NativeBox(element, view, Frame, transform);
            if (!InBounds(box))
                return;
            BuiltInCategory category = CategoryId(element);
            bool cad = element is ImportInstance;
            bool pipe = category == BuiltInCategory.OST_PipeCurves;
            bool conduit = category == BuiltInCategory.OST_Conduit;
            if (!cad && (Math.Max(box.MaxY - box.MinY, box.MaxX - box.MinX) <= 18 ||
                         category == BuiltInCategory.OST_Columns || category == BuiltInCategory.OST_StructuralColumns ||
                         category == BuiltInCategory.OST_StructuralFoundation))
            {
                // A caixa bloqueia colisões, mas só o eixo evita associar uma tag ao tubo vizinho.
                if ((pipe || conduit) && element.Location is LocationCurve axis && axis.Curve is Curve curve && curve.IsBound)
                {
                    Increment();
                    Body.AdicionarCaixaComEixo(box.Expandir(InkMm / 2), key, Axes,
                        TransformPoints(curve.Tessellate(), transform).Select(Frame.Paper));
                }
                else AddBox(box.Expandir(InkMm / 2), key);
                return;
            }

            if (element.Location is LocationCurve location)
            {
                double width = 0;
                if (element is Wall wall)
                {
                    Parameter line = wall.get_Parameter(BuiltInParameter.WALL_KEY_REF_PARAM);
                    bool centered = line != null && line.AsInteger() == (int)WallLocationLine.WallCenterline;
                    width = (centered ? 1 : 2) * wall.Width;
                }
                else if (pipe || conduit)
                    width = element.get_Parameter(pipe ? BuiltInParameter.RBS_PIPE_OUTER_DIAMETER :
                        BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM)?.AsDouble() ?? 0;

                if (width > 0)
                {
                    AddPolyline(TransformPoints(location.Curve.Tessellate(), transform), key,
                        width * Frame.PaperScale + InkMm, axes: pipe || conduit);
                    return;
                }
            }

            using (var options = new Options())
            {
                if (view != null)
                    options.View = view;
                GeometryElement geometry = element.get_Geometry(options);
                if (geometry == null)
                    throw new InvalidOperationException($"Geometria extensa {ElementIdCompat.Valor(element.Id)} sem contorno consultável.");
                AddGeometry(element, geometry, transform, key, cad);
            }
        }

        private void AddGeometry(Element element, GeometryElement geometry, Transform transform, long? key, bool cad)
        {
            int segments = 0;
            var styles = new Dictionary<long, bool>();
            if (cad)
                _notes.Add("Chamadas podem cruzar geometria do CAD. Confira textos incorporados à base sem camada identificável.");
            foreach (var path in GeometryPaths(geometry))
            {
                if (path.Points.Count < 2)
                    continue;
                // Só o que cai no recorte conta no limite de obstáculos (AddPolyline); o resto da base CAD não aborta.
                segments += path.Points.Count - 1;
                if (cad && path.Style > 0 && !styles.ContainsKey(path.Style))
                {
                    var style = element.Document.GetElement(ElementIdCompat.DeValor(path.Style)) as GraphicsStyle;
                    styles[path.Style] = style?.GraphicsStyleCategory != null && CadAnnotationLayer(style.GraphicsStyleCategory.Name);
                }
                AddPolyline(TransformPoints(path.Points, transform), key,
                    annotation: styles.TryGetValue(path.Style, out bool annotation) && annotation);
            }
            if (segments == 0)
                throw new InvalidOperationException($"Geometria extensa {ElementIdCompat.Valor(element.Id)} sem arestas consultáveis.");
        }

        private static IEnumerable<XYZ> TransformPoints(IEnumerable<XYZ> points, Transform transform) =>
            transform == null ? points : points.Select(transform.OfPoint);

        private static bool CadAnnotationLayer(string name)
        {
            string normalized = new string(name.Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            var tokens = new HashSet<string>(Regex.Matches(normalized.ToUpperInvariant(), "[A-Z0-9]+")
                .Cast<Match>().Select(match => match.Value), StringComparer.Ordinal);
            return CadAnnotationTokens.Overlaps(tokens) || (tokens.Contains("ANO") && tokens.Contains("CTA"));
        }

        private static IEnumerable<(IList<XYZ> Points, long Style)> GeometryPaths(GeometryElement geometry, long parentStyle = -1)
        {
            foreach (GeometryObject item in geometry)
            {
                long styleId = ElementIdCompat.Valor(item.GraphicsStyleId);
                long style = styleId > 0 ? styleId : parentStyle;
                if (item is Curve curve)
                    yield return (curve.Tessellate(), style);
                else if (item is PolyLine polyline)
                    yield return (polyline.GetCoordinates(), style);
                else if (item is Solid solid)
                {
                    foreach (Edge edge in solid.Edges)
                        yield return (edge.Tessellate(), style);
                }
                else if (item is GeometryInstance instance)
                {
                    GeometryElement children = instance.GetInstanceGeometry();
                    if (children != null)
                        foreach (var child in GeometryPaths(children, style))
                            yield return child;
                }
                else if (item is Mesh mesh)
                {
                    for (int i = 0; i < mesh.NumTriangles; i++)
                    {
                        MeshTriangle triangle = mesh.get_Triangle(i);
                        XYZ a = triangle.get_Vertex(0);
                        yield return (new[] { a, triangle.get_Vertex(1), triangle.get_Vertex(2), a }, style);
                    }
                }
            }
        }

        private void Linked(RevitLinkInstance link, Transform parent, int depth)
        {
            Document doc = link.GetLinkDocument();
            if (doc == null)
            {
                _notes.Add("Vínculos descarregados não têm geometria exibida.");
                return;
            }
            if (depth >= 3)
                throw new InvalidOperationException("Encadeamento de vínculos excede o limite de três níveis.");

            Transform transform = parent.Multiply(link.GetTotalTransform());
            var modelsFilter = new LogicalOrFilter(new ElementMulticategoryFilter(ModelCategories), new LogicalOrFilter(
                new ElementClassFilter(typeof(DirectShape)), new ElementClassFilter(typeof(ImportInstance))));
            using (BoundingBoxIntersectsFilter spatial = LinkFilter(link, parent, transform.Inverse))
            using (var models = new FilteredElementCollector(doc).WhereElementIsNotElementType()
                .WhereElementIsViewIndependent().WherePasses(modelsFilter))
            {
                if (spatial != null)
                    models.WherePasses(spatial);
                foreach (Element model in models)
                {
                    IncrementLinked();
                    Physical(model, null, transform);
                }
            }

            var annotationsFilter = new LogicalOrFilter(new ElementMulticategoryFilter(LinkedAnnotations),
                new ElementClassFilter(typeof(IndependentTag)));
            using (var annotations = new FilteredElementCollector(doc).WhereElementIsNotElementType().WherePasses(annotationsFilter))
            {
                foreach (Element annotation in annotations)
                {
                    if (!annotation.ViewSpecific)
                        continue;
                    // A vista efetiva do vínculo não é conhecida no Revit 2023.
                    View owner = doc.GetElement(annotation.OwnerViewId) as View;
                    if (owner == null || owner.IsTemplate)
                        throw new InvalidOperationException("Anotação vinculada sem vista proprietária consultável.");
                    // Cortes, vistas de desenho, legendas e folhas do vínculo não aparecem na planta.
                    if (!(owner is ViewPlan))
                        continue;
                    // Sem IncrementLinked: só a anotação que cai no recorte vira obstáculo e conta em Increment.
                    Annotation(annotation, owner, transform);
                }
            }
            using (var nested = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)))
                foreach (RevitLinkInstance child in nested)
                    Linked(child, transform, depth + 1);
            _notes.Add("Vínculos: contornos transformados e anotações das plantas de origem reservados por projeção em toda a profundidade.");
        }

        private BoundingBoxIntersectsFilter LinkFilter(RevitLinkInstance link, Transform parent, Transform inverse)
        {
            BoundingBoxXYZ box = link.get_BoundingBox(null);
            if (!_bounds.HasValue || box == null)
                return null;
            double[] depths = DetalhamentoFrame.Corners(box).Select(point => Frame.Depth(parent.OfPoint(point))).ToArray();
            CaixaPapel limits = _bounds.Value;
            var points = new List<XYZ>();
            foreach (double x in new[] { limits.MinX, limits.MaxX })
            foreach (double y in new[] { limits.MinY, limits.MaxY })
            foreach (double z in new[] { depths.Min() - 1e-7, depths.Max() + 1e-7 })
                points.Add(inverse.OfPoint(Frame.World(new PontoPapel(x, y), z)));
            XYZ low = new XYZ(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z));
            XYZ high = new XYZ(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z));
            return new BoundingBoxIntersectsFilter(new Outline(low, high));
        }

        private void IncrementLinked()
        {
            if (++_linkedCount > MaxLinked)
                throw new InvalidOperationException($"Limite de {MaxLinked} elementos vinculados excedido.");
        }
    }
}
