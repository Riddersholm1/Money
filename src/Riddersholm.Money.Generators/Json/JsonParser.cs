using System.Globalization;
using System.Text;

namespace Riddersholm.Money.Generators.Json;

/// <summary>A small recursive-descent JSON reader. See <see cref="JsonValue"/> for why this exists.</summary>
internal static class JsonParser
{
    /// <summary>Parses <paramref name="text"/>, reporting whether it is valid JSON.</summary>
    /// <remarks>
    /// A <see langword="bool"/> and an <see langword="out"/> value rather than a nullable result, because
    /// <see cref="JsonValue"/> is a union and a union's <c>null</c> pattern tests its <em>contents</em>:
    /// <c>parsed is null</c> on a <c>JsonValue?</c> would be true both for text that failed to parse and for
    /// the perfectly valid document <c>null</c>. The two deserve different diagnostics — invalid JSON
    /// against a file with no currencies — so they are kept apart here rather than by a pattern subtle
    /// enough to be "simplified" back into the wrong one.
    /// </remarks>
    public static bool TryParse(string text, out JsonValue value)
    {
        try
        {
            int index = 0;
            value = ParseValue(text, ref index);
            SkipWhitespace(text, ref index);

            if (index == text.Length)
            {
                return true;
            }
        }
        catch (Exception exception) when (exception is FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            // Malformed text: a bad token, or the cursor running off the end of a truncated document.
            // Either way it is not JSON, which is the answer, not an error.
        }

        value = JsonValue.Null;
        return false;
    }

    private static JsonValue ParseValue(string text, ref int index)
    {
        SkipWhitespace(text, ref index);

        if (index >= text.Length)
        {
            throw new FormatException("Unexpected end of input.");
        }

        // A statement rather than a switch expression so the keyword cases can consume their literal
        // and then name their value. Threading the value through ExpectLiteral as a parameter would
        // keep the expression form at the cost of a parameter that only travels in and back out again.
        switch (text[index])
        {
            case '{':
                return ParseObject(text, ref index);
            case '[':
                return ParseArray(text, ref index);
            case '"':
                return ParseString(text, ref index);
            case 't':
                ExpectLiteral(text, ref index, "true");
                return true;
            case 'f':
                ExpectLiteral(text, ref index, "false");
                return false;
            case 'n':
                ExpectLiteral(text, ref index, "null");
                return JsonValue.Null;
            default:
                return ParseNumber(text, ref index);
        }
    }

    private static JsonValue ParseObject(string text, ref int index)
    {
        Dictionary<string, JsonValue> result = [with(StringComparer.Ordinal)];
        index++; // '{'

        SkipWhitespace(text, ref index);
        if (text[index] == '}')
        {
            index++;
            return result;
        }

        while (true)
        {
            SkipWhitespace(text, ref index);
            string key = ParseString(text, ref index);

            SkipWhitespace(text, ref index);
            Expect(text, ref index, ':');

            result[key] = ParseValue(text, ref index);

            SkipWhitespace(text, ref index);
            char c = text[index++];
            if (c == '}')
            {
                return result;
            }

            if (c != ',')
            {
                throw new FormatException($"Expected ',' or '}}' but found '{c}'.");
            }
        }
    }

    private static JsonValue ParseArray(string text, ref int index)
    {
        List<JsonValue> result = [];
        index++; // '['

        SkipWhitespace(text, ref index);
        if (text[index] == ']')
        {
            index++;
            return result;
        }

        while (true)
        {
            result.Add(ParseValue(text, ref index));

            SkipWhitespace(text, ref index);
            char c = text[index++];
            if (c == ']')
            {
                return result;
            }

            if (c != ',')
            {
                throw new FormatException($"Expected ',' or ']' but found '{c}'.");
            }
        }
    }

    private static string ParseString(string text, ref int index)
    {
        Expect(text, ref index, '"');
        StringBuilder builder = new();

        while (true)
        {
            char c = text[index++];

            if (c == '"')
            {
                return builder.ToString();
            }

            if (c != '\\')
            {
                builder.Append(c);
                continue;
            }

            char escape = text[index++];
            switch (escape)
            {
                case '"':
                    builder.Append('"');
                    break;
                case '\\':
                    builder.Append('\\');
                    break;
                case '/':
                    builder.Append('/');
                    break;
                case 'b':
                    builder.Append('\b');
                    break;
                case 'f':
                    builder.Append('\f');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 't':
                    builder.Append('\t');
                    break;
                case 'u':
                    builder.Append((char)ushort.Parse(
                        text.Substring(index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    index += 4;
                    break;
                default:
                    throw new FormatException($"Unrecognised escape '\\{escape}'.");
            }
        }
    }

    private static JsonValue ParseNumber(string text, ref int index)
    {
        int start = index;

        while (index < text.Length && (char.IsDigit(text[index]) || text[index] is '-' or '+' or '.' or 'e' or 'E'))
        {
            index++;
        }

        string literal = text.Substring(start, index - start);

        // Integers are kept exact, as a long rather than a double; see JsonValue.TryGetInt64.
        if (literal.IndexOfAny(['.', 'e', 'E']) < 0
            && long.TryParse(literal, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long integer))
        {
            return integer;
        }

        return double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : throw new FormatException($"'{literal}' is not a number.");
    }

    /// <summary>
    /// Consumes an exact keyword, advancing <paramref name="index"/> past it, or throws.
    /// </summary>
    /// <remarks>
    /// The multi-character sibling of <see cref="Expect"/>. Both are guards rather than producers: JSON
    /// keywords carry no information beyond their own presence, so the caller names the value.
    /// </remarks>
    private static void ExpectLiteral(string text, ref int index, string literal)
    {
        int available = Math.Min(literal.Length, text.Length - index);

        if (available < literal.Length ||
            string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
        {
            throw new FormatException(
                $"Expected '{literal}' but found '{text.Substring(index, available)}'.");
        }

        index += literal.Length;
    }

    private static void Expect(string text, ref int index, char expected)
    {
        if (text[index] != expected)
        {
            throw new FormatException($"Expected '{expected}' but found '{text[index]}'.");
        }

        index++;
    }

    private static void SkipWhitespace(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }
}
