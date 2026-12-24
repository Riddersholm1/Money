# Performance

Unless a table says otherwise, the figures below were measured with BenchmarkDotNet on .NET 11.0.1 (x64,
Linux) against **NodaMoney 2.11.0**, which is the closest comparable library and happens to make the
opposite choice on the one design decision where speed and robustness pull apart. Reproduce them with:

```sh
dotnet run -c Release --project bench/Riddersholm.Money.Benchmarks
```

The machine was an idle 4-core cloud VM (Intel Xeon, 2.6 GHz), not dedicated hardware. A second run
reproduced the typical figure within 3% and nine in ten within 10%, so a smaller difference than that is
noise. The few that varied more were measured again over four process launches, and that is the figure
shown. Compare the columns of one table with each other, not with numbers from another machine.

## .NET 11 against .NET 10

The same code on the same machine, in a shorter run that measured each suite on one runtime and then the
other:

| Operation | .NET 10 | .NET 11 |
|---|---:|---:|
| `Currency.FromCode("DKK")` | 4.7 ns | 1.4 ns |
| Equality | 5.7 ns | 3.6 ns |
| Add | 7.5 ns | 7.7 ns |
| `ToString("G")` | 102 ns | 81.7 ns |
| `TryFormat(Span<byte>)` | 124 ns | 74.2 ns |
| `Parse(string)` | 82.9 ns | 70.7 ns |
| `Allocate(Span<Money>)`, 64 | 167 ns | 149 ns |
| Serialize (reflection) | 199 ns | 166 ns |

No operation is measurably slower on .NET 11, and every one allocates the same on both. The gains come
from the runtime: the library's code is the same.

## Arithmetic

| Operation | Riddersholm.Money | NodaMoney | bare `decimal` |
|---|---:|---:|---:|
| Create | 1.2 ns | 16.9 ns | — |
| `Currency.FromCode("DKK")` | 1.5 ns | — | — |
| Add | 7.6 ns | 19.3 ns | 7.6 ns |
| Subtract | 7.9 ns | 19.2 ns | — |
| Multiply | 3.9 ns | 27.1 ns | — |
| Divide | 33.1 ns | 56.6 ns | — |
| Round | 12.7 ns | — | 1.9 ns |
| Equality | 3.4 ns | 4.0 ns | — |
| Read `DecimalDigits` | 3.4 ns | — | — |
| Read `Symbol` | 4.4 ns | — | — |

**Nothing here allocates.**

On addition, `Money` and a bare `decimal` measure within a tenth of a nanosecond of each other, and the
ordering between them is not stable enough to mean anything — the honest reading is that **the currency
check costs nothing measurable**, not that adding money is faster than adding a number. An earlier
version of this document reported the difference as though it were a result; it was harness noise.

Two rows do deserve comment.

**The wider struct no longer costs anything on equality.** NodaMoney packs the currency into the unused
bits of the `decimal`'s flags word, which gets `Money` down to 16 bytes and turns equality into a single
128-bit comparison. Ours is 24 bytes and compares two fields. On .NET 10 that made ours the slower one, by
1.4 ns on this machine; on .NET 11 it is level or slightly ahead. The packed trick depends on `decimal`'s
internal layout, needs reinterpretation to read back, and produces a `decimal` that is only valid as long
as nothing inspects it closely. The stated priority for this library is correctness over
micro-optimisation, so the choice would stand even if the gap came back.

**Reading currency metadata does not allocate and does not run a static constructor.** Precision comes
from a `ReadOnlySpan<byte>` over data embedded in the assembly, not from a `CurrencyInfo` object. That
matters because rounding is on everyone's hot path — materialising metadata objects to read one byte
would allocate the whole table the first time anyone rounded an amount.

## Formatting and parsing

