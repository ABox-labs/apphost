using System.Reflection;
using System.Runtime.ExceptionServices;
using ABox.Serialization;
using ABox.TypeScan;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace ABox.AppHost;

public sealed class AppBuilder<TApp> where TApp : App
{
    private readonly AppHost host;
    private readonly List<ICompositionStep> steps = [];
    private Func<IServiceCollection, IServiceProvider>? container;
    private Func<TApp> create = Create;
    private int ran;

    private AppBuilder(AppHost host)
    {
        this.host = host;
    }

    public static AppBuilder<TApp> WithHost(AppHost host, string[]? args = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Claim();
        host.UseArgs(args ?? []);
        return new AppBuilder<TApp>(host);
    }

    public static AppBuilder<TApp> Create(string[] args)
    {
        return Create(args, Environment.GetEnvironmentVariable(AppBuilder.HostVariable), AppBuilder.Hosts);
    }

    public static AppBuilder<TApp> Create(string[] args, string? hostName, IReadOnlyList<HostOption> hosts)
    {
        ArgumentNullException.ThrowIfNull(args);
        HostOption? selected = HostOption.Select(hosts, hostName, out string? error);
        AppBuilder<TApp> builder = WithHost(selected is null ? new NoHost(error) : selected.Create(), args);
        foreach(Action<AppComposition> compose in AppBuilder.Compositions)
        {
            builder.WithStep(compose);
        }
        return builder;
    }

    public AppBuilder<TApp> WithServices(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return WithStep(new Step(app => configure(app.Services)));
    }

    public AppBuilder<TApp> WithStep(ICompositionStep step)
    {
        steps.Add(step ?? throw new ArgumentNullException(nameof(step)));
        return this;
    }

    public AppBuilder<TApp> WithStep(Action<AppComposition> apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        return WithStep(new Step(apply));
    }

    public AppBuilder<TApp> WithContainer(Func<IServiceCollection, IServiceProvider> build)
    {
        container = build ?? throw new ArgumentNullException(nameof(build));
        return this;
    }

    public AppBuilder<TApp> WithContainer<TContainer>(
        IServiceProviderFactory<TContainer> factory, Action<TContainer>? configure = null) where TContainer : notnull
    {
        ArgumentNullException.ThrowIfNull(factory);
        return WithContainer(services =>
        {
            TContainer builder = factory.CreateBuilder(services);
            configure?.Invoke(builder);
            return factory.CreateServiceProvider(builder);
        });
    }

    public AppBuilder<TApp> Expose<TTarget>(string? group = null, params string[] methods) where TTarget : class
    {
        return WithStep(new Step(app => app.Expose<TTarget>(group, methods)));
    }

    public AppBuilder<TApp> AddProvider<TProvider>() where TProvider : class, IOperationProvider
    {
        return WithStep(new Step(app => app.AddProvider<TProvider>()));
    }

    public AppBuilder<TApp> UseGroupRoot(string root)
    {
        return WithStep(new Step(app => app.UseGroupRoot(root)));
    }

    public AppBuilder<TApp> AddOperation(string name, Delegate run)
    {
        return WithStep(new Step(app => app.AddOperation(name, run)));
    }

    public AppBuilder<TApp> AddOperation(string name, string? description, Delegate run, Effect effect = Effect.Write)
    {
        return WithStep(new Step(app => app.AddOperation(name, description, run, effect)));
    }

    public AppBuilder<TApp> ScanTypes(params Assembly[] assemblies)
    {
        return WithStep(new Step(app => app.ScanTypes(assemblies)));
    }

    public AppBuilder<TApp> WithApp(Func<TApp> factory)
    {
        create = factory ?? throw new ArgumentNullException(nameof(factory));
        return this;
    }

    public TApp Run()
    {
        if(Interlocked.Exchange(ref ran, 1) == 1)
        {
            throw new InvalidOperationException($"This AppBuilder already ran {typeof(TApp).Name}. Make a new AppBuilder for the next run.");
        }
        TApp app = create() ?? throw new InvalidOperationException($"The factory of WithApp gave no {typeof(TApp).Name}.");
        app.Claim();
        IServiceCollection services = host.NewServices();
        Compose(app, services);
        IServiceProvider provider = host.NewProvider(services, container);
        app.Start(host, provider);
        return app;
    }

    private void Compose(TApp app, IServiceCollection services)
    {
        host.AddServices(services);
        AppComposition composition = new AppComposition(services);
        app.Compose(composition);
        foreach(ICompositionStep step in steps)
        {
            step.Apply(composition);
        }
        services.TryAddSingleton(host.ReadArguments());
        services.AddSingleton<IApp>(app);
        if(services.LastOrDefault(d => !d.IsKeyedService && d.ImplementationInstance is TypesOf)?.ImplementationInstance is not TypesOf types)
        {
            services.AddTypeScan(services.LastOrDefault(d => d.ImplementationInstance is ScanList)?.ImplementationInstance is ScanList scan
                ? TypeScopes.Of(scan.Assemblies)
                : TypeScopes.Default(typeof(TApp)));
            types = (TypesOf)services.Last(d => !d.IsKeyedService && d.ImplementationInstance is TypesOf).ImplementationInstance!;
        }
        services.AddSerializer(types);
        services.AddBus();
        if(!services.Any(d => d.ServiceType == typeof(NoMessages)))
        {
            services.AddSingleton<IOperationProvider>(p => new MessageProvider(
                p.GetRequiredService<ISerializer>(), p.GetRequiredService<TypesOf>(), p.GetRequiredService<Pipelines>(), p.GetService<GroupRoot>()));
        }
        if(!services.HasPipeline(typeof(OperationCall)))
        {
            services.AddPipeline(new PipelineBuilder<OperationCall>().Handlers(typeof(OperationCallHandler)));
        }
        services.AddSingleton<OperationCatalog>();
        services.AddSingleton(p => new OperationChannel(
            p.GetRequiredService<OperationCatalog>(), p.GetRequiredService<IServiceScopeFactory>(),
            p.GetRequiredService<Pipelines>(), p.GetServices<Gateway>()));
        if(!services.Any(d => d.ServiceType == typeof(ILoggerFactory)))
        {
            services.AddLogging();
        }
    }

    private static TApp Create()
    {
        ConstructorInfo? constructor = typeof(TApp).IsAbstract ? null : typeof(TApp).GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        if(constructor is null)
        {
            throw new InvalidOperationException(
                $"{typeof(TApp).Name} has no constructor with no parameters. Give one with WithApp(() => new {typeof(TApp).Name}(...)).");
        }
        try
        {
            return (TApp)constructor.Invoke(null);
        }
        catch(TargetInvocationException e) when(e.InnerException is { } inner)
        {
            ExceptionDispatchInfo.Capture(inner).Throw();
            throw;
        }
    }

    private sealed class Step(Action<AppComposition> apply): ICompositionStep
    {
        public void Apply(AppComposition composition)
        {
            apply(composition);
        }
    }
}
