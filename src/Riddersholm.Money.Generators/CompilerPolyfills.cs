// netstandard2.0 predates these compiler-only types. They exist purely so that records, 'init'
// accessors and the C# 15 union in Json/JsonValue.cs compile; nothing here is ever emitted into
// generated output, and none of it is visible outside this assembly.
//
// THE NAMESPACE IS LOAD-BEARING. The compiler resolves each of these types by its exact fully-qualified
// name — System.Runtime.CompilerServices.IsExternalInit, .UnionAttribute, .IUnion — and by no other
// means. Moving them into the project's own namespace — which is what a "namespace must match folder
// structure" rule will suggest — makes every 'init' accessor and every record in this assembly fail with
// CS0518, as it did once already, and the union with CS0518 and CS0656. Declaring a type in a System
// namespace is otherwise poor practice, which is why the suppression below is scoped to this one file
// instead of being switched off repository-wide.
//
// .NET 11 ships the union types itself, which is why only this netstandard2.0 project needs them. They
// are internal, so they cannot collide with the real ones in an assembly that references this one.

// Two tools, two suppressions. The pragma silences Roslyn's IDE0130; ReSharper and Rider use their own
// inspection IDs and would otherwise keep offering "move to Riddersholm.Money.Generators" as a one-key
// quick-fix, with nothing to warn that taking it stops the assembly compiling.
#pragma warning disable IDE0130 // Namespace does not match folder structure — deliberate, see above.

// ReSharper disable once CheckNamespace
namespace System.Runtime.CompilerServices;

// Referenced by the compiler, never by our code, so every "unused" analysis is right and irrelevant.
// ReSharper disable once UnusedType.Global
internal static class IsExternalInit;

/// <summary>Marks a type as a C# 15 union. The compiler applies it to every <c>union</c> declaration.</summary>
// ReSharper disable once UnusedType.Global
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
internal sealed class UnionAttribute : Attribute;

/// <summary>Gives access to a union's contents. The compiler implements it on every <c>union</c> declaration.</summary>
// ReSharper disable once UnusedType.Global
internal interface IUnion
{
    /// <summary>The value the union holds, or <see langword="null"/>.</summary>
    object? Value { get; }
}

#pragma warning restore IDE0130
