using ABox.AppHost;
using Microsoft.Extensions.DependencyInjection;

return await AppBuilder.Create(args).Run();

public sealed class Greeter(Words words) {
    public string Hello(string name) => $"{words.Hello} {name}";
}

public sealed record Words(string Hello);

// AppHost finds this method by its name: Add plus the assembly name.
static class Setup {
    public static IServiceCollection AddApp(this IServiceCollection services) => services.AddSingleton(new Words("Hello"));
}
