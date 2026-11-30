using System.Globalization;

namespace Riddersholm.Money.Tests;

/// <summary>
/// Shorthand for the amounts and currencies that appear all over this suite.
/// </summary>
/// <remarks>
/// DKK is the default subject because it is the ordinary case — two decimals, a hundredth-of-a-major
/// minor unit — so a test that does not care about the currency does not have to say which one it means.
/// Tests that <em>are</em> about a currency (JPY's zero digits, KWD's three) name it explicitly, and
/// should keep doing so.
/// </remarks>
internal static class TestMoney
{
    /// <summary>
    /// A registered currency divided into <em>fifths</em>: two decimal places, five minor units per major,
    /// and cash rounding to 0.20.
    /// </summary>
    /// <remarks>
    /// This is the shape MRU and MGA physically have. The shipped table follows ISO 4217, which counts both
    /// in hundredths, so no ISO currency exercises a minor unit that is not a power of ten any more — but a
    /// consumer can still register one, and the exact-arithmetic rounding and allocation paths exist for
    /// it. Tests that need such a currency use this one.
    /// </remarks>
    public static Currency Fifths { get; } = RegisterFifths();

    /// <summary>An amount in Danish kroner.</summary>
    public static Money Dkk(decimal amount) => new(amount, Currency.DKK);

    /// <summary>The decimal written in <paramref name="text"/>, exactly — for amounts in theory tables.</summary>
    /// <remarks>
    /// <para>
    /// An attribute cannot hold a <see cref="decimal"/> constant, so <c>[InlineData]</c> tables used to
    /// carry amounts as <see cref="double"/> and cast them. That only ever worked because the cast used
    /// to round to 15 significant digits, which happened to give back the literal's text. .NET 11 made
    /// the conversion exact: <c>(decimal)1.30</c> is now <c>1.3000000000000000444089209850</c>, which is
    /// no longer the midpoint the test was written to exercise, and <c>(decimal)12.34</c> no longer equals
    /// <c>12.34m</c>. Fourteen theories failed on .NET 11 alone, and any that still passed were doing so
    /// on inputs their author never wrote.
    /// </para>
    /// <para>
    /// Text has no such gap: it is parsed straight into a decimal, so the table means the same thing on
    /// every runtime. Only a sign and a decimal point are accepted, so a typo cannot quietly turn into a
    /// different amount.
    /// </para>
    /// </remarks>
    public static decimal Exact(string text) =>
        decimal.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private static Currency RegisterFifths()
    {
        // Registering identical metadata again is a no-op, so tests running in parallel are safe.
        CurrencyRegistry.Register(new CurrencyInfo(
            code: "QFI",
            numericCode: 0,
            englishName: "Fifth-unit test currency",
            symbol: "QFI",
            decimalDigits: 2,
            minorUnitsPerMajor: 5,
            cashDecimalDigits: 2,
            cashRoundingStep: 20));

        return Currency.FromCode("QFI");
    }
}
