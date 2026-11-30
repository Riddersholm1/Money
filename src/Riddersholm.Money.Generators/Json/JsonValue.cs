using System.Globalization;

namespace Riddersholm.Money.Generators.Json;

/// <summary>
/// A minimal JSON document model: a value is a string, a number, a boolean, an object or an array, and
/// <c>default</c> is JSON's <c>null</c>.
/// </summary>
/// <remarks>
/// <para>
/// Source generators must not carry package dependencies: anything the generator references has to be
/// shipped alongside it in <c>analyzers/dotnet/cs</c>, and a version clash there breaks every consumer's
/// build. <c>System.Text.Json</c> is also unavailable to netstandard2.0 without such a reference, so the
/// few hundred lines needed to read a known-shape file are written by hand instead.
/// </para>
/// <para>
/// A C# 15 union rather than the class wrapping an <c>object?</c> that it replaced. Both store the same
/// thing — one reference, with the number and boolean cases boxed — but only the union tells the compiler
/// which types that reference can hold. Every pattern below is checked against the six case types, so
/// <c>case int i</c> in <see cref="TryGetInt64"/>, which would have compiled against the class and never
/// matched because integers are read as <see cref="long"/>, is error CS8121 here. Being a struct, it also
/// stops allocating a wrapper for every value in the document, and a missing property needs no shared
/// <c>Null</c> instance: it is simply <c>default</c>.
/// </para>
/// <para>
/// The marker types the compiler needs for a union do not exist in netstandard2.0; see
/// <c>CompilerPolyfills.cs</c>. The union is internal and nothing about it reaches generated code, so the
/// compilers that load this generator never see one.
/// </para>
/// </remarks>
internal union JsonValue(string, double, long, bool, Dictionary<string, JsonValue>, List<JsonValue>)
{
    /// <summary>JSON <c>null</c>, which is also what reading an absent property returns.</summary>
    public static JsonValue Null => default;

    /// <summary>Whether this is <c>null</c> — written as such, or absent.</summary>
    public bool IsNull => Value is null;

    /// <summary>The string, or <see langword="null"/> when this is any other kind of value.</summary>
    public string? AsString() => this is string text ? text : null;

    /// <summary>The array's elements, or none when this is not an array.</summary>
    public IReadOnlyList<JsonValue> AsArray() => this is List<JsonValue> elements ? elements : [];

    /// <summary>Reads a property, returning <see cref="Null"/> when this is not an object or the key is absent.</summary>
    public JsonValue this[string key] =>
        this is Dictionary<string, JsonValue> members && members.TryGetValue(key, out JsonValue value) ? value : Null;

    /// <summary>Reads an integer, refusing anything that is not exactly one.</summary>
    /// <remarks>
    /// Strict on purpose. The lenient version this replaced truncated <c>2.7</c> to <c>2</c> and turned
    /// <c>"two"</c> into a silent default, so a typo in a currency file became a currency with the wrong
    /// precision rather than a build error. An integer written as a quoted string is still accepted,
    /// because that is unambiguous.
    /// <para>
    /// Integer literals are read as <see cref="long"/> rather than widened to <see cref="double"/>,
    /// because a double stops representing every integer at 2^53: a minor-unit divisor written as
    /// <c>999999999999999999</c> would otherwise arrive as <c>10^18</c> — a different currency.
    /// </para>
    /// </remarks>
    public bool TryGetInt64(out long value)
    {
        switch (this)
        {
            case long integer:
                value = integer;
                return true;
            case double d when d % 1d is 0d && d is >= -9_007_199_254_740_992d and <= 9_007_199_254_740_992d:
                // An integral double within 2^53 is exact; "2.0" and "2e1" are integers in JSON's eyes.
                value = (long)d;
                return true;
            case string s when long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed):
                value = parsed;
                return true;
            default:
                value = 0;
                return false;
        }
    }
}
