using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Riddersholm.Money.Serialization;

/// <summary>
/// Reads a number from JSON as exactly the <see cref="decimal"/> it spells, or not at all.
/// </summary>
/// <remarks>
/// <see cref="decimal"/> parsing rounds what it cannot hold without saying so: anything past 28 or 29
/// digits is lost, and <c>1e-30</c> becomes zero, which nobody downstream can tell from a zero that was
/// meant. A document is not a place to change an amount.
/// </remarks>
internal static class ExactDecimal
{
    /// <summary>
    /// The number forms a quoted number may take: an optional leading minus and a decimal point —
    /// exactly what <see cref="decimal.ToString(IFormatProvider)"/> writes under the invariant culture.
    /// </summary>
    /// <remarks>
    /// Narrower than <see cref="NumberStyles.Number"/> on purpose. That style allows group separators,
    /// and under the invariant culture it reads <c>"1,5"</c> as fifteen. No exponent either: nothing that
    /// quotes a decimal writes one.
    /// </remarks>
    private const NumberStyles QuotedStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>
    /// The longest text without an exponent that <see cref="decimal"/> always holds exactly: it keeps any
    /// 28 digits, wherever the point is. Longer text has to be compared with what was read.
    /// </summary>
    private const int AlwaysExactLength = 28;

    /// <summary>Reads the current token, a number or a quoted number.</summary>
    /// <param name="reader">The reader, positioned on the value.</param>
    /// <param name="property">The property the value belongs to, for error messages.</param>
    /// <exception cref="JsonException">The value is not a number, or <see cref="decimal"/> cannot hold it exactly.</exception>
    public static decimal Read(ref Utf8JsonReader reader, string property)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string text = reader.GetString()!;

            if (!decimal.TryParse(text, QuotedStyles, CultureInfo.InvariantCulture, out decimal quoted))
            {
                throw new JsonException($"The '{property}' property is not a plain decimal number such as \"100.50\".");
            }

            ThrowIfInexact(text, quoted);
            return quoted;
        }

        if (reader.TokenType != JsonTokenType.Number)
        {
            throw new JsonException($"Expected a number for '{property}' but found {reader.TokenType}.");
        }

        decimal number = reader.GetDecimal();
        ReadOnlySpan<byte> utf8 = reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan;

        // Exponents are allowed here, unlike in a quoted number, because they are part of what a JSON
        // number is: JavaScript writes 0.0000001 as 1e-7. The digits before one still say whether it fits.
        int exponent = utf8.IndexOfAny((byte)'e', (byte)'E');

        if (exponent >= 0)
        {
            ThrowUnless(HasTheDigitsOf(number, utf8[..exponent]));
        }
        else if (utf8.Length > AlwaysExactLength)
        {
            ThrowUnless(HasTheDigitsOf(number, utf8));
        }

        return number;
    }

    /// <summary>Refuses a value that is only the nearest one to what the text says.</summary>
    /// <param name="text">The number, without an exponent. A currency code before or after it is ignored.</param>
    /// <param name="value">What the text was read as.</param>
    /// <exception cref="JsonException"><paramref name="value"/> is not exactly the number in the text.</exception>
    public static void ThrowIfInexact(string text, decimal value) =>
        ThrowUnless(text.Length <= AlwaysExactLength || HasTheDigitsOf<char>(value, text));

    private static void ThrowUnless(bool exact)
    {
        if (!exact)
        {
            throw new JsonException(
                "The number has more digits than can be held exactly, so reading it would change it. Round it before sending it.");
        }
    }

    /// <summary>Whether a value has the same significant digits as the text it was read from.</summary>
    /// <remarks>
    /// Comparing the digits is enough to know the two are equal. Rounding moves a value by less than one
    /// unit in its last place, so it cannot give the same digits at another magnitude.
    /// </remarks>
    /// <typeparam name="TChar"><see cref="byte"/> for UTF-8 or <see cref="char"/> for UTF-16.</typeparam>
    private static bool HasTheDigitsOf<TChar>(decimal value, ReadOnlySpan<TChar> text)
        where TChar : unmanaged, IBinaryInteger<TChar>
    {
        Span<byte> buffer = stackalloc byte[32]; // the longest decimal takes 31: a sign, a point and 29 digits
        value.TryFormat(buffer, out int written, default, CultureInfo.InvariantCulture);
        ReadOnlySpan<byte> held = buffer[..written];

        int textPosition = FirstSignificantDigit(text);
        int heldPosition = FirstSignificantDigit(held);

        while (textPosition < text.Length || heldPosition < held.Length)
        {
            if (NextDigit(text, ref textPosition) != NextDigit(held, ref heldPosition))
            {
                return false;
            }
        }

        return true;
    }

    private static int FirstSignificantDigit<TChar>(ReadOnlySpan<TChar> text)
        where TChar : unmanaged, IBinaryInteger<TChar>
    {
        int index = text.IndexOfAnyInRange(TChar.CreateTruncating('1'), TChar.CreateTruncating('9'));
        return index < 0 ? text.Length : index;
    }

    /// <summary>The next digit; zero once the number has ended, so trailing zeros make no difference.</summary>
    private static int NextDigit<TChar>(ReadOnlySpan<TChar> text, ref int position)
        where TChar : unmanaged, IBinaryInteger<TChar>
    {
        while (position < text.Length)
        {
            int character = int.CreateTruncating(text[position++]);

            if (character is >= '0' and <= '9')
            {
                return character - '0';
            }

            if (character != '.')
            {
                position = text.Length; // the number has ended; a currency code may follow
            }
        }

        return 0;
    }
}
