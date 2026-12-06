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

## NativeAOT

`MoneyJsonSerializerContext` gives the reflection-free path for AOT.
