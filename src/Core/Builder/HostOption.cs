namespace ABox.AppHost;

public sealed record HostOption(string Name, Func<Host> Create)
{
    public static HostOption? Select(IReadOnlyList<HostOption> hosts, string? name, out string error)
    {
        error = "";
        string names = string.Join(", ", hosts.Select(host => host.Name));
        if(hosts.Count == 0)
        {
            error = "The artifact has no host.";
            return null;
        }
        if(string.IsNullOrWhiteSpace(name))
        {
            if(hosts.Count == 1)
                return hosts[0];
            error = $"Set {AppBuilder.HostVariable} to the host to start: {names}.";
            return null;
        }
        HostOption? found = hosts.FirstOrDefault(host => string.Equals(host.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if(found is null)
            error = $"The host '{name}' is not in this artifact. The hosts are: {names}.";
        return found;
    }

    internal static Host HostOf(IReadOnlyList<HostOption> hosts, string? name)
    {
        return Select(hosts, name, out string error) is { } selected ? selected.Create() : new NoHost(error);
    }
}