| Operation | Riddersholm.Money | NodaMoney |
|---|---:|---:|
| `ToString("G")` | 85.2 ns / 48 B | 109 ns / 48 B |
| `ToString("C")`, `CultureInfo.GetCultureInfo("da-DK")` | 148 ns / 48 B | — |
| `ToString("C")`, `new CultureInfo("da-DK")` | 294 ns / 360 B | — |
| `TryFormat(Span<char>)` | 73.6 ns / **0 B** | — |
| `TryFormat(Span<byte>)` | 75.5 ns / **0 B** | — |
| `Parse(string)` | 71.2 ns / **0 B** | 103 ns / **0 B** |
| `Parse(ReadOnlySpan<char>)` | 70.9 ns / **0 B** | — |
| `Parse(ReadOnlySpan<byte>)` | 77.2 ns / **0 B** | — |
| `Currency.Parse("DKK")` | 1.4 ns / **0 B** | — |

The two `C` rows differ only in the culture. One made with `new` can still be changed, so its format is
derived on every call instead of cached; see [formatting.md](formatting.md).

Parsing allocates nothing at all, and `ToString` allocates only the string it returns — the 48 bytes
are the result, not overhead. Every formatting path goes through `TryFormat` into a stack buffer, so
supplying your own buffer removes the last allocation.

### The `C` format's derived-format cache, once it is full

`C` needs a `NumberFormatInfo` carrying the *currency's* symbol and precision rather than the culture's,
so one is derived per culture/currency pair and memoised. The cache is capped at 1024 entries, because
the key space is cultures × currencies and an application formatting attacker-influenced pairs could
otherwise grow it without bound. Past the cap, formatting still works — it just stops memoising.

| | Time | Allocated |
|---|---:|---:|
| `ToString("C")`, pair is cached | 133 ns | 48 B |
| `ToString("C")`, past the cap | 285 ns | 360 B |
| `ToString("C")`, past the cap, with the original cap check (earlier .NET 10 run) | **5364 ns** | 360 B |

These rows use another culture and currency than the table above, so the cached figure differs a little.

The extra 150 ns and 312 bytes on the middle row are one `NumberFormatInfo.Clone()` — the honest price
of not memoising, and the reason the cap does not simply throw the cache away.

The third row is the one worth keeping. The cap was first tested with `ConcurrentDictionary.Count`,
which acquires **every bucket lock**; the moment the cache filled, each format call for an uncached pair
took all of them — an 18× regression on a path that is supposed to be lock-free, and that was
single-threaded, so under real concurrency it would have been a convoy. The size is now tracked in an
`Interlocked` counter read with `Volatile.Read`. `FormatCacheBenchmarks` exists to make that row visible
if anyone reintroduces the problem.

## Allocation (splitting an amount)

| Recipients | `Allocate(n)` | `Allocate(Span<Money>)` | `Allocate(ratios)` | NodaMoney `Split` |
|---|---:|---:|---:|---:|
| 3 | 69.3 ns / 96 B | **42.0 ns / 0 B** | 213 ns / 96 B | 224 ns / 200 B |
| 12 | 126 ns / 312 B | **57.0 ns / 0 B** | 645 ns / 312 B | 554 ns / 344 B |
| 64 | 436 ns / 1,560 B | **148 ns / 0 B** | 5,906 ns / 4,704 B | 2,053 ns / 1,176 B |

The two sections below tell how the code got here. Their before-and-after figures come from earlier runs on
.NET 10, on a machine that was not recorded, so compare them with each other and not with the table above.

### A worked example of measuring before optimising

The first implementation did all its arithmetic in `decimal`, chosen for magnitude safety without any
thought about cost. Benchmarks said a 64-way split took **4122 ns** — slower than NodaMoney's 2838 ns.
Profiling the shape of the code made the reason obvious: one `decimal` division per recipient to
convert minor units back into an amount, at roughly 30 ns each.

