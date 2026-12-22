using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Laniakea.Bridge;
using Xunit;

// Stand-ins with Unity's names, public fields and ToString; the bridge finds the types by name.
namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public override string ToString() => "(1.0, 2.0)";
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3 normalized => this;
        public override string ToString() => "(1.0, 2.0, 3.0)";
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public override string ToString() => "(1.0, 2.0, 3.0, 4.0)";
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color linear => this;
        public override string ToString() => "RGBA(1.000, 0.500, 0.000, 1.000)";
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public override string ToString() => "RGBA(255, 0, 51, 255)";
    }
}

namespace Laniakea.Tests.Shared
{
    /// <summary>A single Unity vector or colour, on .NET 10 and .NET Framework 4.8.</summary>
    public sealed class UnityValueTests
    {
        [Fact]
        public void A_single_unity_value_is_its_components_joined_by_commas()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE"); // a decimal comma must not get in
            try
            {
                Assert.Equal("1.5,-2", Values.Format(new UnityEngine.Vector2(1.5f, -2)));
                Assert.Equal("1,0.25,-3", Values.Format(new UnityEngine.Vector3(1, 0.25f, -3)));
                // Every digit survives; .NET Framework writes this float with one more than .NET 10.
                var precise = Values.Format(new UnityEngine.Vector3(1.0000001f, 0, 0)).Split(',')[0];
                Assert.Equal(1.0000001f, float.Parse(precise, CultureInfo.InvariantCulture));
                Assert.Equal("1,2,3,4.5", Values.Format(new UnityEngine.Vector4(1, 2, 3, 4.5f)));
                Assert.Equal("1,0.5,0,0.25", Values.Format(new UnityEngine.Color(1, 0.5f, 0, 0.25f)));
                Assert.Equal("1,0,0.2,1", Values.Format(new UnityEngine.Color32(255, 0, 51, 255)));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Fact]
        public void A_unity_value_inside_a_list_stays_a_json_object()
        {
            Assert.Equal("[{\"x\":1,\"y\":2,\"z\":3}]", Values.Format(new List<UnityEngine.Vector3> { new(1, 2, 3) }));
            Assert.Equal("[{\"r\":1,\"g\":0.5,\"b\":0,\"a\":1}]", Values.Format(new[] { new UnityEngine.Color(1, 0.5f, 0, 1) }));
        }
    }
}
