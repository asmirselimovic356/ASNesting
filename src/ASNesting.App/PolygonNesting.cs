using System.Windows;

namespace ASNesting;

// Conservative polygon-based placement: actual sampled DXF outlines are checked,
// rather than accepting overlapping bounding rectangles.
internal static class PolygonNesting
{
    public static bool TryPlace(
        IReadOnlyList<Point> source,
        double sheetWidth,
        double sheetHeight,
        double margin,
        double gap,
        IReadOnlyList<List<Point>> occupied,
        out List<Point> placed,
        out double minX,
        out double minY,
        out double width,
        out double height,
        out int rotationDegrees)
    {
        placed = new();
        minX = minY = width = height = 0;
        rotationDegrees = 0;
        if (source.Count < 4) return false;

        var bestScore = double.PositiveInfinity;
        List<Point>? best = null;
        double bx = 0, by = 0, bw = 0, bh = 0;
        int bestAngle = 0;
        foreach (var angle in new[] { 0, 90, 180, 270 })
        {
            var rotated = source.Select(p => Rotate(p, angle)).ToList();
            var ox = rotated.Min(p => p.X);
            var oy = rotated.Min(p => p.Y);
            rotated = rotated.Select(p => new Point(p.X - ox, p.Y - oy)).ToList();
            var rw = rotated.Max(p => p.X);
            var rh = rotated.Max(p => p.Y);
            if (rw + 2 * margin > sheetWidth || rh + 2 * margin > sheetHeight) continue;

            // Fine search step. The final decision always uses polygon collision tests.
            const double step = 5.0;
            bool foundOnThisOrientation = false;
            for (double y = margin; y + rh <= sheetHeight - margin + 1e-6 && !foundOnThisOrientation; y += step)
            for (double x = margin; x + rw <= sheetWidth - margin + 1e-6; x += step)
            {
                var candidate = rotated.Select(p => new Point(p.X + x, p.Y + y)).ToList();
                if (occupied.Any(other => Collides(candidate, other, Math.Max(0, gap)))) continue;
                // Prefer low rows, then left positions, with a small penalty for wasted bounds.
                var score = y * sheetWidth + x + rw * rh * 0.0001;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                    bx = x; by = y; bw = rw; bh = rh; bestAngle = angle;
                }
                foundOnThisOrientation = true;
                break; // first valid placement is lowest/leftmost for this orientation
            }
        }

        if (best == null) return false;
        placed = best;
        minX = bx; minY = by; width = bw; height = bh; rotationDegrees = bestAngle;
        return true;
    }

    private static Point Rotate(Point p, int angle) => angle switch
    {
        90 => new Point(-p.Y, p.X),
        180 => new Point(-p.X, -p.Y),
        270 => new Point(p.Y, -p.X),
        _ => p
    };

    private static bool Collides(IReadOnlyList<Point> a, IReadOnlyList<Point> b, double gap)
    {
        if (a.Count < 3 || b.Count < 3) return true;
        var aMinX = a.Min(p => p.X); var aMaxX = a.Max(p => p.X);
        var aMinY = a.Min(p => p.Y); var aMaxY = a.Max(p => p.Y);
        var bMinX = b.Min(p => p.X); var bMaxX = b.Max(p => p.X);
        var bMinY = b.Min(p => p.Y); var bMaxY = b.Max(p => p.Y);
        if (aMaxX + gap <= bMinX || bMaxX + gap <= aMinX ||
            aMaxY + gap <= bMinY || bMaxY + gap <= aMinY) return false;
        if (a.Any(p => Inside(p, b)) || b.Any(p => Inside(p, a))) return true;
        for (int i = 0; i < a.Count - 1; i++)
        for (int j = 0; j < b.Count - 1; j++)
        {
            var a1 = a[i]; var a2 = a[i + 1];
            var b1 = b[j]; var b2 = b[j + 1];
            if (SegmentsIntersect(a1, a2, b1, b2)) return true;
            if (gap > 0 && SegmentDistance(a1, a2, b1, b2) < gap - 1e-6) return true;
        }
        return false;
    }

    private static bool Inside(Point p, IReadOnlyList<Point> poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            var a = poly[i]; var b = poly[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) &&
                p.X < (b.X - a.X) * (p.Y - a.Y) / ((b.Y - a.Y) == 0 ? 1e-12 : b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    private static double Cross(Point a, Point b, Point c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool SegmentsIntersect(Point a, Point b, Point c, Point d)
    {
        var ab1 = Cross(a, b, c); var ab2 = Cross(a, b, d);
        var cd1 = Cross(c, d, a); var cd2 = Cross(c, d, b);
        return ((ab1 > 0 && ab2 < 0) || (ab1 < 0 && ab2 > 0)) &&
               ((cd1 > 0 && cd2 < 0) || (cd1 < 0 && cd2 > 0));
    }

    private static double SegmentDistance(Point a, Point b, Point c, Point d) =>
        Math.Min(Math.Min(PointSegmentDistance(a, c, d), PointSegmentDistance(b, c, d)),
                 Math.Min(PointSegmentDistance(c, a, b), PointSegmentDistance(d, a, b)));

    private static double PointSegmentDistance(Point p, Point a, Point b)
    {
        var dx = b.X - a.X; var dy = b.Y - a.Y;
        var len = dx * dx + dy * dy;
        if (len < 1e-12) return (p - a).Length;
        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len, 0, 1);
        return (p - new Point(a.X + t * dx, a.Y + t * dy)).Length;
    }
}