The fix was to do the split in `long` arithmetic and construct the result decimal directly from an
integer and a scale, with no division at all. That path applies whenever the minor-unit divisor is a
power of ten — every ISO currency, and any registered one that is not divided into fifths or similar —
and whenever the amount fits in a `long` of minor
units, which for DKK means anything under about 9×10¹⁶. The `decimal` path is still there for
everything else, so behaviour is unchanged and the property tests that assert the sum is preserved pass
untouched.

| | before | after |
|---|---:|---:|
| `Allocate(3)` | 298 ns | 63 ns |
| `Allocate(64)` | 4122 ns | 903 ns |
| `Allocate(Span<Money>)`, 64 | 2347 ns | **148 ns** |

A 4.6× improvement on the array overload and 16× on the span one. None of it was guessable in advance —
the original code looked perfectly reasonable.

### Ratio allocation: exactness that happened to be faster

The largest-remainder method decides who receives the leftover minor units by comparing each
recipient's shortfall. Those comparisons were done on `decimal`s computed as `units * (weight / total)`,
where the division rounds to 28 significant digits — so two recipients whose exact shortfalls *tied*
could be put in the wrong order, and the spare unit went somewhere the documented rule says it should
not. Splitting 757,197 JPY nineteen ways was one such case; a differential test against an exact
integer oracle found it.

The fix computes the shortfalls in `Int128`, falling back to `BigInteger` for weights large enough to
overflow it. Integer arithmetic cannot round, so a tie stays a tie and position breaks it.

| Recipients | before (decimal) | after (Int128) |
|---|---:|---:|
| 3 | 486 ns | **247 ns** |
| 12 | 2,142 ns | **838 ns** |
| 64 | 20,097 ns | **6,581 ns** |

The correct version is 2–3× faster, which was not the goal and is worth being honest about: `decimal`
multiplication and division are far more expensive than `Int128`'s, and the original code was paying
for a rounding step it did not want in the first place. Allocation counts are unchanged.

Splits of more than 64 parts sort the shortfalls instead of searching for the largest one per spare unit,
which was quadratic. These are single stopwatch runs on .NET 10, not BenchmarkDotNet figures:

| Recipients | searching | sorting |
|---|---:|---:|
| 1,000 | 0.9 ms | 0.13 ms |
| 5,000 | 21.5 ms | 0.86 ms |
| 50,000 | 5,068 ms | 11 ms |

## JSON

| Operation | Time | Allocated |
|---|---:|---:|
| Serialize (reflection) | 164 ns | 96 B |
| Serialize (source-generated) | 175 ns | 96 B |
| Serialize to UTF-8 | 144 ns | 64 B |
| Serialize compact (`"100.50 DKK"`) | 191 ns | 48 B |
| Deserialize | 266 ns | 32 B |
| Deserialize (source-generated) | 264 ns | 32 B |
| Deserialize from UTF-8 | 253 ns | 32 B |

The source-generated path is no faster than reflection here, within noise. Use it because it is the one
that works under NativeAOT and full trimming.

## What is deliberately not optimised

- **`Money` is 24 bytes, not 16.** See the equality row above.
- **Division keeps full `decimal` precision.** `100 DKK / 3` carries 28 significant digits rather than
  being truncated to the currency's precision. Truncating would be faster and would silently lose
  money.
- **`Allocate` refuses non-canonical amounts** instead of rounding them for you. The check costs a
  multiply and a comparison, and it is the difference between a split that sums correctly and one that
  quietly does not.
- **Metadata lookup for unknown currencies allocates.** `Currency.FromCode("QQQ").Info` synthesises a
  fallback each time rather than caching, because caching arbitrary caller-supplied codes is an
  unbounded-growth hazard. Known currencies — the case that matters — are cached.

## Method

This document is the only place benchmark figures are published; other documents link here rather than
repeat them. Two numbers for one fact is how they drift apart.

Every number here came from a run before the corresponding claim was written. Where a measurement
contradicted a design assumption, the design changed and the old number was kept in the table above.
