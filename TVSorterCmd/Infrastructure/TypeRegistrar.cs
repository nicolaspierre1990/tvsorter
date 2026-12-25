using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace TVSorter.Cmd.Infrastructure;

/// <summary>
///     Lets Spectre.Console.Cli create its commands from the application's service collection,
///     so they can take the library's services in their constructors.
/// </summary>
internal sealed class TypeRegistrar(IServiceCollection services) : ITypeRegistrar
{
    public ITypeResolver Build() => new TypeResolver(services.BuildServiceProvider());

    public void Register(Type service, Type implementation) => services.AddSingleton(service, implementation);

    public void RegisterInstance(Type service, object implementation) => services.AddSingleton(service, implementation);

    public void RegisterLazy(Type service, Func<object> factory) => services.AddSingleton(service, _ => factory());

    private sealed class TypeResolver(ServiceProvider provider) : ITypeResolver, IDisposable
    {
        public object? Resolve(Type? type) => type == null ? null : provider.GetService(type);

        public void Dispose() => provider.Dispose();
    }
}
