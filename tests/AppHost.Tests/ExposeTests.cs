using Calculator.Core;

namespace ABox.AppHost.Tests;

public class ExposeTests
{
    private DefaultApp app = null!;

    [SetUp]
    public void Start()
    {
        app = new AppBuilder<DefaultApp>().UseHost(new LocalHost())
            .UseRoot(Roots.Tests().Configure(services =>
            {
                services.Expose<Calculator.Core.Calculator>("calc");
                services.Expose<NoteBook>("notes");
            }))
            .Create();
    }

    [TearDown]
    public async Task Stop()
    {
        await app.DisposeAsync();
    }

    [Test]
    public async Task Each_public_method_is_an_operation()
    {
        IMessageResult result = await app.SendAsync(Operation.Of("calc/add", ("a", "2"), ("b", "3")));

        Assert.That(result.Error, Is.Null);
        Assert.That(result.Value, Is.EqualTo(5d));
    }

    [Test]
    public async Task Properties_are_not_operations()
    {
        IMessageResult result = await app.SendAsync(Operation.Of("calc/history"));

        Assert.That(result.Error?.Code, Is.EqualTo(Errors.NotFound));
    }

    [Test]
    public async Task The_exposed_type_is_one_instance()
    {
        await app.SendAsync(Operation.Of("notes/add", ("text", "a")));
        IMessageResult result = await app.SendAsync(Operation.Of("notes/all"));

        Assert.That((IReadOnlyList<Note>)result.Value!, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task With_marked_methods_only_those_are_operations_with_the_attribute_values()
    {
        ListHost host = new ListHost();
        await using DefaultApp marked = new AppBuilder<DefaultApp>().UseHost(host).UseRoot(Roots.Tests().Configure(services => services.Expose<Marked>()).Configure(services => services.WithoutMessageIntegration())).Create();
        List<OperationInfo> operations = host.Operations.ToList();

        Assert.That(operations.Select(o => o.Name), Is.EqualTo(new[] { "marks/read-it" }));
        Assert.That(operations[0].Description, Is.EqualTo("Reads."));
        Assert.That(operations[0].Effect, Is.EqualTo(Effect.Read));
    }

    [Test]
    public async Task Values_bind_with_the_serializer_rules()
    {
        await using DefaultApp bound = new AppBuilder<DefaultApp>().UseHost(new LocalHost())
            .UseRoot(Roots.Tests().Configure(services => services.AddOperation("x/day", (DayOfWeek day, bool flag) => $"{day} {flag}")))
            .Create();

        IMessageResult named = await bound.SendAsync(Operation.Of("x/day", ("day", "Monday"), ("flag", "true")));
        IMessageResult number = await bound.SendAsync(Operation.Of("x/day", ("day", "1"), ("flag", "true")));

        Assert.That(named.Value, Is.EqualTo("Monday True"));
        Assert.That(number.Error?.Code, Is.EqualTo(Errors.NotValid));
    }

    internal sealed class ListHost: Host
    {
        public IReadOnlyList<OperationInfo> Operations => Channel.Operations;

        protected override void Configure(string[] args)
        {
        }
    }

    [Operations("marks")]
    public sealed class Marked
    {
        [Operation("Reads.", Name = "ReadIt", Effect = Effect.Read)]
        public int Read()
        {
            return 1;
        }

        public int NotAnOperation()
        {
            return 2;
        }
    }
}
