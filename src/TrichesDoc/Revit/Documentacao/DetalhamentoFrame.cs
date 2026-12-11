using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Documentacao;

namespace TrichesDoc.Revit.Documentacao
{
    internal sealed class DetalhamentoFrame
    {
        private const double Epsilon = 1e-7;
        private readonly ViewPlan _view;
        private readonly XYZ _right;
        private readonly XYZ _up;
        private readonly XYZ _normal;

        internal DetalhamentoFrame(ViewPlan view)
        {
            _view = view;
            _right = view.RightDirection;
            _up = view.UpDirection;
            _normal = view.ViewDirection;
            PaperScale = 304.8 / view.Scale;
            Crop = ReadCrop();
        }

        internal double PaperScale { get; }
        internal IReadOnlyList<PontoPapel> Crop { get; }

        internal PontoPapel Paper(XYZ point) => new PontoPapel(
            point.DotProduct(_right) * PaperScale, point.DotProduct(_up) * PaperScale);

        internal double Depth(XYZ point) => point.DotProduct(_normal);

        internal XYZ World(PontoPapel point, double depth) => _right.Multiply(point.X / PaperScale)
            .Add(_up.Multiply(point.Y / PaperScale)).Add(_normal.Multiply(depth));

        internal static void ValidateView(Document doc, ViewPlan view)
        {
            if (view == null || view.ViewType != ViewType.FloorPlan)
                throw new InvalidOperationException("O Detalhamento Automático funciona somente em plantas baixas.");
            if (doc.IsFamilyDocument || view.IsTemplate ||
                !FilteredElementCollector.IsViewValidForElementIteration(doc, view.Id))
                throw new InvalidOperationException("Vista incompatível com identificadores de tubo/eletroduto.");

            foreach (ElementId owner in OwnerIds(view))
            {
                using (var regions = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_PlanRegion)
                    .OwnedByView(owner).WhereElementIsNotElementType())
                {
                    if (regions.FirstElementId() != ElementId.InvalidElementId)
                        throw new InvalidOperationException("Região de planta com faixa própria não verificada.");
                }
            }
        }

        internal static IEnumerable<ElementId> OwnerIds(ViewPlan view)
        {
            yield return view.Id;
            ElementId primary = view.GetPrimaryViewId();
            if (primary != ElementId.InvalidElementId && primary != view.Id)
                yield return primary;
        }

        internal (double Min, double Max) ViewDepth(Document doc)
        {
            using (PlanViewRange range = _view.GetViewRange())
            {
                double bottom = PlaneElevation(doc, range, PlanViewPlane.BottomClipPlane, double.NegativeInfinity);
                double depth = PlaneElevation(doc, range, PlanViewPlane.ViewDepthPlane, double.NegativeInfinity);
                double top = PlaneElevation(doc, range, PlanViewPlane.TopClipPlane, double.PositiveInfinity);
                double a = Math.Min(bottom, Math.Min(depth, top)) * _normal.Z;
                double b = Math.Max(bottom, Math.Max(depth, top)) * _normal.Z;
                return (Math.Min(a, b), Math.Max(a, b));
            }
        }

        private double PlaneElevation(Document doc, PlanViewRange range, PlanViewPlane plane, double unlimited)
        {
            ElementId id = range.GetLevelId(plane);
            if (id == PlanViewRange.Unlimited)
                return unlimited;

            Level level;
            if (id == PlanViewRange.Current)
                level = _view.GenLevel;
            else if (id == PlanViewRange.LevelAbove || id == PlanViewRange.LevelBelow)
            {
                Level current = _view.GenLevel;
                if (current == null)
                    throw new InvalidOperationException("Faixa da vista em planta sem nível base consultável.");
                int sign = id == PlanViewRange.LevelAbove ? 1 : -1;
                using (var levels = new FilteredElementCollector(doc).OfClass(typeof(Level)))
                    level = levels.OfType<Level>()
                        .Where(candidate => sign * (candidate.ProjectElevation - current.ProjectElevation) > Epsilon)
                        .OrderBy(candidate => Math.Abs(candidate.ProjectElevation - current.ProjectElevation))
                        .FirstOrDefault();
            }
            else
                level = doc.GetElement(id) as Level;
            if (level == null)
                throw new InvalidOperationException("Faixa da vista em planta sem nível consultável.");
            return level.ProjectElevation + range.GetOffset(plane);
        }

