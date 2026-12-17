using System.Numerics;
using Laniakea.Bridge;

namespace Laniakea.Tests;

/// <summary>The game side's value parser: same answers as before, and no exceptions on the way to "doesn't convert".</summary>
public sealed class BridgeValueParsingTests
{
    public enum Shade { Red, Green, Blue }

    [Flags]
    public enum Parts { None = 0, Head = 1, Body = 2, Legs = 4 }

    public enum Big : ulong { None = 0, Bit = 1UL << 63, High = ulong.MaxValue }

    [Flags]
    public enum BigFlags : ulong { None = 0, Low = 1, HighBit = 1UL << 63 }

    [Theory]
    [InlineData("42", 42)]
    [InlineData(" 42 ", 42)]
    [InlineData("-7", -7)]
    [InlineData("+7", 7)]
    public void Integers_parse_like_before(string text, int expected)
    {
        Assert.True(Values.TryParse(text, out int value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("42.5", 42.5f)]
    [InlineData("1e3", 1000f)]
    [InlineData("1,000.5", 1000.5f)]
    [InlineData("-0.25", -0.25f)]
    public void Floats_parse_invariant(string text, float expected)
    {
        Assert.True(Values.TryParse(text, out float value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("green", Shade.Green)]
    [InlineData("Blue", Shade.Blue)]
    [InlineData("0", Shade.Red)]
    public void Enums_accept_names_in_any_case_and_numbers(string text, Shade expected)
    {
        Assert.True(Values.TryParse(text, out Shade value));
        Assert.Equal(expected, value);
    }

    [Fact]
    public void Flag_enums_accept_names_joined_by_commas()
    {
        Assert.True(Values.TryParse("Head, legs", out Parts parts));
        Assert.Equal(Parts.Head | Parts.Legs, parts);
    }

    [Fact]
    public void Ulong_enums_parse_names_and_numbers_above_long_max_without_throwing()
    {
        Assert.True(Values.TryParse("High", out Big high));
        Assert.Equal(Big.High, high);
        Assert.True(Values.TryParse("9223372036854775808", out Big bit));
        Assert.Equal(Big.Bit, bit);
        Assert.True(Values.TryParse("18446744073709551615", out Big all));
        Assert.Equal(Big.High, all);
        Assert.True(Values.TryParse("Low, HighBit", out BigFlags flags));
        Assert.Equal(BigFlags.Low | BigFlags.HighBit, flags);
        Assert.False(Values.TryParse("-1", out Big _));
        Assert.False(Values.TryParse("Missing", out Big _));
    }

    [Fact]
    public void Other_scalars_parse()
    {
        Assert.True(Values.TryParse("True", out bool flag) && flag);
        Assert.True(Values.TryParse("x", out char letter) && letter == 'x');
        Assert.True(Values.TryParse("255", out byte small) && small == 255);
        Assert.True(Values.TryParse("12.5", out decimal money) && money == 12.5m);
        Assert.True(Values.TryParse("9", out int? maybe) && maybe == 9);
        Assert.True(Values.TryParse("1, 2", out Vector2 vector) && vector == new Vector2(1, 2));
    }

    [Fact]
    public void Numbers_in_a_list_round_like_Convert_and_out_of_range_is_refused()
    {
        Assert.True(Values.TryParse("[1,2.5,3.5]", out List<int>? numbers));
        Assert.Equal(new[] { 1, 2, 4 }, numbers!); // to even, like Convert.ToInt32
        Assert.False(Values.TryParse("[300]", out List<byte>? _));
        Assert.True(Values.TryParse("[\"blue\",1]", out Shade[]? shades));
        Assert.Equal(new[] { Shade.Blue, Shade.Green }, shades!);
    }

    [Fact]
    public void Json_64_bit_numbers_remain_exact_and_out_of_range_numbers_are_refused()
    {
        Assert.True(Values.TryParse("[-9223372036854775808,-9007199254740993,9223372036854775807]", out long[] signed));
        Assert.Equal(new[] { long.MinValue, -9007199254740993L, long.MaxValue }, signed);

        Assert.True(Values.TryParse("[9007199254740993,9223372036854775808,18446744073709551615]", out List<ulong> ids));
        Assert.Equal(new[] { 9007199254740993UL, 1UL << 63, ulong.MaxValue }, ids);
        Assert.False(Values.TryParse("[9223372036854775808]", out long[] _));
        Assert.False(Values.TryParse("[18446744073709551616]", out ulong[] _));
        Assert.False(Values.TryParse("[-1]", out ulong[] _));

        Assert.True(Values.TryParse("[9.007199254740993e15,9007199254740993.5]", out long[] decimals));
        Assert.Equal(new[] { 9007199254740993L, 9007199254740994L }, decimals);

        Assert.True(Values.TryParse("[9223372036854775808,18446744073709551615]", out Big[] flags));
        Assert.Equal(new[] { Big.Bit, Big.High }, flags);
    }

    [Fact]
    public void Untyped_json_numbers_remain_doubles_inside_lists_and_objects()
    {
        Assert.True(Values.TryParse("[1,{\"entries\":[2]}]", out List<object> mixed));
        Assert.Equal(1.0, Assert.IsType<double>(mixed[0]));
        var fields = Assert.IsType<Dictionary<string, object?>>(mixed[1]);
        var entries = Assert.IsType<List<object?>>(fields["entries"]);
        Assert.Equal(2.0, Assert.IsType<double>(Assert.Single(entries)));
    }

    public static TheoryData<string, Type> Refused() => new()
    {
        { "abc", typeof(int) },
        { "42.5", typeof(int) },
        { "99999999999", typeof(int) },
        { "256", typeof(byte) },
        { "-1", typeof(uint) },
        { "wide", typeof(float) },
        { "yes", typeof(bool) },
        { "Purple", typeof(Shade) },
        { "", typeof(Shade) },
        { "Head,,Legs", typeof(Parts) },
        { "xy", typeof(char) },
        { "1,2,3", typeof(Vector2) },
        { "a,b", typeof(Vector2) },
        { "tomorrow-ish", typeof(DateTime) },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_value_that_does_not_convert_throws_nothing_on_the_way(string text, Type type)
    {
        var parse = typeof(Values).GetMethods()
            .Single(m => m.Name == nameof(Values.TryParse) && m.IsGenericMethodDefinition)
            .MakeGenericMethod(type);
        var thread = Environment.CurrentManagedThreadId;
        var thrown = 0;
        void Count(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            if (Environment.CurrentManagedThreadId == thread) Interlocked.Increment(ref thrown);
        }

        var arguments = new object?[] { text, null };
        parse.Invoke(null, arguments); // JIT and reflection setup outside the count
        AppDomain.CurrentDomain.FirstChanceException += Count;
        bool ok;
        try
        {
            ok = (bool)parse.Invoke(null, arguments)!;
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Count;
        }

        Assert.False(ok);
        Assert.Equal(0, thrown);
    }
}
