using System.Reflection;
using EventDrivenArchitecture.Api.Common;
using EventDrivenArchitecture.Contracts.Orders;
using EventDrivenArchitecture.Domain.Abstractions;
using EventDrivenArchitecture.Infrastructure.Messaging;

namespace EventDrivenArchitecture.Tests.ArchitectureTests;

/// <summary>The assemblies and namespaces that the architecture rules are about.</summary>
internal static class Layers
{
    public static readonly Assembly Contracts = typeof(OrderPlaced).Assembly;
    public static readonly Assembly Domain = typeof(Entity).Assembly;
    public static readonly Assembly Infrastructure = typeof(IQueueProvider).Assembly;
    public static readonly Assembly Api = typeof(IEndpoint).Assembly;

    public static readonly string ContractsNamespace = Contracts.GetName().Name!;
    public static readonly string DomainNamespace = Domain.GetName().Name!;
    public static readonly string InfrastructureNamespace = Infrastructure.GetName().Name!;
    public static readonly string ApiNamespace = Api.GetName().Name!;
    public static readonly string FeaturesNamespace = ApiNamespace + ".Features";

    /// <summary>Everything that is specific to a broker or to the messaging library.</summary>
    public static readonly string[] MessagingLibraries = ["Wolverine", "JasperFx", "RabbitMQ", "Azure"];
}
