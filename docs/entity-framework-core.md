# Entity Framework Core

```sh
dotnet add package Riddersholm.Money.EntityFrameworkCore
```

## Mapping

```csharp
modelBuilder.Entity<Product>().HasMoney(p => p.Price);
// Price_Amount decimal(19,4), Price_Currency char(3)

context.Products.Sum(p => p.Price.Amount);              // translated to SQL
context.Products.Where(p => p.Price.Currency == Currency.DKK);
```

The default `decimal(19,4)` covers every ISO currency exactly; EF's own default of `(18,2)` silently
truncates the three-decimal dinars. A single-column text mapping is available model-wide via
`ConfigureMoneyConventions()`.

## Precision guard

A database still rounds anything finer than its column on save — `13.40123 EUR` becomes `13.4012`
without a word. Turn that into an exception that names the entity, property and amount:

```csharp
options.UseSqlServer(connectionString).UseMoneyPrecisionGuard();
```
