using System;
using System.IO;
using Cega.Shlyopok;
using UnityEngine;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3 normalized
        {
            get
            {
                float length = (float)Math.Sqrt(x*x + y*y + z*z);
                return length == 0 ? new Vector3() : new Vector3(x/length, y/length, z/length);
            }
        }
    }
}

internal static class ShlyopokSpaceHarness
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    private static bool Near(float a, float b, float tolerance = .0001f)
    {
        return Math.Abs(a-b) < tolerance;
    }
    private static Vector3 Sub(Vector3 a, Vector3 b)
    {
        return new Vector3(a.x-b.x, a.y-b.y, a.z-b.z);
    }
    private static float Dot(Vector3 a, Vector3 b) { return a.x*b.x + a.y*b.y + a.z*b.z; }
    private static Vector3 Cross(Vector3 a, Vector3 b)
    {
        return new Vector3(a.y*b.z-a.z*b.y, a.z*b.x-a.x*b.z, a.x*b.y-a.y*b.x);
    }
    public static void Main(string[] args)
    {
        Vector3 origin = ShlyopokSpace.Point(0, 0, 0);
        Vector3 right = Sub(ShlyopokSpace.Point(1, 0, 0), origin);
        Vector3 up = Sub(ShlyopokSpace.Point(0, 1, 0), origin);
        Vector3 front = Sub(ShlyopokSpace.Point(0, 0, 1), origin);
        Check(front.x < 0 && Near(front.y, 0) && Near(front.z, 0), "Face must point toward Maxwell's front.");
        Check(up.z > 0 && right.y < 0, "Up and right axes must follow Maxwell's mesh.");
        Check(Dot(Cross(right, up), front) > 0, "Mapping must preserve triangle winding.");
        Vector3 tangent = Sub(ShlyopokSpace.Point(2, -1, 0), origin);
        Check(Near(Dot(tangent, ShlyopokSpace.Normal(1, 2, 3)), 0), "Normals must use the inverse transpose.");

        using (BinaryReader reader = new BinaryReader(File.OpenRead(args[0])))
        {
            Check(new string(reader.ReadChars(4)) == "SHLP" && reader.ReadInt32() == 1, "Mesh header.");
            int count = reader.ReadInt32(); reader.ReadInt32(); int body = reader.ReadInt32();
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < count; i++)
            {
                float x = reader.ReadSingle(), y = reader.ReadSingle(), z = reader.ReadSingle();
                for (int j = 0; j < 5; j++) reader.ReadSingle();
                if (i >= body) continue;
                Vector3 p = ShlyopokSpace.Point((z+.001137f)*1.85f, (y+.003938f)*2.55f-.0008f, -x*2.65f+.29525f);
                min = new Vector3(Math.Min(min.x,p.x), Math.Min(min.y,p.y), Math.Min(min.z,p.z));
                max = new Vector3(Math.Max(max.x,p.x), Math.Max(max.y,p.y), Math.Max(max.z,p.z));
            }
            Check(Near(min.x, -.15933f, .001f) && Near(max.x, .1730f, .001f), "Body length must fit Maxwell's mesh.");
            Check(Near(min.y, -.09942f, .001f) && Near(max.y, .08803f, .001f), "Body width must fit Maxwell's mesh.");
            Check(Near(min.z, -.00767f, .001f) && Near(max.z, .18447f, .001f), "Body height must fit Maxwell's mesh.");
        }
        Console.WriteLine("PASS: Maxwell mesh coordinates, winding, normals and body bounds.");
    }
}
