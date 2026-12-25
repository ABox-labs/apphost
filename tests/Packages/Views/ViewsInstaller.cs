using ABox.Composition.Installers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Views;

public sealed class Greeter {
    public string Hello(string name) => $"Hello {name}";
}

public sealed class ViewsInstaller: Installer {
    protected override void Install(InstallContext context) {
        context.Services.AddRazorComponents().AddInteractiveServerComponents();
        context.Services.AddTransient<IStartupFilter, ViewsFilter>();
    }
}

public sealed class ViewsFilter: IStartupFilter {
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app => {
        next(app);
        app.UseRouting();
        app.UseAntiforgery();
        app.UseEndpoints(endpoints => {
            endpoints.MapStaticAssets();
            endpoints.MapRazorComponents<Page>().AddInteractiveServerRenderMode();
        });
    };
}
