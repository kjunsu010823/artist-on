using UnityEngine;
using UnityEngine.UI;
using V = UnityEngine.Vector2;
using F = UnityEngine.Mathf;

// Single-contour path painter for a white-texture UI Graphic. Drawing coordinates
// are in source pixels, Y down. Scratch space is reused between paths and frames.
internal sealed class C2Ink
{
    const int Capacity = 768; // ten cubics, each split at most 64 ways, plus lines
    const float Epsilon = 0.00001f;
    readonly V[] path = new V[Capacity];
    readonly V[] polygon = new V[Capacity];
    readonly int[] ring = new int[Capacity];
    VertexHelper mesh;
    int count;
    float aa, flat2, tiny2;

    public void Begin(VertexHelper h, float unitsPerPixel)
    {
        mesh = h;
        float pixel = F.Max(0.001f, F.Abs(unitsPerPixel));
        aa = 1.1f * pixel;
        flat2 = .04f * pixel * pixel;
        tiny2 = F.Max(1e-8f, .0004f * pixel * pixel);
        count = 0;
    }

    public void M(V p) { count = 1; path[0] = p; }
    public void L(V p)
    {
        if (count > 0 && (path[count - 1] - p).sqrMagnitude <= tiny2) return;
        if (count >= Capacity) throw new System.InvalidOperationException("C2 path exceeds point budget");
        path[count++] = p;
    }
    public void C(V ctrl1, V ctrl2, V end) => Cubic(path[count - 1], ctrl1, ctrl2, end, 0);
    public void Q(V ctrl, V end)
    {
        V start = path[count - 1];
        Cubic(start, start + (ctrl - start) * (2f / 3), end + (ctrl - end) * (2f / 3), end, 0);
    }

    static float Cross(V a, V b) => a.x * b.y - a.y * b.x;
    static V Normal(V d) => new V(d.y, -d.x).normalized;
    static float Dist2(V p, V edge)
    {
        float t = F.Clamp01(V.Dot(p, edge) / F.Max(edge.sqrMagnitude, 1e-10f));
        return (p - edge * t).sqrMagnitude;
    }
    void Cubic(V a, V b, V c, V d, int depth)
    {
        // Distance to the finite chord also catches a folded or closed cubic.
        if (depth >= 6 || (Dist2(b - a, d - a) <= flat2 && Dist2(c - a, d - a) <= flat2))
        {
            L(d);
            return;
        }
        V ab = (a + b) * .5f, bc = (b + c) * .5f, cd = (c + d) * .5f;
        V l = (ab + bc) * .5f, r = (bc + cd) * .5f, mid = (l + r) * .5f;
        Cubic(a, ab, l, mid, depth + 1);
        Cubic(mid, r, cd, d, depth + 1);
    }

    void Vert(V p, Color32 c) => mesh.AddVert(new Vector3(p.x, -p.y, 0), c, V.zero);
    void Quad(int a, int b, int c, int d)
    {
        mesh.AddTriangle(a, b, c);
        mesh.AddTriangle(c, b, d);
    }
    // Unit edge normals intersect at this offset. Limit spikes at acute corners.
    static V Bisector(V a, V b)
    {
        V sum = a + b;
        float len2 = sum.sqrMagnitude;
        return len2 < Epsilon ? a : sum * F.Min(2 / len2, 2 / F.Sqrt(len2));
    }

