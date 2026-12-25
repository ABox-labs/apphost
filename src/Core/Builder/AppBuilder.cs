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
    private Host? host;
    private CompositionRoot? root;
    private ContainerBridge? bridge;
    private Func<TApp> create = Create;
    private TApp? app;
    private bool ran;

    public AppBuilder<TApp> UseHost(Host replacement)
    {
        host = replacement ?? throw new ArgumentNullException(nameof(replacement));
        return this;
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

    public TApp Run(params string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if(Interlocked.Exchange(ref ran, true))
        {
            throw new InvalidOperationException($"This AppBuilder already ran {typeof(TApp).Name}. Make a new AppBuilder for the next run.");
        }
        HostRegistration registration = host is null ? AppBuilder.Registration : new HostRegistration();
        Host started = host ?? HostOption.HostOf(registration.Hosts, Environment.GetEnvironmentVariable(AppBuilder.HostVariable));
        started.Claim();
        started.UseArgs(args);
        app = create() ?? throw new InvalidOperationException($"The factory of WithApp gave no {typeof(TApp).Name}.");
        app.Claim();
        IServiceCollection services = started.NewServices();
        AppInstallation installation = new AppInstallation(root ?? DefaultRoot(registration), context => AddApp(context, started, registration));
        if(root is not null && bridge is null)
        {
            installation.RejectContainer();
        }
        installation.InstallTo(services);
        IServiceProvider provider = started.NewProvider(services, installed => AppContainer.Build(installed, bridge ?? new MicrosoftBridge()));
        app.Start(started, provider);
        return app;
    }

    private static CompositionRoot DefaultRoot(HostRegistration registration)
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

    private void AddApp(InstallContext context, Host started, HostRegistration registration)
    {
        foreach(Action<InstallContext> add in registration.Operations)
        {
            add(context);
        }
        AddDefaults(context, started);
    }

    private void AddDefaults(InstallContext context, Host started)
    {
        context.Services.TryAddSingleton(started.ReadArguments());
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
