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
using ABox.Serialization.Converters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ABox.AppHost;

public sealed class AppBuilder<TApp> where TApp : App
{
    private readonly Host host;
    private readonly HostRegistration registration;
    private CompositionRoot? root;
    private ContainerBridge? bridge;
    private Func<TApp> create = Create;
    private TApp? app;
    private bool ran;

    private AppBuilder(Host host, HostRegistration registration)
    {
        this.host = host;
        this.registration = registration;
    }

    public static AppBuilder<TApp> WithHost(Host host, string[]? args = null)
    {
        return WithHost(host, args, new HostRegistration());
    }

    public static AppBuilder<TApp> Create(string[] args)
    {
        return Create(args, Environment.GetEnvironmentVariable(AppBuilder.HostVariable), AppBuilder.Hosts);
    }

    public static AppBuilder<TApp> Create(string[] args, string? hostName, IReadOnlyList<HostOption> hosts)
    {
        ArgumentNullException.ThrowIfNull(args);
        HostOption? selected = HostOption.Select(hosts, hostName, out string? error);
        return WithHost(selected is null ? new NoHost(error) : selected.Create(), args, AppBuilder.Registration);
    }

    public AppBuilder<TApp> UseRoot(CompositionRoot replacement)
    {
        root = replacement ?? throw new ArgumentNullException(nameof(replacement));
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
        AppInstallation installation = new AppInstallation(root ?? DefaultRoot(), AddApp);
        if(root is not null && bridge is null)
        {
            installation.RejectContainer();
        }
        installation.InstallTo(services);
        IServiceProvider provider = host.NewProvider(services, installed => AppContainer.Build(installed, bridge ?? new MicrosoftBridge()));
        app.Start(host, provider);
        return app;
    }

    private static AppBuilder<TApp> WithHost(Host host, string[]? args, HostRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Claim();
        host.UseArgs(args ?? []);
        return new AppBuilder<TApp>(host, registration);
    }

    private CompositionRoot DefaultRoot()
    {
        CompositionRoot detecting = new CompositionRoot().Detect(typeof(TApp).Assembly);
        if(Assembly.GetEntryAssembly() is { } entry && entry.IsDefined(typeof(InstallerReferencesAttribute)))
        {
            detecting.Detect(entry);
        }
        foreach(string project in registration.Projects)
        {
            detecting.Detect(Assembly.Load(project));
        }
        return detecting;
    }

    private void AddApp(InstallContext context)
    {
        foreach(Action<InstallContext> add in registration.Operations)
        {
            add(context);
        }
        AddDefaults(context);
    }

    private void AddDefaults(InstallContext context)
    {
        context.Services.TryAddSingleton(host.ReadArguments());
        context.Single<IApp>(app!);
        if(!context.Services.Any(d => d.ServiceType == typeof(NoMessages)))
        {
            context.Single<IOperationProvider>(provider => new MessageProvider(
                provider.GetRequiredService<ISerializer>(), provider.GetRequiredService<MessageCatalog>()));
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
