# Amounts, rounding and comparison

## Amounts are exact

`new Money(100.005m, Currency.DKK)` keeps `100.005`. Multiplication and division never round.

Whether VAT rounds per line or per invoice is a domain question with legal consequences, so the
library refuses to decide it for you. Round when you mean to — usually when persisting or displaying:

```csharp
var subtotal = unitPrice * quantity * taxRate;   // exact, no error accumulated
var payable  = subtotal.Round();                 // your decision, stated once
```

`IsCanonical` tells you whether an amount is actually representable in its currency.

## Minor units

Most libraries assume every currency has 100 minor units. ISO 4217 disagrees:

```csharp
Currency.JPY.DecimalDigits;         // 0
Currency.KWD.DecimalDigits;         // 3
Currency.CLF.DecimalDigits;         // 4
Currency.XXX.HasMinorUnit;          // false

new Money(1.2345m, Currency.KWD).Round();  // 1.234 KWD, not 1.23
```

Precision follows ISO 4217 exactly, so amounts agree with every bank, card scheme and ISO 20022 message.

Payment APIs and ISO 8583 messages carry amounts as integer minor units, and these conversions never
round either — an amount finer than the currency is refused rather than cut:

```csharp
Money.FromMinorUnits(1050, Currency.DKK);        // 10.50 DKK
new Money(10.50m, Currency.DKK).ToMinorUnits();  // 1050
new Money(10.505m, Currency.DKK).ToMinorUnits(); // throws — Round() first, deliberately
```

## Cash rounding

Cash precision is tracked separately from accounting precision, because small coins get withdrawn:

```csharp
new Money(12.34m, Currency.CHF).Round();        // 12.34 — the ledger
new Money(12.34m, Currency.CHF).RoundToCash();  // 12.35 — the till
new Money(12.30m, Currency.DKK).RoundToCash();  // 12.50 — Denmark has no coin below 50 øre
```

See [Currency data](currency-data.md) for where both precisions come from.

## Withdrawn currencies

Withdrawn currencies stay usable, because ledgers are full of them. `Currency.FromCode("BGN")` still
rounds and formats lev amounts after Bulgaria's move to the euro; `IsWithdrawn` tells you not to accept
it for new money, and naming `Currency.BGN` in new code produces an `[Obsolete]` warning.

## Unknown currencies

`Currency` packs the three letters of the ISO code into an integer, so the code *is* the value. A
currency loaded from a database round-trips byte for byte even if this library has never heard of it:

```csharp
var future = Currency.FromCode("QQQ");
future.Code;      // "QQQ"
future.IsKnown;   // false — no metadata, but the value is intact
```

`Round()` refuses to act on one, because rounding to a guessed precision is how money goes missing.
`Round(2)` works on anything.

## Comparison

```csharp
price > budget                       // throws if the currencies differ — that's a bug in your code
moneyList.OrderBy(m => m)            // works on mixed currencies: orders by currency, then amount
dkk100 == eur100                     // false — a correct answer, not an exception
```

`CompareTo` never throws, because it is what `List.Sort` calls and a comparer that throws corrupts the
sort rather than merely failing. The operators do throw, because `if (price > budget)` across two
currencies is a mistake worth catching where it happens.

## Currency conversion

Conversion is deliberately explicit, never implicit:

```csharp
var rate = new ExchangeRate(Currency.DKK, Currency.EUR, 0.134m);
rate.Convert(price).Round();   // 13.40 EUR
```

Fetching rates stays an application concern; where the number came from and how stale it may be are
auditing questions, not value-object questions.
