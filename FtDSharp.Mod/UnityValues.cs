using Numerics = System.Numerics;

namespace FtDSharp.Mod;

internal static class UnityValues
{
    public static Numerics.Vector2 ToNumerics(UnityEngine.Vector2 v) => new(v.x, v.y);
    public static Numerics.Vector3 ToNumerics(UnityEngine.Vector3 v) => new(v.x, v.y, v.z);
    public static Numerics.Vector4 ToNumerics(UnityEngine.Vector4 v) => new(v.x, v.y, v.z, v.w);
    public static Numerics.Quaternion ToNumerics(UnityEngine.Quaternion q) => new(q.x, q.y, q.z, q.w);
    public static Numerics.Vector4 ToNumerics(UnityEngine.Color c) => new(c.r, c.g, c.b, c.a);

    public static UnityEngine.Vector2 ToUnity(Numerics.Vector2 v) => new(v.X, v.Y);
    public static UnityEngine.Vector3 ToUnity(Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    public static UnityEngine.Vector4 ToUnity(Numerics.Vector4 v) => new(v.X, v.Y, v.Z, v.W);
    public static UnityEngine.Quaternion ToUnity(Numerics.Quaternion q) => new(q.X, q.Y, q.Z, q.W);
    public static UnityEngine.Color ToUnityColor(Numerics.Vector4 c) => new(c.X, c.Y, c.Z, c.W);
}
