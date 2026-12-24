using NetArchTest.Rules;

namespace Event_Driven_Architecture.Tests.ArchitectureTests;

/// <summary>Dependencies point inwards, and only Infrastructure knows how events travel.</summary>
[TestFixture]
public class LayerDependencyTests
{
    [Test]
    public void Contracts_Should_ReferenceOnlyTheFramework()
    {
        // Other services take this assembly as a package, so anything it references becomes their dependency too.
        // Collecting coverage adds the reference to netstandard.
        var references = Layers.Contracts.GetReferencedAssemblies().Select(reference => reference.Name);

        Assert.That(references, Has.All.StartsWith("System.").Or.EqualTo("netstandard"));
    }

    [Test]
    public void Domain_Should_NotDependOnOuterLayersOrFrameworks()
    {
        var result = Types.InAssembly(Layers.Domain)
            .ShouldNot()
            .HaveDependencyOnAny(
            [
                Layers.InfrastructureNamespace,
                Layers.ApiNamespace,
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                .. Layers.MessagingLibraries,
            ])
            .GetResult();

        Assert.That(result.FailingTypes.Select(type => type.FullName), Is.Empty);
    }

    [Test]
    public void Infrastructure_Should_NotDependOnTheApi()
    {
        var result = Types.InAssembly(Layers.Infrastructure)
            .ShouldNot().HaveDependencyOnAny(Layers.ApiNamespace)
            .GetResult();

        Assert.That(result.FailingTypes.Select(type => type.FullName), Is.Empty);
    }

    [Test]
    public void Api_Should_NotDependOnAQueueProviderOrTheMessagingLibrary()
    {
        // This is what makes the queue provider swappable: slices see only IEventPublisher and IEventHandler.
        // Wolverine's packages generate a type into every assembly, so look only at the API's own namespace.
        var result = Types.InAssembly(Layers.Api)
            .That().ResideInNamespace(Layers.ApiNamespace)
            .ShouldNot().HaveDependencyOnAny(Layers.MessagingLibraries)
            .GetResult();

        Assert.That(result.FailingTypes.Select(type => type.FullName), Is.Empty);
    }

    [Test]
    public void OnlyProviders_Should_DependOnABroker()
    {
        var result = Types.InAssembly(Layers.Infrastructure)
            .That().DoNotResideInNamespace(Layers.InfrastructureNamespace + ".Messaging.Providers")
            .ShouldNot().HaveDependencyOnAny("RabbitMQ", "Azure", "Wolverine.RabbitMQ", "Wolverine.AzureServiceBus")
            .GetResult();

        Assert.That(result.FailingTypes.Select(type => type.FullName), Is.Empty);
    }
}
