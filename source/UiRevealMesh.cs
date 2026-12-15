using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // Only triangles crossing the rim need new geometry. Keep the original draw
    // commands (including textures and scissor rectangles) and their ordering.
    private static class RevealMesh {
        private const int Sides = 128;
        private static readonly Vector2[] Normals = MakeNormals();
        private static readonly List<ImDrawVert> Extra = new();
        private static readonly List<ushort> Indices = new();
        private static readonly List<uint> Ends = new();
        private static int originalCount;
        private static bool overflow;

        private static Vector2[] MakeNormals() {
            var normals = new Vector2[Sides];
            for(int i = 0; i < Sides; i++) {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / Sides);
                normals[i] = new(cos, sin);
            }
            return normals;
        }

        private readonly record struct Point(Vector2 Pos, Vector2 Uv, uint Dark, uint Light, int Index) {
            public Point(ImDrawVert v, int index) : this(v.Pos, v.Uv, v.Col, LightColour(v.Col), index) { }
            public static Point Intersect(Point a, Point b, float t) => new(Vector2.Lerp(a.Pos, b.Pos, t),
                Vector2.Lerp(a.Uv, b.Uv, t), Lerp(a.Dark,b.Dark,t), Lerp(a.Light,b.Light,t), -1);
            private static uint Lerp(uint a, uint b, float t) {
                if(a == b) return a;
                var x = ImGui.ColorConvertU32ToFloat4(a);
                var y = ImGui.ColorConvertU32ToFloat4(b);
                return ImGui.ColorConvertFloat4ToU32(Vector4.Lerp(x, y, t));
            }
        }

        private static void Emit(Point p, bool dark) {
            int idx = p.Index;
            if(idx < 0) {
                idx = originalCount + Extra.Count;
                if(idx >= ushort.MaxValue - 1) { overflow = true; return; }
                Extra.Add(new(p.Pos, p.Uv, dark ? p.Dark : p.Light));
            }
            Indices.Add((ushort)idx);
        }

        private static bool Separated(Vector2 a, Vector2 b, Vector2 c, float outer2) {
            var edge = b - a;
            var normal = new Vector2(-edge.Y, edge.X);
            float side = Vector2.Dot(normal, a);
            return side * side > outer2 * edge.LengthSquared() && side * Vector2.Dot(normal, c - a) >= 0;
        }

        private static void Triangle(Point a, Point b, Point c, int layer) {
            if(overflow) return;
            if(a.Dark == a.Light && b.Dark == b.Light && c.Dark == c.Light) layer = -1;
            for(; layer >= 0; layer--) {
                var wave = Waves[layer];
                float r = wave.Radius;
                var da = a.Pos - wave.Origin;
                var db = b.Pos - wave.Origin;
                var dc = c.Pos - wave.Origin;
                float r2 = r*r;
                if(da.LengthSquared() <= r2 && db.LengthSquared() <= r2 && dc.LengthSquared() <= r2) break;
                var min = Vector2.Min(da, Vector2.Min(db, dc));
                var max = Vector2.Max(da, Vector2.Max(db, dc));
                var nearest = Vector2.Max(min, Vector2.Min(max, Vector2.Zero));
                // Reject thin triangles whose bounding boxes touch the rim but
                // whose edges lie outside the circumscribed polygon.
                float outer2 = r2 * 1.00061f;
                if(nearest.LengthSquared() > outer2 || Separated(da,db,dc,outer2) || Separated(db,dc,da,outer2) || Separated(dc,da,db,outer2)) continue;
                Clip(a, b, c, layer, wave.Origin, r);
                return;
            }
            var dark = layer < 0 ? baseDark : Waves[layer].Dark;
            Emit(a,dark); Emit(b,dark); Emit(c,dark);
        }

        // Use the same polygon for shared vertices and cuts. Even a subpixel
        // disagreement can produce a gradient across an entire triangle.
        internal static bool Covers(Vector2 delta, float radius) {
            float d2 = delta.LengthSquared(), r2 = radius * radius;
            return d2 <= r2 || (d2 <= r2 * 1.00061f && Vector2.Dot(delta, NearestNormal(delta)) <= radius + 0.001f);
        }

        private static Vector2 NearestNormal(Vector2 p) {
            int sector = (int)MathF.Round(MathF.Atan2(p.Y,p.X) * (Sides / MathF.Tau));
            return Normals[sector & (Sides-1)];
        }

        // A small triangle typically meets only one or two sides. Cut first at
        // the most distant vertex, then test only the remaining outer corners.
        private static bool FindPlane(Span<Point> polygon, Vector2 origin, float radius, out Vector2 plane) {
            var far = Vector2.Zero;
            float limit = radius * radius * 1.00061f;
            foreach(ref readonly var p in polygon) {
                var delta = p.Pos-origin;
                float square = delta.LengthSquared();
                if(square > limit) { far = delta; limit = square; }
            }
            if(far != Vector2.Zero) { plane = NearestNormal(far); return true; }
            foreach(ref readonly var p in polygon) {
                var delta = p.Pos-origin;
                if(delta.LengthSquared() <= radius*radius) continue;
                plane = NearestNormal(delta);
                if(Vector2.Dot(delta,plane) > radius+0.001f) return true;
            }
            plane = default;
            return false;
        }

        [System.Runtime.CompilerServices.SkipLocalsInit]
        private static void Clip(Point a, Point b, Point c, int layer, Vector2 origin, float radius) {
            Span<Point> polygon = stackalloc Point[Sides+4];
            Span<Point> inside = stackalloc Point[Sides+4];
            Span<Point> outside = stackalloc Point[Sides+4];
            polygon[0] = a; polygon[1] = b; polygon[2] = c;
            int count = 3;
            for(int step = 0; step < Sides && FindPlane(polygon[..count],origin,radius,out var n); step++) {
                int inCount = 0, outCount = 0;
                var previous = polygon[count-1];
                float dp = Vector2.Dot(previous.Pos - origin, n) - radius;
                for(int i = 0; i < count; i++) {
                    var p = polygon[i];
                    float d = Vector2.Dot(p.Pos - origin, n) - radius;
                    if((dp > 0) != (d > 0)) {
                        var cut = Point.Intersect(previous, p, dp / (dp - d));
                        inside[inCount++] = outside[outCount++] = cut;
                    }
                    if(d > 0) outside[outCount++] = p;
                    else inside[inCount++] = p;
                    previous = p; dp = d;
                }
                if(outCount == 0) break;
                for(int i = 2; i < outCount; i++) Triangle(outside[0], outside[i-1], outside[i], layer-1);
                if(inCount < 3 || overflow) return;
                var swap = polygon; polygon = inside; inside = swap;
                count = inCount;
            }
            var dark = Waves[layer].Dark;
            Emit(polygon[0],dark); Emit(polygon[1],dark); Emit(polygon[2],dark);
            if(overflow) return;
            var first = Indices[^3];
            for(int i = 3; i < count; i++) {
                var prev = Indices[^1];
                Indices.Add(first); Indices.Add(prev); Emit(polygon[i],dark);
            }
        }

        public static unsafe void Apply(ImDrawListPtr list, bool foreground = false) {
            var verts = list.VtxBuffer.AsSpan();
            var indices = list.IdxBuffer.AsSpan();
            var commands = list.CmdBuffer.AsSpan();
            if(verts.IsEmpty || commands.IsEmpty || indices.IsEmpty) return;
            // A menu can start part-way through another painter's command. Keep
            // its prefix intact, including any earlier 16-bit vertex batches.
            int start = foreground ? Overlays[0].FirstIndex : 0;
            int firstCmd = 0, range = 0;
            while(firstCmd < commands.Length && commands[firstCmd].IdxOffset + commands[firstCmd].ElemCount <= start) firstCmd++;
            if(firstCmd == commands.Length) return;
            originalCount = (int)list.VtxCurrentIdx;
            int vertexBase = verts.Length - originalCount;
            overflow = originalCount >= ushort.MaxValue || Waves.Count > 16;
            Extra.Clear(); Indices.Clear(); Ends.Clear();
            foreach(var cmd in commands[firstCmd..]) {
                if(overflow) break;
                if(cmd.UserCallback != null || cmd.VtxOffset != vertexBase || cmd.ElemCount % 3 != 0 || cmd.IdxOffset + cmd.ElemCount > indices.Length) { overflow = true; break; }
                for(int i = Math.Max(start,(int)cmd.IdxOffset); i < cmd.IdxOffset + cmd.ElemCount && !overflow; i += 3) {
                    if(foreground) {
                        while(range < Overlays.Count && i >= Overlays[range].EndIndex) range++;
                        if(range == Overlays.Count || i < Overlays[range].FirstIndex) {
                            Indices.Add(indices[i]); Indices.Add(indices[i+1]); Indices.Add(indices[i+2]);
                            continue;
                        }
                    }
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    Triangle(new(verts[vertexBase+a],a),new(verts[vertexBase+b],b),new(verts[vertexBase+c],c),Waves.Count-1);
                }
                Ends.Add((uint)(start + Indices.Count));
            }
            if(foreground) {
                foreach(var part in Overlays) {
                    // If there is no index space left, use one palette for the
                    // whole menu to keep its text legible even on huge lists.
                    bool dark = overflow && ThemeDarkAt(part.Bounds.Center);
                    for(int i = part.FirstVertex; i < part.EndVertex; i++)
                        if(!(overflow ? dark : ThemeDarkAt(verts[i].Pos))) verts[i].Col = LightColour(verts[i].Col);
                }
            } else {
                for(int i = 0; i < verts.Length; i++)
                    if(!ThemeDarkAt(verts[i].Pos)) verts[i].Col = LightColour(verts[i].Col);
            }
            int growth = start + Indices.Count - indices.Length;
            if(overflow || Extra.Count == 0 || growth < 0) return;
            // Let ImGui own allocations. PrimReserve can invalidate both spans.
            uint offset = commands[firstCmd].IdxOffset;
            list.PrimReserve(growth, Extra.Count);
            CollectionsMarshal.AsSpan(Extra).CopyTo(list.VtxBuffer.AsSpan()[(vertexBase+originalCount)..]);
            CollectionsMarshal.AsSpan(Indices).CopyTo(list.IdxBuffer.AsSpan()[start..]);
            for(int i = 0; i < Ends.Count; i++) {
                ref var cmd = ref list.CmdBuffer.Ref(firstCmd+i);
                cmd.IdxOffset = offset;
                cmd.ElemCount = Ends[i] - offset;
                offset = Ends[i];
            }
            list.Handle->VtxWritePtr = list.VtxBuffer.Data + list.VtxBuffer.Size;
            list.Handle->IdxWritePtr = list.IdxBuffer.Data + list.IdxBuffer.Size;
            list.VtxCurrentIdx = (uint)(list.VtxBuffer.Size - vertexBase);
        }
    }
}