    int PreparePolygon()
    {
        int n = count;
        if (n > 1 && (path[n - 1] - path[0]).sqrMagnitude <= tiny2) n--;
        System.Array.Copy(path, polygon, n);
        int i = 0, stable = 0;
        while (n >= 3 && stable < n)
        {
            V a = polygon[(i + n - 1) % n], b = polygon[i], c = polygon[(i + 1) % n];
            if ((b - a).sqrMagnitude <= tiny2 || Dist2(b - a, c - a) <= tiny2)
            {
                System.Array.Copy(polygon, i + 1, polygon, i, n - i - 1);
                n--;
                i = (i + n - 1) % n;
                stable = 0;
            }
            else { i = (i + 1) % n; stable++; }
        }
        if (n < 3) return 0;
        float area = 0;
        for (i = 1; i + 1 < n; i++) area += Cross(polygon[i] - polygon[0], polygon[i + 1] - polygon[0]);
        if (F.Abs(area) < Epsilon) return 0;
        if (area < 0) System.Array.Reverse(polygon, 0, n);
        for (i = 0; i < n; i++) ring[i] = i;
        return n;
    }
    bool Ear(int a, int b, int c, int n)
    {
        V p = polygon[a], q = polygon[b], r = polygon[c];
        if (Cross(q - p, r - p) <= Epsilon) return false;
        for (int j = 0; j < n; j++)
        {
            int k = ring[j];
            if (k == a || k == b || k == c) continue;
            V v = polygon[k];
            if (Cross(q - p, v - p) >= -Epsilon && Cross(r - q, v - q) >= -Epsilon &&
                Cross(p - r, v - r) >= -Epsilon) return false;
        }
        return true;
    }
    public void Fill(Color32 color)
    {
        if (color.a == 0) return;
        int n = PreparePolygon();
        if (n < 3) return;
        int first = mesh.currentVertCount;
        Color32 clear = color;
        clear.a = 0;
        for (int i = 0; i < n; i++)
        {
            V p = polygon[i];
            V a = Normal(p - polygon[(i + n - 1) % n]), b = Normal(polygon[(i + 1) % n] - p);
            Vert(p, color);
            Vert(p + Bisector(a, b) * aa, clear);
        }
        int left = n, pos = 0, failed = 0;
        while (left > 2 && failed < left)
        {
            int a = ring[(pos + left - 1) % left], b = ring[pos], c = ring[(pos + 1) % left];
            if (Ear(a, b, c, left))
            {
                mesh.AddTriangle(first + a * 2, first + b * 2, first + c * 2);
                System.Array.Copy(ring, pos + 1, ring, pos, left - pos - 1);
                left--;
                pos = (pos + left - 1) % left;
                failed = 0;
            }
            else { pos = (pos + 1) % left; failed++; }
        }
        for (int i = 0; i < n; i++)
        {
            int a = first + i * 2, b = first + ((i + 1) % n) * 2;
            Quad(a, a + 1, b, b + 1);
        }
    }

    static V Rotate(V v, float radians)
    {
        float c = F.Cos(radians), s = F.Sin(radians);
        return new V(c * v.x - s * v.y, s * v.x + c * v.y);
    }
    void Cap(V p, V normal, float r, Color32 color, Color32 clear)
    {
        int center = mesh.currentVertCount;
        Vert(p, color);
        for (int j = 0; j <= 8; j++)
        {
            V dir = j == 8 ? -normal : Rotate(normal, j * (F.PI / 8));
            Vert(p + dir * r, color);
            Vert(p + dir * (r + aa), clear);
            if (j == 0) continue;
            int i = mesh.currentVertCount - 4;
            mesh.AddTriangle(center, i, i + 2);
            Quad(i, i + 1, i + 2, i + 3);
        }
    }
    void Section(V p, V a, V b, float r, Color32 color, Color32 clear, bool start = false)
    {
        int i = mesh.currentVertCount;
        Vert(p + a * (r + aa), clear);
        Vert(p + a * r, color);
        Vert(p + b * r, color);
        Vert(p + b * (r + aa), clear);
        if (start) return;
        for (int j = i; j < i + 3; j++) Quad(j - 4, j - 3, j, j + 1);
    }
    public void Stroke(Color32 color, float width)
    {
        if (count < 2 || width <= 0 || color.a == 0) return;
        float r = F.Max(0, (width - aa) * .5f);
        if (width < aa) color.a = (byte)F.RoundToInt(color.a * width / aa);
        Color32 clear = color;
        clear.a = 0;
        V prev = Normal(path[1] - path[0]);
        Cap(path[0], -prev, r, color, clear);
        Section(path[0], prev, -prev, r, color, clear, true);
        for (int i = 1; i < count - 1; i++)
        {
            V p = path[i], next = Normal(path[i + 1] - p), join = Bisector(prev, next);
            float turn = F.Atan2(Cross(prev, next), V.Dot(prev, next));
            if (F.Abs(turn) < .32f) Section(p, join, -join, r, color, clear);
            else
            {
                int steps = F.CeilToInt(F.Abs(turn) * (8 / F.PI));
                for (int j = 0; j <= steps; j++)
                {
                    V dir = j == steps ? next : Rotate(prev, turn * j / steps);
                    if (turn > 0) Section(p, dir, -join, r, color, clear);
                    else Section(p, join, -dir, r, color, clear);
                }
            }
            prev = next;
        }
        Section(path[count - 1], prev, -prev, r, color, clear);
        Cap(path[count - 1], prev, r, color, clear);
    }
}
