# Riddersholm.Money

[![Build](https://img.shields.io/github/actions/workflow/status/Riddersholm1/Money/pipeline.yml?branch=main&logo=github&label=build)](https://github.com/Riddersholm1/Money/actions/workflows/pipeline.yml)
[![Coverage](https://img.shields.io/codecov/c/github/Riddersholm1/Money?logo=codecov&label=coverage)](https://codecov.io/gh/Riddersholm1/Money)
[![NuGet](https://img.shields.io/nuget/v/Riddersholm.Money?logo=nuget&label=nuget)](https://www.nuget.org/packages/Riddersholm.Money)
[![Downloads](https://img.shields.io/nuget/dt/Riddersholm.Money?logo=nuget&label=downloads)](https://www.nuget.org/packages/Riddersholm.Money)
[![.NET](https://img.shields.io/badge/.NET-10%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download)
[![License](https://img.shields.io/github/license/Riddersholm1/Money?label=license)](https://github.com/Riddersholm1/Money/blob/main/LICENSE)

An exact, ISO 4217-aware money type for .NET 10 and .NET 11 that never rounds behind your back.

```csharp
var price = new Money(100m, Currency.DKK);

price + new Money(50m, Currency.DKK);   // 150.00 DKK
price + new Money(50m, Currency.EUR);   // throws CurrencyMismatchException

new Money(10m, Currency.DKK).Allocate(3);
// 3.34 DKK, 3.33 DKK, 3.33 DKK — never loses a øre
```

## Features

- **Exact amounts** — arithmetic never rounds; rounding is always your explicit decision.
- **Lossless allocation** — split by count or ratio, and the parts always sum to the whole.
- **ISO 4217 precision** — 0, 2, 3 or 4 decimals as the currency requires, plus separate cash rounding.
- **Correct formatting and parsing** — the currency's precision, not the culture's; no guessed symbols.
- **Batteries included** — System.Text.Json built in, EF Core mapping and custom currencies as add-ons.
- **Fast** — arithmetic and parsing allocate nothing.
- **AOT- and trim-compatible**, with zero dependencies in the core package.

## Installation

```sh
dotnet add package Riddersholm.Money
```

| Package | Purpose |
|---|---|
| `Riddersholm.Money` | The `Money` and `Currency` types, formatting, parsing and JSON |
| `Riddersholm.Money.EntityFrameworkCore` | Mapping, LINQ translation and a precision guard for EF Core |
| `Riddersholm.Money.Generators` | Your own currencies on the built-in `Currency` type |

The packages target `net10.0` and `net11.0`.

## Quick start

```csharp
using Riddersholm.Money;

var daDK = new CultureInfo("da-DK");
var enUS = new CultureInfo("en-US");

var subtotal = new Money(100.005m, Currency.DKK) * 3;            // 300.015 DKK — exact
var payable  = subtotal.Round();                                 // 300.02 DKK — your decision

payable.ToString("C", daDK);                                     // 300,02 kr.
new Money(1234m, Currency.JPY).ToString("C", enUS);              // ¥1,234 — yen has no decimals

Money.Parse("100,50 kr.", daDK);                                 // 100.50 DKK
Money.TryParse("100 kr.", CultureInfo.InvariantCulture, out _);  // false — kr is DKK, NOK, SEK or ISK

JsonSerializer.Serialize(payable);                               // {"amount":300.02,"currency":"DKK"}
```

## Documentation

| Topic | Description |
|---|---|
| [Amounts and rounding](https://github.com/Riddersholm1/Money/blob/main/docs/amounts.md) | Exactness, minor units, cash rounding, comparison, conversion |
| [Allocation](https://github.com/Riddersholm1/Money/blob/main/docs/allocation.md) | The algorithms and their guarantees |
| [Formatting](https://github.com/Riddersholm1/Money/blob/main/docs/formatting.md) | All six format specifiers |
| [Parsing](https://github.com/Riddersholm1/Money/blob/main/docs/parsing.md) | What is accepted, and what is refused on purpose |
| [JSON](https://github.com/Riddersholm1/Money/blob/main/docs/json.md) | Shapes, strict reading and NativeAOT |
| [Entity Framework Core](https://github.com/Riddersholm1/Money/blob/main/docs/entity-framework-core.md) | Column mapping and the precision guard |
| [Custom currencies](https://github.com/Riddersholm1/Money/blob/main/docs/custom-currencies.md) | Adding currencies with the source generator |
| [Currency data](https://github.com/Riddersholm1/Money/blob/main/docs/currency-data.md) | Which currencies ship, and where the data comes from |
| [Performance](https://github.com/Riddersholm1/Money/blob/main/docs/performance.md) | Benchmarks, and what is deliberately not optimised |
| [Architecture](https://github.com/Riddersholm1/Money/blob/main/docs/architecture.md) | How the pieces fit, and why `Currency` is four bytes |
| [Design decisions](https://github.com/Riddersholm1/Money/blob/main/docs/design-decisions.md) | Every contested choice, with the argument against it |
| [Changelog](https://github.com/Riddersholm1/Money/blob/main/CHANGELOG.md) | Release notes and upgrade guides |

## Contributing

Contributions are welcome — see [CONTRIBUTING.md](https://github.com/Riddersholm1/Money/blob/main/CONTRIBUTING.md).
Please report security issues privately, as described in [SECURITY.md](https://github.com/Riddersholm1/Money/blob/main/SECURITY.md).
This project follows a [Code of Conduct](https://github.com/Riddersholm1/Money/blob/main/CODE_OF_CONDUCT.md).

## License

[MIT](https://github.com/Riddersholm1/Money/blob/main/LICENSE) © 2026 Jesper Bruhn Riddersholm
