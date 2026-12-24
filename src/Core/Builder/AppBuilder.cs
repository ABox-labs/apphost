using System.Reflection;
using System.Runtime.ExceptionServices;
using ABox.Composition;
using ABox.Composition.Containers;
using ABox.Composition.Installers;
using ABox.Composition.Installers.Detection;
using ABox.Composition.Microsoft;
using ABox.Messages;
using ABox.Messages.Catalog;
using ABox.Messages.Pipelines;
using ABox.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ABox.AppHost;

public sealed class AppBuilder<TApp> where TApp : App
{
    private readonly AppHost host;
    private readonly CompositionRoot root = new();
    private ContainerBridge bridge = new MicrosoftBridge();
    private Func<TApp> create = Create;
    private TApp? app;
    private bool ran;

    private AppBuilder(AppHost host, IReadOnlyList<Action<CompositionRoot>> compositions)
    {
        this.host = host;
        foreach(Action<CompositionRoot> compose in compositions)
        {
            compose(root);
        }
        root.Configure(context => app!.Compose(context));
    }

    public static AppBuilder<TApp> WithHost(AppHost host, string[]? args = null)
    {
        return WithHost(host, args, []);
    }

    public static AppBuilder<TApp> Create(string[] args)
    {
        return Create(args, Environment.GetEnvironmentVariable(AppBuilder.HostVariable), AppBuilder.Hosts);
    }

    public static AppBuilder<TApp> Create(string[] args, string? hostName, IReadOnlyList<HostOption> hosts)
    {
        ArgumentNullException.ThrowIfNull(args);
        HostOption? selected = HostOption.Select(hosts, hostName, out string? error);
        return WithHost(selected is null ? new NoHost(error) : selected.Create(), args, AppBuilder.Compositions);
    }

    public AppBuilder<TApp> Detect(Assembly assembly)
    {
        root.Detect(assembly);
        return this;
    }

    public AppBuilder<TApp> Install<TInstaller>() where TInstaller : Installer, new()
    {
        root.Install<TInstaller>();
        return this;
    }

    public AppBuilder<TApp> Without<TInstaller>() where TInstaller : Installer
    {
        root.Without<TInstaller>();
        return this;
    }

    public AppBuilder<TApp> Configure(Action<InstallContext> configure)
    {
        root.Configure(configure);
        return this;
    }

    public AppBuilder<TApp> UseContainer(ContainerBridge container)
    {
        bridge = container ?? throw new ArgumentNullException(nameof(container));
        return this;
    }

    public AppBuilder<TApp> WithApp(Func<TApp> factory)
    {
        create = factory ?? throw new ArgumentNullException(nameof(factory));
        return this;
    }

    public TApp Run()
    {
        if(Interlocked.Exchange(ref ran, true))
        {
            throw new InvalidOperationException($"This AppBuilder already ran {typeof(TApp).Name}. Make a new AppBuilder for the next run.");
        }
        app = create() ?? throw new InvalidOperationException($"The factory of WithApp gave no {typeof(TApp).Name}.");
        app.Claim();
        IServiceCollection services = host.NewServices();
        DetectApp();
        root.Configure(AddDefaults).InstallTo(services);
        IServiceProvider provider = host.NewProvider(services, installed => AppContainer.Build(installed, bridge));
        app.Start(host, provider);
        return app;
    }

    private static AppBuilder<TApp> WithHost(AppHost host, string[]? args, IReadOnlyList<Action<CompositionRoot>> compositions)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Claim();
        host.UseArgs(args ?? []);
        return new AppBuilder<TApp>(host, compositions);
    }

    private void DetectApp()
    {
        root.Detect(typeof(TApp).Assembly);
        if(Assembly.GetEntryAssembly() is { } entry && entry.IsDefined(typeof(InstallerReferencesAttribute)))
        {
            root.Detect(entry);
        }
    }

    private void AddDefaults(InstallContext context)
    {
        context.Services.TryAddSingleton(host.ReadArguments());
        context.Single<IApp>(app!);
        if(!context.Services.Any(d => d.ServiceType == typeof(NoMessages)))
        {
            context.Single<IOperationProvider>(provider => new MessageProvider(
                provider.GetRequiredService<ISerializer>(), provider.GetRequiredService<MessageCatalog>(), provider.GetService<GroupRoot>()));
        }
        if(!context.Services.HasPipeline(typeof(OperationCall)))
        {
            context.Services.AddPipeline(new PipelineBuilder<OperationCall>().Handlers(typeof(OperationCallHandler)));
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
}