        internal (XYZ Inicio, XYZ Fim)? Clip(XYZ start, XYZ end, (double Min, double Max) depth)
        {
            double a = Depth(start);
            double delta = Depth(end) - a;
            if (Math.Abs(delta) <= Epsilon)
            {
                if (a < depth.Min - Epsilon || a > depth.Max + Epsilon)
                    return null;
            }
            else
            {
                double first = (depth.Min - a) / delta;
                double last = (depth.Max - a) / delta;
                double lo = Math.Max(0, Math.Min(first, last));
                double hi = Math.Min(1, Math.Max(first, last));
                if (hi < lo)
                    return null;
                (start, end) = (At(start, end, lo), At(start, end, hi));
            }

            if (Crop == null)
                return (start, end);

            PontoPapel origin = Paper(start);
            PontoPapel direction = Paper(end) - origin;
            var fractions = new SortedSet<double> { 0, 1 };
            for (int i = 0; i < Crop.Count; i++)
            {
                PontoPapel offset = Crop[i] - origin;
                PontoPapel edge = Crop[(i + 1) % Crop.Count] - Crop[i];
                double denominator = Cross(direction, edge);
                if (Math.Abs(denominator) <= Epsilon)
                    continue;
                double t = Cross(offset, edge) / denominator;
                double u = Cross(offset, direction) / denominator;
                if (t > 0 && t < 1 && u >= -Epsilon && u <= 1 + Epsilon)
                    fractions.Add(t);
            }

            double previous = 0;
            double bestLength = 0;
            (XYZ Inicio, XYZ Fim)? visible = null;
            foreach (double current in fractions.Skip(1))
            {
                if (current - previous > bestLength && Inside(origin + direction * ((previous + current) / 2), Crop))
                {
                    bestLength = current - previous;
                    visible = (At(start, end, previous), At(start, end, current));
                }
                previous = current;
            }
            return visible;
        }

        private IReadOnlyList<PontoPapel> ReadCrop()
        {
            if (!_view.CropBoxActive)
                return null;

            BoundingBoxXYZ box = _view.CropBox;
            if (box == null)
                throw new InvalidOperationException("Recorte de modelo ativo sem limites consultáveis.");
            CaixaPapel expected = CaixaPapel.Envolver(Corners(box).Select(Paper));
            IList<CurveLoop> loops;
            using (var manager = _view.GetCropRegionShapeManager())
                loops = manager.GetCropShape();
            if (loops.Count != 1)
                throw new InvalidOperationException("Recorte dividido ou múltiplo sem verificação nesta versão.");
            var vertices = new List<XYZ>();
            foreach (Curve curve in loops[0])
            {
                if (!(curve is Line))
                    throw new InvalidOperationException("Recorte curvo sem verificação nesta versão.");
                vertices.Add(curve.GetEndPoint(0));
            }
            if (vertices.Count < 3)
                throw new InvalidOperationException("Contorno de recorte incompleto.");

            // Use o envelope nativo para distinguir as coordenadas do modelo das coordenadas da caixa.
            var polygons = new List<PontoPapel[]>();
            foreach (Transform transform in new[] { Transform.Identity, box.Transform })
            {
                PontoPapel[] candidate = vertices.Select(point => Paper(transform.OfPoint(point))).ToArray();
                CaixaPapel bounds = CaixaPapel.Envolver(candidate);
                if (Math.Abs(bounds.MinX - expected.MinX) <= 0.05 && Math.Abs(bounds.MaxX - expected.MaxX) <= 0.05 &&
                    Math.Abs(bounds.MinY - expected.MinY) <= 0.05 && Math.Abs(bounds.MaxY - expected.MaxY) <= 0.05 &&
                    (polygons.Count == 0 || !RoundedPoints(candidate).SetEquals(RoundedPoints(polygons[0]))))
                    polygons.Add(candidate);
            }
            if (polygons.Count != 1)
                throw new InvalidOperationException("Referencial do recorte de modelo não verificado.");
            return polygons[0];
        }

        internal static IEnumerable<XYZ> Corners(BoundingBoxXYZ box)
        {
            XYZ low = box.Min;
            XYZ high = box.Max;
            Transform transform = box.Transform;
            foreach (double x in new[] { low.X, high.X })
            foreach (double y in new[] { low.Y, high.Y })
            foreach (double z in new[] { low.Z, high.Z })
                yield return transform.OfPoint(new XYZ(x, y, z));
        }

        private static HashSet<(double, double)> RoundedPoints(IEnumerable<PontoPapel> points) =>
            new HashSet<(double, double)>(points.Select(p => (Math.Round(p.X, 6), Math.Round(p.Y, 6))));

        private static bool Inside(PontoPapel point, IReadOnlyList<PontoPapel> polygon)
        {
            bool inside = false;
            for (int i = 0; i < polygon.Count; i++)
            {
                PontoPapel a = polygon[i];
                PontoPapel b = polygon[(i + 1) % polygon.Count];
                if (Math.Abs(Cross(point - a, b - a)) <= Epsilon &&
                    Math.Min(a.X, b.X) - Epsilon <= point.X && point.X <= Math.Max(a.X, b.X) + Epsilon &&
                    Math.Min(a.Y, b.Y) - Epsilon <= point.Y && point.Y <= Math.Max(a.Y, b.Y) + Epsilon)
                    return true;
                if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < a.X + (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y))
                    inside = !inside;
            }
            return inside;
        }

        private static double Cross(PontoPapel a, PontoPapel b) => a.X * b.Y - a.Y * b.X;
        private static XYZ At(XYZ a, XYZ b, double t) => a.Add(b.Subtract(a).Multiply(t));
    }
}
