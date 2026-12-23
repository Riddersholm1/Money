using System.Text.Json;
using System.Text.Json.Serialization;

namespace Riddersholm.Money.Serialization;

/// <summary>
/// Reads and writes <see cref="ExchangeRate"/> as
/// <c>{"BaseCurrency":"DKK","QuoteCurrency":"EUR","Rate":0.134,"IsSpecified":true}</c>.
/// </summary>
/// <remarks>
/// <para>
/// Applied automatically through a <see cref="JsonConverterAttribute"/>. The shape is the one the
/// serializer wrote by itself before this converter existed, naming policy included. What it could not do
/// was read it back: every rate returned as <c>default(ExchangeRate)</c>.
/// </para>
/// <para>
/// Reading is strict, as it is for <see cref="Money"/>: a missing or repeated property is refused, and so
/// is a rate the constructor would not accept. The one exception is a document that states an unspecified
/// rate in full, which is how <c>default(ExchangeRate)</c> is written; it reads back as that.
/// </para>
/// </remarks>
public sealed class ExchangeRateJsonConverter : JsonConverter<ExchangeRate>
{
    /// <inheritdoc />
    public override ExchangeRate Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException(
                $"Expected an object for ExchangeRate but found {reader.TokenType}. Use ExchangeRate? if the value is genuinely optional.");
        }

        Currency? baseCurrency = null;
        Currency? quoteCurrency = null;
        decimal? rate = null;

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string name = reader.GetString()!;
            reader.Read();

            if (Matches(name, nameof(ExchangeRate.BaseCurrency), options))
            {
                ThrowIfRepeated(baseCurrency is not null, name);
                baseCurrency = MoneyJsonConverter.ReadCurrency(ref reader, name);
            }
            else if (Matches(name, nameof(ExchangeRate.QuoteCurrency), options))
            {
                ThrowIfRepeated(quoteCurrency is not null, name);
                quoteCurrency = MoneyJsonConverter.ReadCurrency(ref reader, name);
            }
            else if (Matches(name, nameof(ExchangeRate.Rate), options))
            {
                ThrowIfRepeated(rate is not null, name);
                rate = ExactDecimal.Read(ref reader, name);
            }
            else
            {
                // IsSpecified lands here too. It follows from the rate, so there is nothing to read.
                reader.Skip();
            }
        }

        if (baseCurrency is not { } from || quoteCurrency is not { } to || rate is not { } value)
        {
            throw new JsonException("ExchangeRate requires a base currency, a quote currency and a rate.");
        }

        if (value == 0m && from == Currency.None && to == Currency.None)
        {
            return default(ExchangeRate);
        }

        try
        {
            return new ExchangeRate(from, to, value);
        }
        catch (ArgumentException exception)
        {
            // A JsonException is what callers handle for a bad document; ASP.NET Core answers it with a 400.
            throw new JsonException($"The ExchangeRate is not valid. {exception.Message}", exception);
        }
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ExchangeRate value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        writer.WriteStartObject();
        writer.WriteString(NameOf(nameof(ExchangeRate.BaseCurrency), options), value.BaseCurrency.Code);
        writer.WriteString(NameOf(nameof(ExchangeRate.QuoteCurrency), options), value.QuoteCurrency.Code);
        writer.WriteNumber(NameOf(nameof(ExchangeRate.Rate), options), value.Rate);
        writer.WriteBoolean(NameOf(nameof(ExchangeRate.IsSpecified), options), value.IsSpecified);
        writer.WriteEndObject();
    }

    private static string NameOf(string property, JsonSerializerOptions options) =>
        options.PropertyNamingPolicy?.ConvertName(property) ?? property;

    /// <summary>
    /// Case-insensitive, as for <see cref="Money"/>, so camelCase and PascalCase documents both read whatever
    /// the options say. Any other policy, such as snake_case, is matched through the options.
    /// </summary>
    private static bool Matches(string name, string property, JsonSerializerOptions options) =>
        name.Equals(property, StringComparison.OrdinalIgnoreCase)
        || name.Equals(NameOf(property, options), StringComparison.OrdinalIgnoreCase);

    private static void ThrowIfRepeated(bool seen, string name)
    {
        if (seen)
        {
            throw new JsonException($"ExchangeRate has more than one '{name}' property.");
        }
    }
}
