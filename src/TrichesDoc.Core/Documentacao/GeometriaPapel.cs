using System;
using System.Collections.Generic;
using System.Linq;

namespace TrichesDoc.Core.Documentacao
{
    public readonly struct PontoPapel : IEquatable<PontoPapel>
    {
        public PontoPapel(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }
        public double Y { get; }
        internal bool Valido => GeometriaPapel.Finito(X) && GeometriaPapel.Finito(Y);

        public bool Equals(PontoPapel outro) => X.Equals(outro.X) && Y.Equals(outro.Y);
        public override bool Equals(object obj) => obj is PontoPapel outro && Equals(outro);
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();
        public static bool operator ==(PontoPapel a, PontoPapel b) => a.Equals(b);
        public static bool operator !=(PontoPapel a, PontoPapel b) => !a.Equals(b);

        public static PontoPapel operator +(PontoPapel a, PontoPapel b) => new PontoPapel(a.X + b.X, a.Y + b.Y);
        public static PontoPapel operator -(PontoPapel a, PontoPapel b) => new PontoPapel(a.X - b.X, a.Y - b.Y);
        public static PontoPapel operator *(PontoPapel a, double escala) => new PontoPapel(a.X * escala, a.Y * escala);
        internal double Produto(PontoPapel outro) => X * outro.X + Y * outro.Y;
        internal double Comprimento => GeometriaPapel.Hipotenusa(X, Y);
    }

