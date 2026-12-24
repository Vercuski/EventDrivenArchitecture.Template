using Event_Driven_Architecture.Api;
using Event_Driven_Architecture.Api.Common;
using Event_Driven_Architecture.Domain.Messaging;
using Event_Driven_Architecture.Infrastructure.Messaging;
using NetArchTest.Rules;

namespace Event_Driven_Architecture.Tests.ArchitectureTests;

/// <summary>Features talk to each other through events only.</summary>
[TestFixture]
public class SliceTests
{
    private static IEnumerable<string> FeatureNamespaces => Layers.Api.GetTypes()
        .Select(type => type.Namespace)
        .OfType<string>()
        .Where(ns => ns.StartsWith(Layers.FeaturesNamespace + ".", StringComparison.Ordinal))
        .Select(ns => string.Join('.', ns.Split('.').Take(Layers.FeaturesNamespace.Split('.').Length + 1)))
        .Distinct()
        .Order();

    [TestCaseSource(nameof(FeatureNamespaces))]
    public void Feature_Should_NotDependOnOtherFeatures(string feature)
    {
        var otherFeatures = FeatureNamespaces.Where(ns => ns != feature).ToArray();
        if (otherFeatures.Length == 0)
        {
            Assert.Pass("Only one feature exists, so there is nothing it could depend on yet.");
        }

        var result = Types.InAssembly(Layers.Api)
            .That().ResideInNamespace(feature)
            .ShouldNot().HaveDependencyOnAny(otherFeatures)
            .GetResult();

        Assert.That(result.FailingTypes.Select(type => type.FullName), Is.Empty);
    }

    [Test]
    public void EndpointsAndHandlers_Should_BeSealedAndLiveInFeatures()
    {
        var types = Layers.Api.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }
            && (typeof(IEndpoint).IsAssignableFrom(type) || typeof(ISliceHandler).IsAssignableFrom(type) || IsEventHandler(type)));

        Assert.That(
            types.Where(type => !type.IsSealed || type.Namespace?.StartsWith(Layers.FeaturesNamespace, StringComparison.Ordinal) != true),
            Is.Empty);
    }

    [Test]
    public void EveryPublishedContract_Should_BeInTheEventCatalog()
    {
        var catalog = EventCatalogRegistration.CreateEventCatalog();

        Assert.That(catalog.Events.Keys, Is.SupersetOf(Layers.Contracts.GetExportedTypes()));
    }

    [Test]
    public void EveryHandledEvent_Should_BeInTheEventCatalog()
    {
        var catalog = EventCatalogRegistration.CreateEventCatalog();

        Assert.That(catalog.Events.Keys, Is.SupersetOf(MessagingRegistration.FindHandlers(Layers.Api).Keys));
    }

    private static bool IsEventHandler(Type type)
    {
        return type.GetInterfaces().Any(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEventHandler<>));
    }
}
