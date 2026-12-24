using System.Reflection;
using Event_Driven_Architecture.Api.Common;
using Event_Driven_Architecture.Contracts.Orders;
using Event_Driven_Architecture.Domain.Abstractions;
using Event_Driven_Architecture.Infrastructure.Messaging;

namespace Event_Driven_Architecture.Tests.ArchitectureTests;

/// <summary>The assemblies and namespaces that the architecture rules are about.</summary>
internal static class Layers
{
    public static readonly Assembly Contracts = typeof(OrderPlaced).Assembly;
    public static readonly Assembly Domain = typeof(Entity).Assembly;
    public static readonly Assembly Infrastructure = typeof(IQueueProvider).Assembly;
    public static readonly Assembly Api = typeof(IEndpoint).Assembly;

    public static readonly string ContractsNamespace = RootNamespace(typeof(OrderPlaced));
    public static readonly string DomainNamespace = RootNamespace(typeof(Entity));
    public static readonly string InfrastructureNamespace = RootNamespace(typeof(IQueueProvider));
    public static readonly string ApiNamespace = RootNamespace(typeof(IEndpoint));
    public static readonly string FeaturesNamespace = ApiNamespace + ".Features";

    /// <summary>Everything that is specific to a broker or to the messaging library.</summary>
    public static readonly string[] MessagingLibraries = ["Wolverine", "JasperFx", "RabbitMQ", "Azure"];

    // An assembly's name can differ from its namespace, such as My-Shop.Api and My_Shop.Api. These types are all one
    // namespace below the root.
    private static string RootNamespace(Type type) => type.Namespace![..type.Namespace!.LastIndexOf('.')];
}