    public readonly struct CaixaPapel
    {
        public CaixaPapel(double minX, double minY, double maxX, double maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public double MinX { get; }
        public double MinY { get; }
        public double MaxX { get; }
        public double MaxY { get; }
        internal bool Valida => GeometriaPapel.Finito(MinX) && GeometriaPapel.Finito(MinY)
            && GeometriaPapel.Finito(MaxX) && GeometriaPapel.Finito(MaxY) && MinX <= MaxX && MinY <= MaxY;

        public CaixaPapel Expandir(double margem) => new CaixaPapel(MinX - margem, MinY - margem, MaxX + margem, MaxY + margem);
        public CaixaPapel Transladar(PontoPapel ponto) => new CaixaPapel(MinX + ponto.X, MinY + ponto.Y, MaxX + ponto.X, MaxY + ponto.Y);
        public bool Contem(PontoPapel ponto) => ponto.X >= MinX && ponto.X <= MaxX && ponto.Y >= MinY && ponto.Y <= MaxY;
        public bool Sobrepoe(CaixaPapel outra) => MinX <= outra.MaxX && MaxX >= outra.MinX
            && MinY <= outra.MaxY && MaxY >= outra.MinY;

        public static CaixaPapel Envolver(IEnumerable<PontoPapel> pontos)
        {
            using (var cursor = pontos.GetEnumerator())
            {
                if (!cursor.MoveNext()) throw new ArgumentException("Informe ao menos um ponto.", nameof(pontos));
                var primeiro = cursor.Current;
                var caixa = new CaixaPapel(primeiro.X, primeiro.Y, primeiro.X, primeiro.Y);
                while (cursor.MoveNext()) caixa = caixa.Incluir(cursor.Current);
                return caixa;
            }
        }

        internal CaixaPapel Incluir(PontoPapel ponto) => new CaixaPapel(Math.Min(MinX, ponto.X), Math.Min(MinY, ponto.Y),
            Math.Max(MaxX, ponto.X), Math.Max(MaxY, ponto.Y));

        internal PontoPapel[] Cantos() => new[]
        {
            new PontoPapel(MinX, MinY), new PontoPapel(MaxX, MinY), new PontoPapel(MaxX, MaxY), new PontoPapel(MinX, MaxY),
        };
    }

    public readonly struct TrechoPapel
    {
        public TrechoPapel(PontoPapel inicio, PontoPapel fim)
        {
            Inicio = inicio;
            Fim = fim;
        }

        public PontoPapel Inicio { get; }
        public PontoPapel Fim { get; }
        public double Comprimento => Direcao.Comprimento;
        public PontoPapel Em(double fracao) => Inicio + Direcao * fracao;
        public CaixaPapel Caixa => new CaixaPapel(Math.Min(Inicio.X, Fim.X), Math.Min(Inicio.Y, Fim.Y),
            Math.Max(Inicio.X, Fim.X), Math.Max(Inicio.Y, Fim.Y));
        internal PontoPapel Direcao => Fim - Inicio;
        internal bool Valido => Inicio.Valido && Fim.Valido;
    }

    internal static class GeometriaPapel
    {
        internal const double Epsilon = 1e-8;
        internal static bool Finito(double valor) => Math.Abs(valor) <= 1e100;
        internal static bool NaoNegativo(double valor) => valor >= 0 && Finito(valor);

        internal static double Hipotenusa(double x, double y)
        {
            double maior = Math.Max(Math.Abs(x), Math.Abs(y));
            if (maior == 0) return 0;
            double razao = Math.Min(Math.Abs(x), Math.Abs(y)) / maior;
            return maior * Math.Sqrt(1 + razao * razao);
        }

        internal static bool Atravessa(TrechoPapel trecho, CaixaPapel caixa, out double inicio, out double fim)
        {
            inicio = 0;
            fim = 1;
            var delta = trecho.Direcao;
            return CortarEixo(delta.X, caixa.MinX - trecho.Inicio.X, caixa.MaxX - trecho.Inicio.X, ref inicio, ref fim)
                && CortarEixo(delta.Y, caixa.MinY - trecho.Inicio.Y, caixa.MaxY - trecho.Inicio.Y, ref inicio, ref fim);
        }

        internal static bool Atravessa(TrechoPapel trecho, CaixaPapel caixa) => Atravessa(trecho, caixa, out _, out _);

        private static bool CortarEixo(double delta, double minimo, double maximo, ref double inicio, ref double fim)
        {
            if (delta == 0) return minimo <= 0 && maximo >= 0;
            double a = minimo / delta, b = maximo / delta;
            inicio = Math.Max(inicio, Math.Min(a, b));
            fim = Math.Min(fim, Math.Max(a, b));
            return inicio <= fim;
        }

        private static int Orientacao(TrechoPapel trecho, PontoPapel ponto)
        {
            var delta = trecho.Direcao;
            var relativo = ponto - trecho.Inicio;
            double area = delta.X * relativo.Y - delta.Y * relativo.X;
            return Math.Abs(area) <= Epsilon * delta.Comprimento ? 0 : Math.Sign(area);
        }

        private static bool Intersectam(TrechoPapel a, TrechoPapel b) => a.Caixa.Sobrepoe(b.Caixa)
            && Orientacao(a, b.Inicio) * Orientacao(a, b.Fim) <= 0
            && Orientacao(b, a.Inicio) * Orientacao(b, a.Fim) <= 0;

        internal static double Distancia(PontoPapel ponto, TrechoPapel trecho)
        {
            double comprimento = trecho.Comprimento;
            var relativo = ponto - trecho.Inicio;
            if (comprimento == 0) return relativo.Comprimento;
            var delta = trecho.Direcao;
            var direcao = new PontoPapel(delta.X / comprimento, delta.Y / comprimento);
            double aoLongo = Math.Max(0, Math.Min(comprimento, relativo.Produto(direcao)));
            return (relativo - direcao * aoLongo).Comprimento;
        }

        internal static double Distancia(CaixaPapel caixa, TrechoPapel trecho)
        {
            if (Atravessa(trecho, caixa)) return 0;
            double DistanciaExtremo(PontoPapel p) => Hipotenusa(Math.Max(0, Math.Max(caixa.MinX - p.X, p.X - caixa.MaxX)),
                Math.Max(0, Math.Max(caixa.MinY - p.Y, p.Y - caixa.MaxY)));
            var distancia = Math.Min(DistanciaExtremo(trecho.Inicio), DistanciaExtremo(trecho.Fim));
            foreach (var canto in caixa.Cantos()) distancia = Math.Min(distancia, Distancia(canto, trecho));
            return distancia;
        }

        internal static bool EstaoProximos(TrechoPapel a, TrechoPapel b, double margem) => Intersectam(a, b)
            || (margem > 0 && (Distancia(a.Inicio, b) <= margem || Distancia(a.Fim, b) <= margem
                || Distancia(b.Inicio, a) <= margem || Distancia(b.Fim, a) <= margem));

        internal static TrechoPapel[] Fechar(IReadOnlyList<PontoPapel> pontos, int quantidade)
        {
            var arestas = new TrechoPapel[quantidade];
            for (int i = 0; i < quantidade; i++)
                arestas[i] = new TrechoPapel(pontos[i], pontos[(i + 1) % quantidade]);
            return arestas;
        }

        internal static bool TentarArestasRecorte(IReadOnlyList<PontoPapel> recorte, out TrechoPapel[] arestas)
        {
            arestas = null;
            if (recorte == null) return true;
            int total = recorte.Count;
            if (total > 0 && recorte[0] == recorte[total - 1]) total--;
            if (total < 3 || recorte.Any(ponto => !ponto.Valido)) return false;
            var candidatas = Fechar(recorte, total);
            var origem = recorte[0];
            double area = 0;
            foreach (var aresta in candidatas)
            {
                var a = aresta.Inicio - origem;
                var b = aresta.Fim - origem;
                area += a.X * b.Y - a.Y * b.X;
            }
            if (Math.Abs(area) <= Epsilon * Epsilon) return false;
            arestas = candidatas;
            return true;
        }

        internal static bool Dentro(PontoPapel ponto, TrechoPapel[] arestas)
        {
            bool dentro = false;
            foreach (var aresta in arestas)
            {
                var a = aresta.Inicio;
                var b = aresta.Fim;
                if ((a.Y > ponto.Y) == (b.Y > ponto.Y)) continue;
                double x = a.X + (ponto.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
                if (x > ponto.X) dentro = !dentro;
            }
            return dentro;
        }

        internal static bool Dentro(CaixaPapel caixa, TrechoPapel[] arestas) => arestas == null
            || (Dentro(new PontoPapel(caixa.MinX, caixa.MinY), arestas)
                && !arestas.Any(aresta => Atravessa(aresta, caixa)));

        internal static IReadOnlyList<CaixaPapel> RetangulosRegiao(IReadOnlyList<IReadOnlyList<PontoPapel>> contornos)
        {
            if (contornos == null) throw new ArgumentNullException(nameof(contornos));
            var arestas = new List<(int Contorno, int Posicao, int Total, TrechoPapel Geometria)>();
            var niveis = new SortedSet<double>();
            int vertices = 0;
            for (int contorno = 0; contorno < contornos.Count; contorno++)
            {
                var pontos = contornos[contorno];
                if (pontos == null)
                    throw new ArgumentException("Contorno sem área válida.", nameof(contornos));
                if (pontos.Count > 2000 - vertices)
                    throw new ArgumentException("Limite de 2000 vértices da região excedido.", nameof(contornos));
                vertices += pontos.Count;
                if (!TentarArestasRecorte(pontos, out var bordas))
                    throw new ArgumentException("Contorno sem área válida.", nameof(contornos));
                for (int posicao = 0; posicao < bordas.Length; posicao++)
                {
                    var borda = bordas[posicao];
                    var proxima = bordas[(posicao + 1) % bordas.Length];
                    if (borda.Comprimento <= Epsilon
                        || (Orientacao(borda, proxima.Fim) == 0 && borda.Direcao.Produto(proxima.Direcao) < 0))
                        throw new ArgumentException("Aresta degenerada ou sobreposta na região.", nameof(contornos));
                    arestas.Add((contorno, posicao, bordas.Length, borda));
                    niveis.Add(borda.Inicio.Y);
                }
            }

            for (int i = 0; i < arestas.Count; i++)
            {
                var a = arestas[i];
                for (int j = i + 1; j < arestas.Count; j++)
                {
                    var b = arestas[j];
                    int distancia = b.Posicao - a.Posicao;
                    if (a.Contorno == b.Contorno && (distancia == 1 || distancia == a.Total - 1)) continue;
                    if (Intersectam(a.Geometria, b.Geometria))
                        throw new ArgumentException("Contornos da região se cruzam ou se tocam.", nameof(contornos));
                }
            }

            var retangulos = new List<CaixaPapel>();
            var alturas = niveis.ToArray();
            for (int i = 1; i < alturas.Length; i++)
            {
                double baixo = alturas[i - 1], alto = alturas[i], meio = baixo + (alto - baixo) / 2;
                if (!(baixo < meio && meio < alto))
                    throw new ArgumentException("Faixa da região abaixo da precisão numérica.", nameof(contornos));
                var cruzamentos = new List<(double Meio, double Baixo, double Alto)>();
                foreach (var aresta in arestas)
                {
                    var borda = aresta.Geometria;
                    if ((borda.Inicio.Y > meio) == (borda.Fim.Y > meio)) continue;
                    cruzamentos.Add((Abscissa(borda, meio), Abscissa(borda, baixo), Abscissa(borda, alto)));
                }
                cruzamentos.Sort();
                if (cruzamentos.Count % 2 != 0)
                    throw new ArgumentException("Preenchimento da região indeterminado.", nameof(contornos));
                for (int j = 0; j < cruzamentos.Count; j += 2)
                {
                    var esquerda = cruzamentos[j];
                    var direita = cruzamentos[j + 1];
                    if (esquerda.Meio >= direita.Meio)
                        throw new ArgumentException("Faixa degenerada na região.", nameof(contornos));
                    retangulos.Add(new CaixaPapel(Math.Min(esquerda.Baixo, esquerda.Alto), baixo,
                        Math.Max(direita.Baixo, direita.Alto), alto));
                    if (retangulos.Count > 12000)
                        throw new ArgumentException("Limite de 12000 faixas da região excedido.", nameof(contornos));
                }
            }
            if (retangulos.Count == 0) throw new ArgumentException("Região sem preenchimento.", nameof(contornos));
            return retangulos;
        }

        private static double Abscissa(TrechoPapel trecho, double y)
        {
            var a = trecho.Inicio;
            var b = trecho.Fim;
            if (y == a.Y) return a.X;
            if (y == b.Y) return b.X;
            return a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
        }
    }
}
