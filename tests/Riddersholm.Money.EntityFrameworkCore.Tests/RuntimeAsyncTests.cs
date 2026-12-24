using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace Riddersholm.Money.EntityFrameworkCore.Tests;

/// <summary>
/// Pins how async code is compiled for each framework — see the runtime-async note in
/// Directory.Build.targets.
/// </summary>
/// <remarks>
/// Here because this is the suite whose async tests matter: they drive <c>SaveChangesAsync</c> through
/// the precision guard, so on .NET 11 they run as runtime-async callers of EF Core 11, and on .NET 10 as
/// ordinary state machines calling EF Core 10. Without this test the .NET 11 half could quietly fall
/// back to state machines — a condition in the build typed slightly wrong is enough — and every other
/// test would still pass, because the two compile to the same behaviour.
/// </remarks>
public sealed class RuntimeAsyncTests
{
    [Fact]
    public void Async_methods_are_runtime_async_on_dotnet_11_and_state_machines_on_dotnet_10()
    {
        MethodInfo method = typeof(RuntimeAsyncTests).GetMethod(nameof(YieldOnceAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

        bool runtimeAsync = method.MethodImplementationFlags.HasFlag(MethodImplAttributes.Async);
        bool stateMachine = method.GetCustomAttribute<AsyncStateMachineAttribute>() is not null;

#if NET11_0_OR_GREATER
        Assert.True(runtimeAsync, "net11.0 builds should compile async methods with runtime-async=on.");
        Assert.False(stateMachine, "a runtime-async method has no compiler-generated state machine.");
#else
        Assert.False(runtimeAsync, "net10.0 has no runtime async outside a preview, so it must not be enabled there.");
        Assert.True(stateMachine, "net10.0 builds should keep compiler-generated state machines.");
#endif
    }

    /// <summary>
    /// The shipped assemblies must stay loadable on Mono, which runs Blazor WebAssembly and .NET MAUI and
    /// cannot execute a runtime-async method. NuGet hands those apps the same net11.0 build as everyone
    /// else, so one such method would be an <see cref="InvalidProgramException"/> in their application.
    /// </summary>
    [Theory]
    [InlineData(typeof(Money))]
    [InlineData(typeof(MoneyValueConverter))]
    public void The_shipped_assemblies_contain_no_runtime_async_methods(Type shipped)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        IEnumerable<string> runtimeAsync = shipped.Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(all))
            .Where(method => method.MethodImplementationFlags.HasFlag(MethodImplAttributes.Async))
            .Select(method => $"{method.DeclaringType}.{method.Name}");

        Assert.Empty(runtimeAsync);
    }

    private static async Task YieldOnceAsync() => await Task.Yield();
}
