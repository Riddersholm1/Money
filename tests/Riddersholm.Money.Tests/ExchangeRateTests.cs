using System.Text.Json;
using Xunit;

namespace Riddersholm.Money.Tests;

public sealed class ExchangeRateTests
{
    private static readonly ExchangeRate DkkToEur = new(Currency.DKK, Currency.EUR, 0.134m);

    [Fact]
    public void Conversion_produces_the_quote_currency()
    {
        Money euros = DkkToEur.Convert(new Money(100m, Currency.DKK));

        Assert.Equal(Currency.EUR, euros.Currency);
        Assert.Equal(13.4m, euros.Amount);
    }

    [Fact]
    public void Conversion_does_not_round()
    {
        // Consistent with the rest of the library: the caller decides where rounding belongs.
        Money euros = DkkToEur.Convert(new Money(1m, Currency.DKK));

        Assert.Equal(0.134m, euros.Amount);
        Assert.Equal(0.13m, euros.Round().Amount);
    }

    [Fact]
    public void Converting_the_wrong_currency_is_refused()
    {
        CurrencyMismatchException error = Assert.Throws<CurrencyMismatchException>(
            () => DkkToEur.Convert(new Money(100m, Currency.USD)));

        Assert.Equal(Currency.USD, error.Left);
        Assert.Equal(Currency.DKK, error.Right);
    }

    [Fact]
    public void Converting_back_returns_the_base_currency()
    {
        Money kroner = DkkToEur.ConvertBack(new Money(13.4m, Currency.EUR));

        Assert.Equal(Currency.DKK, kroner.Currency);
        Assert.Equal(100m, kroner.Amount);
        Assert.Throws<CurrencyMismatchException>(() => DkkToEur.ConvertBack(new Money(1m, Currency.DKK)));
    }

    [Fact]
    public void Inverting_swaps_the_currencies()
    {
        ExchangeRate inverted = DkkToEur.Invert();

        Assert.Equal(Currency.EUR, inverted.BaseCurrency);
        Assert.Equal(Currency.DKK, inverted.QuoteCurrency);
        Assert.Equal(1m / 0.134m, inverted.Rate);
    }

    [Fact]
    public void Non_positive_rates_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExchangeRate(Currency.DKK, Currency.EUR, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExchangeRate(Currency.DKK, Currency.EUR, -1m));
    }

    [Fact]
    public void Rates_have_value_equality()
    {
        Assert.Equal(DkkToEur, new ExchangeRate(Currency.DKK, Currency.EUR, 0.134m));
        Assert.NotEqual(DkkToEur, new ExchangeRate(Currency.DKK, Currency.EUR, 0.135m));
    }

    /// <summary>
    /// A rate used to be written correctly and read back as <c>default(ExchangeRate)</c>: the serializer
    /// had no setters to use, and calls a struct's parameterless constructor.
    /// </summary>
    [Fact]
    public void A_rate_survives_json()
    {
        Assert.Equal(DkkToEur, JsonSerializer.Deserialize<ExchangeRate>(JsonSerializer.Serialize(DkkToEur)));

        JsonSerializerOptions snakeCase = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

        foreach (JsonSerializerOptions options in new[] { JsonSerializerOptions.Web, snakeCase })
        {
            Assert.Equal(DkkToEur, JsonSerializer.Deserialize<ExchangeRate>(JsonSerializer.Serialize(DkkToEur, options), options));
        }
    }

    /// <summary>What the serializer wrote before there was a converter, so stored documents and readers keep working.</summary>
    [Fact]
    public void The_json_shape_is_unchanged()
    {
        Assert.Equal(
            """{"BaseCurrency":"DKK","QuoteCurrency":"EUR","Rate":0.134,"IsSpecified":true}""",
            JsonSerializer.Serialize(DkkToEur));
        Assert.Equal(
            """{"baseCurrency":"DKK","quoteCurrency":"EUR","rate":0.134,"isSpecified":true}""",
            JsonSerializer.Serialize(DkkToEur, JsonSerializerOptions.Web));
    }

    [Fact]
    public void An_unspecified_rate_survives_json_as_unspecified()
    {
        string json = JsonSerializer.Serialize(default(ExchangeRate));

        Assert.False(JsonSerializer.Deserialize<ExchangeRate>(json).IsSpecified);
        Assert.Null(JsonSerializer.Deserialize<ExchangeRate?>("null"));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExchangeRate>("null"));
    }

    /// <summary>A missing currency must not quietly become XXX, nor a missing rate zero.</summary>
    [Theory]
    [InlineData("{\"QuoteCurrency\":\"EUR\",\"Rate\":0.134}")]
    [InlineData("{\"BaseCurrency\":\"DKK\",\"Rate\":0.134}")]
    [InlineData("{\"BaseCurrency\":\"DKK\",\"QuoteCurrency\":\"EUR\"}")]
    [InlineData("{}")]
    public void An_incomplete_rate_in_json_is_refused(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExchangeRate>(json));

    /// <summary>The constructor's rules hold for a document too, as the exception a reader of JSON expects.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1e-30")]
    [InlineData("\"0,134\"")]
    [InlineData("null")]
    [InlineData("0.1,\"Rate\":0.2")]
    public void An_invalid_rate_in_json_is_refused(string rate) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExchangeRate>(
            $$"""{"BaseCurrency":"DKK","QuoteCurrency":"EUR","Rate":{{rate}}}"""));

    [Theory]
    [InlineData("{\"BaseCurrency\":\"DKK\",\"QuoteCurrency\":\"DKK\",\"Rate\":2}")]
    [InlineData("{\"BaseCurrency\":null,\"QuoteCurrency\":\"EUR\",\"Rate\":2}")]
    public void Invalid_currencies_in_json_are_refused(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExchangeRate>(json));

    [Fact]
    public void ToString_uses_the_conventional_pair_notation() =>
        Assert.Equal("DKK/EUR 0.134", DkkToEur.ToString());
}
