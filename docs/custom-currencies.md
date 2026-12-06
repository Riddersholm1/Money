# Custom currencies

```sh
dotnet add package Riddersholm.Money.Generators
```

Describe your currencies in a JSON file and mark it for the generator:

```xml
<AdditionalFiles Include="my-currencies.json" RiddersholmCurrencies="true" />
```

```json
{
  "currencies": [
    {
      "code": "XBT",
      "numericCode": 0,
      "name": "Bitcoin",
      "symbol": "₿",
      "decimalDigits": 8
    }
  ]
}
```

They appear on the built-in type:

```csharp
Currency.XBT.DecimalDigits;   // 8 — yours, on the built-in type
```

C# 14 static extension members put your currencies on `Currency` itself, with metadata registered from
a module initializer: no reflection, no runtime registry code, trim- and AOT-safe. The generated code is
plain C# 14 and the generator runs in the .NET 10 SDK's compiler, so it works there and on .NET 11 alike.

The format is the one the built-in table uses, described by
[`eng/iso-4217.schema.json`](../eng/iso-4217.schema.json). Malformed data is a build error (`RMG006`),
never a wrong currency.
