# JSON

System.Text.Json support is in the core package and works with no configuration:

```csharp
JsonSerializer.Serialize(new Money(100.50m, Currency.DKK));
// {"amount":100.50,"currency":"DKK"}
```

## Alternative shapes

Two alternative shapes are available via `options.AddMoney(...)`: a quoted amount for JavaScript
consumers whose only number type is a double, and a compact `"100.50 DKK"` string. Reading accepts all
three whatever you write, so changing the format never breaks stored documents.

## Strict reading

Reading is strict where leniency would change the amount: `"1,5"` is refused rather than read as
fifteen, and a repeated `amount` or `currency` property is refused rather than resolved.

An amount that `decimal` cannot hold exactly is refused rather than rounded: more than 28 significant
digits, or too small, such as `1e-30`, which would otherwise read as zero. Trailing zeros don't count, and
exponents are fine in a numeric amount, so JavaScript's `1e-7` reads as `0.0000001`. A sender that computes
with more digits than that should round before sending.

## Exchange rates

`ExchangeRate` round-trips too, as an object with its base currency, quote currency and rate. Property
names follow the serializer's naming policy:

```csharp
JsonSerializer.Serialize(new ExchangeRate(Currency.DKK, Currency.EUR, 0.134m));
// {"BaseCurrency":"DKK","QuoteCurrency":"EUR","Rate":0.134,"IsSpecified":true}
```

A missing or repeated property, or a rate the constructor would refuse, is a `JsonException`.

## NativeAOT

`MoneyJsonSerializerContext` gives the reflection-free path for AOT.
